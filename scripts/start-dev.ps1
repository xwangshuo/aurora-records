<#
.SYNOPSIS
    学生成绩管理系统一键启动脚本（Windows / PowerShell）。

.DESCRIPTION
    1. 检查 .NET、Node.js、npm、SQL Server LocalDB 与 sqlcmd。
    2. 首次运行且 StudentDB 不存在时，自动执行 database 目录中的建库脚本。
    3. 缺少前端依赖时自动执行 npm install。
    4. 分别在独立窗口启动后端 API（5000）和前端 Vite（4000）。
    5. 等待服务就绪后打开浏览器。

.EXAMPLE
    .\scripts\start-dev.ps1
    正常启动；不会删除已有数据库。

.EXAMPLE
    .\scripts\start-dev.ps1 -InitDatabase -Force
    删除并重建 StudentDB，然后启动系统。

.EXAMPLE
    .\scripts\start-dev.ps1 -CheckOnly
    只检查本机环境、数据库和端口状态，不启动服务。
#>
[CmdletBinding()]
param(
    [switch]$InitDatabase,
    [switch]$Force,
    [switch]$NoBrowser,
    [switch]$CheckOnly,
    [int]$BackendPort = 5000,
    [int]$FrontendPort = 4000,
    [string]$DbInstance = '(localdb)\MSSQLLocalDB'
)

$ErrorActionPreference = 'Stop'

$Root = Split-Path -Parent $PSScriptRoot
$BackendDir = Join-Path $Root 'backend'
$ApiProject = Join-Path $BackendDir 'src\StudentScore.Api\StudentScore.Api.csproj'
$FrontendDir = Join-Path $Root 'frontend'
$DatabaseDir = Join-Path $Root 'database'
$LogDir = Join-Path $Root 'logs'
$BackendUrl = "http://localhost:$BackendPort"
$FrontendUrl = "http://localhost:$FrontendPort"

function Write-Step {
    param([string]$Message)
    Write-Host "`n==> $Message" -ForegroundColor Cyan
}

function Write-Ok {
    param([string]$Message)
    Write-Host "[OK] $Message" -ForegroundColor Green
}

function Write-WarnMessage {
    param([string]$Message)
    Write-Host "[警告] $Message" -ForegroundColor Yellow
}

function Test-Command {
    param([string]$Name)
    return $null -ne (Get-Command $Name -ErrorAction SilentlyContinue)
}

function Get-ListenerProcess {
    param([int]$Port)

    $connection = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue |
        Select-Object -First 1

    if ($null -eq $connection) {
        return $null
    }

    $process = Get-Process -Id $connection.OwningProcess -ErrorAction SilentlyContinue
    [PSCustomObject]@{
        Port = $Port
        ProcessId = $connection.OwningProcess
        ProcessName = if ($process) { $process.ProcessName } else { '未知进程' }
    }
}

function Test-HttpReady {
    param([string]$Url)

    try {
        $null = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 2 -MaximumRedirection 0
        return $true
    }
    catch {
        # 404/401 等 HTTP 响应也说明 Web 服务已经开始监听。
        return $null -ne $_.Exception.Response
    }
}

function Wait-HttpReady {
    param(
        [string]$Name,
        [string]$Url,
        [int]$TimeoutSeconds
    )

    Write-Host "等待 $Name 就绪" -NoNewline
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)

    while ((Get-Date) -lt $deadline) {
        if (Test-HttpReady -Url $Url) {
            Write-Host ' 完成' -ForegroundColor Green
            return $true
        }

        Start-Sleep -Seconds 2
        Write-Host '.' -NoNewline
    }

    Write-Host ' 超时' -ForegroundColor Red
    return $false
}

function Start-LocalDbIfNeeded {
    if ($DbInstance -notlike '(localdb)*') {
        return
    }

    if (-not (Test-Command 'sqllocaldb')) {
        Write-WarnMessage '未找到 SqlLocalDB 命令，将跳过 LocalDB 启动检查。'
        return
    }

    $instanceName = $DbInstance -replace '^\(localdb\)\\?', ''
    if ([string]::IsNullOrWhiteSpace($instanceName)) {
        $instanceName = 'MSSQLLocalDB'
    }

    try {
        $null = & sqllocaldb start $instanceName 2>&1
    }
    catch {
        Write-WarnMessage "LocalDB 实例 $instanceName 启动检查失败，将继续尝试连接。"
    }
}

function Get-DatabaseState {
    if (-not (Test-Command 'sqlcmd')) {
        return 'SqlCmdMissing'
    }

    $query = "SET NOCOUNT ON; SELECT CASE WHEN DB_ID('StudentDB') IS NULL THEN 'MISSING' ELSE 'READY' END;"
    $output = & sqlcmd -S $DbInstance -E -C -Q $query -h -1 -W 2>&1
    $exitCode = $LASTEXITCODE

    if ($exitCode -ne 0) {
        return 'Unreachable'
    }

    $match = $output |
        ForEach-Object { $_.ToString() } |
        Where-Object { $_ -match 'MISSING|READY' } |
        Select-Object -Last 1

    if ($match -match 'READY') {
        return 'READY'
    }

    if ($match -match 'MISSING') {
        return 'MISSING'
    }

    return 'Unknown'
}

function Invoke-DatabaseScripts {
    param([switch]$Reset)

    if (-not (Test-Command 'sqlcmd')) {
        throw '未找到 sqlcmd，无法初始化数据库。请安装 SQL Server Client Tools / sqlcmd 后重试。'
    }

    $scripts = @(
        '01_create_database.sql',
        '02_init_data.sql',
        '03_course_schedule.sql',
        '04_academic_upgrade.sql',
        '05_role_permission.sql',
        '06_announcement_copy.sql'
    )

    foreach ($scriptName in $scripts) {
        $scriptPath = Join-Path $DatabaseDir $scriptName
        if (-not (Test-Path -LiteralPath $scriptPath)) {
            throw "缺少数据库脚本：$scriptPath"
        }

        Write-Host "  执行 $scriptName"
        & sqlcmd -S $DbInstance -E -C -f 65001 -b -i $scriptPath
        if ($LASTEXITCODE -ne 0) {
            throw "数据库脚本执行失败：$scriptName"
        }
    }

    Write-Ok '数据库初始化完成。'
}

function Start-ServiceWindow {
    param(
        [string]$Title,
        [string]$WorkingDirectory,
        [string]$Command,
        [string]$LogPath
    )

    $fullCommand = @"
`$Host.UI.RawUI.WindowTitle = '$Title'
Set-Location -LiteralPath '$WorkingDirectory'
Write-Host '$Title' -ForegroundColor Cyan
Write-Host '日志文件：$LogPath' -ForegroundColor DarkGray
Write-Host ''
$Command 2>&1 | Tee-Object -FilePath '$LogPath'
Write-Host ''
Write-Host '服务进程已退出。可查看上方错误信息或日志文件。' -ForegroundColor Yellow
"@

    $encodedCommand = [Convert]::ToBase64String(
        [System.Text.Encoding]::Unicode.GetBytes($fullCommand)
    )

    Start-Process -FilePath 'powershell.exe' `
        -WorkingDirectory $WorkingDirectory `
        -ArgumentList @('-NoExit', '-NoProfile', '-ExecutionPolicy', 'Bypass', '-EncodedCommand', $encodedCommand) |
        Out-Null
}

# 1. 基础路径检查
if (-not (Test-Path -LiteralPath $ApiProject)) {
    throw "未找到后端入口项目：$ApiProject"
}

if (-not (Test-Path -LiteralPath (Join-Path $FrontendDir 'package.json'))) {
    throw "未找到前端 package.json：$FrontendDir"
}

if (-not (Test-Path -LiteralPath $DatabaseDir)) {
    throw "未找到数据库脚本目录：$DatabaseDir"
}

New-Item -ItemType Directory -Path $LogDir -Force | Out-Null

# 2. 运行环境检查
Write-Step '检查本机运行环境'

if (-not (Test-Command 'dotnet')) {
    throw '未找到 dotnet 命令。请先安装 .NET 10 SDK：https://dotnet.microsoft.com/download'
}

$dotnetVersionText = (& dotnet --version | Select-Object -First 1)
$dotnetVersion = $null
if ([version]::TryParse($dotnetVersionText, [ref]$dotnetVersion)) {
    if ($dotnetVersion.Major -lt 10) {
        throw "当前 .NET SDK 为 $dotnetVersionText，本项目需要 .NET 10 SDK。"
    }
}
Write-Ok ".NET SDK $dotnetVersionText"

if (-not (Test-Command 'node')) {
    throw '未找到 node 命令。请先安装 Node.js 20 或更高版本：https://nodejs.org/'
}

$nodeVersionText = (& node --version).TrimStart('v')
$nodeVersion = $null
if ([version]::TryParse($nodeVersionText, [ref]$nodeVersion)) {
    if ($nodeVersion.Major -lt 20) {
        Write-WarnMessage "Node.js 版本为 $nodeVersionText，建议升级到 Node.js 20 或更高版本。"
    }
}
Write-Ok "Node.js $nodeVersionText"

if (-not (Test-Command 'npm')) {
    throw '未找到 npm 命令。请重新安装 Node.js，并确认 npm 已加入 PATH。'
}
Write-Ok "npm $(& npm --version)"

# 3. 数据库检查与初始化
Write-Step '检查 SQL Server LocalDB 与 StudentDB'
Start-LocalDbIfNeeded
$databaseState = Get-DatabaseState

switch ($databaseState) {
    'READY' {
        Write-Ok 'StudentDB 已存在，保留现有数据。'

        if ($InitDatabase) {
            if (-not $Force) {
                Write-WarnMessage '-InitDatabase 会先删除并重建 StudentDB，现有数据将全部丢失。'
                $answer = Read-Host '确认重建请输入 YES，其他输入将取消初始化'
                if ($answer -ne 'YES') {
                    Write-Host '已取消数据库重建，继续使用现有数据库。'
                    $InitDatabase = $false
                }
                else {
                    Invoke-DatabaseScripts -Reset
                }
            }
            else {
                Write-WarnMessage '已指定 -Force，开始删除并重建 StudentDB。'
                Invoke-DatabaseScripts -Reset
            }
        }
    }
    'MISSING' {
        Write-WarnMessage '未检测到 StudentDB，将自动创建并写入演示数据。'
        Invoke-DatabaseScripts
    }
    'SqlCmdMissing' {
        Write-WarnMessage '未找到 sqlcmd，无法自动检查或初始化数据库。后端启动后可能无法连接数据库。'
    }
    'Unreachable' {
        Write-WarnMessage "无法连接数据库实例 $DbInstance。请确认 LocalDB/SQL Server 已启动，或修改 appsettings.json 连接串。"
    }
    default {
        Write-WarnMessage '无法确认 StudentDB 状态，将继续启动；如后端报数据库错误，请手动执行 database 目录脚本。'
    }
}

# 4. 端口检查
Write-Step "检查端口 $BackendPort / $FrontendPort"
$backendListener = Get-ListenerProcess -Port $BackendPort
$frontendListener = Get-ListenerProcess -Port $FrontendPort

if ($null -ne $backendListener -and $null -ne $frontendListener) {
    $backendReady = Test-HttpReady -Url $BackendUrl
    $frontendReady = Test-HttpReady -Url $FrontendUrl

    if ($backendReady -and $frontendReady) {
        if ($NoBrowser) {
            Write-Ok '系统已在运行。'
        }
        else {
            Write-Ok '系统已在运行，正在打开浏览器。'
            Start-Process $FrontendUrl | Out-Null
        }
        return
    }
}

if ($null -ne $backendListener -or $null -ne $frontendListener) {
    $occupied = @($backendListener, $frontendListener) |
        Where-Object { $null -ne $_ } |
        ForEach-Object { "端口 $($_.Port) 被 PID $($_.ProcessId)（$($_.ProcessName)）占用" }

    throw ($occupied -join "；") + '。请先关闭旧服务窗口或停止对应进程后重试。'
}

Write-Ok '端口均空闲。'

if ($CheckOnly) {
    Write-Step '检查完成（-CheckOnly），未启动服务。'
    return
}

# 5. 前端依赖
if (-not (Test-Path -LiteralPath (Join-Path $FrontendDir 'node_modules'))) {
    Write-Step '首次运行，安装前端依赖（npm install）'
    Push-Location $FrontendDir
    try {
        & npm install --no-audit --no-fund
        if ($LASTEXITCODE -ne 0) {
            throw 'npm install 失败，请检查网络或 npm 镜像配置。'
        }
    }
    finally {
        Pop-Location
    }
    Write-Ok '前端依赖安装完成。'
}

# 6. 启动后端和前端
$timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backendLog = Join-Path $LogDir "backend-$timestamp.log"
$frontendLog = Join-Path $LogDir "frontend-$timestamp.log"

Write-Step '启动后端 API 与前端开发服务器'

$backendCommand = @"
`$env:ASPNETCORE_ENVIRONMENT = 'Development'
`$env:ASPNETCORE_URLS = '$BackendUrl'
dotnet run --project '$ApiProject'
"@

$frontendCommand = "npm run dev"

Start-ServiceWindow `
    -Title "学生成绩系统 - 后端 API ($BackendPort)" `
    -WorkingDirectory $BackendDir `
    -Command $backendCommand `
    -LogPath $backendLog

Start-ServiceWindow `
    -Title "学生成绩系统 - 前端 Vite ($FrontendPort)" `
    -WorkingDirectory $FrontendDir `
    -Command $frontendCommand `
    -LogPath $frontendLog

# 7. 等待就绪并打开浏览器
$backendReady = Wait-HttpReady -Name '后端 API' -Url $BackendUrl -TimeoutSeconds 180
$frontendReady = Wait-HttpReady -Name '前端页面' -Url $FrontendUrl -TimeoutSeconds 120

if (-not $backendReady) {
    Write-WarnMessage "后端未在限定时间内就绪，请查看后端窗口或日志：$backendLog"
}

if (-not $frontendReady) {
    Write-WarnMessage "前端未在限定时间内就绪，请查看前端窗口或日志：$frontendLog"
    throw '前端启动失败。'
}

Write-Step '启动完成'
Write-Ok "访问地址：$FrontendUrl"
Write-Host '演示账号：admin / Admin@123；教师 1001 / 1001@123；学生 2026001 / 2026001@123'
Write-Host '停止服务：关闭标题为“学生成绩系统”的两个 PowerShell 窗口即可。'
Write-Host "运行日志：$LogDir"

if (-not $NoBrowser) {
    Start-Process $FrontendUrl | Out-Null
}

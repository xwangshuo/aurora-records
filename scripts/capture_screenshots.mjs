// 截图脚本：用本机 Chrome + playwright-core 以 1440×900 视口截取各角色的真实页面
//
// 运行前提：
//   1. 后端已启动：cd backend && dotnet run --project src/StudentScore.Api --no-launch-profile   （http://localhost:5000）
//   2. 前端已启动：cd frontend && npm run dev                                                  （http://localhost:4000）
//   3. 能加载 playwright-core（仅用于驱动本机已安装的 Chrome，不下载额外浏览器）：
//        npm i playwright-core                      （在任意目录安装后，设置环境变量 PW_CORE_DIR 指向其 node_modules\playwright-core）
//        默认还会尝试 %TEMP%\pw-shot\node_modules\playwright-core 与 frontend\node_modules\playwright-core
//
// 用法：
//   node scripts/capture_screenshots.mjs [输出目录]     默认输出到 docs/screenshots/v7-aurora
//
// 说明：脚本只读取数据，不修改数据库；登录态通过调用 POST /api/auth/login 获取令牌后写入 localStorage，
//       与前端 src/stores/user.ts 的存储键（student-score-token / student-score-user）保持一致。
import { createRequire } from 'node:module'
import path from 'node:path'
import os from 'node:os'
import fs from 'node:fs'
import { fileURLToPath } from 'node:url'

const __dirname = path.dirname(fileURLToPath(import.meta.url))
const ROOT = path.resolve(__dirname, '..')
const OUT = path.resolve(process.argv[2] ?? path.join(ROOT, 'docs', 'screenshots', 'v7-aurora'))
const WEB = process.env.WEB_BASE ?? 'http://localhost:4000'
const API = process.env.API_BASE ?? 'http://localhost:5000'
const VIEWPORT = { width: 1440, height: 900 }
const TOKEN_KEY = 'student-score-token'
const USER_KEY = 'student-score-user'

function loadPlaywright() {
  const candidates = [
    process.env.PW_CORE_DIR,
    path.join(os.tmpdir(), 'pw-shot', 'node_modules', 'playwright-core'),
    path.join(ROOT, 'frontend', 'node_modules', 'playwright-core'),
  ].filter(Boolean)
  for (const dir of candidates) {
    try {
      return createRequire(path.join(dir, 'package.json'))('playwright-core')
    } catch {
      // 尝试下一个候选位置
    }
  }
  throw new Error('找不到 playwright-core：请先 npm i playwright-core，并把环境变量 PW_CORE_DIR 设为它的安装目录')
}

function findChrome() {
  const list = [
    process.env.CHROME_PATH,
    'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
    'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
  ].filter(Boolean)
  const hit = list.find((p) => fs.existsSync(p))
  if (!hit) throw new Error('未找到本机 Chrome/Edge，可用环境变量 CHROME_PATH 指定')
  return hit
}

async function apiLogin(loginName, password) {
  const res = await fetch(`${API}/api/auth/login`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ loginName, password }),
  })
  const body = await res.json()
  if (body?.code !== 0 || !body?.data?.token) {
    throw new Error(`登录失败（${loginName}）：${body?.message ?? res.status}`)
  }
  return body.data
}

/** 每个角色的截图清单：file 文件名、hash 路由、before 可选的页面内预处理动作 */
const ROLES = [
  {
    key: 'student',
    loginName: '2026001',
    password: '2026001@123',
    shots: [
      { file: '01-学生工作台.png', hash: '/dashboard' },
      { file: '02-学生成绩单.png', hash: '/score/transcript' },
      { file: '03-学生选课中心.png', hash: '/training/selection' },
      { file: '04-学生课程表.png', hash: '/schedule' },
    ],
  },
  {
    key: 'teacher',
    loginName: '1001',
    password: '1001@123',
    shots: [
      { file: '05-教师工作台.png', hash: '/dashboard' },
      { file: '06-教师成绩录入.png', hash: '/score/entry', settle: 2600 },
      { file: '07-教师课程表.png', hash: '/schedule' },
    ],
  },
  {
    key: 'admin',
    loginName: 'admin',
    password: 'Admin@123',
    shots: [
      { file: '08-管理员工作台.png', hash: '/dashboard' },
      { file: '09-学生档案管理.png', hash: '/basic/student' },
      { file: '10-专业目录.png', hash: '/basic/major' },
      { file: '11-课程管理.png', hash: '/basic/course' },
      { file: '12-培养计划.png', hash: '/training/plan' },
      { file: '13-教师账号管理.png', hash: '/system/teacher' },
      { file: '14-管理员账号管理.png', hash: '/system/admin' },
      {
        file: '15-命令面板.png',
        hash: '/dashboard',
        before: async (page) => {
          await page.keyboard.press('Control+K')
          await page.waitForTimeout(700)
        },
      },
      { file: '16-页面不存在.png', hash: '/no-such-page' },
    ],
  },
]

async function waitSettled(page, extra = 0) {
  await page.waitForLoadState('networkidle', { timeout: 8000 }).catch(() => {})
  // 等待 Element Plus 的加载遮罩消失，再留出图表动画时间
  await page
    .waitForFunction(
      () => {
        const masks = Array.from(document.querySelectorAll('.el-loading-mask'))
        return masks.every((m) => m.style.display === 'none' || !m.isConnected)
      },
      null,
      { timeout: 8000 },
    )
    .catch(() => {})
  await page.waitForTimeout(1600 + extra)
}

const { chromium } = loadPlaywright()
fs.mkdirSync(OUT, { recursive: true })

const browser = await chromium.launch({ executablePath: findChrome(), headless: true })
const problems = []
const summary = []

try {
  // 00 登录页：全新上下文，不带登录态
  {
    const ctx = await browser.newContext({ viewport: VIEWPORT, locale: 'zh-CN', deviceScaleFactor: 1 })
    const page = await ctx.newPage()
    page.on('pageerror', (err) => problems.push(`[登录页] pageerror: ${err.message}`))
    await page.goto(`${WEB}/#/login`, { waitUntil: 'load' })
    await waitSettled(page)
    await page.screenshot({ path: path.join(OUT, '00-登录页.png') })
    summary.push('00-登录页.png')
    await ctx.close()
  }

  for (const role of ROLES) {
    const user = await apiLogin(role.loginName, role.password)
    const ctx = await browser.newContext({ viewport: VIEWPORT, locale: 'zh-CN', deviceScaleFactor: 1 })
    await ctx.addInitScript(
      ({ tokenKey, userKey, token, userJson }) => {
        if (!location.origin.startsWith('http')) return
        localStorage.setItem(tokenKey, token)
        localStorage.setItem(userKey, userJson)
      },
      { tokenKey: TOKEN_KEY, userKey: USER_KEY, token: user.token, userJson: JSON.stringify(user) },
    )
    const page = await ctx.newPage()
    page.on('pageerror', (err) => problems.push(`[${role.key}] pageerror: ${err.message}`))
    page.on('console', (msg) => {
      if (msg.type() === 'error') problems.push(`[${role.key}] console.error: ${msg.text().slice(0, 200)}`)
    })
    page.on('response', (res) => {
      if (res.status() >= 400 && res.url().includes('/api/')) {
        problems.push(`[${role.key}] HTTP ${res.status()} ${res.url()}`)
      }
    })

    for (const shot of role.shots) {
      await page.goto(`${WEB}/#${shot.hash}`, { waitUntil: 'load' })
      await waitSettled(page, shot.settle ?? 0)
      if (shot.before) await shot.before(page)
      const target = path.join(OUT, shot.file)
      await page.screenshot({ path: target })
      summary.push(shot.file)
    }
    await ctx.close()
  }
} finally {
  await browser.close()
}

console.log(`输出目录：${OUT}`)
for (const name of summary) {
  const stat = fs.statSync(path.join(OUT, name))
  console.log(`  OK  ${name}  (${Math.round(stat.size / 1024)} KB)`)
}
if (problems.length) {
  console.log('捕获到的页面问题：')
  for (const p of [...new Set(problems)]) console.log('  ! ' + p)
} else {
  console.log('未捕获到页面错误或失败的接口请求。')
}
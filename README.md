# 学生成绩管理系统（复杂信息系统开发 · 期末大作业）

基于示例项目重写并扩展的学生成绩管理系统，按课程讲授的**分层架构、Repository 模式、SqlSugar ORM、JWT 鉴权、OpenXML 文档导出、SignalR 实时通讯与软件测试**组织实现。

- 后端：ASP.NET Core `net10.0` + SqlSugarCore + JWT + SignalR + OpenXML
- 前端：Vue 3 + TypeScript + Vite + Element Plus + Pinia + ECharts + Axios
- 数据库：SQL Server（开发环境使用 LocalDB）
- 界面：按课程 UI 设计图（`成绩管理系统UI设计图` 01–09）实现的「极光玻璃 / Aurora Glass」视觉体系与三层极光动效，设计约定见 [`docs/设计规范.md`](docs/设计规范.md)

完整设计说明、界面截图、开发过程与测试记录见 [`docs/软件说明书.docx`](docs/软件说明书.docx)（PDF 同目录）；收尾阶段的 AI 协作提示词原文见 [`docs/AI协作提示词原文.md`](docs/AI协作提示词原文.md)。

## 目录结构

```
最终开发/
├─ backend/
│  ├─ StudentScore.slnx
│  ├─ src/
│  │  ├─ StudentScore.Domain/          # 实体、领域规则、聚合读模型、仓储接口、PasswordHasher（PBKDF2）、角色常量
│  │  ├─ StudentScore.Application/     # DTO、应用服务、用例编排、抽象（当前用户/导出/通知）、CourseAccess 任课校验、LoginAttemptLimiter
│  │  ├─ StudentScore.Infrastructure/  # SqlSugar 仓储实现、JWT、OpenXML 导出、SignalR 通知
│  │  └─ StudentScore.Api/             # 控制器、统一响应、异常中间件、Hub、依赖注入
│  └─ tests/
│     ├─ StudentScore.Domain.Tests/       # 64 个领域单元测试
│     └─ StudentScore.Application.Tests/  # 163 个应用服务单元测试（含 RolePermissionTests 35 个）
├─ database/
│  ├─ 01_create_database.sql           # 建库建表、索引、外键、扩展属性（含 Course.GradeStatus、CourseTeacher、CoursePrerequisite）
│  ├─ 02_init_data.sql                 # 演示数据（4 专业 / 7 课程 / 120 学生 / 626 条选课；124 个账号密码列为 PBKDF2 哈希；含任课关系与先修关系）
│  ├─ 03_course_schedule.sql           # 课程表演示排课（13 个上课时段）+ IX_CourseSchedule_Course 索引
│  ├─ 04_academic_upgrade.sql          # v8 教务升级（幂等）：Course.Capacity、Announcement / SystemSetting / AuditLog 表、默认学期与示例公告（v10 已同步公告口径）
│  ├─ 05_role_permission.sql           # v9 权限加固（幂等）：Course.GradeStatus（存量课程置 Locked）、CourseTeacher 任课关系、CoursePrerequisite 先修关系及种子
│  ├─ 06_announcement_copy.sql         # v10 公告口径同步（幂等）：成绩通知改为审核发布后、升级公告去掉已下线的全局搜索描述
│  └─ crebas.sql                       # 历史基线（2026-10-04 PowerDesigner 导出，仅 7 表），仅供对照，勿直接执行
├─ frontend/                           # Vue3 前端（开发端口 4000）
├─ scripts/
│  ├─ start-dev.ps1                    # Windows 一键启动脚本（环境自检 / 自动建库 / 拉起前后端 / 日志入 logs/）
│  ├─ gen_init_data.py                 # 演示数据生成脚本（可重新生成 02 脚本，含 GradeStatus / 任课关系 / 先修关系）
│  ├─ gen_manual.py                    # 软件说明书生成脚本（再用 Word 更新目录域并导出 PDF）
│  ├─ capture_screenshots.mjs          # 界面截图脚本（1440×900 实拍 17 张，默认写入 docs/screenshots/v7-aurora）
│  ├─ capture_motion_frames.mjs        # 极光动效证据脚本（正常 / 减少动效两套场景，写入 docs/screenshots/v6-motion）
│  ├─ verify_academic_upgrade.mjs      # 端到端验收脚本（Playwright 真实浏览器，19 项：顶栏无搜索 / 公告口径 / 学生本人数据 / 实时推送）
│  ├─ verify_role_permissions.mjs      # v9 角色权限端到端验收（教师/学生/管理员三角色真实浏览器，25 项，含 v10 无搜索与本人数据断言）
│  ├─ verify_student_self_api.py       # v10 学生本人视角接口复测（学生 token 走查全部可达/不可达接口，49 项）
│  └─ smoke_api.py                     # 接口冒烟脚本（后端启动后运行，可重复执行，当前 101 项断言）
├─ 一键启动.bat                        # 双击入口：调用 scripts/start-dev.ps1
├─ .vscode/                            # 调试 / 构建 / 测试任务（launch.json、tasks.json）
└─ docs/
   ├─ 软件说明书.docx / .pdf           # 课程提交用说明书（含截图与开发过程，2026-12-18 版）
   ├─ 设计规范.md                      # 极光玻璃界面与动效规范（按现行 main.css / auroraChart.ts 重写）
   ├─ AI协作提示词原文.md              # 2026-12-18 收尾阶段发给 AI 的提示词原文（作业目录上一级文件的原文照录）
   ├─ screenshots/                     # 最初版界面截图（旧版，保留）
   ├─ screenshots/v2/                  # 12-11 遗留截图（实测为 500×320 裁切，已弃用，勿用于提交）
   ├─ screenshots/v3/                  # 12-18 上午 17 张（旧「学籍档案」风格，历史版本，已被 v7 取代）
   ├─ screenshots/v4-aurora/           # 12-18 极光玻璃第一版 17 张（历史版本）
   ├─ screenshots/v5-aurora/           # 12-18 极光玻璃深化版 17 张（历史版本）
   ├─ screenshots/v6-motion/           # 12-18 极光动效证据：17 张静态图 + motion-report.json + frames/（13 帧）+ reduced/（2 张）
   ├─ screenshots/v7-aurora/           # 12-18 最终实拍 17 张 1440×900（说明书第 7 章引用）
   ├─ screenshots/v8-academic-upgrade/ # 12-18 教务升级验收 14 张（历史版本，含已下线的全局搜索截图）
   ├─ screenshots/v9-role-permissions/ # 12-18 角色权限加固验收 12 张
   ├─ screenshots/v10-student-self-and-no-search/ # v10 验收 13 张（学生本人数据 / 无顶栏搜索 / 公告口径 / 教师端）
   ├─ screenshots/v10-role-permissions/            # v10 角色权限回归 13 张
   └─ 验证记录/                         # 单元测试、接口冒烟、端到端验收与各版本验证记录
```

## 快速开始

### 0. Windows 一键启动（推荐）

在项目根目录双击 **`一键启动.bat`** 即可（等价于 `powershell -ExecutionPolicy Bypass -File scripts/start-dev.ps1`）。脚本会自动完成以下检查与启动：

1. 检查 .NET 10、Node.js/npm、LocalDB 与 `sqlcmd`；
2. 首次运行且 `StudentDB` 不存在时，自动执行 `database` 下的六个 SQL 脚本；
3. 缺少 `frontend/node_modules` 时自动执行 `npm install`；
4. 分别启动后端 `http://localhost:5000` 和前端 `http://localhost:4000`；
5. 前端就绪后自动打开浏览器。

已有数据库不会在普通启动时被删除。若需要恢复为初始演示数据，可在 PowerShell 中执行：

```powershell
.\scripts\start-dev.ps1 -InitDatabase -Force
```

只检查环境、数据库和端口而不启动服务（可安全重复执行）：

```powershell
.\scripts\start-dev.ps1 -CheckOnly
```

停止系统时，关闭标题为“学生成绩系统”的两个 PowerShell 服务窗口即可；启动日志按时间戳写入 `logs/` 目录（`backend-*.log` / `frontend-*.log`，已加入 `.gitignore`）。

### 1. 初始化数据库

要求本机已安装 SQL Server（Express / Developer / LocalDB 均可）。默认连接串使用 LocalDB：

```bash
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -f 65001 -b -i database/01_create_database.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -f 65001 -b -i database/02_init_data.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -f 65001 -b -i database/03_course_schedule.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -f 65001 -b -i database/04_academic_upgrade.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -f 65001 -b -i database/05_role_permission.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -f 65001 -b -i database/06_announcement_copy.sql
```

如使用完整版 SQL Server，把命令中的 `-S "(localdb)\MSSQLLocalDB"` 换成自己的实例名（如 `-S .`），并同步修改
`backend/src/StudentScore.Api/appsettings.json` 中的连接串。`-f 65001` 用于正确读取 UTF-8 中文脚本。
六条命令执行完毕后，`StudentDB` 中应有 14 张表（原 9 张含课程表 `CourseSchedule`，v8 新增 `Announcement`、`SystemSetting`、`AuditLog`，v9 新增 `CourseTeacher`、`CoursePrerequisite`）、4 个专业、7 门课程、
120 名学生、626 条选课记录、13 条排课记录（v9 另含 7 条任课关系、4 条先修关系）；`Users` 表 124 行账号的 `Password` 列均为 `PBKDF2$100000$…` 格式的加盐哈希。
`04_academic_upgrade.sql`、`05_role_permission.sql` 与 `06_announcement_copy.sql` 均可重复执行（幂等），已有库依次执行这三个脚本即可完成升级（05 会把存量课程成绩状态置为已锁定，保持原有“成绩已发布”语义；06 仅在旧公告文案仍存在时更新第 2、3 条公告口径）。

### 2. 启动后端

```bash
cd backend
dotnet restore
dotnet run --project src/StudentScore.Api
```

监听 `http://localhost:5000`，REST 接口统一使用 `/api` 前缀，响应体为 `{ code, message, data }`。
数据库连接串、JWT 参数均在 `appsettings.json` 的 `ConnectionStrings:Default` 与 `Jwt` 节中配置。
CORS 默认仅放行前端开发地址 `http://localhost:4000` 与 `http://127.0.0.1:4000`（见 `Program.cs`，生产部署需按域名补充）。

### 3. 启动前端

```bash
cd frontend
npm install
npm run dev
```

浏览器访问 `http://localhost:4000`。Vite 已把 `/api` 与 `/hubs`（WebSocket）代理到后端 5000 端口。

> 也可以用 VS Code 一键启动：仓库自带 `.vscode/launch.json`，在「运行和调试」中选
> **一键启动：后端 + 前端**，会同时拉起 API 与前端开发服务器并自动打开浏览器；`Ctrl+Shift+B`
> 可执行构建、类型检查、单元测试与重建演示数据库等任务（`.vscode/tasks.json`）。

### 4. 演示账号

| 角色 | 登录名 | 密码 | 说明 |
| --- | --- | --- | --- |
| 系统管理员 | `admin` | `Admin@123` | 专业/学生/课程/培养计划/教师与管理员账号 |
| 教师 | `1001` / `1002` / `1003` | `工号@123` | 仅能查看与录入本人任课课程成绩（1001：C语言程序设计、数据结构；1002：数据库原理、高等数学；1003：计算机网络、操作系统、软件工程） |
| 学生 | `2026001` 起 | `学号@123` | 选课、查看成绩单、导出 Word/Excel（仅能查看本人数据） |

> 密码在数据库中以 PBKDF2（HMAC-SHA256，10 万次迭代 + 16 字节随机盐）哈希存储，登录时由 `PasswordHasher.Verify` 校验；以上为演示初始密码。
> 同一登录名 10 分钟内连续 5 次密码错误将临时锁定 10 分钟（返回 429）；账号被停用后，已签发的旧令牌在下一次请求即返回 401。

## 功能清单

- **角色化工作台（按权限收口）**：管理员看全校态势（在册学生/开设课程/选课记录/全校平均分/专业学业概览/学业结构/学生档案）；**教师只看本人教学班**（我的课程/修读学生/教学班平均分/我的教学班选课分布/成绩分布/优秀学生榜/学业预警/待录成绩，不出现全校专业统计与档案入口）；学生看本人的学分/GPA/课程成绩/已通过课程/平均分/分数段分布（不展示专业排名、专业人数或同专业对比）；看板接口服务端按角色与任课关系强制过滤（学生调用直接 403）；支持一键刷新与数据时间戳
- **基础信息**：专业、课程、学生（含账号联动创建/重置密码/级联删除，转专业时清理旧专业无成绩计划记录）的增删改查与分页检索；课程管理支持为课程指定/调整**任课教师**（多选）并展示成绩状态
- **学业画像**：按学生聚合已出分课程、分数段、挂科与培养计划完成度；学生本人（仅显示已审核锁定成绩）只返回本人成绩与选课推导的数据（学业状态、学分进度、分数段分布），服务端不再读取同专业他人成绩汇总（`majorRank=0`、`majorSize=0`）；管理员查看学生档案抽屉保留专业排名与专业人数
- **人才培养**：培养计划维护（为专业批量建立应修课程，同时为全体学生建档）、学生选课与退选
- **课程表**：周课表视图（周一至周日 × 1–12 节，自动并排重叠时段、今日高亮、逐段悬浮详情）；学生看本人已选课程，**教师看本人任课课程**，管理员看全校排课并可查看任意课程排课；排课维护仅管理员可操作
- **成绩管理（录入 → 提交审核 → 锁定发布）**：教师仅能对本人任课课程录入 0–100 分成绩，保存为**草稿**（不影响学生端）；草稿提交审核后进入**待审核**（教师不可再改，管理员可修改/审核通过/退回重审）；管理员审核通过后变为**已锁定**并统一向已出分学生发布出分通知；锁定后任何人不能直接修改，需管理员退回重审解锁。花名册导出/导入同样受任课关系与成绩状态约束（仅草稿或管理员待审核阶段可导入）
- **花名册闭环**：按课程导出 xlsx 花名册（含未出分学生模板），填写后导入并逐行返回处理结果（导入只写草稿，不直接推送通知）
- **成绩单**：学生查看本人的 GPA、平均分、已获学分、挂科门数与分数段分布（仅统计已审核锁定成绩，未审核成绩显示为未出分），不展示专业排名或同专业对比，支持打印、导出 Word / Excel（OpenXML，无需安装 Office）
- **实时通知**：管理员审核通过（成绩锁定）后，对应已出分学生页面即时弹出「成绩已发布」提醒，并写入顶栏铃铛的站内消息中心（未读数字角标、消息面板，支持全部已读 / 单条删除 / 清空，按账号存在浏览器本地；SignalR）
- **界面与动效**：极光天幕 + 玻璃卡 + 紫蓝渐变主色 + 极光图表主题；环境层 / 进入层 / 交互层三层动效，支持 `prefers-reduced-motion`（详见 `docs/设计规范.md`）
- **教务公告**：公告中心（全角色，分类/关键词筛选、置顶优先、分页、详情弹窗）；管理员公告管理（草稿 / 发布 / 撤回 / 删除，按角色定向推送，置顶）；发布后经 SignalR 向在线目标角色实时弹窗并写入站内消息，点击直达公告详情（v10 已同步公告口径：成绩通知改为审核发布后、升级公告去掉已下线的全局搜索描述）
- **教务设置与选课规则**：管理员设置当前学期、选课起止时间、是否限制学分上限及上限值；学生选课中心展示规则横幅（窗口状态、已选/上限/剩余学分），选课按「窗口 → 容量 → 时间冲突 → 学分上限 → 先修课程」顺序校验，退选同样受窗口与已出分限制；课程可设置容量（不限 / 上限），可选列表显示已选、剩余、已满、冲突与**先修未通过**提示（先修课程须已锁定且成绩 ≥ 60 才算通过），先修未通过的课程在前端禁用选课、后端拒绝绕过
- **操作日志审计**：写操作与登录（成功/失败）由中间件统一留痕（操作人、角色、动作、方法、路径、结果码、耗时、请求体摘要），管理员可按关键词、结果、时间范围分页检索并查看详情；审计失败不影响业务
- **单账号入口与账号安全**：账号入口唯一收敛到顶栏用户头像下拉（身份信息、账号与安全、退出登录），侧栏不再重复；「账号与安全」内可修改密码（校验原密码、6–20 位、两次一致、新旧不同），修改成功后自动退出并重新登录；登录失败节流（同一登录名 10 分钟内连续失败 5 次锁定 10 分钟，返回 429）；JWT 每次请求校验用户仍存在且启用，停用账号后旧令牌立即失效（401）
- **高效操作**：侧栏分组导航、面包屑、各页面自带的列表检索框、成绩单直接打印（v10 已移除顶栏全局搜索与 `Ctrl+K` 命令面板，顶栏只保留面包屑、日期、通知铃铛与账号入口）
- **用户与角色**：教师、管理员账号管理（新增/编辑/重置密码/停用/删除），角色授权（管理员 / 教师 / 学生）

## 测试

```bash
cd backend
dotnet test StudentScore.slnx
```

当前共 227 个单元测试全部通过（2026-12-18 v10 实跑：Domain 64 + Application 163，`docs/验证记录/v10-验证记录.md`）：

- `StudentScore.Domain.Tests`（64 个）：GPA 计算口径（6）、成绩区间与绩点换算（15）、学业状态判定（19）、编号生成规则（14，含 JS 安全整数约束）、密码 PBKDF2 哈希（10，5 个 Fact + 1 个 Theory×5）
- `StudentScore.Application.Tests`（163 个）：既有 133 个（登录认证与改密、分页参数、课表服务、花名册服务、课程统计、学业画像、学生服务转专业清理 + v8 的教务公告、周次区间解析、教务设置、选课规则、审计服务）+ v9 新增 35 个（`RolePermissionTests`：任课校验、草稿/待审核/锁定成绩流程与通知、看板范围、教师课表范围、选课先修规则、未锁定成绩脱敏、登录失败锁定 429 等）；v10 移除 6 个全局搜索用例（`SearchServiceTests` 整套随 `/api/search` 下线），新增 1 个「学生本人画像不读取同专业他人学业汇总、响应不含他人信息」断言，学业画像测试同步断言学生本人 `majorRank=0`、`majorSize=0`（管理员画像保留排名）

接口冒烟脚本覆盖登录、越权（401/403）、课程表、成绩保存与查询、成绩单导出（docx/xlsx）、学业画像、
课程统计、花名册导出/导入，以及 v8 的公告闭环、教务设置与选课规则、操作日志审计，v9 新增的任课关系越权（非任课教师读名单/保存/统计/导出/提交 403）、成绩审核锁定状态机（草稿→提交→退回→重提→审核通过→锁定后禁止修改）、教师看板/课表范围、先修课阻断与放行、停用账号旧令牌 401、连续 5 次失败后 429 等真实链路；v10 移除全局搜索断言并新增「`/api/search` 已下线返回 404」「学生本人画像 `majorRank=0`、`majorSize=0` 且不含同专业他人数据」「学生成绩单仅返回本人学号」断言。运行前请先初始化数据库并启动后端（`http://localhost:5000`）：

```bash
python scripts/smoke_api.py
```

脚本每次运行前会清理同名残留测试数据，结束时自动删除本次创建的测试课程、测试教师与测试学生，可重复执行。
2026-12-18 v10 实跑 **101/101**（退出码 0），完整输出见 `docs/验证记录/v10-smoke_api.txt`（v9 的 100 项权限与安全断言全部保留，搜索用例改写为 404 下线校验与学生本人数据边界断言）。

学生本人视角接口复测（v10 新增，学生 2026001 token 走查全部学生可达接口与越权接口）：

```bash
python scripts/verify_student_self_api.py
```

2026-12-18 实跑 **49/49 通过**：成绩单、学业画像、选课规则/已选/可选、课表、公告、成绩单 Word/Excel 导出均只返回本人数据（画像 `majorRank=0`、`majorSize=0`，无他人学号）；18 个越权接口全部 403；`/api/search` 返回 404。完整输出见 `docs/验证记录/v10-student-self-api.txt`。

端到端验收（需前端 4000 与后端 5000 均在运行，依赖本机 Chrome 与 playwright-core）：

```bash
node scripts/verify_academic_upgrade.mjs
node scripts/verify_role_permissions.mjs
```

2026-12-18 v10 实跑：`verify_academic_upgrade.mjs` **19/19 通过**（三角色顶栏无搜索框且 `Ctrl+K` 不弹窗、公告口径已更新、学生工作台/成绩单不出现「专业排名」「共 30 人」、学生课表与教师本人视角正常、公告实时推送正常），`verify_role_permissions.mjs` **25/25 通过**（保留 v9 全部角色权限回归与 v10 本人数据断言）；两脚本均无页面错误与失败请求，截图分别输出到 `docs/screenshots/v10-student-self-and-no-search/`（13 张）与 `docs/screenshots/v10-role-permissions/`（13 张），记录见 `docs/验证记录/v10-e2e-academic.txt`、`docs/验证记录/v10-e2e-role-permissions.txt`。

前端检查（`cd frontend`）：

```bash
npm run type-check   # vue-tsc --noEmit，退出码 0
npm run build        # 构建成功（主包约 932 kB / gzip 292 kB，仅有常规分块体积提示）
```

## 权限模型（v9 角色权限加固）

| 能力 | 系统管理员 | 教师 | 学生 |
| --- | --- | --- | --- |
| 看板 `dashboard/*` | 全校口径 | 仅本人任课课程（我的教学班） | 不可调用（403） |
| 成绩录入 `mark/courses|students|save` | 全部课程（待审核可改；已锁定需先退回重审） | 仅本人任课课程，且仅草稿状态可改 | 403 |
| 成绩审核 `mark/submit|approve|reject` | 可提交、审核通过、退回重审 | 仅本人课程可提交审核；审核/退回 403 | 403 |
| 花名册导出 / 导入 | 全部课程；导入受状态限制 | 仅本人任课课程；导入仅草稿 | 403 |
| 课程统计 `mark/course-stats` | 全部课程 | 仅本人任课课程 | 403 |
| 课表 `schedule/timetable|course/{id}` | 全校排课，可查任意课程 | 仅本人任课课程（他人课程 403） | 本人已选课程 |
| 排课维护 `schedule/course/{id}` | 可保存 | 403 | 403 |
| 课程管理 `course` | 维护课程与任课教师 | 403 | 403 |
| 成绩单 / 画像 / 我的选课 | 任意学生（学生档案抽屉保留专业排名） | 403（无学生档案入口） | 仅本人，且仅显示已锁定成绩；本人画像 `majorRank=0`、`majorSize=0`，不展示排名/专业人数/同专业对比 |
| 全局搜索 `/api/search` | v10 已整体下线（404） | 404 | 404；各页面自带列表检索不受影响 |
| 选课 / 退选 | 403（学生专属） | 403 | 窗口 → 容量 → 冲突 → 学分上限 → 先修课；已有成绩不可退选 |
| 账号安全 | 可停用/启用账号 | 改密 | 改密 |

- **服务端强制**：所有规则在 Application 层（`CourseAccess`、各服务）与 API 角色特性中执行，前端仅做入口隐藏与禁用提示，绕过前端直接调接口同样被 403/400 拒绝。
- **成绩状态机**：`Draft（草稿，学生不可见，保存/导入不推送） → Submitted（待审核，教师只读，管理员可改/审核/退回） → Locked（已锁定，学生可见，任何人不可直接改，仅管理员可退回重审解锁为 Draft）`；审核通过时统一向该课程已出分学生发布 `PublishScoresAsync` 通知。
- **任课关系维护**：`CourseTeacher(CourseID, TeacherUserID)`，管理员在「课程管理」编辑课程时多选教师；种子数据见 `database/02_init_data.sql` 与 `database/05_role_permission.sql`。

## 与课程知识点的对应

| 课程内容 | 本项目落地 |
| --- | --- |
| 分层架构与依赖倒置 | Api → Application → Domain；Infrastructure 实现 Domain 仓储接口（并引用 Application 复用工作单元 / 导出 / 通知抽象），宿主统一装配 |
| Repository 五原则 | 接口在 Domain、实现在 Infrastructure、签名不含 SqlSugar 类型；业务异常在服务层抛出（排课 / 计划关系独立仓储与集合式 SQL 的折中见说明书 9.3） |
| O/R Mapping（SqlSugar） | 实体特性映射、参数化查询、`SqlQueryAsync` 聚合读模型、事务共享同一连接 |
| JWT 鉴权与授权 | 自定义声明 `uid/login/name/role/sno`、`[Authorize(Roles=...)]`、SignalR 查询串令牌、密码 PBKDF2 哈希、CORS 白名单 |
| OpenXML | 成绩单 Word（表格/合并单元格）与 Excel（样式/合并）导出文件名清洗；花名册 xlsx 导出与读回 |
| SignalR 实时通讯 | `NotificationHub` 按学号分组，服务端提交后推送，前端自动重连 |
| 软件测试 | 测试金字塔：领域纯函数 → 应用服务（内存仓储替身）→ 接口冒烟 |
| Git 与工程化 | 分层工程、`.slnx` 解决方案、README、设计规范、验证记录、说明书与截图均由脚本生成；main / dev / feat 分支与 v1.0 / v2.0 / v2.1 标签 |

## 已知取舍与后续改进

- **领域层与 ORM**：9 个实体类仍带 `[SugarTable]/[SugarColumn]`，`StudentScore.Domain` 引用 SqlSugarCore；规则与仓储接口不依赖 ORM，可脱离数据库测试。后续可改为 Fluent 映射并把映射配置下沉到 Infrastructure。
- **课程归属（v9 已修复）**：新增 `CourseTeacher` 任课关系表与 `CourseAccess` 服务，成绩录入/花名册/统计/课表/看板全部在服务端按「管理员全局、教师仅本人任课课程、学生仅本人」强制校验；管理员在课程管理中维护任课教师。未分配任课教师的课程由管理员统一管理（教师不可见）。
- **均分口径**：看板、学生画像与导出文件的“平均分”是按已出分课程门次的算术平均（2026-12-18 已把导出文档中的“加权平均分”统一改为“平均分”）；GPA 才是学分加权（`GpaCalculator`）。
- **演示账号**：登录页保留 admin / 1001 / 2026001 三个演示入口，便于答辩演示；初始密码规则统一（`学号@123` / `工号@123`）。v9 已补登录失败节流（进程内计数，10 分钟窗口 5 次失败锁 10 分钟，重启即清零，多实例部署需改分布式存储）与停用账号令牌立即失效；**未做**首登强制改密、密码复杂度策略与令牌主动吊销黑名单。
- **真实教务差距（v9 已梳理并部分修复）**：见 `docs/验证记录/v9-权限审计与修复设计.md`。已修复：任课关系、学生数据自可见、成绩草稿/提交审核/锁定发布、先修课程、看板/课表/搜索范围、登录节流与旧令牌失效；v10 进一步移除顶栏全局搜索（前端入口 + `/api/search` 整套后端代码）并去掉学生端专业排名/专业人数口径。仍存在的差距：按学期/学年与教学班（行政班）建模、重修/补考与缓考状态、培养方案版本与学分结构、成绩复议/复核留痕、教室资源与排课冲突全量校验、公告定向已支持角色但未支持按专业/班级定向、首登改密等，列为后续改进。
- **学生画像专业排名口径（v10 已收紧）**：`GetMyProfileAsync` 不再调用 `marks.GetStudentAcademicsAsync()` 读取同专业他人学业汇总，学生本人画像的 `majorRank`、`majorSize` 恒为 0，前端学生工作台 / 我的成绩单只展示本人成绩与选课推导的数据；管理员画像 `GetProfileAsync` 仍按专业全员成绩计算并展示专业排名与专业人数。
- **前端体积**：Element Plus 全量注册 + ECharts 按需引入后，主包 gzip 292.40 kB、Dashboard 分包 gzip 189.49 kB（构建提示部分分块超过 500 kB）；已移除从未接入的 `unplugin-auto-import` / `unplugin-vue-components` 依赖，进一步优化可真正接入按需注册。
- **软件说明书**：`docs/软件说明书.docx` / `.pdf` 已由 `scripts/gen_manual.py` 按最新代码与 2026-12-18 实拍截图（`docs/screenshots/v7-aurora/`）重新生成；若后续再改代码，请先重拍截图（`node scripts/capture_screenshots.mjs`）再重跑生成脚本，并用 Word 更新目录域后导出 PDF，保持文档与代码一致。

> 说明：示例系统使用单工程 `StudentScore.Api` + 服务直接操作 SqlSugar；本项目按课程要求拆分为四个工程，
> 并把「培养计划」从 `Mark` 表的隐式约定改为显式的 `MajorCourse` 关系表，使计划维护、选课加选与成绩录入三者语义清晰。
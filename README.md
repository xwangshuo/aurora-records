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
│  │  ├─ StudentScore.Domain/          # 实体、领域规则、聚合读模型、仓储接口、PasswordHasher（PBKDF2）
│  │  ├─ StudentScore.Application/     # DTO、应用服务、用例编排、抽象（当前用户/导出/通知）
│  │  ├─ StudentScore.Infrastructure/  # SqlSugar 仓储实现、JWT、OpenXML 导出、SignalR 通知
│  │  └─ StudentScore.Api/             # 控制器、统一响应、异常中间件、Hub、依赖注入
│  └─ tests/
│     ├─ StudentScore.Domain.Tests/       # 64 个领域单元测试
│     └─ StudentScore.Application.Tests/  # 131 个应用服务单元测试
├─ database/
│  ├─ 01_create_database.sql           # 建库建表、索引、外键、扩展属性（Users.Password 为 nvarchar(200)，存 PBKDF2 哈希）
│  ├─ 02_init_data.sql                 # 演示数据（4 专业 / 7 课程 / 120 学生 / 626 条选课；124 个账号密码列为 PBKDF2 哈希）
│  ├─ 03_course_schedule.sql           # 课程表演示排课（13 个上课时段）+ IX_CourseSchedule_Course 索引
│  ├─ 04_academic_upgrade.sql          # v8 教务升级（幂等）：Course.Capacity、Announcement / SystemSetting / AuditLog 表、默认学期与示例公告
│  └─ crebas.sql                       # 历史基线（2026-10-04 PowerDesigner 导出，仅 7 表），仅供对照，勿直接执行
├─ frontend/                           # Vue3 前端（开发端口 4000）
├─ scripts/
│  ├─ start-dev.ps1                    # Windows 一键启动脚本（环境自检 / 自动建库 / 拉起前后端 / 日志入 logs/）
│  ├─ gen_init_data.py                 # 演示数据生成脚本（可重新生成 02 脚本，密码写 PBKDF2 哈希）
│  ├─ gen_manual.py                    # 软件说明书生成脚本（再用 Word 更新目录域并导出 PDF）
│  ├─ capture_screenshots.mjs          # 界面截图脚本（1440×900 实拍 17 张，默认写入 docs/screenshots/v7-aurora）
│  ├─ capture_motion_frames.mjs        # 极光动效证据脚本（正常 / 减少动效两套场景，写入 docs/screenshots/v6-motion）
│  ├─ verify_academic_upgrade.mjs      # v8 端到端验收脚本（Playwright 真实浏览器，17 项，输出 v8 截图）
│  └─ smoke_api.py                     # 接口冒烟脚本（后端启动后运行，可重复执行，当前 63 项断言）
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
   ├─ screenshots/v8-academic-upgrade/ # 12-18 教务升级验收 14 张（全局搜索 / 公告 / 设置 / 日志 / 选课规则 / 实时推送）
   └─ 验证记录/                         # 单元测试、接口冒烟、端到端验收与 v8 教务升级验证记录
```

## 快速开始

### 0. Windows 一键启动（推荐）

在项目根目录双击 **`一键启动.bat`** 即可（等价于 `powershell -ExecutionPolicy Bypass -File scripts/start-dev.ps1`）。脚本会自动完成以下检查与启动：

1. 检查 .NET 10、Node.js/npm、LocalDB 与 `sqlcmd`；
2. 首次运行且 `StudentDB` 不存在时，自动执行 `database` 下的四个 SQL 脚本；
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
```

如使用完整版 SQL Server，把四条命令中的 `-S "(localdb)\MSSQLLocalDB"` 换成自己的实例名（如 `-S .`），并同步修改
`backend/src/StudentScore.Api/appsettings.json` 中的连接串。`-f 65001` 用于正确读取 UTF-8 中文脚本。
四条命令执行完毕后，`StudentDB` 中应有 12 张表（原 9 张含课程表 `CourseSchedule`，v8 新增 `Announcement`、`SystemSetting`、`AuditLog`）、4 个专业、7 门课程、
120 名学生、626 条选课记录、13 条排课记录；`Users` 表 124 行账号的 `Password` 列均为 `PBKDF2$100000$…` 格式的加盐哈希。
`04_academic_upgrade.sql` 可重复执行（幂等），已有库直接执行该脚本即可完成升级。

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
| 教师 | `1001` / `1002` / `1003` | `工号@123` | 录入任意课程成绩 |
| 学生 | `2026001` 起 | `学号@123` | 选课、查看成绩单、导出 Word/Excel |

> 密码在数据库中以 PBKDF2（HMAC-SHA256，10 万次迭代 + 16 字节随机盐）哈希存储，登录时由 `PasswordHasher.Verify` 校验；以上为演示初始密码。

## 功能清单

- **角色化工作台**：管理员看全校态势，教师看出分进度与待办，学生看学分/GPA/成绩分布；支持一键刷新与数据时间戳
- **基础信息**：专业、课程、学生（含账号联动创建/重置密码/级联删除，转专业时清理旧专业无成绩计划记录）的增删改查与分页检索
- **学业画像**：按学生聚合已出分课程、分数段、挂科与培养计划完成度，学生本人与管理员均可查看
- **人才培养**：培养计划维护（为专业批量建立应修课程，同时为全体学生建档）、学生选课与退选
- **课程表**：周课表视图（周一至周日 × 1–12 节，自动并排重叠时段、今日高亮、逐段悬浮详情）；学生看本人已选课程，教师/管理员看全校排课；管理员可在课程管理里按课程增删排课
- **成绩管理**：教师按课程录入/修改 0–100 分成绩，批量保存；课程平均分/及格率/最高最低分统计
- **花名册闭环**：按课程导出 xlsx 花名册（含未出分学生模板），填写后导入并逐行返回处理结果
- **成绩单**：学生查看 GPA、平均分、已获学分与排名，支持打印、导出 Word / Excel（OpenXML，无需安装 Office）
- **实时通知**：教师发布成绩后，对应学生页面即时弹出「成绩已发布」提醒，并写入顶栏铃铛的站内消息中心（未读数字角标、消息面板，支持全部已读 / 单条删除 / 清空，按账号存在浏览器本地；SignalR）
- **界面与动效**：极光天幕 + 玻璃卡 + 紫蓝渐变主色 + 极光图表主题；环境层 / 进入层 / 交互层三层动效，支持 `prefers-reduced-motion`（详见 `docs/设计规范.md`）
- **真·全局搜索**：`Ctrl/Cmd+K` 或点击顶栏搜索框，按当前角色实时检索后端数据——学生档案（学号/姓名）、课程、专业、账号（管理员）、成绩、教务公告，以及命中的功能菜单；结果分组展示并高亮关键词，回车/点击直达目标页面（学生详情抽屉、课程编辑弹窗、公告详情、成绩录入选中课程、成绩单行高亮等），支持最近搜索与键盘 ↑↓/Enter/Esc 导航
- **教务公告**：公告中心（全角色，分类/关键词筛选、置顶优先、分页、详情弹窗）；管理员公告管理（草稿 / 发布 / 撤回 / 删除，按角色定向推送，置顶）；发布后经 SignalR 向在线目标角色实时弹窗并写入站内消息，点击直达公告详情
- **教务设置与选课规则**：管理员设置当前学期、选课起止时间、是否限制学分上限及上限值；学生选课中心展示规则横幅（窗口状态、已选/上限/剩余学分），选课按「窗口 → 容量 → 时间冲突 → 学分上限」顺序校验，退选同样受窗口约束；课程可设置容量（不限 / 上限），可选列表显示已选、剩余、已满与冲突提示
- **操作日志审计**：写操作与登录（成功/失败）由中间件统一留痕（操作人、角色、动作、方法、路径、结果码、耗时、请求体摘要），管理员可按关键词、结果、时间范围分页检索并查看详情；审计失败不影响业务
- **单账号入口与账号安全**：账号入口唯一收敛到顶栏用户头像下拉（身份信息、账号与安全、退出登录），侧栏不再重复；「账号与安全」内可修改密码（校验原密码、6–20 位、两次一致、新旧不同），修改成功后自动退出并重新登录
- **高效操作**：`Ctrl+K` 全局搜索、侧栏分组导航、面包屑、成绩单直接打印
- **用户与角色**：教师、管理员账号管理（新增/编辑/重置密码/停用/删除），角色授权（管理员 / 教师 / 学生）

## 测试

```bash
cd backend
dotnet test StudentScore.slnx
```

当前共 195 个单元测试全部通过（2026-12-18 v8 教务升级后实跑，`docs/验证记录/v8-单元测试运行记录.txt`）：

- `StudentScore.Domain.Tests`（64 个）：GPA 计算口径（6）、成绩区间与绩点换算（15）、学业状态判定（19）、编号生成规则（14，含 JS 安全整数约束）、密码 PBKDF2 哈希（10，5 个 Fact + 1 个 Theory×5）
- `StudentScore.Application.Tests`（131 个）：原有 66 个（登录认证与改密、分页参数、课表服务、花名册服务、课程统计、学业画像、学生服务转专业清理）+ v8 新增 65 个：全局搜索、教务公告（CRUD / 发布撤回 / 角色可见性 / 推送）、周次区间解析、教务设置、选课规则（窗口 / 容量 / 冲突 / 学分上限）、审计服务

接口冒烟脚本覆盖登录、越权（401/403）、课程表、成绩保存与查询、成绩单导出（docx/xlsx）、学业画像、
课程统计、花名册导出/导入，以及 v8 新增的全局搜索、公告闭环、教务设置与选课规则、操作日志审计等真实链路；运行前请先初始化数据库并启动后端（`http://localhost:5000`）：

```bash
python scripts/smoke_api.py
```

脚本每次运行前会清理同名残留测试数据，结束时自动删除本次创建的测试课程与测试学生，可重复执行。
2026-12-18 v8 升级后实跑 **63/63**（退出码 0，耗时 0.6 秒），完整输出见 `docs/验证记录/v8-接口冒烟运行记录.txt`（原 40 项回归全部保留，另 23 项为搜索 / 公告 / 设置 / 审计及清理与基线断言）。

端到端验收（需前端 4000 与后端 5000 均在运行，依赖本机 Chrome 与 playwright-core）：

```bash
node scripts/verify_academic_upgrade.mjs
```

2026-12-18 实跑 **17/17 通过**，无页面错误与失败请求，截图输出到 `docs/screenshots/v8-academic-upgrade/`（14 张），
覆盖单账号入口唯一性、三角色全局搜索与深链直达、公告中心与管理、教务设置、操作日志、课程容量、选课规则、公告实时推送（SignalR）。
汇总说明见 `docs/验证记录/v8-教务升级验证记录.md`。

前端检查（`cd frontend`）：

```bash
npm run type-check   # vue-tsc --noEmit，退出码 0
npm run build        # 构建成功（主包约 932 kB / gzip 292 kB，仅有常规分块体积提示）
```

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
- **课程归属**：`Course` 表没有 TeacherID，教师可录入任意课程成绩（示例系统的既有设计）；若课程要求“任课教师只能录自己的课”，需为课程增加任课教师关系并在 `MarkController` 中校验。
- **均分口径**：看板、学生画像与导出文件的“平均分”是按已出分课程门次的算术平均（2026-12-18 已把导出文档中的“加权平均分”统一改为“平均分”）；GPA 才是学分加权（`GpaCalculator`）。
- **演示账号**：登录页保留 admin / 1001 / 2026001 三个演示入口，便于答辩演示；初始密码规则统一（`学号@123` / `工号@123`），未做首登强制改密与登录失败限流；生产部署应移除演示入口数组并收紧策略。
- **前端体积**：Element Plus 全量注册 + ECharts 按需引入后，主包 gzip 291.82 kB、Dashboard 分包 gzip 189.00 kB（构建提示部分分块超过 500 kB）；已移除从未接入的 `unplugin-auto-import` / `unplugin-vue-components` 依赖，进一步优化可真正接入按需注册。
- **软件说明书**：`docs/软件说明书.docx` / `.pdf` 已由 `scripts/gen_manual.py` 按最新代码与 2026-12-18 实拍截图（`docs/screenshots/v7-aurora/`）重新生成；若后续再改代码，请先重拍截图（`node scripts/capture_screenshots.mjs`）再重跑生成脚本，并用 Word 更新目录域后导出 PDF，保持文档与代码一致。

> 说明：示例系统使用单工程 `StudentScore.Api` + 服务直接操作 SqlSugar；本项目按课程要求拆分为四个工程，
> 并把「培养计划」从 `Mark` 表的隐式约定改为显式的 `MajorCourse` 关系表，使计划维护、选课加选与成绩录入三者语义清晰。
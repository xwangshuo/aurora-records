# 学生成绩管理系统（复杂信息系统开发 · 期末大作业）

基于示例项目重写并扩展的学生成绩管理系统，按课程讲授的**分层架构、Repository 模式、SqlSugar ORM、JWT 鉴权、OpenXML 文档导出、SignalR 实时通讯与软件测试**组织实现。

- 后端：ASP.NET Core `net10.0` + SqlSugarCore + JWT + SignalR + OpenXML
- 前端：Vue 3 + TypeScript + Vite + Element Plus + Pinia + ECharts + Axios
- 数据库：SQL Server（开发环境使用 LocalDB）
- 界面：统一的「学籍档案 / 学术账簿」视觉体系，设计约定见 [`docs/设计规范.md`](docs/设计规范.md)

完整设计说明、界面截图、开发过程与测试记录见 [`docs/软件说明书.docx`](docs/软件说明书.docx)。

## 目录结构

```
最终开发/
├─ backend/
│  ├─ StudentScore.slnx
│  ├─ src/
│  │  ├─ StudentScore.Domain/          # 实体、值对象规则、聚合读模型、仓储接口
│  │  ├─ StudentScore.Application/     # DTO、应用服务、用例编排、抽象（当前用户/导出/通知）
│  │  ├─ StudentScore.Infrastructure/  # SqlSugar 仓储实现、JWT、OpenXML 导出、SignalR 通知
│  │  └─ StudentScore.Api/             # 控制器、统一响应、异常中间件、Hub、依赖注入
│  └─ tests/
│     ├─ StudentScore.Domain.Tests/       # 54 个领域单元测试
│     └─ StudentScore.Application.Tests/  # 63 个应用服务单元测试
├─ database/
│  ├─ 01_create_database.sql           # 建库建表、索引、外键、扩展属性
│  ├─ 02_init_data.sql                 # 演示数据（4 专业 / 7 课程 / 120 学生 / 626 条选课）
│  └─ 03_course_schedule.sql           # 课程表演示排课（13 个上课时段，1-16 周）
├─ frontend/                           # Vue3 前端（开发端口 4000）
├─ scripts/
│  ├─ gen_init_data.py                 # 演示数据生成脚本（可重新生成 02 脚本）
│  ├─ gen_manual.py                    # 软件说明书生成脚本（再导出 PDF）
│  ├─ capture_screenshots.mjs          # 界面截图脚本（1440×900 实拍 17 张，写入 docs/screenshots/v3）
│  └─ smoke_api.py                     # 接口冒烟脚本（后端启动后运行，可重复执行）
├─ .vscode/                            # 一键启动 / 构建 / 测试任务（launch.json、tasks.json）
└─ docs/
   ├─ 软件说明书.docx                   # 课程提交用说明书（含截图与开发过程）
   ├─ 软件说明书.pdf                    # 同一文档的 PDF 版本（便于直接阅读）
   ├─ screenshots/                      # 最初版界面截图（旧版，保留）
   ├─ screenshots/v2/                   # 12-11 遗留截图（实测为 500×320 裁切，已弃用，勿用于提交）
   ├─ screenshots/v3/                   # 2026-12-18 实拍 17 张 1440×900 截图（说明书第 7 章引用）
   └─ 验证记录/                          # 单元测试与接口冒烟脚本的实跑输出
```

## 快速开始

### 0. Windows 一键启动（推荐）

在项目根目录双击 **`一键启动.bat`** 即可。脚本会自动完成以下检查与启动：

1. 检查 .NET 10、Node.js/npm、LocalDB 与 `sqlcmd`；
2. 首次运行且 `StudentDB` 不存在时，自动执行 `database` 下的三个 SQL 脚本；
3. 缺少 `frontend/node_modules` 时自动执行 `npm install`；
4. 分别启动后端 `http://localhost:5000` 和前端 `http://localhost:4000`；
5. 前端就绪后自动打开浏览器。

已有数据库不会在普通启动时被删除。若需要恢复为初始演示数据，可在 PowerShell 中执行：

```powershell
.\scripts\start-dev.ps1 -InitDatabase -Force
```

只检查环境、数据库和端口而不启动服务：

```powershell
.\scripts\start-dev.ps1 -CheckOnly
```

停止系统时，关闭标题为“学生成绩系统”的两个 PowerShell 服务窗口即可；启动日志写入 `logs/` 目录。

### 1. 初始化数据库

要求本机已安装 SQL Server（Express / Developer / LocalDB 均可）。默认连接串使用 LocalDB：

```bash
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -f 65001 -b -i database/01_create_database.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -f 65001 -b -i database/02_init_data.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -f 65001 -b -i database/03_course_schedule.sql
```

如使用完整版 SQL Server，把三条命令中的 `-S "(localdb)\MSSQLLocalDB"` 换成自己的实例名（如 `-S .`），并同步修改
`backend/src/StudentScore.Api/appsettings.json` 中的连接串。`-f 65001` 用于正确读取 UTF-8 中文脚本。
三条命令执行完毕后，`StudentDB` 中应有 9 张表（含课程表 `CourseSchedule`）、4 个专业、7 门课程、
120 名学生、626 条选课记录与 13 条排课记录。

### 2. 启动后端

```bash
cd backend
dotnet restore
dotnet run --project src/StudentScore.Api
```

监听 `http://localhost:5000`，REST 接口统一使用 `/api` 前缀，响应体为 `{ code, message, data }`。
数据库连接串、JWT 参数均在 `appsettings.json` 的 `ConnectionStrings:Default` 与 `Jwt` 节中配置。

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

## 功能清单

- **角色化工作台**：管理员看全校态势，教师看出分进度与待办，学生看学分/GPA/成绩分布；支持一键刷新与数据时间戳
- **基础信息**：专业、课程、学生（含账号联动创建/重置密码/级联删除）的增删改查与分页检索
- **学业画像**：按学生聚合已出分课程、分数段、挂科与培养计划完成度，学生本人与管理员均可查看
- **人才培养**：培养计划维护（为专业批量建立应修课程，同时为全体学生建档）、学生选课与退选
- **课程表**：周课表视图（周一至周日 × 1–12 节，自动并排重叠时段、今日高亮、逐段悬浮详情）；学生看本人已选课程，教师/管理员看全校排课；管理员可在课程管理里按课程增删排课
- **成绩管理**：教师按课程录入/修改 0–100 分成绩，批量保存；课程平均分/及格率/最高最低分统计
- **花名册闭环**：按课程导出 xlsx 花名册（含未出分学生模板），填写后导入并逐行返回处理结果
- **成绩单**：学生查看 GPA、加权平均分、已获学分与排名，支持打印、导出 Word / Excel（OpenXML，无需安装 Office）
- **实时通知**：教师发布成绩后，对应学生页面即时弹出「成绩已发布」提醒（SignalR）
- **高效操作**：`Ctrl+K` 全局命令面板、侧栏分组导航、面包屑、成绩单直接打印
- **用户与角色**：教师、管理员账号管理（新增/编辑/重置密码/停用/删除），角色授权（管理员 / 教师 / 学生）

## 测试

```bash
cd backend
dotnet test StudentScore.slnx
```

当前共 117 个单元测试全部通过（2026-12-18 实跑，`docs/验证记录/单元测试运行记录.txt`）：

- `StudentScore.Domain.Tests`（54 个）：GPA 计算口径、成绩区间与绩点换算、编号生成规则（含 JS 安全整数约束）、学业状态判定
- `StudentScore.Application.Tests`（63 个）：登录认证（9）、分页参数（9）、课表服务（23）、花名册服务（8）、课程统计（7）、学业画像（7）

接口联调另验证了：登录与角色越权（401/403）、成绩录入、成绩单导出（docx 2088 B / xlsx 3058 B）、
SignalR 握手与消息投递（教师保存成绩 → 学生端收到 `scorePublished`）。

接口冒烟脚本覆盖登录、越权（401/403）、课程表、成绩保存与查询、成绩单导出（docx/xlsx）、学业画像、
课程统计、花名册导出/导入等真实链路，运行前请先初始化数据库并启动后端（`http://localhost:5000`）：

```bash
python scripts/smoke_api.py
```

脚本每次运行前会清理同名残留测试数据，结束时自动删除本次创建的测试课程与测试学生，可重复执行。
2026-12-18 两轮实跑均为 40/40（退出码 0），完整输出见 `docs/验证记录/接口冒烟运行记录.txt`。

## 与课程知识点的对应

| 课程内容 | 本项目落地 |
| --- | --- |
| 分层架构与依赖倒置 | Domain ← Application ← Infrastructure/Api；仓储接口在 Domain，实现只在 Infrastructure |
| Repository 五原则 | 只为聚合根建仓储；接口不出现 SqlSugar 类型；仓储不写业务；业务异常在服务层抛出 |
| O/R Mapping（SqlSugar） | 实体特性映射、参数化查询、`SqlQueryAsync` 聚合读模型、事务共享同一连接 |
| JWT 鉴权与授权 | 自定义声明 `uid/login/name/role/sno`、`[Authorize(Roles=...)]`、SignalR 查询串令牌 |
| OpenXML | 成绩单 Word（表格/合并单元格）与 Excel（样式/合并）导出 |
| SignalR 实时通讯 | `NotificationHub` 按学号分组，服务端提交后推送，前端自动重连 |
| 软件测试 | 测试金字塔：领域纯函数 → 应用服务（内存仓储替身）→ 接口联调 |
| Git 与工程化 | 分层工程、`.slnx` 解决方案、README、说明书与界面设计规范文档化 |

## 已知取舍与后续改进

- **课程归属**：`Course` 表没有 TeacherID，教师可录入任意课程成绩（README 的既有设计）；若课程要求“任课教师只能录自己的课”，需为课程增加任课教师关系并在 `MarkController` 中校验。
- **均分口径**：看板与学生画像的“平均分”是按已出分课程门次的算术平均；GPA 才是学分加权（`GpaCalculator`）。界面文案已统一为“平均分”，避免与“加权均分”混淆。
- **演示账号**：登录页保留 admin / 1001 / 2026001 三个演示入口，便于答辩演示；生产部署应移除该数组或改为环境变量控制。
- **前端体积**：Element Plus 全量注册 + ECharts 按需引入后，主包 gzip 约 289 kB，Dashboard 分包 gzip 约 195 kB；课程项目可接受，进一步优化可引入 `unplugin-vue-components` 按需注册。
- **软件说明书**：`docs/软件说明书.docx` / `.pdf` 已由 `scripts/gen_manual.py` 按最新代码与 2026-12-18 实拍截图（`docs/screenshots/v3/`）重新生成；若后续再改代码，请先重拍截图（`node scripts/capture_screenshots.mjs`）再重跑生成脚本，保持文档与代码一致。

> 说明：示例系统使用单工程 `StudentScore.Api` + 服务直接操作 SqlSugar；本项目按课程要求拆分为四个工程，
> 并把「培养计划」从 `Mark` 表的隐式约定改为显式的 `MajorCourse` 关系表，使计划维护、选课加选与成绩录入三者语义清晰。
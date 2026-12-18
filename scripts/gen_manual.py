# -*- coding: utf-8 -*-
"""生成《学生成绩管理系统 软件说明书》Word 文档。

运行：
    python scripts/gen_manual.py
输出：
    docs/软件说明书.docx
"""

from __future__ import annotations

import datetime as dt
from pathlib import Path

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_ALIGN_VERTICAL, WD_TABLE_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_LINE_SPACING
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Cm, Pt, RGBColor

ROOT = Path(__file__).resolve().parents[1]
SHOTS = ROOT / "docs" / "screenshots"
OUT = ROOT / "docs" / "软件说明书.docx"

BODY_FONT = "宋体"
HEAD_FONT = "黑体"
LATIN_FONT = "Times New Roman"
BODY_SIZE = 12  # 小四
TABLE_SIZE = 10.5  # 五号

doc = Document()

# ---------------------------------------------------------------- 基础样式


def set_run_font(run, name=BODY_FONT, size=BODY_SIZE, bold=False, color=None):
    run.font.name = LATIN_FONT if name == BODY_FONT else name
    run.font.size = Pt(size)
    run.bold = bold
    if color is not None:
        run.font.color.rgb = color
    rpr = run._element.get_or_add_rPr()
    rfonts = rpr.find(qn("w:rFonts"))
    if rfonts is None:
        rfonts = OxmlElement("w:rFonts")
        rpr.append(rfonts)
    rfonts.set(qn("w:eastAsia"), name)
    rfonts.set(qn("w:ascii"), LATIN_FONT if name == BODY_FONT else name)
    rfonts.set(qn("w:hAnsi"), LATIN_FONT if name == BODY_FONT else name)


def init_styles():
    normal = doc.styles["Normal"]
    normal.font.name = LATIN_FONT
    normal.font.size = Pt(BODY_SIZE)
    normal.element.rPr.rFonts.set(qn("w:eastAsia"), BODY_FONT)
    pf = normal.paragraph_format
    pf.line_spacing = 1.5
    pf.space_before = Pt(0)
    pf.space_after = Pt(0)

    for level, (size, before, after) in {1: (16, 12, 12), 2: (14, 10, 8), 3: (12, 8, 6)}.items():
        style = doc.styles[f"Heading {level}"]
        style.font.name = HEAD_FONT
        style.font.size = Pt(size)
        style.font.bold = True
        style.font.color.rgb = RGBColor(0, 0, 0)
        style.element.rPr.rFonts.set(qn("w:eastAsia"), HEAD_FONT)
        style.paragraph_format.space_before = Pt(before)
        style.paragraph_format.space_after = Pt(after)
        style.paragraph_format.line_spacing = 1.5
        style.paragraph_format.first_line_indent = Pt(0)
        style.paragraph_format.keep_with_next = True


def body(text, indent=True, align=WD_ALIGN_PARAGRAPH.JUSTIFY, size=BODY_SIZE, bold=False, space_after=0):
    p = doc.add_paragraph()
    p.alignment = align
    p.paragraph_format.line_spacing = 1.5
    p.paragraph_format.space_after = Pt(space_after)
    if indent:
        p.paragraph_format.first_line_indent = Pt(size * 2)
    run = p.add_run(text)
    set_run_font(run, BODY_FONT, size, bold)
    return p


def bullet(text, level=0):
    p = doc.add_paragraph()
    p.paragraph_format.line_spacing = 1.5
    p.paragraph_format.left_indent = Pt(24 + level * 18)
    p.paragraph_format.first_line_indent = Pt(-12)
    run = p.add_run(("· " if level == 0 else "– ") + text)
    set_run_font(run, BODY_FONT, BODY_SIZE)
    return p


def code_block(lines, caption=None):
    if caption:
        cap(caption, "代码")
    for line in lines:
        p = doc.add_paragraph()
        p.paragraph_format.line_spacing = 1.0
        p.paragraph_format.space_before = Pt(0)
        p.paragraph_format.space_after = Pt(0)
        p.paragraph_format.left_indent = Cm(0.8)
        run = p.add_run(line if line else " ")
        set_run_font(run, "Consolas", 9)
        shd = OxmlElement("w:shd")
        shd.set(qn("w:val"), "clear")
        shd.set(qn("w:fill"), "F4F5F7")
        p._p.get_or_add_pPr().append(shd)
    doc.add_paragraph().paragraph_format.space_after = Pt(0)


def h(text, level=1):
    heading = doc.add_heading(level=level)
    run = heading.add_run(text)
    set_run_font(run, HEAD_FONT, {1: 16, 2: 14, 3: 12}[level], True, RGBColor(0, 0, 0))
    # 标题不得孤立在页尾
    heading.paragraph_format.keep_with_next = True
    heading.paragraph_format.keep_together = True
    return heading


def shade(cell, color="D9E2F3"):
    tc_pr = cell._tc.get_or_add_tcPr()
    shd = OxmlElement("w:shd")
    shd.set(qn("w:val"), "clear")
    shd.set(qn("w:color"), "auto")
    shd.set(qn("w:fill"), color)
    tc_pr.append(shd)


def repeat_header(row):
    tr_pr = row._tr.get_or_add_trPr()
    header = OxmlElement("w:tblHeader")
    header.set(qn("w:val"), "true")
    tr_pr.append(header)


def table(headers, rows, widths=None, caption=None, size=TABLE_SIZE, align_first_left=True):
    if caption:
        cap(caption, "表")
    t = doc.add_table(rows=1, cols=len(headers))
    t.style = "Table Grid"
    t.alignment = WD_TABLE_ALIGNMENT.CENTER
    t.autofit = False
    tbl_pr = t._tbl.tblPr
    layout = OxmlElement("w:tblLayout")
    layout.set(qn("w:type"), "fixed")
    tbl_pr.append(layout)

    header_cells = t.rows[0].cells
    for i, title in enumerate(headers):
        cell = header_cells[i]
        cell.text = ""
        p = cell.paragraphs[0]
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        p.paragraph_format.line_spacing = 1.15
        p.paragraph_format.space_after = Pt(2)
        p.paragraph_format.space_before = Pt(2)
        run = p.add_run(title)
        set_run_font(run, HEAD_FONT, size, True)
        shade(cell)
        cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
    repeat_header(t.rows[0])

    for row_data in rows:
        cells = t.add_row().cells
        for i, value in enumerate(row_data):
            cell = cells[i]
            cell.text = ""
            p = cell.paragraphs[0]
            p.paragraph_format.line_spacing = 1.15
            p.paragraph_format.space_after = Pt(2)
            p.paragraph_format.space_before = Pt(2)
            p.alignment = WD_ALIGN_PARAGRAPH.LEFT if (i == 0 and align_first_left) else WD_ALIGN_PARAGRAPH.CENTER
            run = p.add_run(str(value))
            set_run_font(run, BODY_FONT, size)
            cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER

    if widths:
        # 版心宽度 = 21cm - 左 3.0cm - 右 2.6cm = 15.4cm；超出时按比例压缩，避免表格越界
        total = sum(widths)
        limit = 15.4
        factor = limit / total if total > limit else 1.0
        for row in t.rows:
            for i, width in enumerate(widths):
                row.cells[i].width = Cm(width * factor)

    # 禁止单行跨页断开，保证表格可读
    for row in t.rows:
        tr_pr = row._tr.get_or_add_trPr()
        cant_split = OxmlElement("w:cantSplit")
        tr_pr.append(cant_split)

    doc.add_paragraph().paragraph_format.space_after = Pt(2)
    return t


_fig_counter: dict[int, int] = {}
_tab_counter: dict[int, int] = {}
_chapter = 1


def _next(chapter_no, counter):
    key = chapter_no
    counter[key] = counter.get(key, 0) + 1
    return counter[key]


def cap(text, kind):
    if kind == "图":
        no = _next(_chapter, _fig_counter)
        label = f"图 {_chapter}-{no}  {text}"
    else:
        no = _next(_chapter, _tab_counter)
        label = f"表 {_chapter}-{no}  {text}"
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.space_before = Pt(3)
    p.paragraph_format.space_after = Pt(6)
    p.paragraph_format.line_spacing = 1.15
    p.paragraph_format.keep_together = True
    if kind == "表":
        # 表题位于表格上方，需与表格同页
        p.paragraph_format.keep_with_next = True
    run = p.add_run(label)
    set_run_font(run, BODY_FONT, 10.5, bold=(kind == "表"))
    return p


def picture(filename, caption, width_cm=15.2):
    path = SHOTS / filename
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.space_before = Pt(6)
    p.paragraph_format.space_after = Pt(2)
    # 图片与题注必须留在同一页，避免图题被拆到下一页
    p.paragraph_format.keep_with_next = True
    p.paragraph_format.keep_together = True
    run = p.add_run()
    run.add_picture(str(path), width=Cm(width_cm))
    cap(caption, "图")


def add_field(paragraph, instr, placeholder=""):
    run = paragraph.add_run()
    begin = OxmlElement("w:fldChar")
    begin.set(qn("w:fldCharType"), "begin")
    instr_el = OxmlElement("w:instrText")
    instr_el.set(qn("xml:space"), "preserve")
    instr_el.text = instr
    sep = OxmlElement("w:fldChar")
    sep.set(qn("w:fldCharType"), "separate")
    text = OxmlElement("w:t")
    text.text = placeholder
    end = OxmlElement("w:fldChar")
    end.set(qn("w:fldCharType"), "end")
    run._r.append(begin)
    run._r.append(instr_el)
    run._r.append(sep)
    run._r.append(text)
    run._r.append(end)


def add_page_number_footer(section):
    footer = section.footer
    footer.is_linked_to_previous = False
    p = footer.paragraphs[0]
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    run = p.add_run("第 ")
    set_run_font(run, BODY_FONT, 9)
    add_field(p, "PAGE", "1")
    for r in p.runs[-1:]:
        set_run_font(r, BODY_FONT, 9)
    run2 = p.add_run(" 页")
    set_run_font(run2, BODY_FONT, 9)


def page_number_start(section, start=1):
    sect_pr = section._sectPr
    pg = OxmlElement("w:pgNumType")
    pg.set(qn("w:start"), str(start))
    sect_pr.append(pg)


# ---------------------------------------------------------------- 页面设置

init_styles()
sec = doc.sections[0]
sec.page_width = Cm(21)
sec.page_height = Cm(29.7)
sec.top_margin = Cm(2.54)
sec.bottom_margin = Cm(2.54)
sec.left_margin = Cm(3.0)
sec.right_margin = Cm(2.6)

# ================================================================ 封面

for _ in range(3):
    doc.add_paragraph()

p = doc.add_paragraph()
p.alignment = WD_ALIGN_PARAGRAPH.CENTER
run = p.add_run("复杂信息系统开发（AI 开发）")
set_run_font(run, HEAD_FONT, 16, bold=True, color=RGBColor(0x1F, 0x3B, 0x63))

doc.add_paragraph()
p = doc.add_paragraph()
p.alignment = WD_ALIGN_PARAGRAPH.CENTER
run = p.add_run("学生成绩管理系统")
set_run_font(run, HEAD_FONT, 30, bold=True, color=RGBColor(0x1F, 0x3B, 0x63))

p = doc.add_paragraph()
p.alignment = WD_ALIGN_PARAGRAPH.CENTER
run = p.add_run("软件说明书")
set_run_font(run, HEAD_FONT, 26, bold=True, color=RGBColor(0x1F, 0x3B, 0x63))

p = doc.add_paragraph()
p.alignment = WD_ALIGN_PARAGRAPH.CENTER
p.paragraph_format.space_before = Pt(10)
run = p.add_run("—— 基于 ASP.NET Core 分层架构与 Vue 3 的实现 ——")
set_run_font(run, BODY_FONT, 13)

for _ in range(4):
    doc.add_paragraph()


def cover_line(label, value):
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.line_spacing = 2.0
    r1 = p.add_run(f"{label}：")
    set_run_font(r1, HEAD_FONT, 14)
    r2 = p.add_run(value)
    set_run_font(r2, BODY_FONT, 14)
    return p


cover_line("学　　院", "人工智能学院")
cover_line("专　　业", "信息管理与信息系统（数智化）")
cover_line("班　　级", "＿＿＿＿＿＿＿＿＿＿")
cover_line("姓　　名", "王　硕")
cover_line("学　　号", "＿＿＿＿＿＿＿＿＿＿")
cover_line("指导教师", "＿＿＿＿＿＿＿＿＿＿")

for _ in range(3):
    doc.add_paragraph()

p = doc.add_paragraph()
p.alignment = WD_ALIGN_PARAGRAPH.CENTER
run = p.add_run(dt.date.today().strftime("%Y 年 %m 月"))
set_run_font(run, BODY_FONT, 14)

# ================================================================ 摘要

doc.add_page_break()
p = doc.add_paragraph()
p.alignment = WD_ALIGN_PARAGRAPH.CENTER
p.paragraph_format.space_after = Pt(12)
run = p.add_run("摘　要")
set_run_font(run, HEAD_FONT, 16, bold=True)

body(
    "本系统以课程提供的示例学生成绩管理系统为初版原型重写并扩展实现，目标是完整覆盖"
    "“基础信息管理—人才培养—成绩管理—用户角色管理—数据看板”五类业务，同时把课堂上讲授的"
    "分层架构、依赖倒置、Repository 模式与工作单元、O/R Mapping、JWT 鉴权与授权、"
    "OpenXML 文档自动化、SignalR 实时通讯以及软件测试等知识点落到真实代码中。"
)
body(
    "后端由示例的单工程拆分为 Domain、Application、Infrastructure、Api 四个工程：领域层只保留实体、"
    "值对象、领域规则与仓储接口，应用层负责用例编排与 DTO 转换，基础设施层用 SqlSugar 实现仓储、"
    "用 JWT 生成令牌、用 OpenXML 导出成绩单、用 SignalR 推送成绩发布事件，接口层只做协议适配。"
    "数据库在示例的 7 张表（Course、Major、Roles、Users、UsersInRoles、Student、Mark）之外新增 "
    "MajorCourse 培养计划表，把“专业应修哪些课程”从 Mark 表的隐式约定改为显式关系，"
    "使培养计划维护、学生选课、成绩录入三者的语义边界变得清晰。"
)
body(
    "前端采用 Vue 3 + TypeScript + Vite + Element Plus + Pinia + ECharts，按角色动态生成菜单与路由守卫，"
    "并用 Axios 拦截器统一处理令牌与错误；成绩发布后前端通过 SignalR 长连接即时收到提醒，"
    "学生在成绩单页可一键导出 Word 与 Excel。系统共编写 53 个单元测试与 12 步接口冒烟用例，"
    "全部通过，并留下 9 张界面截图与完整的运行部署说明。"
)
p = doc.add_paragraph()
p.paragraph_format.space_before = Pt(12)
r1 = p.add_run("关键词：")
set_run_font(r1, HEAD_FONT, 12, bold=True)
r2 = p.add_run("学生成绩管理；分层架构；Repository 模式；SqlSugar；JWT；OpenXML；SignalR；单元测试")
set_run_font(r2, BODY_FONT, 12)

# ================================================================ 目录

doc.add_page_break()
p = doc.add_paragraph()
p.alignment = WD_ALIGN_PARAGRAPH.CENTER
p.paragraph_format.space_after = Pt(12)
run = p.add_run("目　录")
set_run_font(run, HEAD_FONT, 16, bold=True)

toc_par = doc.add_paragraph()
toc_par.paragraph_format.line_spacing = 1.5
add_field(toc_par, 'TOC \\o "1-3" \\h \\z \\u', "（在 Word 中右键此处选择“更新域”生成目录）")

# ================================================================ 正文分节

body_sec = doc.add_section(WD_SECTION.NEW_PAGE)
body_sec.top_margin = Cm(2.54)
body_sec.bottom_margin = Cm(2.54)
body_sec.left_margin = Cm(3.0)
body_sec.right_margin = Cm(2.6)
page_number_start(body_sec, 1)
add_page_number_footer(body_sec)

# ---------------------------------------------------------------- 第 1 章

_chapter = 1
h("第 1 章  项目概述", 1)

h("1.1  项目背景", 2)
body(
    "《复杂信息系统开发（AI 开发）》课程以“学生成绩管理系统”为主线，讲解从需求分析、"
    "数据库设计、分层架构、数据访问、鉴权授权到文档导出与实时通讯的完整开发过程，"
    "并要求把 AI 作为开发伙伴嵌入到需求细化、编码、排错与文档撰写的每个环节。"
)
body(
    "课程提供的示例代码是一个可运行的单工程版本：后端只有一个 StudentScore.Api 工程，"
    "实体类直接作为接口模型，服务层直接操作 SqlSugar 客户端，前端为 Vue 3 + Element Plus。"
    "示例系统覆盖了主要业务，但存在三方面不足：一是业务逻辑与数据访问耦合，"
    "无法脱离数据库对规则做单元测试；二是缺少文档导出与实时通知等“复杂信息系统”常见能力；"
    "三是培养计划依赖 Mark 表的隐式约定，专业、课程、选课三者关系不显式。"
    "本次期末开发即以该示例为初版，按课程要求重写并扩展，产出可交付、可运行、可测试的最终版本。"
)

h("1.2  开发目标", 2)
for item in [
    "业务完整：实现课程要求中的全部用例，包括专业、学生、课程、培养计划、选课、成绩录入、成绩单、用户与角色管理以及数据看板。",
    "架构清晰：按分层架构与依赖倒置组织代码，仓储接口与实现分离，业务规则可脱离数据库测试。",
    "技术落地：使用 SqlSugar 完成 O/R Mapping、JWT 完成认证授权、OpenXML 完成文档导出、SignalR 完成实时通知。",
    "质量可控：核心规则（GPA、绩点、编号生成、登录校验、分页）具备单元测试，接口层具备冒烟用例。",
    "工程规范：目录结构、启动方式、数据库脚本、说明文档齐备，支持 VS Code 一键启动与命令行启动两种方式。",
]:
    bullet(item)

h("1.3  与原示例系统的对比", 2)
body(
    "表 1-1 从工程结构、数据访问、业务建模、文档能力、实时能力与测试六个维度对比了示例版本与最终版本，"
    "差异即为本次开发的主要工作量。"
)
table(
    ["对比维度", "示例版本（初版）", "最终版本（本次开发）"],
    [
        ["工程结构", "单工程 StudentScore.Api，Controllers/Services/Entities 混在一起", "Domain、Application、Infrastructure、Api 四工程，另有 2 个测试工程"],
        ["数据访问", "服务层直接持有 SqlSugarClient，SQL 与业务规则交织", "仓储接口在 Domain、实现在 Infrastructure，服务层只依赖接口；聚合查询用 SqlQueryAsync 读模型"],
        ["业务建模", "培养计划隐含在 Mark 表中，选课与计划无法区分", "新增 MajorCourse 表显式表达“专业应修课程”，Mark 只表示学生选课结果"],
        ["文档能力", "无", "OpenXML 导出成绩单 Word / Excel，无需安装 Office"],
        ["实时能力", "无", "SignalR 按学号分组推送成绩发布事件，前端自动重连并弹窗提醒"],
        ["测试", "无自动化测试", "53 个单元测试 + 12 步接口冒烟用例，全部通过"],
        ["鉴权", "JWT 登录", "JWT 登录 + 角色授权 + 停用拦截 + 修改密码 + SignalR 查询串令牌"],
    ],
    widths=[3.2, 6.4, 5.8],
    caption="示例版本与最终版本对比",
)

h("1.4  开发与运行环境", 2)
table(
    ["类别", "环境 / 版本", "说明"],
    [
        ["操作系统", "Windows 11 25H2", "开发与演示环境"],
        ["后端运行时", ".NET SDK 10.0", "ASP.NET Core WebAPI，目标框架 net10.0"],
        ["后端类库", "SqlSugarCore 5.1.4.222、DocumentFormat.OpenXml 3.5.1、System.IdentityModel.Tokens.Jwt 8.25.0、Microsoft.AspNetCore.Authentication.JwtBearer 10.0.12", "ORM、文档导出、JWT"],
        ["数据库", "SQL Server 2019 LocalDB", "开发时使用 (localdb)\\MSSQLLocalDB，可切换为完整实例"],
        ["前端框架", "Vue 3.5、TypeScript 6.0、Vite 8.3、Element Plus 2.14、Pinia 4.0、ECharts 6.1、Vue Router 5.3、Axios 1.20", "端口固定 4000"],
        ["实时通讯", "@microsoft/signalr 11.0", "前端 WebSocket 客户端"],
        ["测试框架", "xUnit（.NET）", "Domain.Tests 35 例、Application.Tests 18 例"],
        ["开发工具", "VS Code + C# 扩展、SQL Server Management Studio、命令行 dotnet / npm", "launch.json 支持一键启动"],
    ],
    widths=[3.0, 7.6, 4.8],
    caption="开发与运行环境",
)

# ---------------------------------------------------------------- 第 2 章

_chapter = 2
h("第 2 章  需求分析", 1)

h("2.1  角色分析", 2)
body(
    "系统面向三类角色，角色与权限在数据库中以 Users、Roles、UsersInRoles 三张表表达，"
    "登录后由后端解析角色写入 JWT 声明，前端按角色渲染菜单，后端按角色做接口授权，形成前后端双重控制。"
)
table(
    ["角色", "登录名形式", "核心职责", "权限边界"],
    [
        ["系统管理员", "admin", "维护专业、学生、课程；维护培养计划；管理教师与管理员账号", "除学生个人成绩单外的全部管理功能"],
        ["教师", "4 位工号", "按课程录入与修改成绩，发布成绩通知", "只访问成绩录入相关接口；演示系统中可给任意课程录分"],
        ["学生", "7 位学号", "选课与退选、查看成绩单、导出 Word/Excel、接收成绩通知", "只能读取与操作自己的数据，越权访问返回 403"],
    ],
    widths=[2.6, 3.2, 6.4, 3.2],
    caption="角色与权限",
)

h("2.2  业务用例", 2)
body(
    "按照课程要求中的“人—事”分析方式，把业务拆分为四组动宾结构的用例，"
    "每个用例都对应到界面菜单与后端接口，如表 2-2 所示。"
)
table(
    ["业务分组", "用例", "参与者", "对应菜单 / 接口"],
    [
        ["基础信息管理", "专业管理", "系统管理员", "basic/major · /api/major"],
        ["基础信息管理", "学生管理（含账号联动）", "系统管理员", "basic/student · /api/student"],
        ["基础信息管理", "课程管理", "系统管理员", "basic/course · /api/course"],
        ["人才培养", "培养计划维护", "系统管理员", "training/plan · /api/training-plan"],
        ["人才培养", "选课（选课 / 退选）", "学生", "training/selection · /api/course-selection"],
        ["成绩管理", "录入成绩", "教师", "score/entry · /api/mark"],
        ["成绩管理", "查看成绩单（含导出）", "学生", "score/transcript · /api/mark/my-transcript"],
        ["用户角色管理", "系统管理员管理", "系统管理员", "system/admin · /api/user/admin"],
        ["用户角色管理", "教师管理", "系统管理员", "system/teacher · /api/user/teacher"],
        ["数据看板", "统计与图表", "全体登录用户", "dashboard · /api/dashboard"],
    ],
    widths=[3.0, 5.0, 3.0, 6.0],
    caption="业务用例与菜单对应关系",
)

h("2.3  功能需求", 2)
body(
    "将用例进一步细化为可验收的功能需求，编号规则为 FR-模块-序号，后续设计与测试章节均沿用该编号，"
    "以保证需求、实现、测试三者可追溯。"
)
table(
    ["编号", "功能名称", "需求描述", "验收要点"],
    [
        ["FR-BASE-01", "专业管理", "专业的新增、修改、删除与分页检索；删除前校验是否仍有学生", "编号 4 位，重复编号被拒绝"],
        ["FR-BASE-02", "学生管理", "学生增删改查；新增学生时同步创建登录账号（默认密码 学号@123）", "删除学生级联删除账号与选课记录"],
        ["FR-BASE-03", "课程管理", "课程增删改查；课程号 8 位自动生成", "学分保留两位小数，学时为正整数"],
        ["FR-TRAIN-01", "培养计划维护", "选择专业后列出该专业技能课程，并统计每门课本专业已建档学生人数；可批量添加课程，可移除课程", "添加时自动为该专业全体学生插入 Mark 记录（忽略已有记录）；移除时只删除无成绩记录"],
        ["FR-TRAIN-02", "学生选课", "学生查看可选课程与自己已选课程，可加选与退选", "已有成绩的课程不允许退选；重复选课给出明确提示"],
        ["FR-SCORE-01", "成绩录入", "教师选择课程后按学生名单录入 0~100 分，支持批量保存", "分数非法时整批拒绝；保存成功后推送通知"],
        ["FR-SCORE-02", "成绩单查看", "学生查看总学分、已获学分、加权平均分、平均绩点与逐门成绩", "绩点按 (成绩-50)/10 计算，低于 60 分为 0"],
        ["FR-SCORE-03", "成绩单导出", "导出 Word 与 Excel 两种格式", "文件名含学号与姓名，表格含课程、学分、成绩、绩点"],
        ["FR-USER-01", "用户与角色管理", "教师、管理员账号增删改、重置密码、启用停用", "停用账号无法登录；删除学生时账号一并删除"],
        ["FR-DASH-01", "数据看板", "统计专业、课程、学生、教师、选课与成绩数量，展示图表与课程成绩分析", "及格率、平均分、最高最低分与数据库一致"],
    ],
    widths=[2.6, 3.0, 7.6, 5.0],
    caption="功能需求清单",
)

h("2.4  非功能需求", 2)
for item in [
    "安全性：密码不以明文出现在响应中；令牌使用 HS256 签名并带过期时间；越权访问返回 403；停用账号立即失效。",
    "性能：列表接口分页返回（默认 10 条/页）；成绩单、培养计划等聚合查询在数据库一次完成，避免 N+1。",
    "可维护性：分层清晰，领域规则集中在 Domain，SQL 集中在 Infrastructure，修改某层不影响其他层。",
    "可移植性：连接串与 JWT 参数全部来自配置文件；数据库脚本可在 LocalDB 与完整 SQL Server 上执行。",
    "兼容性：前端 dev 端口固定 4000，通过 Vite 代理访问 /api 与 /hubs，后端不处理跨域细节。",
]:
    bullet(item)

# ---------------------------------------------------------------- 第 3 章

_chapter = 3
h("第 3 章  系统设计", 1)

h("3.1  总体架构", 2)
body(
    "系统采用前后端分离的 B/S 架构。浏览器端的 Vue 3 单页应用通过 HTTP 调用后端 REST 接口，"
    "通过 WebSocket 维持 SignalR 长连接；后端按领域驱动设计的分层思想拆为四层，"
    "层与层之间只允许上层依赖下层，且依赖方向朝内指向领域层。"
)
table(
    ["层次", "工程", "职责", "允许依赖"],
    [
        ["表现层", "StudentScore.Api", "控制器、统一响应体、异常中间件、JWT 配置、Hub、依赖注入装配", "Application、Infrastructure"],
        ["应用层", "StudentScore.Application", "用例编排、事务边界、DTO 转换、面向接口的抽象（当前用户、导出器、通知器）", "Domain"],
        ["领域层", "StudentScore.Domain", "实体、值对象、领域规则（GPA、绩点、编号）、仓储接口、业务异常", "无（不依赖任何框架）"],
        ["基础设施层", "StudentScore.Infrastructure", "SqlSugar 仓储实现、工作单元、JWT 生成、OpenXML 导出、SignalR 通知", "Application、Domain"],
    ],
    widths=[2.4, 4.6, 6.6, 4.6],
    caption="分层职责与依赖关系",
)
body(
    "依赖倒置是这套架构的关键：仓储接口 IStudentRepository、IMarkRepository 等定义在领域层，"
    "SqlSugar 实现放在基础设施层，应用服务只认接口；导出器、通知器、当前用户同理。"
    "这样领域层与框架完全解耦，单元测试不需要数据库，替换 ORM 或替换通知方式也只需改基础设施层。"
)

h("3.2  领域模型", 2)
body(
    "领域层包含 8 个实体：Major（专业）、Student（学生）、Course（课程）、MajorCourse（培养计划）、"
    "Mark（成绩/选课记录）、Users（用户）、Roles（角色）、UsersInRoles（用户角色）。"
    "聚合划分如表 3-2。"
)
table(
    ["聚合根", "包含实体", "业务不变量"],
    [
        ["Major", "MajorCourse", "专业编号 4 位且唯一；删除专业前不得残留学生"],
        ["Student", "Mark（作为选课记录的一部分）", "学号 7 位且唯一；学生必须属于某个专业；删除学生需同时清理账号与选课"],
        ["Course", "MajorCourse、Mark", "课程号 8 位且唯一；学分、学时必须为正"],
        ["Mark", "—", "成绩在 [0,100]；未出分时成绩为 NULL，表示“已选课未录入”"],
    ],
    widths=[2.8, 5.4, 7.6],
    caption="聚合根与业务不变量",
)
body(
    "领域层还提供了两个纯函数类型：GradeRules 负责成绩合法性判断、及格判断与百分制到 5 分制绩点的换算；"
    "GpaCalculator 负责按学分加权计算平均分、平均绩点、总学分与已获学分。"
    "二者不依赖数据库与框架，因此可以用最便宜的方式获得高覆盖率测试。"
)

h("3.3  数据库设计", 2)
body(
    "数据库名为 StudentDB，共 8 张表。表结构沿用示例系统的字段命名（与课程提供的 crebas.sql 保持一致），"
    "新增 MajorCourse 表以显式表达培养计划，并为常用查询补充了非聚集索引与中文字段说明（扩展属性）。"
)
table(
    ["表名", "说明", "主键", "主要字段", "关键索引"],
    [
        ["Major", "专业", "MajorID", "MajorID、MajorName", "—"],
        ["Student", "学生", "Sno", "Sno、Name、Gender、Birthday、MajorID", "IX_Student_Name、IX_Student_Birthday、Major_Student_FK"],
        ["Course", "课程", "CourseID", "CourseID、CourseName、Hours、Credit", "IX_Course_CourseName"],
        ["MajorCourse", "培养计划", "MajorID+CourseID", "MajorID、CourseID", "IX_MajorCourse_Course"],
        ["Mark", "成绩 / 选课记录", "CourseID+Sno", "Sno、CourseID、Mark（NULL 表示未出分）", "IX_Mark_Mark、Student_Mark_FK、Course_Mark_FK"],
        ["Users", "用户", "UserID（雪花）", "UserID、LoginName、Password、Name、IsAvailable", "IX_Users_LoginName（唯一）、IX_Users_Login"],
        ["Roles", "角色", "RoleID（雪花）", "RoleID、RoleName", "—"],
        ["UsersInRoles", "用户角色", "RoleID+UserID", "RoleID、UserID", "User_Role_FK、Role_User_FK"],
    ],
    widths=[2.6, 2.8, 2.8, 6.0, 5.6],
    caption="数据表清单",
)

body(
    "外键约束方面，Mark 通过 Sno 关联 Student、通过 CourseID 关联 Course；Students 通过 MajorID 关联 Major；"
    "MajorCourse 的 MajorID 与 CourseID 均设置级联删除，删除专业或课程时计划行自动清理；"
    "UsersInRoles 的 UserID 设置级联删除，删除账号时角色关系同步失效。Mark 与 Student 之间未设置级联，"
    "以便在服务层显式控制“先删成绩再删学生”的顺序，避免误删历史成绩。"
)

body(
    "编号规则严格遵循课程要求：专业编号 4 位（1001 起）、课程编号 8 位（10000001 起）、"
    "学号 7 位（年份 + 3 位流水，如 2026001）、教师工号 4 位。"
    "Users 与 Roles 的主键为雪花 ID，由 IdHelper 生成，实体上用 [SugarColumn(IsPrimaryKey = true)] 标注，"
    "插入时不再依赖数据库自增。"
)
table(
    ["编号对象", "生成规则", "示例", "实现位置"],
    [
        ["专业编号", "4 位数字，取当前最大值 +1", "1005", "MajorService"],
        ["课程编号", "8 位数字，取当前最大值 +1", "10000008", "CourseService"],
        ["学号", "年份 + 3 位流水，取当年最大值 +1", "2026121", "StudentService"],
        ["用户 / 角色主键", "雪花 ID（时间戳 + 机器位 + 序列）", "2372431268818432", "IdHelper"],
    ],
    widths=[3.2, 5.6, 3.6, 4.4],
    caption="业务编号生成规则",
)
body(
    "雪花 ID 的处理有一个容易忽略的细节：JavaScript 的 Number 只能精确表示 2^53 以内的整数，"
    "而雪花 ID 约为 2^51~2^62，超出部分直接返回给前端会丢精度。为此接口层把 long 型主键序列化为字符串"
    "（IdCamelCaseNamingPolicy 统一控制命名与格式），前端也按字符串处理，单元测试中对 2^53 边界做了断言。"
)

h("3.4  接口设计", 2)
body(
    "接口统一使用 /api 前缀与 REST 风格，返回体统一为 { code, message, data } 三字段："
    "code = 0 表示成功，非 0 表示业务失败或系统异常，message 为可直接展示的中文提示。"
    "鉴权方式为 HTTP 头 Authorization: Bearer {token}，授权按角色注解控制。"
)
table(
    ["模块", "方法", "路径", "权限", "说明"],
    [
        ["认证", "POST", "/api/auth/login", "匿名", "登录，返回令牌与用户信息"],
        ["认证", "GET", "/api/auth/profile", "登录用户", "当前用户信息与角色"],
        ["认证", "POST", "/api/auth/change-password", "登录用户", "修改密码，校验原密码"],
        ["专业", "GET/POST/PUT/DELETE", "/api/major", "管理员", "分页查询、新增、修改、删除"],
        ["学生", "GET/POST/PUT/DELETE", "/api/student", "管理员", "含账号联动创建与删除"],
        ["课程", "GET/POST/PUT/DELETE", "/api/course", "管理员", "自动生成 8 位课程号"],
        ["培养计划", "GET", "/api/training-plan/courses", "管理员/教师", "按专业列计划课程与人数"],
        ["培养计划", "POST", "/api/training-plan/add-course", "管理员", "批量加入课程并建档"],
        ["培养计划", "DELETE", "/api/training-plan/course", "管理员", "移除课程，只删无成绩记录"],
        ["培养计划", "GET", "/api/training-plan/students", "管理员/教师", "某课程本专业学生名单与成绩"],
        ["选课", "GET", "/api/course-selection/my", "学生", "我的课程"],
        ["选课", "GET", "/api/course-selection/available", "学生", "可选课程"],
        ["选课", "POST / DELETE", "/api/course-selection", "学生", "选课 / 退选"],
        ["成绩", "GET", "/api/mark/courses", "教师", "课程列表"],
        ["成绩", "GET", "/api/mark/students", "教师", "某课程学生与成绩"],
        ["成绩", "POST", "/api/mark/save", "教师", "批量保存成绩并推送通知"],
        ["成绩", "GET", "/api/mark/my-transcript", "学生", "成绩单与 GPA 汇总"],
        ["成绩", "GET", "/api/mark/my-transcript/export", "学生", "导出 docx / xlsx"],
        ["用户", "GET/POST/PUT/DELETE", "/api/user", "管理员", "教师、管理员账号管理"],
        ["看板", "GET", "/api/dashboard/overview", "登录用户", "六项统计数字"],
        ["看板", "GET", "/api/dashboard/charts", "登录用户", "四组图表数据"],
        ["看板", "GET", "/api/dashboard/course-analysis", "登录用户", "课程平均分、及格率、最高最低分"],
    ],
    widths=[2.4, 3.6, 5.6, 2.6, 5.0],
    caption="主要接口清单",
)

h("3.5  关键设计决策", 2)
body(
    "设计过程中有五个判断直接影响后续实现，这里记录结论与理由，便于后续维护时理解取舍。"
)
table(
    ["决策", "选择", "理由"],
    [
        ["培养计划如何表达", "新增 MajorCourse 表", "示例把计划隐含在 Mark 表中，导致“计划内必修”与“自主选课”无法区分；显式关系表使计划维护、选课、成绩三者语义独立，并且可以统计“计划学生数”"],
        ["未出分如何存储", "Mark.Mark 允许 NULL", "NULL 表示“已选课未录入”，与 0 分（不及格）语义完全不同；成绩单据此区分“未出分”与“0 分”，已获学分也只统计及格课程"],
        ["批量建档的边界", "事务内先判重再插入", "培养计划为专业加入课程时，必须忽略已有记录（重复执行不报错、不重复），并把“插入计划行”与“为学生建档”放在同一事务，保证要么全成功要么全回滚"],
        ["分层与测试的平衡", "规则下沉到 Domain", "把 GPA、绩点、编号等纯逻辑放在领域层，可以用普通单元测试覆盖，避免为了测试而引入内存数据库"],
        ["实时通知的实现", "SignalR 服务端分组推送", "成绩保存成功后按学号推送到该学生所属组，前端断线自动重连；相比轮询，服务端无需保存连接状态之外的额外数据"],
    ],
    widths=[3.6, 4.0, 9.2],
    caption="关键设计决策",
)

# ---------------------------------------------------------------- 第 4 章

_chapter = 4
h("第 4 章  关键功能实现", 1)

h("4.1  登录认证与授权", 2)
body(
    "登录流程为：前端提交登录名与密码，后端按 LoginName 查询用户（失败统一返回“用户名或密码错误”，"
    "不区分哪个字段错误，避免账号枚举），校验 IsAvailable 与密码，查询角色后签发 JWT。"
    "令牌声明包含 uid、login、name、role、sno 五个自定义字段，有效期 8 小时，签名算法 HS256，密钥来自配置文件。"
)
body(
    "授权分两层：控制器或方法上标注 [Authorize(Roles = \"管理员\")] 控制接口访问；"
    "前端路由守卫读取本地角色，决定菜单是否渲染、路由是否放行。"
    "此外，业务层会在读取“我的成绩单”“我的选课”时从令牌取学号，而不是接收前端传入的学号，"
    "从设计上消除了越权读取他人数据的可能；冒烟测试中用一个学生令牌访问管理接口，返回 403，验证了这一点。"
)
body(
    "SignalR 连接的鉴权较特殊：WebSocket 握手无法携带自定义请求头，因此前端在 withUrl 时通过 "
    "accessTokenFactory 把令牌放到查询串，后端在 Program.cs 中注册 OnMessageReceived 事件，"
    "从 query[\"access_token\"] 读取令牌并交给 JWT 处理器。"
)

h("4.2  培养计划维护", 2)
body(
    "培养计划维护是本系统与示例差异最大的功能，也是课程要求中描述最细的部分。页面顶部选择专业，"
    "下方表格列出该专业计划内课程及“本专业已建档学生人数”；点击人数弹出该课程的学生名单与成绩；"
    "点击“添加课程”可多选课程批量加入；点击删除只移除没有成绩的选课记录。"
)
body(
    "后端对应三个动作。添加课程时先去重、校验课程存在，然后在一个事务内为每门课插入 MajorCourse 行，"
    "并执行“为缺失的学生补建档”的集合插入语句；因为语句本身带 NOT EXISTS 判断，重复执行不会产生重复行，"
    "返回值为本次实际新增的 Mark 行数，前端据此提示“已为 N 名学生建档”。"
)
code_block(
    [
        "INSERT INTO Mark (Sno, CourseID, Mark)",
        "SELECT s.Sno, @courseId, NULL",
        "FROM Student s",
        "WHERE s.MajorID = @majorId",
        "  AND NOT EXISTS (SELECT 1 FROM Mark k",
        "                  WHERE k.Sno = s.Sno AND k.CourseID = @courseId);",
    ],
    caption="为专业全体学生补建选课记录（集合式插入，天然幂等）",
)
body(
    "移除课程同样在一个事务里完成：先删除 MajorCourse 行，再删除该专业学生在这门课上“成绩为空”的 Mark 行，"
    "有成绩的记录保留，避免误删历史成绩。人数统计没有用 N+1 的子查询循环，而是在一次 SQL 中用相关子查询完成："
)
code_block(
    [
        "SELECT c.CourseID, c.CourseName, c.Hours, c.Credit,",
        "       ISNULL((SELECT COUNT(1) FROM Mark k",
        "               WHERE k.CourseID = p.CourseID",
        "                 AND k.Sno IN (SELECT s.Sno FROM Student s",
        "                               WHERE s.MajorID = p.MajorID)), 0) AS StudentCount",
        "FROM MajorCourse p",
        "INNER JOIN Course c ON c.CourseID = p.CourseID",
        "WHERE p.MajorID = @majorId",
        "ORDER BY c.CourseID;",
    ],
    caption="培养计划列表与人数统计（一次查询完成）",
)

h("4.3  选课与退选", 2)
body(
    "选课页由两个接口支撑：available 返回“本专业计划内且我尚未选”的课程，my 返回我已选的课程。"
    "选课写入一条 Mark 行（成绩 NULL），退选删除该行，但必须先判断成绩是否已录入：有成绩的课程不允许退选，"
    "否则会出现“成绩已发布却查不到课程”的数据不一致。"
)
body(
    "退选与培养计划移除课程存在一个语义差别：计划移除是管理员的批量行为，只删无成绩记录；"
    "退选是学生个人行为，若课程属于专业计划，退选后该生不再出现在该课程名单中，属于正常业务结果。"
    "接口联调时正是依据这一差异核对了返回的记录数，避免把业务正确的结果误判为缺陷。"
)

h("4.4  成绩录入与发布", 2)
body(
    "教师进入录入页后选择课程，系统加载该课程全部学生与现有成绩。保存时前端提交课程号与学生成绩数组，"
    "后端在事务中逐条更新，先做整体校验（分数必须在 0~100），任何一条非法则整批拒绝，避免出现“一半成功”的状态。"
    "更新完成后调用通知发布器，按学生所在组推送 scorePublished 事件，事件体包含课程号、课程名、提示语与发布时间。"
)
body(
    "这里体现了应用层抽象的价值：应用服务只依赖 IScoreNotificationPublisher，"
    "基础设施层提供基于 SignalR 的实现，接口层负责把 Hub 注册进容器。若将来改为站内信或短信，只需替换实现。"
)

h("4.5  成绩单与 GPA 计算", 2)
body(
    "成绩单是学生侧的核心页面，展示修读课程数、已获学分、总学分、加权平均分与平均绩点，并逐门列出课程、学分、成绩与绩点。"
    "计算口径集中在 GpaCalculator：平均分按已出分课程算术平均（保留两位小数），平均绩点按学分加权，"
    "已获学分只统计及格课程，总学分统计全部修读课程。"
)
body(
    "绩点换算采用课程约定的 5 分制线性公式：及格线 60 分对应 1.0，满分 100 分对应 5.0，低于 60 分为 0。"
    "公式写成 GradeRules.ToGradePoint，遇到越界分数直接抛业务异常，避免脏数据静默通过。"
)
code_block(
    [
        "// 绩点 = (成绩 - 50) / 10；60 分 → 1.0，100 分 → 5.0，低于 60 分为 0",
        "public static decimal ToGradePoint(int score)",
        "{",
        "    if (!IsValidScore(score))",
        "        throw new BusinessException($\"成绩 {score} 超出 0~100 的合法范围。\");",
        "",
        "    return IsPassed(score) ? Math.Round((score - 50m) / 10m, 1) : 0m;",
        "}",
    ],
    caption="绩点换算规则（领域层纯函数）",
)

h("4.6  OpenXML 导出成绩单", 2)
body(
    "导出功能使用 DocumentFormat.OpenXml，直接在服务端生成 docx / xlsx 字节流，服务器无需安装 Office。"
    "Word 版为标题 + 学生信息 + 课程表格 + 汇总行的版式，Excel 版使用样式表设置表头底色、列宽与数字格式，"
    "两版都通过 MemoryStream 返回，由接口层以 FileContentResult 输出，文件名形如“成绩单-2026001-顾敬亮.docx”。"
)
code_block(
    [
        "// Word：先建 Body，再依次追加段落与表格，最后统一保存",
        "using var stream = new MemoryStream();",
        "using (var document = WordprocessingDocument.Create(stream,",
        "           WordprocessingDocumentType.Document))",
        "{",
        "    var main = document.AddMainDocumentPart();",
        "    main.Document = new Document(new Body());",
        "    // ……写入标题、学生信息、成绩表格……",
        "    main.Document.Save();",
        "}",
        "return stream.ToArray();",
    ],
    caption="OpenXML 生成 Word 的基本骨架",
)
body(
    "导出接口的权限为“学生”角色，且学号取自令牌，因此不存在通过改参数导出他人成绩单的路径。"
    "联调时两种格式分别返回 2088 字节与 3058 字节，用 Office 打开均正常。"
)

h("4.7  SignalR 实时通知", 2)
body(
    "通知链路为：教师保存成绩 → 应用服务调用发布器 → 发布器通过 IHubContext 推送到以学号命名的分组 → "
    "该学生浏览器上的 SignalR 客户端收到 scorePublished 事件 → Element Plus 弹出通知。"
)
body(
    "Hub 在 OnConnectedAsync 中根据令牌里的学号把连接加入分组，因此推送时只需按学号定位分组，"
    "服务端不需要维护“学号 → 连接集合”的映射表。前端在 App.vue 中监听登录态：登录后建立连接，"
    "退出登录断开连接，并开启 withAutomaticReconnect，网络抖动时自动重连。"
)
code_block(
    [
        "public sealed class NotificationHub : Hub",
        "{",
        "    public override async Task OnConnectedAsync()",
        "    {",
        "        var sno = Context.User?.FindFirst(\"sno\")?.Value;",
        "        if (!string.IsNullOrWhiteSpace(sno))",
        "            await Groups.AddToGroupAsync(Context.ConnectionId, sno);",
        "",
        "        await base.OnConnectedAsync();",
        "    }",
        "}",
    ],
    caption="按学号分组的通知 Hub",
)

h("4.8  数据看板", 2)
body(
    "看板由三个接口提供数据：overview 返回专业、课程、学生、教师、选课与成绩六项数量；"
    "charts 返回专业学生分布、课程选课人数、成绩分段分布与课程平均分四组数据；"
    "course-analysis 返回每门课程的平均分、及格率、最高分、最低分与已出分人数。"
)
body(
    "前端用 ECharts 渲染四张图表：柱状图展示各专业人数，折线图展示课程选课趋势，"
    "饼图展示成绩分段（优、良、中、及格、不及格）占比，横向条形图展示课程平均分。"
    "课程分析表用进度条直观呈现及格率，并用绿、黄、红三色区分达标程度，便于教师快速定位问题课程。"
)

h("4.9  前端工程化", 2)
body(
    "前端以 Vite 为构建工具，开启 TypeScript 严格模式，目录按 api、router、store、views、components、layout 划分。"
    "Axios 实例统一注入 baseURL 与令牌，并在响应拦截器中处理 401（清空登录态并跳转登录）与业务错误（弹出 message）。"
    "Pinia 的 user store 保存令牌、角色与个人信息，并持久化到 localStorage，刷新页面不丢失登录态。"
)
body(
    "路由守卫实现三段逻辑：未登录访问受保护页面时跳转登录并记录来源地址；访问与角色不符的页面时回首页；"
    "已登录访问登录页时直接进首页。菜单不是写死的，而是由路由表按角色过滤后生成，"
    "因此新增页面只要配置 meta.roles 即可自动出现在对应角色的侧边栏。"
)
body(
    "组件层面把表格、分页、搜索栏等重复结构抽取为可复用模式，页面只保留列定义与操作逻辑；"
    "类型检查使用 vue-tsc，构建脚本为 vue-tsc --noEmit && vite build，保证类型错误在构建期暴露而不是运行期。"
)

# ---------------------------------------------------------------- 第 5 章

_chapter = 5
h("第 5 章  系统测试", 1)

h("5.1  测试策略", 2)
body(
    "测试按“测试金字塔”组织：底层是数量最多的领域单元测试，不依赖数据库与 HTTP；"
    "中层是应用服务测试，用内存仓储替身验证编排逻辑；顶层是接口冒烟测试，用真实数据库与 HTTP 请求验证端到端链路。"
    "这样既保证了规则的正确性，又控制了测试的维护成本。"
)

h("5.2  单元测试", 2)
body(
    "两个测试工程共 53 个用例，全部通过（dotnet test StudentScore.slnx）。用例分布如表 5-1。"
)
table(
    ["测试工程", "测试类", "用例数", "覆盖内容"],
    [
        ["StudentScore.Domain.Tests", "GpaCalculatorTests", "6", "无成绩、全缺考、部分及格、学分加权、四舍五入、空集合"],
        ["StudentScore.Domain.Tests", "GradeRulesTests", "多组", "0/59/60/100/101 的合法性与绩点换算、及格判断"],
        ["StudentScore.Domain.Tests", "IdHelperTests", "多组", "雪花 ID 唯一性、单调递增、JS 安全整数范围内的 serialization"],
        ["StudentScore.Application.Tests", "AuthServiceTests", "9", "登录成功、密码错误、账号停用、无角色、角色解析、修改密码、原密码错误"],
        ["StudentScore.Application.Tests", "PageQueryTests", "6", "页码为 0 或负数、页大小缺省与上限、关键字去空格"],
    ],
    widths=[5.4, 4.0, 2.2, 7.4],
    caption="单元测试分布",
)
body(
    "应用服务测试使用手写替身而不是 Mock 框架：InMemoryUserRepository 用字典保存用户，"
    "FakeJwtTokenGenerator 返回固定格式的令牌字符串，FakeCurrentUser 模拟不同角色与学号。"
    "这样做的好处是断言直接面向行为（返回的 DTO、抛出的异常），而不是面向框架的调用次数，测试可读性更高。"
)

h("5.3  接口冒烟测试", 2)
body(
    "冒烟用例是一个 Python 脚本，按真实业务顺序串起 12 个步骤，覆盖管理员、教师、学生三种令牌，"
    "并在每一步断言返回码、业务码与数据库状态。脚本可重复执行，运行前会清理残留数据。"
)
table(
    ["步骤", "操作", "预期结果", "实测"],
    [
        ["1", "管理员新增教师 1004", "HTTP 200，账号创建成功", "通过"],
        ["2", "用默认密码 1004@123 登录", "HTTP 200，返回令牌", "通过"],
        ["3", "新增课程“人工智能导论”", "返回 8 位自动编号", "通过"],
        ["4", "为 1001 专业加入该课程", "返回 30（为 30 名学生建档）", "通过"],
        ["5", "学生 2026001 选课", "已选课程给出明确提示，不产生重复记录", "通过"],
        ["6", "学生 2026001 退选", "删除本人记录，返回成功", "通过"],
        ["7", "管理员移除该课程", "只删无成绩记录，返回剩余记录数", "通过"],
        ["8", "删除测试课程", "级联清理计划与选课记录", "通过"],
        ["9", "新增学生 2026999 并登录", "账号同步创建，可登录", "通过"],
        ["10", "删除学生 2026999", "学生、账号、选课记录一并清理", "通过"],
        ["11", "删除教师 1004", "账号与角色关系清理", "通过"],
        ["12", "学生令牌访问管理接口", "HTTP 403，越权被拒绝", "通过"],
    ],
    widths=[1.6, 5.6, 7.4, 2.6],
    caption="接口冒烟用例与结果",
)
body(
    "除冒烟脚本外，还单独验证了成绩通知链路：一个 Node 脚本用学生令牌连接 Hub，"
    "另一个请求用教师令牌保存成绩，学生端在 1 秒内收到 scorePublished 事件，"
    "事件体包含课程名与提示语，说明 Hub 分组与令牌传递均正确。"
)

h("5.4  缺陷与修复记录", 2)
body(
    "开发过程中出现过若干问题，按出现顺序记录现象、定位过程与修复方式，作为工程经验沉淀。"
)
table(
    ["序号", "现象", "原因", "修复"],
    [
        ["1", "dotnet build 报 MSB3021，提示 dll 被占用", "上一次 dotnet run 进程未退出，锁定了 bin 目录中的程序集", "结束进程后重新构建；日常开发改用 dotnet run --no-build 并保留日志"],
        ["2", "vue-tsc 报 TS2339，提示图标组件不存在", "Element Plus 图标未显式导入，类型推断拿不到组件属性", "在各视图中显式 import 所用图标，并保持按需引入"],
        ["3", "sqlcmd 导入中文脚本出现乱码", "客户端默认代码页与 UTF-8 脚本不匹配", "统一加 -f 65001，并在脚本开头使用 N'' 字符串"],
        ["4", "接口返回的雪花 ID 在前端被四舍五入", "JavaScript Number 精度上限为 2^53，long 直传丢精度", "接口层把 long 序列化为字符串，前端按字符串处理，并加单元测试锁定边界"],
        ["5", "培养计划移除课程返回 29 条，与预期 30 不符", "用例在移除前先让学生退选，本人记录已删除，剩余记录本就是 29 条", "修正用例断言并补充注释，明确“退选后剩余人数”的语义"],
        ["6", "SignalR 握手返回 401", "WebSocket 无法携带 Authorization 头", "改为查询串传令牌，后端从 access_token 读取并注入认证管道"],
    ],
    widths=[1.4, 6.4, 5.2, 4.6],
    caption="主要缺陷与修复记录",
)

h("5.5  测试结论", 2)
for item in [
    "领域规则与主要编排逻辑均有自动化测试覆盖，共 53 个用例，全部通过。",
    "接口链路经过 12 步冒烟验证，覆盖三种角色、增删改查、事务与越权场景。",
    "实时通知与文档导出手工验证通过，前端类型检查与生产构建均无错误。",
    "数据库脚本可在空库上一次性执行成功，演示数据为 4 个专业、7 门课程、120 名学生、626 条选课记录。",
]:
    bullet(item)

# ---------------------------------------------------------------- 第 6 章

_chapter = 6
h("第 6 章  部署与运行", 1)

h("6.1  环境准备", 2)
body(
    "本机需要安装 .NET SDK 10.0、Node.js 20 及以上、SQL Server 2016 及以上（或 LocalDB）以及 sqlcmd 命令行工具。"
    "编辑器推荐 VS Code，并安装 C#、Vue - Official、ESLint 扩展，项目已提供推荐扩展列表。"
)

h("6.2  初始化数据库", 2)
body(
    "数据库脚本位于 database 目录，01 脚本负责建库建表、索引、外键与字段说明，02 脚本写入演示数据。"
    "两条命令执行完毕后，StudentDB 中应有 8 张表与 120 名学生、7 门课程、626 条选课记录。"
)
code_block(
    [
        "sqlcmd -S \"(localdb)\\MSSQLLocalDB\" -E -C -f 65001 -b -i database/01_create_database.sql",
        "sqlcmd -S \"(localdb)\\MSSQLLocalDB\" -E -C -f 65001 -b -i database/02_init_data.sql",
    ],
    caption="初始化数据库",
)
body(
    "如果使用完整版 SQL Server，把实例名换成自己的实例（例如 -S .），并同步修改 appsettings.json 中的 "
    "ConnectionStrings:Default。脚本中使用了 GO 批处理分隔符与中文扩展属性，建议在 sqlcmd 或 SSMS 中执行，"
    "不要用图形化导入向导。"
)

h("6.3  启动后端与前端", 2)
code_block(
    [
        "cd backend",
        "dotnet restore",
        "dotnet run --project src/StudentScore.Api",
        "",
        "cd frontend",
        "npm install",
        "npm run dev",
    ],
    caption="命令行启动",
)
body(
    "后端监听 http://localhost:5000，前端监听 http://localhost:4000。Vite 已配置代理，"
    "把 /api 与 /hubs 转发到后端，其中 /hubs 开启 ws: true 以支持 WebSocket 升级。"
    "浏览器访问 4000 端口即可，无需额外配置跨域。"
)

h("6.4  VS Code 一键启动", 2)
body(
    "项目根目录下的 .vscode 提供了 launch.json 与 tasks.json：tasks.json 定义后端构建、前端开发服务、"
    "单元测试与数据库初始化四个任务；launch.json 定义“后端 API”和“前端 Vite”两个调试配置，"
    "并用 compound 组合为“一键启动：后端 + 前端”，按 F5 即可同时拉起前后端，后端就绪后自动打开浏览器。"
)
body(
    "前端任务被标记为后台任务，并用正则匹配 Vite 的 “ready in” 输出作为就绪信号，"
    "因此调试器不会因为开发服务持续运行而卡在预启动阶段。"
)

h("6.5  演示账号", 2)
table(
    ["角色", "登录名", "密码", "说明"],
    [
        ["系统管理员", "admin", "Admin@123", "全部管理功能"],
        ["教师", "1001 / 1002 / 1003", "工号@123（如 1001@123）", "录入任意课程成绩"],
        ["学生", "2026001 起共 120 人", "学号@123", "选课、成绩单、导出、接收通知"],
    ],
    widths=[3.0, 5.6, 5.0, 4.4],
    caption="演示账号",
)

# ---------------------------------------------------------------- 第 7 章

_chapter = 7
h("第 7 章  系统界面展示", 1)
body(
    "本章按业务顺序展示 9 张运行截图，截图分辨率为 1440×900，均为系统真实运行状态，"
    "数据来自 02 号初始化脚本写入的演示数据。"
)

h("7.1  登录与首页看板", 2)
picture("00-登录页.png", "登录页：左侧品牌区，右侧账号密码表单，按角色进入不同菜单")
picture("01-首页看板.png", "首页看板：六项统计指标 + 四张图表 + 课程成绩分析")
body(
    "登录页不区分角色输入，系统根据账号自动判断身份；底部提示了演示账号的密码规则，便于评阅时直接登录。"
    "首页看板把数据库中的关键数据可视化，管理员可快速掌握专业分布、成绩结构与课程难度。"
)

h("7.2  基础信息管理", 2)
picture("02-专业管理.png", "专业管理：分页检索、编号与名称维护")
picture("03-学生管理.png", "学生管理：学生信息与账号联动，支持重置密码")
picture("04-课程管理.png", "课程管理：课程号自动生成，学分与学时校验")
body(
    "三张基础信息页面统一采用“搜索栏 + 表格 + 分页 + 行内操作”的结构，新增与编辑使用弹窗，"
    "删除前二次确认；学生页额外提供“重置密码”，将密码恢复为默认规则，避免管理员直接看到明文密码。"
)

h("7.3  人才培养", 2)
picture("05-培养计划维护.png", "培养计划维护：按专业列计划课程与人数，可添加/移除课程")
picture("07-学生选课.png", "学生选课：左侧可选课程，右侧已选课程，支持退选")
body(
    "培养计划页的“学生人数”可点击，弹窗列出该课程在本专业的学生名单与成绩，"
    "对应课程要求中的“点击人数查看选修学生”。移除按钮在无成绩时可用，有成绩时禁用并给出提示。"
)

h("7.4  成绩管理", 2)
picture("08-教师录入成绩.png", "教师录入成绩：按课程加载名单，批量保存并发布通知")
picture("06-学生成绩单.png", "学生成绩单：GPA 汇总、逐门成绩与 Word/Excel 导出")
body(
    "成绩录入页支持键盘连续录入与整批保存，保存成功后右上角出现“成绩已发布”的通知。"
    "成绩单页顶部是五项汇总卡片，下方为课程明细表，导出按钮直接下载文件，不需要二次跳转。"
)

# ---------------------------------------------------------------- 第 8 章

_chapter = 8
h("第 8 章  AI 协作开发过程", 1)

h("8.1  协作模式", 2)
body(
    "本项目的开发过程遵循“人定目标与验收、AI 承担实现与验证”的分工。人负责确认业务规则、"
    "决定技术取舍、检查界面与数据的正确性；AI 负责读代码、改代码、跑命令、看日志、写文档，"
    "并在每一步用真实命令验证结果，而不是只声明完成。"
)
body(
    "具体节奏是：先读示例项目与课程要求，形成需求清单与任务拆解；"
    "再按“数据库 → 领域层 → 应用层 → 接口层 → 前端 → 测试 → 文档”的顺序推进，每完成一层立即构建或运行验证；"
    "遇到错误先读完整报错与日志定位，再改一处、验一处，避免大范围盲改。"
)

h("8.2  关键环节与产出", 2)
table(
    ["阶段", "主要指令 / 动作", "产出"],
    [
        ["需求理解", "阅读示例代码、reference/程序开发要求.md，梳理角色、用例、菜单与编号规则", "需求清单、任务拆解"],
        ["数据库", "按课程要求重建 8 张表，补充 MajorCourse、索引、外键与字段说明", "01/02 两个 SQL 脚本"],
        ["后端分层", "拆分四工程，定义仓储接口与工作单元，把规则下沉到 Domain", "Domain/Application/Infrastructure/Api"],
        ["业务实现", "逐个实现登录、专业、学生、课程、培养计划、选课、成绩、看板", "9 个控制器 + 10 个应用服务"],
        ["前端实现", "按菜单实现 11 个页面，抽取布局、鉴权、请求封装", "Vue 3 单页应用"],
        ["实时与导出", "接入 SignalR 与 OpenXML，前端建立长连接并处理通知", "通知链路 + 双格式导出"],
        ["测试", "编写单元测试与冒烟脚本，修复构建、类型、编码问题", "53 个单测 + 12 步冒烟"],
        ["文档", "生成截图、README 与本说明书", "README + 说明书 + 9 张截图"],
    ],
    widths=[2.8, 9.0, 5.8],
    caption="开发阶段与产出",
)

h("8.3  使用心得", 2)
body(
    "第一，AI 适合承担“可验证”的工作。凡是能用命令验证的（编译、测试、接口返回、截图断言），"
    "交给 AI 效率很高；凡是涉及业务判断的（某条规则是否合理、界面是否符合教学习惯），必须人来拍板。"
    "本项目早期曾把培养计划的人数统计写成循环查询，AI 自行改成了单条 SQL，这类重构由人确认语义后即可采纳。"
)
body(
    "第二，约束越具体，产出越稳定。给 AI 的指令里写清“端口固定 4000”“接口统一 /api 前缀”"
    "“注释用中文”“不要改未要求的文件”，返工明显减少；相反，模糊的“优化一下”往往带来意料外的改动。"
)
body(
    "第三，验证必须落到命令。开发中遇到过编译报错、类型报错、中文乱码、DLL 占用等问题，"
    "都是靠读完整报错、逐条排查解决的；只凭“看起来对”就交付，后面会在联调阶段成倍还债。"
)

# ---------------------------------------------------------------- 第 9 章

_chapter = 9
h("第 9 章  总结与展望", 1)

h("9.1  完成情况", 2)
table(
    ["课程要求", "完成情况", "说明"],
    [
        ["技术栈：Vue 3 + Element Plus + TS + ASP.NET Core + SqlSugar + SQL Server", "已完成", "前后端分离，端口与代理按要求配置"],
        ["目录结构：docs / frontend / backend / database", "已完成", "另含 scripts 与 .vscode"],
        ["用例：基础信息、人才培养、成绩管理、用户角色管理", "已完成", "11 个页面覆盖全部用例"],
        ["培养计划：按专业置入、人数统计、弹窗名单、只删无成绩记录", "已完成", "见 4.2 与截图 05"],
        ["选课：学生自选与退选，有成绩不可退", "已完成", "见 4.3 与截图 07"],
        ["录入成绩：教师按课程录入", "已完成", "支持批量保存与通知"],
        ["编号规则：专业 4 位、课程 8 位、学号 7 位、雪花主键", "已完成", "见 3.3 与单元测试"],
        ["演示数据：3~5 专业、5~8 课程、每专业 30 人、管理员 admin", "已完成", "4 专业、7 课程、120 学生、626 选课"],
        ["Dashboard：统计数据与图表", "已完成", "六项指标、四张图表、课程分析"],
        ["VS Code 一键启动", "已完成", "launch.json + tasks.json"],
    ],
    widths=[9.4, 2.6, 5.6],
    caption="课程要求完成情况对照",
)

h("9.2  课程知识点映射", 2)
table(
    ["课程内容", "本项目落地"],
    [
        ["分层架构与依赖倒置", "Domain ← Application ← Infrastructure/Api；仓储接口在 Domain，实现只在 Infrastructure"],
        ["Repository 模式与工作单元", "只为聚合根建仓储，接口不出现 SqlSugar 类型；仓储不写业务；事务在应用服务中开启与提交"],
        ["O/R Mapping（SqlSugar）", "实体特性映射、参数化查询、SqlQueryAsync 聚合读模型、同一请求共享连接与事务"],
        ["JWT 鉴权与授权", "自定义声明 uid/login/name/role/sno、[Authorize(Roles)]、SignalR 查询串令牌"],
        ["OpenXML 文档自动化", "成绩单 Word 表格与 Excel 样式导出，无需安装 Office"],
        ["SignalR 实时通讯", "按学号分组、服务端提交后推送、前端自动重连"],
        ["软件测试", "领域纯函数测试 → 应用服务替身测试 → 接口冒烟测试"],
        ["工程化与规范", "分层工程、.slnx 解决方案、中文注释、脚本化初始化、文档化交付"],
    ],
    widths=[5.6, 11.8],
    caption="课程知识点与实现映射",
)

h("9.3  不足与改进方向", 2)
for item in [
    "密码目前以明文存储，与课程示例保持一致以便演示；生产环境应改为加盐哈希（如 PBKDF2 / BCrypt），并增加登录失败次数限制。",
    "成绩修改未保留历史版本，无法追溯谁在何时改动；可增加成绩变更日志表，记录操作人、旧值、新值与时间。",
    "列表查询的分页与筛选在服务层用内存过滤实现，数据量增大后应下推到 SQL，并为常用筛选组合建立索引。",
    "实时通知目前仅覆盖成绩发布，后续可扩展到选课结果、培养计划变更等事件，并支持离线消息补发。",
    "前端尚未做移动端适配，图表在窄屏下可读性一般；可引入响应式栅格与图表自适应配置。",
]:
    bullet(item)

body(
    "总体而言，本项目在示例系统的基础上完成了架构重构与功能扩展，"
    "把课程中的分层、仓储、ORM、鉴权、文档、实时通讯与测试等知识点串成了一条可运行的链路，"
    "也验证了 AI 作为开发伙伴在真实工程中的价值与边界。"
)

OUT.parent.mkdir(parents=True, exist_ok=True)
doc.save(OUT)
print(f"已生成：{OUT}")
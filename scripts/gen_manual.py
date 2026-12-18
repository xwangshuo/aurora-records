# -*- coding: utf-8 -*-
"""生成《学生成绩管理系统 软件说明书》Word 文档。

运行：
    py -3.12 scripts/gen_manual.py
输出：
    docs/软件说明书.docx

说明：正文中的数字（117 个单元测试、40 项冒烟断言、9 张表、17 张截图等）均来自
2026-12-18 的实跑与实拍记录；重新生成前请先核对 docs/验证记录/ 下的运行记录。
"""

from __future__ import annotations

import datetime as dt
from pathlib import Path

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_ALIGN_VERTICAL, WD_TABLE_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Cm, Pt, RGBColor

ROOT = Path(__file__).resolve().parents[1]
SHOTS = ROOT / "docs" / "screenshots" / "v3"
OUT = ROOT / "docs" / "软件说明书.docx"

BODY_FONT = "宋体"
HEAD_FONT = "黑体"
KAI_FONT = "楷体"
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


def quote(lines):
    """原文摘录：楷体、左缩进、浅灰底纹。lines 为若干行字符串。"""
    for line in lines:
        p = doc.add_paragraph()
        p.paragraph_format.line_spacing = 1.3
        p.paragraph_format.space_before = Pt(2)
        p.paragraph_format.space_after = Pt(2)
        p.paragraph_format.left_indent = Cm(0.6)
        p.paragraph_format.right_indent = Cm(0.3)
        run = p.add_run(line)
        set_run_font(run, KAI_FONT, 10.5)
        shd = OxmlElement("w:shd")
        shd.set(qn("w:val"), "clear")
        shd.set(qn("w:fill"), "F2F4F1")
        p._p.get_or_add_pPr().append(shd)
    sp = doc.add_paragraph()
    sp.paragraph_format.space_after = Pt(2)


def ui_desc(what, can, how):
    """界面说明段：是什么 / 能干什么 / 怎么操作，三段合为一段，五号字。"""
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
    p.paragraph_format.line_spacing = 1.4
    p.paragraph_format.space_after = Pt(6)
    p.paragraph_format.left_indent = Cm(0.2)
    p.paragraph_format.right_indent = Cm(0.2)
    for label, text in (("是什么：", what), ("能干什么：", can), ("怎么操作：", how)):
        r1 = p.add_run(label)
        set_run_font(r1, HEAD_FONT, 10.5, bold=True)
        r2 = p.add_run(text + "　")
        set_run_font(r2, BODY_FONT, 10.5)
    return p


def _next(chapter_no, counter):
    key = chapter_no
    counter[key] = counter.get(key, 0) + 1
    return counter[key]


_fig_counter: dict[int, int] = {}
_tab_counter: dict[int, int] = {}
_code_counter: dict[int, int] = {}
_chapter = 1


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


def code_caption(text):
    """代码清单题注：独立于图/表编号，写作「代码 章-序」。"""
    no = _next(_chapter, _code_counter)
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.LEFT
    p.paragraph_format.space_before = Pt(4)
    p.paragraph_format.space_after = Pt(0)
    p.paragraph_format.line_spacing = 1.15
    p.paragraph_format.keep_with_next = True
    run = p.add_run(f"代码 {_chapter}-{no}  {text}")
    set_run_font(run, HEAD_FONT, 9.5, bold=True)
    return p


def code_block(lines, caption=None):
    if caption:
        code_caption(caption)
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
run = p.add_run("—— 基于 ASP.NET Core 分层架构与 Vue 3 的实现（2026-12-18 版）——")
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
    "OpenXML 文档自动化、SignalR 实时通讯、软件测试与 Git 版本管理等知识点落到真实代码中。"
)
body(
    "后端由示例的单工程拆分为 Domain、Application、Infrastructure、Api 四个工程：领域层保留实体、"
    "领域规则（GPA、绩点、学业状态、编号）与仓储接口，应用层负责用例编排与 DTO 转换（14 个应用服务），"
    "基础设施层用 SqlSugar 实现 8 个仓储接口、用 JWT 生成令牌、用 OpenXML 读写成绩单与花名册、"
    "用 SignalR 推送成绩发布事件，接口层只做协议适配（10 个控制器、54 个端点）。数据库在示例的 7 张表之外"
    "新增 MajorCourse 培养计划表与 CourseSchedule 课程时间表，共 9 张表。"
)
body(
    "前端采用 Vue 3 + TypeScript + Vite + Element Plus + Pinia + ECharts，共 12 个业务路由页面与 1 个 404 兜底页，"
    "按角色动态生成菜单与路由守卫，并用 Axios 拦截器统一处理令牌与错误。在示例功能之上，本学期把系统继续做深："
    "增加了周课表与按课程排课、成绩花名册的 xlsx 导出与导入、单门课程成绩统计、学生学业画像、学业预警与学业结构、"
    "三角色（学生 / 教师 / 管理员）视图工作台、Ctrl+K 命令面板，以及一套统一的“学籍档案”界面视觉。"
    "系统共编写 117 个单元测试（领域层 54 个、应用层 63 个）与 40 项接口冒烟断言，全部通过，前端类型检查与生产构建通过；"
    "说明书附 17 张 1440×900 的最新界面截图与完整运行部署说明，全部数字与截图均来自 2026-12-18 的实跑与实拍。"
)
p = doc.add_paragraph()
p.paragraph_format.space_before = Pt(12)
r1 = p.add_run("关键词：")
set_run_font(r1, HEAD_FONT, 12, bold=True)
r2 = p.add_run("学生成绩管理；分层架构；Repository 模式；SqlSugar；JWT；OpenXML；SignalR；软件测试；Git")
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

# 分节符挂在一个空段落上；把它压到 1 磅并清掉段距，避免目录之后多出一整页空白
_brk = doc.paragraphs[-1]
_brk.paragraph_format.space_before = Pt(0)
_brk.paragraph_format.space_after = Pt(0)
_brk.paragraph_format.line_spacing = Pt(1)
_brk_pPr = _brk._p.get_or_add_pPr()
_brk_rPr = OxmlElement("w:rPr")
for _tag in ("w:sz", "w:szCs"):
    _el = OxmlElement(_tag)
    _el.set(qn("w:val"), "2")
    _brk_rPr.append(_el)
_brk_sect = _brk_pPr.find(qn("w:sectPr"))
if _brk_sect is not None:
    _brk_sect.addprevious(_brk_rPr)
else:
    _brk_pPr.append(_brk_rPr)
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
body(
    "在 12 月 8 日课程布置期末大作业之后，本项目又按“把业务做得更复杂一些”的要求完成了一轮功能迭代（12 月 11 日）："
    "新增课程表与排课、花名册导出与导入、课程统计、学业画像与学业预警，重做了三个角色的工作台与整套界面视觉；"
    "12 月 18 日收尾阶段补齐了 Git 版本管理、可重复执行的接口冒烟脚本与 45 个新增单元测试，"
    "并按最新代码与本轮实拍截图重写了本说明书。"
)

h("1.2  开发目标", 2)
for item in [
    "业务完整：实现课程要求中的全部用例——专业、学生、课程、培养计划、选课、课程表与排课、成绩录入、课程统计、成绩花名册导入导出、成绩单、学业画像、用户与角色管理、数据看板与学业预警。",
    "架构清晰：按分层架构与依赖倒置组织代码，仓储接口与实现分离，业务规则集中在领域层与应用服务，可脱离数据库测试。",
    "技术落地：使用 SqlSugar 完成 O/R Mapping、JWT 完成认证授权、OpenXML 完成文档导出与读取、SignalR 完成实时通知。",
    "质量可控：领域规则、应用服务编排均有单元测试（117 个），接口层有可重复执行的冒烟脚本（40 项断言），前端通过 vue-tsc 类型检查与生产构建。",
    "工程规范：目录结构、启动方式、数据库脚本、README、设计规范与说明书齐备；使用 Git 分支配色管理（main 稳定、dev 集成、feat 开发），支持 VS Code 一键启动与命令行启动两种方式。",
    "文档一致：说明书中的测试数、页面数、表数、截图数与最新代码、实跑输出保持一致，截图全部为 1440×900 实拍，说明书由脚本生成以便复核。",
]:
    bullet(item)

h("1.3  与原示例系统的对比", 2)
body(
    "表 1-1 从工程结构、数据访问、业务建模、业务复杂度、文档能力、实时能力、测试、鉴权与版本管理九个维度"
    "对比了示例版本与最终版本，差异即为本次开发的主要工作量。"
)
table(
    ["对比维度", "示例版本（初版）", "最终版本（本次开发）"],
    [
        ["工程结构", "单工程 StudentScore.Api，Controllers/Services/Entities 混在一起", "Domain、Application、Infrastructure、Api 四工程，另有 2 个测试工程"],
        ["数据访问", "服务层直接持有 SqlSugarClient，SQL 与业务规则交织", "仓储接口在 Domain、实现在 Infrastructure，服务层只依赖接口；聚合查询用 SqlQueryAsync 读模型"],
        ["业务建模", "培养计划隐含在 Mark 表中，选课与计划无法区分", "新增 MajorCourse（培养计划）与 CourseSchedule（排课）两张表；Mark 只表示学生选课与成绩"],
        ["业务复杂度", "基础信息 + 培养计划 + 选课 + 成绩 + 看板", "增加周课表与排课、花名册导入导出、课程统计、学业画像、学业预警、角色化工作台、命令面板与 404 兜底页"],
        ["文档能力", "无", "OpenXML 导出成绩单 Word / Excel；导出花名册 xlsx 并读回导入，无需安装 Office"],
        ["实时能力", "无", "SignalR 按学号分组（student:{学号}）推送成绩发布事件，前端自动重连并弹窗提醒"],
        ["测试", "无自动化测试", "117 个单元测试（领域 54 + 应用 63）+ 40 项接口冒烟断言，全部通过"],
        ["鉴权", "JWT 登录", "JWT 登录 + 角色授权 + 停用拦截 + 修改密码 + SignalR 查询串令牌"],
        ["版本管理", "无", "Git 仓库：main 稳定 / dev 集成 / feat 分支开发，中文提交信息，发布打 v1.0 标签"],
    ],
    widths=[2.4, 5.4, 8.4],
    caption="示例版本与最终版本对比",
    size=10,
)

h("1.4  开发与运行环境", 2)
table(
    ["类别", "环境 / 版本", "说明"],
    [
        ["操作系统", "Windows 11 25H2", "开发与演示环境"],
        ["后端运行时", ".NET SDK 10.0（net10.0）", "ASP.NET Core WebAPI"],
        ["后端类库", "SqlSugarCore 5.1.4.222、DocumentFormat.OpenXml 3.5.1、System.IdentityModel.Tokens.Jwt 8.25.0、Microsoft.AspNetCore.Authentication.JwtBearer 10.0.12", "ORM、文档导出与读取、JWT"],
        ["数据库", "SQL Server LocalDB（(localdb)\\MSSQLLocalDB）", "可切换为完整 SQL Server 实例"],
        ["前端框架", "Vue 3.5、TypeScript 6.0、Vite 8.3、Element Plus 2.14、Pinia 4.0、ECharts 6.1、Vue Router 5.3、Axios 1.20、@microsoft/signalr 11.0", "开发端口固定 4000"],
        ["测试框架", "xUnit：Domain.Tests 54 例、Application.Tests 63 例（合计 117）", "另有 vue-tsc 类型检查、接口冒烟脚本"],
        ["脚本工具", "Python 3.12（python-docx，生成说明书）、Node.js 22（截图脚本）、sqlcmd", "脚本均放在 scripts 目录"],
        ["版本管理", "Git（仓库位于 最终开发 目录；分支 main / dev / feat/*）", "中文提交信息，提交按「类型: 内容」"],
        ["开发工具", "VS Code + C# 扩展、SQL Server Management Studio、命令行 dotnet / npm", "launch.json 支持一键启动"],
    ],
    widths=[2.2, 7.6, 5.6],
    caption="开发与运行环境",
    size=10,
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
        ["系统管理员", "admin", "维护专业、学生、课程与排课；维护培养计划；管理教师与管理员账号；查看学业画像、学业预警与各类统计", "除学生个人成绩单与选课操作外的全部管理功能"],
        ["教师", "4 位工号", "按课程录入与修改成绩；导出/导入成绩花名册；查看课程统计、全校课表与学业洞察", "只访问教学与成绩相关接口；演示系统中未绑定“任课教师”，可给任意课程录分（见 9.3）"],
        ["学生", "7 位学号", "选课与退选、查看本人课表、查看成绩单与学业画像、导出 Word/Excel、打印成绩单、接收成绩通知", "只能读取与操作自己的数据；访问他人画像或管理接口返回 403"],
    ],
    widths=[2.4, 2.6, 6.8, 3.6],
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
        ["基础信息管理", "专业管理（含专业学业指标）", "系统管理员", "basic/major · /api/major"],
        ["基础信息管理", "学生管理（账号联动、档案与学业画像）", "系统管理员", "basic/student · /api/student"],
        ["基础信息管理", "课程管理（含按课程排课）", "系统管理员", "basic/course · /api/course、/api/schedule/course/{id}"],
        ["人才培养", "培养计划维护", "系统管理员", "training/plan · /api/training-plan"],
        ["人才培养", "选课（选课 / 退选）", "学生", "training/selection · /api/course-selection"],
        ["人才培养", "课程表（周课表）", "学生 / 教师 / 管理员", "schedule · /api/schedule/timetable"],
        ["成绩管理", "录入与发布成绩", "教师 / 管理员", "score/entry · /api/mark/save"],
        ["成绩管理", "成绩花名册导出与导入", "教师 / 管理员", "score/entry · /api/mark/roster/*"],
        ["成绩管理", "单门课程成绩统计", "教师 / 管理员", "score/entry · /api/mark/course-stats"],
        ["成绩管理", "查看成绩单（含导出、打印）", "学生", "score/transcript · /api/mark/my-transcript"],
        ["成绩管理", "查看学业画像", "学生本人 / 管理员", "dashboard、basic/student · /api/student/me/profile、/api/student/{sno}/profile"],
        ["用户角色管理", "系统管理员管理", "系统管理员", "system/admin · /api/user/admin"],
        ["用户角色管理", "教师管理", "系统管理员", "system/teacher · /api/user/teacher"],
        ["数据看板", "角色化工作台、统计图表与学业预警", "全体登录用户（按角色呈现）", "dashboard · /api/dashboard"],
    ],
    widths=[2.4, 5.0, 2.8, 6.2],
    caption="业务用例与菜单对应关系",
    size=10,
)

h("2.3  功能需求", 2)
body(
    "将用例进一步细化为可验收的功能需求，编号规则为 FR-模块-序号，后续设计与测试章节均沿用该编号，"
    "以保证需求、实现、测试三者可追溯。"
)
table(
    ["编号", "功能名称", "需求描述", "验收要点"],
    [
        ["FR-BASE-01", "专业管理", "专业的新增、修改、删除与分页检索；删除前校验是否仍有学生", "编号 4 位且重复被拒绝；列表展示各专业平均分与及格率"],
        ["FR-BASE-02", "学生管理", "学生增删改查；新增学生时同步创建登录账号（默认密码 学号@123）并按培养计划自动建档", "删除学生级联删除账号与选课记录；可查看学生学业画像"],
        ["FR-BASE-03", "课程管理", "课程增删改查；课程号 8 位自动生成；按课程维护排课", "学分保留两位小数，学时为整数；已有选课记录的课程不可删除"],
        ["FR-TRAIN-01", "培养计划维护", "选择专业后列出该专业计划课程，并统计每门课已选修人数；可批量添加课程、移除课程、查看名单", "添加时为该专业全体学生补建选课记录（忽略已有记录）；移除时只删无成绩记录，遇到成绩则拒绝"],
        ["FR-TRAIN-02", "学生选课", "学生查看可选课程与自己已选课程，可加选与退选", "已有成绩的课程不允许退选；重复选课给出明确提示"],
        ["FR-TRAIN-03", "课程表与排课", "管理员按课程维护上课时间段（星期、起止节次、教室、周次），整体覆盖保存；学生看已选课程课表，教师与管理员看全校排课", "星期 1–7、节次 1–12、结束不早于开始、同天同开始节次不重复、单课不超过 12 段；重叠时段自动并排显示"],
        ["FR-SCORE-01", "成绩录入", "教师选择课程后按学生名单录入 0~100 分，支持批量保存", "学号须在名单内且不重复，分数非法时整批拒绝；保存成功后向有成绩的学生推送通知"],
        ["FR-SCORE-02", "成绩单查看", "学生查看专业排名、学分进度、分数段分布、平均分、平均绩点与逐门成绩", "绩点按 (成绩-50)/10 计算，低于 60 分为 0；未出分显示“—”"],
        ["FR-SCORE-03", "成绩单导出与打印", "导出 Word 与 Excel 两种格式，支持直接打印", "文件名含学号与姓名，表格含课程、学分、成绩、绩点；返回合法 OpenXML 文件"],
        ["FR-SCORE-04", "花名册导入导出", "按课程导出 xlsx 花名册（含未出分学生模板），填写后导入并逐行返回结果", "名单外学号、非整数、越界、重复均给出带行号的中文错误；只写入合法行并在事务内提交；错误明细最多 20 条"],
        ["FR-SCORE-05", "课程成绩统计", "按课程统计应录/已出分/未出分人数、平均分、及格率、最高最低分与五分段", "全未出分时各项为 0；平均分与及格率保留两位小数；仅统计指定课程"],
        ["FR-PROF-01", "学业画像与学业状态", "学生本人与管理员可查看学生画像：已出分/挂科门数、平均分与绩点、已获学分、同专业排名、学业状态、分数段与逐门课程", "并列共享名次；无成绩排名为 0 且状态为“关注”；学生查看他人返回 403"],
        ["FR-USER-01", "用户与角色管理", "教师、管理员账号增删改、重置密码、启用停用", "停用账号无法登录；删除学生时账号一并删除"],
        ["FR-DASH-01", "数据看板", "按角色展示统计指标、图表与洞察：总览、图表、优秀学生榜、学业预警、待录成绩、专业统计与学业结构", "及格率、平均分、最高最低分与数据库一致；学生只能看到本人数据"],
    ],
    widths=[2.3, 2.6, 6.0, 4.5],
    caption="功能需求清单",
    size=9.5,
)

h("2.4  非功能需求", 2)
for item in [
    "安全性：密码不以明文出现在响应中；令牌使用 HS256 签名并带过期时间；越权访问返回 401/403；停用账号无法登录；学生只能读取自己的成绩单、课表与画像。",
    "性能：列表分页返回（默认 10 条/页）；成绩单、培养计划人数、看板等聚合查询在数据库一次完成，避免 N+1；看板接口并行请求但单连接内顺序查询。",
    "可维护性：分层清晰，领域规则集中在 Domain，SQL 集中在 Infrastructure，修改某层不影响其他层；界面约定见 docs/设计规范.md。",
    "可移植性：连接串与 JWT 参数全部来自配置文件；数据库脚本可在 LocalDB 与完整 SQL Server 上执行。",
    "可验证性：core 规则有单元测试、接口有可重复执行的冒烟脚本、说明书由脚本生成，数字与截图可追溯到验证记录。",
    "兼容性：前端 dev 端口固定 4000，通过 Vite 代理访问 /api 与 /hubs，后端不处理跨域细节；界面兼容 1280×800 与 1920×1080。",
]:
    bullet(item)

# ---------------------------------------------------------------- 第 3 章

_chapter = 3
h("第 3 章  系统设计", 1)

h("3.1  总体架构", 2)
body(
    "系统采用前后端分离的 B/S 架构。浏览器端的 Vue 3 单页应用通过 HTTP 调用后端 REST 接口，"
    "通过 WebSocket 维持 SignalR 长连接；后端按领域驱动设计的分层思想拆为四层，"
    "层与层之间只允许上层依赖下层，且依赖方向朝内指向领域层。解决方案文件为 StudentScore.slnx，"
    "含 4 个源代码工程与 2 个测试工程。"
)
table(
    ["层次", "工程", "职责", "允许依赖"],
    [
        ["表现层", "StudentScore.Api", "控制器、统一响应体、异常中间件、JWT 配置、Hub、依赖注入装配", "Application、Infrastructure"],
        ["应用层", "StudentScore.Application", "用例编排、事务边界、DTO 转换、面向接口的抽象（当前用户、导出器、通知器等 7 个）", "Domain"],
        ["领域层", "StudentScore.Domain", "实体、领域规则（GPA、绩点、学业状态、编号）、聚合读模型、仓储接口、业务异常", "SqlSugarCore 仅用于实体特性映射（[SugarTable]/[SugarColumn]），不调用 ORM 客户端 API，也不引用 Web 框架"],
        ["基础设施层", "StudentScore.Infrastructure", "SqlSugar 仓储实现、工作单元、JWT 生成、OpenXML 导出与读取、SignalR 通知实现", "Application、Domain"],
    ],
    widths=[1.9, 3.4, 5.4, 4.7],
    caption="分层职责与依赖关系",
    size=9.5,
)
body(
    "依赖倒置是这套架构的关键：仓储接口 IStudentRepository、IMarkRepository 等定义在领域层，"
    "SqlSugar 实现放在基础设施层，应用服务只认接口；导出器、通知器、当前用户同理，均由 Program.cs 在宿主项目统一装配"
    "（8 个仓储实现、14 个应用服务均以 Scoped 注册）。"
)
body(
    "这里需要如实说明一处取舍：领域层的 9 个实体类仍保留了 SqlSugar 的 [SugarTable]/[SugarColumn] 特性映射，"
    "因此 StudentScore.Domain 的工程文件引用了 SqlSugarCore 5.1.4.222，这与“领域层不依赖任何框架”的理想状态有差距。"
    "不过领域层不引用 SqlSugarClient 等 ORM 客户端 API，领域规则（GpaCalculator、GradeRules、AcademicStanding、IdHelper）"
    "与 8 个仓储接口都不依赖 ORM，领域测试也完全不需要数据库；把实体特性改为 Fluent 映射的成本与收益已列入 9.3 的改进方向。"
)

h("3.2  领域模型", 2)
body(
    "领域层包含 9 个实体：Major（专业）、Student（学生）、Course（课程）、MajorCourse（培养计划）、"
    "CourseSchedule（课程时间表）、Mark（成绩 / 选课记录）、Users（用户）、Roles（角色）、UsersInRoles（用户角色）。"
    "聚合划分与业务不变量如表 3-2。"
)
table(
    ["聚合根", "包含实体", "业务不变量"],
    [
        ["Major", "MajorCourse", "专业编号 4 位且唯一；删除专业前不得残留学生"],
        ["Student", "Mark（作为选课记录的一部分）", "学号 7 位且唯一；学生必须属于某个专业；删除学生需同时清理账号与选课"],
        ["Course", "MajorCourse、CourseSchedule、Mark", "课程号 8 位且唯一；学分、学时必须为正；删除课程前不得有选课记录，且须先清空排课"],
        ["Mark", "—", "成绩在 [0,100]；未出分时成绩为 NULL，表示“已选课未录入”"],
        ["CourseSchedule", "—", "星期 1–7、节次 1–12 且结束节次不早于开始节次；同一天同一开始节次不可重复；单门课最多 12 段；教室与周次非空且不超过 20 字"],
    ],
    widths=[2.2, 4.2, 9.0],
    caption="聚合根与业务不变量",
    size=10,
)
body(
    "领域层还提供了三组纯逻辑类型：GradeRules 负责成绩合法性判断、及格判断与百分制到 5 分制绩点的换算；"
    "GpaCalculator 负责计算修读门数、已出分门数、总学分、已获学分、平均分（已出分课程算术平均）与平均绩点（学分加权）；"
    "AcademicStanding 负责学业状态判定——无成绩归“关注”，挂科 ≥3 门或均分 <60 为“高风险”，"
    "挂科 ≥1 门或均分 <75 为“关注”，均分 ≥90 且无挂科为“优秀”，其余为“良好”。"
    "三者不依赖数据库与 Web 框架，可以用最便宜的方式获得高覆盖率测试（合计 40 个用例）。"
)

h("3.3  数据库设计", 2)
body(
    "数据库名为 StudentDB，共 9 张表。表结构沿用示例系统的字段命名（与课程提供的 crebas.sql 保持一致），"
    "新增 MajorCourse 表显式表达培养计划，新增 CourseSchedule 表保存课程时间表；"
    "常用查询补充了非聚集索引与中文字段说明（扩展属性），排课表另有检查约束。"
)
table(
    ["表名", "说明", "主键", "主要字段", "关键索引 / 约束"],
    [
        ["Major", "专业", "MajorID", "MajorID、MajorName", "—"],
        ["Student", "学生", "Sno", "Sno、Name、Gender、Birthday、MajorID", "IX_Student_Name、IX_Student_Birthday、Major_Student_FK"],
        ["Course", "课程", "CourseID", "CourseID、CourseName、Hours、Credit", "IX_Course_CourseName"],
        ["MajorCourse", "培养计划", "MajorID+CourseID", "MajorID、CourseID", "IX_MajorCourse_Course；两个外键均级联删除"],
        ["Mark", "成绩 / 选课记录", "CourseID+Sno", "Sno、CourseID、Mark（NULL 表示未出分）", "IX_Mark_Mark、Student_Mark_FK、Course_Mark_FK"],
        ["CourseSchedule", "课程时间表", "ScheduleID（自增）", "CourseID、Weekday、StartSection、EndSection、Classroom、WeekRange", "CK 星期 1–7 与节次 1–12；FK_COURSESCHEDULE_COURSE（无级联）"],
        ["Users", "用户", "UserID（雪花）", "UserID、LoginName、Password、Name、IsAvailable", "IX_Users_LoginName（唯一）、IX_Users_Login"],
        ["Roles", "角色", "RoleID（雪花）", "RoleID、RoleName", "—"],
        ["UsersInRoles", "用户角色", "RoleID+UserID", "RoleID、UserID", "User_Role_FK、Role_User_FK；UserID 级联删除"],
    ],
    widths=[2.7, 2.0, 3.0, 3.9, 3.8],
    caption="数据表清单",
    size=8.5,
)

body(
    "外键约束方面，Mark 通过 Sno 关联 Student、通过 CourseID 关联 Course；Student 通过 MajorID 关联 Major；"
    "MajorCourse 的 MajorID 与 CourseID、UsersInRoles 的 UserID 设置级联删除，删除相应主表记录时关系行自动清理；"
    "Mark 与 Student 之间未设置级联，以便在服务层显式控制“先删成绩再删学生”的顺序，避免误删历史成绩；"
    "CourseSchedule 的 CourseID 外键不设级联，因此删除课程前必须先把该课排课清空（详见 4.9 与 6.2）。"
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
    "code = 0 表示成功，非 0 表示业务失败或系统异常，message 为可直接展示的中文提示；"
    "文件导出类接口直接返回二进制流。鉴权方式为 HTTP 头 Authorization: Bearer {token}，"
    "授权按控制器或动作上的 [Authorize(Roles = ...)] 标注控制。全部 54 个端点如表 3-5 所示"
    "（路径按控制器路由拼接，方法列含多个动词时表示共用同一路径）。"
)
table(
    ["模块", "方法", "路径", "权限", "说明"],
    [
        ["认证", "POST", "/api/auth/login", "匿名", "登录，返回令牌与用户信息"],
        ["认证", "GET", "/api/auth/profile", "登录用户", "当前用户信息与角色"],
        ["认证", "POST", "/api/auth/change-password", "登录用户", "修改密码，校验原密码"],
        ["专业", "GET", "/api/major/list", "登录用户", "分页检索（页码、页大小、关键字）"],
        ["专业", "GET", "/api/major/all", "登录用户", "全部专业（下拉、统计用）"],
        ["专业", "POST", "/api/major", "管理员", "新增专业，4 位编号自动生成"],
        ["专业", "PUT", "/api/major/{id}", "管理员", "修改专业名称"],
        ["专业", "DELETE", "/api/major/{id}", "管理员", "删除专业（仍有学生时拒绝）"],
        ["学生", "GET", "/api/student/list", "管理员", "分页检索，支持学号/姓名/专业/性别筛选"],
        ["学生", "GET", "/api/student/me", "学生", "本人基本信息"],
        ["学生", "GET", "/api/student/me/profile", "学生", "本人学业画像"],
        ["学生", "GET", "/api/student/{sno}", "管理员", "按学号查询学生"],
        ["学生", "GET", "/api/student/{sno}/profile", "管理员", "指定学生的学业画像"],
        ["学生", "POST", "/api/student", "管理员", "新增学生并创建账号、按计划建档"],
        ["学生", "PUT", "/api/student/{sno}", "管理员", "修改学生信息"],
        ["学生", "DELETE", "/api/student/{sno}", "管理员", "删除学生并清理账号与选课"],
        ["学生", "POST", "/api/student/{sno}/reset-password", "管理员", "重置密码为「学号@123」"],
        ["课程", "GET", "/api/course/list", "登录用户", "分页检索"],
        ["课程", "GET", "/api/course/all", "登录用户", "全部课程"],
        ["课程", "POST", "/api/course", "管理员", "新增课程，8 位编号自动生成"],
        ["课程", "PUT", "/api/course/{id}", "管理员", "修改课程"],
        ["课程", "DELETE", "/api/course/{id}", "管理员", "删除课程（已有选课记录时拒绝）"],
        ["培养计划", "GET", "/api/training-plan/courses", "管理员", "按专业列计划课程与选课人数"],
        ["培养计划", "POST", "/api/training-plan/add-course", "管理员", "批量加入课程并为专业学生建档"],
        ["培养计划", "DELETE", "/api/training-plan/course", "管理员", "移除课程（只删无成绩记录）"],
        ["培养计划", "GET", "/api/training-plan/students", "管理员", "某课程本专业学生名单与成绩"],
        ["选课", "GET", "/api/course-selection/my", "学生", "我的已选课程（含出分状态）"],
        ["选课", "GET", "/api/course-selection/available", "学生", "可选课程（计划内优先）"],
        ["选课", "POST", "/api/course-selection", "学生", "选课"],
        ["选课", "DELETE", "/api/course-selection/{courseId}", "学生", "退选（已出分拒绝）"],
        ["课程表", "GET", "/api/schedule/timetable", "登录用户", "周课表：学生本人 / 教师与管理员全校"],
        ["课程表", "GET", "/api/schedule/course/{courseId}", "教师、管理员", "读取某课程排课"],
        ["课程表", "PUT", "/api/schedule/course/{courseId}", "管理员", "整体覆盖保存某课程排课"],
        ["成绩", "GET", "/api/mark/courses", "教师、管理员", "课程列表与出分进度"],
        ["成绩", "GET", "/api/mark/students", "教师、管理员", "按 courseId 取课程名单与成绩"],
        ["成绩", "POST", "/api/mark/save", "教师、管理员", "批量保存成绩并推送通知"],
        ["成绩", "GET", "/api/mark/my-transcript", "学生", "成绩单与 GPA 汇总"],
        ["成绩", "GET", "/api/mark/my-transcript/export", "学生", "导出成绩单（format=docx|xlsx）"],
        ["成绩", "GET", "/api/mark/roster/export", "教师、管理员", "按 courseId 导出花名册 xlsx"],
        ["成绩", "POST", "/api/mark/roster/import", "教师、管理员", "按 courseId 导入 xlsx 花名册"],
        ["成绩", "GET", "/api/mark/course-stats", "教师、管理员", "按 courseId 返回单课成绩统计"],
        ["用户", "GET", "/api/user/teachers", "管理员", "教师账号列表"],
        ["用户", "GET", "/api/user/admins", "管理员", "管理员账号列表"],
        ["用户", "POST", "/api/user/teacher", "管理员", "新增教师账号"],
        ["用户", "PUT", "/api/user/teacher", "管理员", "修改教师账号"],
        ["用户", "POST", "/api/user/admin", "管理员", "新增管理员账号"],
        ["用户", "PUT", "/api/user/admin", "管理员", "修改管理员账号"],
        ["用户", "DELETE", "/api/user/{userId}", "管理员", "删除账号"],
        ["用户", "POST", "/api/user/{userId}/reset-password", "管理员", "重置账号密码"],
        ["用户", "POST", "/api/user/{userId}/toggle-available", "管理员", "启用 / 停用账号"],
        ["看板", "GET", "/api/dashboard/overview", "登录用户", "专业、课程、学生、教师、选课、已出分与平均分"],
        ["看板", "GET", "/api/dashboard/charts", "登录用户", "四组图表数据"],
        ["看板", "GET", "/api/dashboard/course-analysis", "登录用户", "各课程平均分、及格率、最高最低分（接口保留）"],
        ["看板", "GET", "/api/dashboard/insights", "教师、管理员", "优秀学生榜、学业预警、待录成绩、专业统计、学业结构"],
    ],
    widths=[1.7, 2.2, 5.4, 1.9, 4.4],
    caption="接口清单（共 54 个端点）",
    size=8.5,
)

h("3.5  关键设计决策", 2)
body(
    "设计过程中有八个判断直接影响后续实现，这里记录结论与理由，便于后续维护时理解取舍。"
)
table(
    ["决策", "选择", "理由"],
    [
        ["培养计划如何表达", "新增 MajorCourse 表", "示例把计划隐含在 Mark 表中，导致“计划内必修”与“自主选课”无法区分；显式关系表使计划维护、选课、成绩三者语义独立，并且可以统计“计划学生数”"],
        ["未出分如何存储", "Mark.Mark 允许 NULL", "NULL 表示“已选课未录入”，与 0 分（不及格）语义完全不同；成绩单据此区分“未出分”与“0 分”，已获学分也只统计及格课程"],
        ["批量建档的边界", "事务内先判重再插入", "培养计划为专业加入课程时，必须忽略已有记录（重复执行不报错、不重复），并把“插入计划行”与“为学生建档”放在同一事务，保证要么全成功要么全回滚"],
        ["分层与测试的平衡", "规则下沉到 Domain，应用层用接口 + 内存替身测试", "把 GPA、绩点、学业状态、编号等纯逻辑放在领域层，用普通单元测试覆盖；服务层的编排用内存仓储替身验证，不引入内存数据库"],
        ["实时通知的实现", "SignalR 服务端分组推送，仅学生入组", "成绩保存成功后按学号推送到 student:{学号} 组，只通知有成绩的学生本人；教师与管理员连接不入组，避免无关广播"],
        ["排课保存的粒度", "按课程“整体覆盖”保存", "课表编辑面对的是“一门课的全部时间段”这一整体；一次事务中先删后插，避免逐条增删造成中间态；再用去重与“单课 ≤12 段”限制兜底误操作"],
        ["花名册导入的容错", "逐行校验、只写合法行，错误明细上限 20 条", "一份名单常有几十行，一两行填错就整批退回的体验很差；逐行校验给出带行号的中文错误，合法行在事务中写入，既容错又不产生“写了一半”的中间状态"],
        ["领域层与 ORM 的关系", "实体保留 SqlSugar 特性映射，规则与接口不依赖 ORM（3B 口径）", "沿用示例的 [SugarTable]/[SugarColumn] 标记可少写一套映射配置，代价是 Domain 工程引用了 SqlSugarCore；这一取舍已如实写入 3.1，并把改为 Fluent 映射列入 9.3"],
    ],
    widths=[2.9, 3.6, 8.9],
    caption="关键设计决策",
    size=9.5,
)

# ---------------------------------------------------------------- 第 4 章

_chapter = 4
h("第 4 章  关键功能实现", 1)

h("4.1  登录认证与授权", 2)
body(
    "登录流程为：前端提交登录名与密码，后端按 LoginName 查询用户（失败统一返回“用户名或密码错误”，"
    "不区分哪个字段错误，避免账号枚举），校验 IsAvailable 与密码，查询角色后签发 JWT。"
    "令牌声明包含 uid、login、name、role、sno 五个自定义字段，有效期 8 小时，签名算法 HS256，密钥来自配置文件"
    "（启动时校验密钥长度不少于 32 位）。"
)
body(
    "授权分两层：控制器或方法上标注 [Authorize(Roles = \"系统管理员\")] 等特性控制接口访问（10 个控制器共 54 个端点，见 3.4）；"
    "前端路由守卫读取本地角色，决定菜单是否渲染、路由是否放行。"
    "此外，业务层会在读取“我的成绩单”“我的选课”“我的课表”“我的学业画像”时从令牌取学号，而不是接收前端传入的学号，"
    "从设计上消除了越权读取他人数据的可能；冒烟测试中用一个学生令牌访问管理员接口、一个管理员令牌访问学生成绩单，均返回 403，验证了这一点。"
)
body(
    "SignalR 连接的鉴权较特殊：WebSocket 握手无法携带自定义请求头，因此前端在 withUrl 时通过 "
    "accessTokenFactory 把令牌放到查询串，后端在 Program.cs 中注册 OnMessageReceived 事件，"
    "仅在请求路径以 /hubs 开头时从 query[\"access_token\"] 读取令牌并交给 JWT 处理器。"
)

h("4.2  培养计划维护", 2)
body(
    "培养计划维护是本系统与示例差异最大的功能，也是课程要求中描述最细的部分。页面顶部选择专业，"
    "下方表格列出该专业计划内课程及“已选修人数”；点击人数弹出该课程的学生名单与成绩；"
    "点击「添加课程」可多选课程批量加入；点击「移除」弹出确认框，说明后果并交由后端判定是否允许。"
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
    "有成绩的记录保留，避免误删历史成绩；若该课程已有成绩则抛出业务异常拒绝移除（界面在课程尚无选课学生时禁用「移除」按钮）。"
    "人数统计没有用 N+1 的子查询循环，而是在一次 SQL 中用相关子查询完成："
)
code_block(
    [
        "SELECT c.CourseID, c.CourseName, c.Hours, c.Credit,",
        "       ISNULL((",
        "           SELECT COUNT(1) FROM Mark k",
        "           INNER JOIN Student s ON s.Sno = k.Sno",
        "           WHERE k.CourseID = p.CourseID AND s.MajorID = p.MajorID",
        "       ), 0) AS StudentCount",
        "FROM MajorCourse p",
        "INNER JOIN Course c ON c.CourseID = p.CourseID",
        "WHERE p.MajorID = @majorId",
        "ORDER BY c.CourseID;",
    ],
    caption="培养计划列表与人数统计（一次查询完成）",
)

h("4.3  选课与退选", 2)
body(
    "选课页由两个接口支撑：available 返回“本专业计划内或可选且我尚未选”的课程，my 返回我已选的课程。"
    "选课写入一条 Mark 行（成绩 NULL），退选删除该行，但必须先判断成绩是否已录入：有成绩的课程不允许退选，"
    "否则会出现“成绩已发布却查不到课程”的数据不一致。"
)
body(
    "退选与培养计划移除课程存在一个语义差别：计划移除是管理员的批量行为，只删无成绩记录；"
    "退选是学生个人行为，若课程属于专业计划，退选后该生不再出现在该课程名单中，属于正常业务结果。"
    "接口联调时正是依据这一差异核对了返回的记录数，避免把业务正确的结果误判为缺陷。"
)
body(
    "另外，新增学生时 StudentService 会按所在专业的培养计划为其插入未出分的选课记录"
    "（MarkRepository.AddPlanForStudentAsync，同样是带 NOT EXISTS 的集合插入）。"
    "因此 2026001 这类新生首次登录时“我的选课”已经包含计划内课程：12 月 18 日的接口冒烟里，"
    "测试学生 2026998 创建后立即在“我的选课”中看到了刚加入计划的测试课程（断言 10a），再次选同一门课被拒绝（10b），"
    "退选（10c）之后又可以重新加选（10d）。"
)
body(
    "课表页的“学生视角”直接复用已选课程：学生退选某门课后，该课的排课时段随之从本人课表消失；教师与管理员的课表则是全校排课。"
)

h("4.4  成绩录入与发布", 2)
body(
    "教师进入录入页后选择课程，系统加载该课程全部学生与现有成绩，并在顶部汇总应录人数、已出分、未出分与平均分。"
    "保存时前端提交课程号与学生成绩数组，后端先做整体校验：学号不能重复提交、必须在课程名单内、"
    "有分数的必须在 0~100 之间；任何一条不合法则整批拒绝，避免出现“一半成功”的状态。"
    "校验通过后在事务中逐条更新（分数为 null 时回写为未出分），提交完成后调用 IScoreNotificationPublisher 推送通知："
    "只向本次填写了成绩的学生推送 scorePublished 事件，事件体包含 courseId、courseName、"
    "message（“课程「××」的成绩已发布，快去查看吧。”）与 publishedAt。"
)
body(
    "这里体现了应用层抽象的价值：应用服务只依赖 IScoreNotificationPublisher，"
    "接口层提供基于 SignalR 的实现（SignalRScoreNotifier）并注册进容器。若将来改为站内信或短信，只需替换实现。"
)
body(
    "录入页在 12 月 11 日之后还集成了课程统计卡（4.10）与花名册导入导出按钮（4.6）；"
    "成绩保存成功后，对应学生浏览器右上角弹出的“成绩发布”通知由 4.7 的 SignalR 链路送达。"
)

h("4.5  成绩单与 GPA 计算", 2)
body(
    "成绩单是学生侧的核心页面：顶部是“学籍概览”，给出专业排名、已获学分进度、不及格与已出分门数、分数段分布；"
    "中部是四项汇总（已修课程、已获学分、平均分、平均绩点）；下方“成绩明细”逐门列出学时、学分、成绩、绩点，可按成绩排序。"
    "计算口径集中在 GpaCalculator：平均分按已出分课程算术平均（保留两位小数），平均绩点按学分加权（保留两位小数），"
    "已获学分只统计及格课程，总学分统计全部修读课程；学业画像（4.11）复用同一口径，避免同一学生在不同页面看到两个版本的平均分。"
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

h("4.6  OpenXML 导出成绩单、花名册导出与导入", 2)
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
    "12 月 18 日冒烟记录中文档导出分别返回 2185 字节（docx）与 3200 字节（xlsx），脚本校验了 ZIP 头（PK）与 Content-Type，确认为有效 OpenXML 包。"
)
body(
    "12 月 11 日起新增花名册 xlsx 的导出与读取。导出列固定为学号、姓名、性别、专业、课程编号、课程名称、学分、成绩、绩点、状态"
    "（未出分 / 及格 / 不及格），全部选课学生都在表内，未出分者也占一行，教师可以直接在导出文件上填分再导回。"
    "读取器 OpenXmlMarkRosterReader 打开第一个工作表，在前 10 行内寻找同时含“学号”“成绩”的表头行，"
    "兼容共享字符串、内联字符串与数字单元格，不合法文件返回“上传的文件不是有效的 xlsx 文件。”"
)
body(
    "实测（冒烟断言 16a / 16b）：测试课程花名册导出 4251 字节；原样回传导入读到 31 行，更新 1 条（唯一已出分的测试学生 88 分）、"
    "跳过 30 条（成绩列空）、无错误，说明导出模板与导入读取首尾相接、可以闭环使用。"
)

h("4.7  SignalR 实时通知", 2)
body(
    "通知链路为：教师保存成绩（或花名册导入写入成绩）→ 应用服务调用 IScoreNotificationPublisher.PublishScoresAsync → "
    "SignalRScoreNotifier 通过 IHubContext 推送到以学号命名的分组 student:{学号} → "
    "该学生浏览器上的 SignalR 客户端收到 scorePublished 事件 → Element Plus 弹出“成绩发布”通知。"
)
body(
    "Hub 在 OnConnectedAsync 中先判断令牌里的角色：只有学生角色才会按学号加入分组，教师与管理员连接不入组，"
    "因此推送时只需按学号定位分组，服务端不需要维护“学号 → 连接集合”的映射表，也不会把成绩广播给无关的人。"
    "前端在 realtime/notification.ts 中管理连接：登录后建立连接、退出登录断开连接，并开启 withAutomaticReconnect，"
    "网络抖动时自动重连；连接失败只记录告警日志，不影响主流程。"
)
code_block(
    [
        "[Authorize]",
        "public sealed class NotificationHub : Hub",
        "{",
        "    public override async Task OnConnectedAsync()",
        "    {",
        "        var user = Context.User;",
        "",
        "        if (user?.FindFirst(\"role\")?.Value == RoleNames.Student)",
        "        {",
        "            var sno = user.FindFirst(\"sno\")?.Value;",
        "            if (!string.IsNullOrWhiteSpace(sno))",
        "            {",
        "                await Groups.AddToGroupAsync(",
        "                    Context.ConnectionId, StudentGroup(sno));",
        "            }",
        "        }",
        "",
        "        await base.OnConnectedAsync();",
        "    }",
        "",
        "    public static string StudentGroup(string sno) => $\"student:{sno}\";",
        "}",
    ],
    caption="按学号分组的通知 Hub（仅学生角色入组，组名 student:{学号}）",
)

h("4.8  数据看板与学业预警", 2)
body(
    "看板接口有四个：overview 返回 7 个统计字段（专业数、课程数、学生数、教师数、选课记录数、已出分数、平均分）；"
    "charts 返回四组图表数据（专业学生分布、课程选课人数、专业平均分、成绩分段分布：优秀 ≥90、良好 80–89、中等 70–79、及格 60–69、不及格 <60）；"
    "course-analysis 返回每门课程的平均分、及格率、最高分、最低分与已出分人数（接口保留在 /api/dashboard/course-analysis，当前界面未直接使用）；"
    "insights 仅教师与管理员可访问，返回优秀学生榜（已出分 ≥3 门、按均分降序取前 6，并列时按学号升序）、"
    "学业预警（有成绩且挂科 ≥1 门或均分 <60，按挂科数降序、均分升序取前 8，并附学业状态）、"
    "专业统计（以专业表为准、含无学生专业；及格率为已出分成绩中 ≥60 的占比）、待录成绩课程（未出分人数 >0，按未出分人数降序）"
    "与学业结构（优秀 / 良好 / 关注 / 高风险四档人数）。"
)
body(
    "前端按角色呈现三种工作台：学生看到“我的学业”——4 张指标卡（平均分、平均绩点、已获学分、专业排名）+"
    "“课程成绩”表（修读课程、学分、成绩、绩点、状态）+“学业档案”卡（专业、专业排名、挂科门数、学分进度与成绩分布条形图）；"
    "教师与管理员看到“成绩工作台 / 教务总览”——5 张指标卡（在册学生、开设课程、选课记录、全校平均分、待录成绩）+"
    "“专业学业概览”柱线图 + “成绩分布”环形图，向下滚动还有优秀学生榜、学业预警、待录成绩与学业结构等洞察面板。"
)
body(
    "图表用 ECharts 渲染并按容器尺寸自适应；风险与状态信息用松绿、黄铜、朱砂三色区分，同时写出文字标签，不单独依赖颜色传达含义。"
    "页头的数据更新时间与「重新载入」按钮让看板可以随时刷新到最新状态。"
)

h("4.9  课程表与排课", 2)
body(
    "课程表是本学期“把业务做得更复杂”时新增的功能。数据来自新表 CourseSchedule（见 3.3），"
    "由 database/03_course_schedule.sql 写入 13 个演示时段（7 门课，每门 1–2 段，1–16 周）。"
    "页面 TimetableView 以周一至周日 × 第 1–12 节的时间网格展示：左侧是节次与起始时间刻度（08:00 起），"
    "每门课以卡片显示课程名、教室与周次；同一天内时间重叠的课程会按“泳道”自动并排分栏（dayLayouts 计算），互不遮挡；"
    "当天列高亮并标注“今日”，右上角注明当前视角（学生视角·我的课程 / 教师视角·全校排课）。"
)
body("ScheduleService 提供三个用例，规则如下：")
bullet("取周课表：学生只取自己已选课程（学号取自令牌，缺失返回 403），教师与管理员取全部课程；结果按星期、开始节次排序。")
bullet("取单门课程排课：课程不存在返回 404。")
bullet(
    "保存排课（整体覆盖）：请求携带该课程的全部时间段，先校验——单门课不超过 12 段；星期 1–7；节次 1–12 且结束节次不早于开始节次；"
    "教室、周次非空且不超过 20 字；同一天同一开始节次不可重复。校验通过后在事务中先删后插，任一步异常则回滚。"
)
body(
    "权限与边界：课表查询所有登录角色可用；读取单课排课为教师与管理员；保存排课仅管理员（前端入口在「课程管理 → 排课」弹窗）。"
    "由于 CourseSchedule 对 Course 的外键未设置级联删除，删除课程前必须先把该课排课清空（PUT 提交空数组），"
    "12 月 18 日的冒烟脚本清理顺序正是“删除测试学生 → 清空排课 → 移除培养计划 → 删除课程 → 删除教师”。"
)
body(
    "该服务在 12 月 11 日上线时没有自动化测试，方案 2 为它补齐了 23 个单元测试（ScheduleServiceTests，见 5.2），"
    "覆盖角色分流、排序、各类校验、重复时段、段数上限与写库异常回滚。"
)

h("4.10  花名册导入导出与课程统计", 2)
body(
    "MarkRosterService 负责两件事：ExportAsync 导出指定课程花名册（课程不存在返回 404；按学号升序；"
    "每行含学号、姓名、性别、专业、成绩、绩点、状态，未出分者在“状态”列标“未出分”）；"
    "ImportAsync 从上传的 xlsx 批量导入成绩（课程不存在报错；先取课程名单，名单外的学号一律不写入）。"
)
body(
    "导入的逐行校验顺序为：整行空白忽略 → 成绩列为空则跳过（Skipped 加 1，不算错误）→ 学号为空 / 不在名单 / "
    "成绩列不是 0–100 的整数 / 超出 0–100 / 同学号重复出现（只保留第一条合法成绩），分别记一条带行号的中文错误。"
    "合法行在事务中写入并沿用 SignalR 通知；错误明细最多返回 20 条，超出部分汇总为“其余 N 条错误已省略。”；"
    "全部行都没有合法成绩时不开启事务、也不发通知。"
)
body(
    "CourseStatsService 提供单门课程统计：应录人数、已出分、未出分、平均分（两位小数）、及格率（已出分中 ≥60 的占比，两位小数）、"
    "最高分、最低分与五个分数段（90-100 / 80-89 / 70-79 / 60-69 / 不及格）；全部未出分时各项为 0，"
    "分数段口径由 ScoreBands 统一定义，课程统计、录入页与学业画像共用，避免同一分数在不同页面落到不同段。"
    "12 月 18 日为这两个服务分别补齐了 8 个与 7 个单元测试。"
)

h("4.11  学业画像与学业状态", 2)
body(
    "学业画像是 12 月 11 日新增的聚合视图（StudentProfileService）：学生通过 GET /api/student/me/profile 查看本人"
    "（令牌无学号返回 403），管理员通过 GET /api/student/{sno}/profile 查看任意学生（不存在返回 404）。"
    "画像包含三部分：学生基本信息；学业汇总（已出分门数、计划门数、挂科门数、平均分、平均绩点、总学分、已获学分、"
    "同专业排名 / 专业人数、学业状态及中文标签）；分数段分布与逐门课程（含是否培养计划内 InPlan、是否已出分 HasMark、是否及格 Passed）。"
)
body(
    "排名口径：在同专业“已出分”学生中，名次 = 平均分高于本人的人数 + 1，因此并列同分共享名次（例如两人并列第 2，下一名是第 4）；"
    "本人无成绩时排名为 0，学业状态归入“关注”。平均分与绩点直接复用 GpaCalculator，与成绩单同口径。"
)
body(
    "学业状态由领域纯函数 AcademicStanding.Evaluate 判定，判定顺序为：无成绩 → 关注；挂科 ≥3 门或均分 <60 → 高风险；"
    "挂科 ≥1 门或均分 <75 → 关注；均分 ≥90 且无挂科 → 优秀；其余 → 良好。该函数同时被看板洞察（学业预警、学业结构）复用，"
    "有 19 个单元测试覆盖各档边界；画像服务补齐了 7 个单元测试（含并列名次、无成绩、非学生 403、学生不存在 404 等）。"
)

h("4.12  前端工程化与交互", 2)
body(
    "前端以 Vite 8 为构建工具，TypeScript 6 严格检查（vue-tsc --noEmit -p tsconfig.app.json），"
    "代码按 api、router、stores、views、layout、realtime、utils、types、styles 划分；视图共 14 个 .vue 文件，"
    "路由为 12 个业务页面 + 1 个 404 兜底页。Axios 实例统一注入 baseURL(/api) 与令牌，响应拦截器处理 401"
    "（清空登录态并跳转登录，兼容 Blob 错误体解析）、403 与业务错误提示。"
)
body(
    "Pinia 的 user store 把令牌与用户信息持久化到 localStorage（键 student-score-token / student-score-user），刷新不丢登录态；"
    "路由守卫实现三段逻辑：未登录访问受保护页面跳转登录并记录 redirect；访问与角色不符的页面回首页；已登录访问登录页直接进首页。"
    "侧边栏不是写死的，而是由 menuGroups 按角色过滤后渲染（5 个分组共 11 个菜单项），新增页面只要配置 meta.roles 即可出现在对应角色的菜单里。"
)
body(
    "12 月 11 日的界面重构确立了“学籍档案 / 学术账簿”视觉体系（docs/设计规范.md）：纸色底、面板与 1px 发丝线，"
    "标题用衬线体、正文用系统无衬线，数字统一使用等宽数字，强调色只用松绿（主行动 / 成功）、黄铜（提醒）、朱砂（风险 / 不及格），"
    "不使用紫蓝渐变与无意义动画；列表页统一为“页头 + 指标卡 + 筛选条 + 面板表格 + 分页”的骨架，空数据、加载态、危险操作二次确认都有统一约定。"
)
body(
    "交互细节：顶栏“搜索功能与页面”或 Ctrl+K 呼出命令面板（输入筛选、↑↓ 选择、回车跳转、Esc 关闭）；"
    "成绩单支持 window.print() 直接打印；不存在的路由进入 404 兜底页（返回工作台 / 回到上一页）；"
    "实时通知模块在登录后建立 SignalR 连接（withAutomaticReconnect），退出登录时断开。"
    "12 月 18 日实跑 npm run type-check 退出码 0，npm run build 成功（7.47 s；主包 gzip 289.24 kB、Dashboard 分包 gzip 194.89 kB，"
    "构建提示部分分块超过 500 kB，属已知取舍）。"
)

# ---------------------------------------------------------------- 第 5 章

_chapter = 5
h("第 5 章  系统测试", 1)

h("5.1  测试策略", 2)
body(
    "测试按“测试金字塔”组织：底层是数量最多的领域单元测试，不依赖数据库与 HTTP；"
    "中层是应用服务测试，用内存仓储替身验证编排逻辑、事务边界与异常；顶层是接口冒烟测试，用真实数据库与 HTTP 请求验证端到端链路。"
    "再辅以两类检查：前端 vue-tsc 类型检查与 Vite 生产构建；说明书截图用脚本按 1440×900 实拍并逐张人工核对。"
    "这样既保证了规则的正确性，又控制了测试的维护成本。"
)

h("5.2  单元测试", 2)
body(
    "两个测试工程共 117 个用例（领域 54 + 应用 63），全部通过，0 失败 0 跳过；下方数字来自 2026-12-18 的实跑输出"
    "（dotnet test StudentScore.slnx，记录见 docs/验证记录/单元测试运行记录.txt）。用例分布如表 5-1。"
)
table(
    ["测试工程", "测试类", "用例数", "覆盖内容"],
    [
        ["Domain.Tests", "GpaCalculatorTests", "6", "无成绩、全缺考、部分及格、学分加权、四舍五入、空集合"],
        ["Domain.Tests", "GradeRulesTests", "15", "0 / 59 / 60 / 100 / 101 的合法性与绩点换算（Theory 多组数据）、及格判断"],
        ["Domain.Tests", "AcademicStandingTests", "19", "无成绩 → 关注；挂科 3 门或均分 <60 → 高风险；挂科 1 门或均分 <75 → 关注；≥90 且无挂科 → 优秀；其余 → 良好；中文标签"],
        ["Domain.Tests", "IdHelperTests", "14", "雪花 ID 唯一性、单调递增、JS 安全整数（2^53）边界"],
        ["Application.Tests", "AuthServiceTests", "9", "登录成功、密码错误、账号停用、无角色、角色解析、修改密码、原密码错误"],
        ["Application.Tests", "PageQueryTests", "9", "页码为 0 或负数、页大小缺省与上限、关键字去空格"],
        ["Application.Tests", "ScheduleServiceTests", "23", "按角色取课表与排序、学生无学号 403、单课排课 404、整体覆盖保存与事务提交、空数组清空、星期 / 节次 / 教室 / 周次校验、同天同节重复、超过 12 段上限、写库异常回滚"],
        ["Application.Tests", "MarkRosterServiceTests", "8", "混合导入逐行报错并只写合法行 + 通知、全空跳过不开事务不发通知、合法重复只保留第一条、超过 20 条错误截断汇总、课程不存在、写库异常回滚、导出排序与绩点 / 状态口径、导出 404"],
        ["Application.Tests", "CourseStatsServiceTests", "7", "均分 / 及格率 / 最高最低分 / 五分段、全未出分归零、满分、60 与 59 边界、四舍五入、只统计指定课程、课程不存在 404"],
        ["Application.Tests", "StudentProfileServiceTests", "7", "本人画像的 GPA / 排名 / 状态、并列共享名次、无成绩排名 0 且归“关注”、挂科统计与已获学分、非学生 403、学生不存在 404、管理员跨专业查看"],
        ["合计", "10 个测试类", "117", "全部通过（失败 0，跳过 0）"],
    ],
    widths=[3.1, 4.0, 1.4, 6.9],
    caption="单元测试分布",
    size=8.5,
)
body(
    "应用服务测试使用手写替身而不是 Mock 框架（backend/tests/StudentScore.Application.Tests/Fakes.cs）："
    "FakeUnitOfWork 记录 Begin / Commit / Rollback 的调用次数，InMemory 系列仓储用 List 保存数据并支持按需注入异常，"
    "FakeScoreNotificationPublisher 记录被通知的学号，FakeRosterReader 与 FakeRosterExporter 模拟 xlsx 读写。"
    "这样做的好处是断言直接面向行为（返回的 DTO、抛出的异常、事务是否回滚），而不是面向框架的调用次数，测试可读性更高。"
    "5.2 的 45 个新用例（课表 23、花名册 8、课程统计 7、学业画像 7）是 12 月 18 日为 12 月 11 日新增的四个服务补齐的。"
)

h("5.3  接口冒烟测试", 2)
body(
    "冒烟脚本 scripts/smoke_api.py 只依赖 Python 标准库，对运行中的后端按真实业务顺序发请求，"
    "共 19 组编号步骤、40 项断言，覆盖管理员、教师、学生三种令牌。脚本每次运行前清理同名残留测试数据，"
    "结束时（含异常退出）自动删除本次创建的测试教师 1098、测试学生 2026998 与测试课程，退出码 0 表示全部通过、1 表示有失败。"
    "表 5-2 是 12 月 18 日的实跑结果摘要（完整记录见 docs/验证记录/接口冒烟运行记录.txt）。"
)
table(
    ["步骤组", "验证内容", "关键断言与实测结果"],
    [
        ["01–02", "未登录访问受保护接口；三种角色登录", "401；管理员 admin、教师 1001、学生 2026001 分别返回角色「系统管理员 / 教师 / 学生」与学生学号"],
        ["03–05", "测试残留清理；看板基线；角色越权", "无同名残留；4 专业 / 7 课程 / 120 学生 / 626 条选课；学生调管理员接口 403、教师调排课保存 403、管理员调学生成绩单 403"],
        ["06–07", "新增教师 1098；新增测试课程", "默认密码「工号@123」可登录；课程号自动生成 8 位编号"],
        ["08–10", "培养计划加入测试课程；新增学生 2026998；选课与退选", "为专业 1001 全体学生建档（新增条数 = 学生数，列表人数 ≥30）；新生用「学号@123」登录；按计划自动建档（我的选课含测试课程，未出分、属计划内）；再选同一门课被拒；退选后重新加选成功"],
        ["11", "排课保存与课表", "管理员为测试课程排 2 个时段；结束节次早于开始节次被拒；学生课表与管理员（全校）课表均含这 2 个时段"],
        ["12", "成绩名单、保存与校验", "名单 31 人（专业 30 人 + 测试学生）；保存测试学生 88 分；101 分被拒；名单外学号 2026120 被拒"],
        ["13", "成绩单与 OpenXML 导出", "学生成绩单含 88 分且绩点非空；导出 docx 2185 字节、xlsx 3200 字节，均为有效 OpenXML 文件"],
        ["14–15", "课程统计；学业画像与越权", "已出分 1 人、均分 88、及格率 100、最高 / 最低 88、80–89 段 1 人；学生本人画像学号 2026998、已出分 1 门、均分 88；管理员可查指定学生画像；学生查他人画像 403"],
        ["16–17", "花名册导出与回传导入；已出分退选", "导出 4251 字节；回传导入读到 31 行、更新 1 条、跳过 30 条、无错误；已有成绩的课程退选被拒（「已录入成绩」）"],
        ["18–19", "清理与回归基线", "测试学生、课程、教师全部删除；看板回到 4 专业 / 7 课程 / 120 学生 / 626 条选课"],
    ],
    widths=[1.5, 4.0, 10.0],
    caption="接口冒烟验证摘要与实测结果（40 项断言全部通过）",
    size=9.5,
)
body(
    "该脚本首次运行时曾出现 35/40 失败（见 5.4 第 7 条），暴露的是脚本自身的三个假设错误而不是后端缺陷；"
    "修正后连续运行两次均为 40/40、退出码 0（耗时 0.4 s 与 0.2 s），且演示数据未被改动。"
    "另外，实时通知链路在 12 月 8 日的联调中单独验证过：一个 Node 脚本用学生令牌连接 Hub，教师保存成绩后学生端在 1 秒内收到 scorePublished 事件"
    "（记录见 README 测试节）；12 月 18 日未重复该手工联调，冒烟脚本覆盖的是保存成绩与花名册导入的接口行为。"
)

h("5.4  缺陷与修复记录", 2)
body(
    "开发过程中出现过若干问题，按出现顺序记录现象、原因与修复方式，作为工程经验沉淀；"
    "其中第 7–10 条是 12 月 18 日收尾阶段实际发生的。"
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
        ["7", "冒烟脚本首跑 35/40 失败（10a、12d、16b 等断言不成立）", "三条脚本假设与代码不符：新生在培养计划内会自动建档，再 POST 选课必然报“该课程已选修”；2026001 本就在课程名单内，且被脚本写了 70 分污染数据；花名册回传读到 31 行而不是 30 行", "10a 改为断言“我的选课含测试课程（未出分、属计划内）”；名单外学号改用 2026120；16b 期望 totalRows=31、updated=1、skipped=30；通过接口把 2026001 该课成绩改回 null 并清理计划与课程后重跑，两次 40/40"],
        ["8", "新增应用测试首次构建报 CS0535：InMemoryMarkRepository 未实现 IMarkRepository.DeleteByStudentAsync", "内存替身漏实现了接口成员", "补齐 DeleteByStudentAsync 后 dotnet test 全绿（Domain 54 + Application 63 = 117）"],
        ["9", "12 月 11 日留下的 v2 截图实测全部为 500×320 的页面左上角裁切（11 张，且缺 06 与专业目录、课程管理、课程表）", "截图时视口或裁切参数设置错误，只看文件名无法发现", "改写 scripts/capture_screenshots.mjs，用本机 Chrome + playwright-core 以 1440×900 无头重拍 17 张（v3），并逐张人工核对内容"],
        ["10", "文档与代码数字不一致：README 写 72 个测试（54+18），旧说明书仍写 53 个，实跑为 117 个（54+63）；说明书的接口表与新功能也停在 12 月 8 日", "文档数字靠手写维护，没有统一来源", "以 dotnet test 实跑输出生成 docs/验证记录/单元测试运行记录.txt；README 更新为 117；说明书由 scripts/gen_manual.py 重新生成，数字统一"],
    ],
    widths=[1.0, 4.0, 5.2, 5.2],
    caption="主要缺陷与修复记录",
    size=9,
)

h("5.5  测试结论", 2)
for item in [
    "领域规则与应用服务共 117 个单元测试全部通过（领域 54 + 应用 63，失败 0、跳过 0），12 月 18 日实跑记录已归档。",
    "接口冒烟 40 项断言两轮均通过，覆盖三种角色、401/403 越权、排课与课表、成绩保存与校验、成绩单导出、学业画像、课程统计、花名册导出导入与清理回基线。",
    "前端 vue-tsc --noEmit 类型检查通过（退出码 0），npm run build 生产构建成功（Vite 7.47 s）；构建提示部分分块超过 500 kB，属已知取舍。",
    "数据库脚本 01 / 02 / 03 可在空库上顺序执行；基线数据为 9 张表、4 个专业、7 门课程、120 名学生、626 条选课记录（428 条已出分）、13 条排课。",
    "说明书引用的 17 张截图全部为 12 月 18 日以 1440×900 实拍的页面全貌（docs/screenshots/v3）。",
]:
    bullet(item)

# ---------------------------------------------------------------- 第 6 章

_chapter = 6
h("第 6 章  部署与运行", 1)

h("6.1  环境准备", 2)
body(
    "本机需要安装 .NET SDK 10.0、Node.js 20 及以上、SQL Server 2016 及以上（或 LocalDB）以及 sqlcmd 命令行工具。"
    "编辑器推荐 VS Code，并安装 C#、Vue - Official、ESLint 扩展，项目已提供推荐扩展列表。"
    "只有再次生成说明书或截图时才需要 Python 3.12（含 python-docx）与 Node 脚本依赖 playwright-core（仅驱动本机已安装的 Chrome/Edge，不下载浏览器）。"
)

h("6.2  初始化数据库", 2)
body(
    "数据库脚本位于 database 目录：01 脚本负责建库建表（9 张表）、索引、外键与字段说明，02 脚本写入演示数据（4 专业 / 7 课程 / 120 学生 / 626 条选课），"
    "03 脚本创建课程时间表 CourseSchedule 并写入 13 条演示排课。三条命令按顺序执行完毕后，StudentDB 中应有 9 张表、"
    "120 名学生、7 门课程、626 条选课记录（其中 428 条已出分）与 13 条排课记录。"
)
code_block(
    [
        "sqlcmd -S \"(localdb)\\MSSQLLocalDB\" -E -C -f 65001 -b -i database/01_create_database.sql",
        "sqlcmd -S \"(localdb)\\MSSQLLocalDB\" -E -C -f 65001 -b -i database/02_init_data.sql",
        "sqlcmd -S \"(localdb)\\MSSQLLocalDB\" -E -C -f 65001 -b -i database/03_course_schedule.sql",
    ],
    caption="初始化数据库（三条命令）",
)
body(
    "如果使用完整版 SQL Server，把实例名换成自己的实例（例如 -S .），并同步修改 appsettings.json 中的 "
    "ConnectionStrings:Default。脚本中使用了 GO 批处理分隔符与中文扩展属性，建议在 sqlcmd 或 SSMS 中执行；"
    "03 脚本可重复执行（先清空再写入演示排课）。注意 CourseSchedule 对 Course 的外键未设级联删除："
    "若要通过界面或接口删除某门已排课的课程，需先在「课程管理 → 排课」清空该课时间段。"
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
    "项目根目录下的 .vscode 提供了 launch.json 与 tasks.json：tasks.json 定义后端构建（build-backend）、前端开发服务（dev-frontend）、"
    "单元测试（test-backend）与数据库初始化（init-database，依次执行 01 / 02 / 03 三条 sqlcmd 命令）四个任务；"
    "launch.json 定义“后端 API（.NET）”“前端 Vite（Chrome）”两个调试配置，并用 compound 组合为“一键启动：后端 + 前端”，"
    "按 F5 即可同时拉起前后端，后端就绪后自动打开浏览器。"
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
        ["教师", "1001 / 1002 / 1003", "工号@123（如 1001@123）", "录入任意课程成绩、管理花名册与统计"],
        ["学生", "2026001 起共 120 人", "学号@123", "选课、课表、成绩单、导出、打印、接收通知"],
    ],
    widths=[2.6, 4.2, 4.4, 4.8],
    caption="演示账号",
)

h("6.6  辅助脚本", 2)
body("scripts 目录下的脚本都已入库，可按需重新运行以复核交付物：")
table(
    ["脚本", "作用", "运行方式 / 前提"],
    [
        ["smoke_api.py", "接口冒烟：19 组步骤、40 项断言，自动清理测试数据，可重复执行", "python scripts/smoke_api.py（先启动后端；已初始化 01–03 脚本）"],
        ["capture_screenshots.mjs", "以 1440×900 视口登录三种角色并截取 17 张界面图到 docs/screenshots/v3", "node scripts/capture_screenshots.mjs（先启动前后端，并安装 playwright-core）"],
        ["gen_manual.py", "生成本说明书 docs/软件说明书.docx（再用 Word 导出 PDF）", "py -3.12 scripts/gen_manual.py（需 python-docx）"],
        ["gen_init_data.py", "生成演示数据脚本 database/02_init_data.sql", "py -3.12 scripts/gen_init_data.py"],
    ],
    widths=[2.9, 6.4, 6.1],
    caption="辅助脚本一览",
    size=9.5,
)

# ---------------------------------------------------------------- 第 7 章

_chapter = 7
h("第 7 章  系统界面展示", 1)
body(
    "本章按角色与业务顺序展示 17 张运行截图（图 7-1 至图 7-17），全部为 2026-12-18 用 scripts/capture_screenshots.mjs 驱动本机 Chrome、"
    "以 1440×900 视口在真实运行的前后端上实拍，数据来自 01–03 号脚本写入的演示数据与演示账号（admin、教师 1001、学生 2026001），"
    "未修改任何业务数据。每张图下方按“是什么—能干什么—怎么操作”三个问题给出说明。"
)

h("7.1  登录页", 2)
picture("00-登录页.png", "登录页：左侧品牌区与成绩单样式示意，右侧账号密码表单与演示账号快捷入口")
ui_desc(
    "系统登录页。左侧为“学籍档案 / 学生成绩管理系统”品牌区与成绩单样式示意，右侧为登录账号、密码表单与三张演示账号卡片。",
    "按账号自动识别角色（管理员 admin、教师工号、学生学号）并进入对应工作台；点击演示账号卡片可直接填入对应账号与密码。",
    "输入登录账号与密码（或点“演示账号”卡片），点击「登录系统」；未登录访问其他页面会被路由守卫重定向回登录页。",
)

h("7.2  学生视角", 2)
picture("01-学生工作台.png", "学生工作台（我的学业）：指标卡、课程成绩表与学业档案卡")
ui_desc(
    "学生登录后的“我的学业”首页。",
    "页头显示姓名与数据更新时间；四张指标卡给出平均分、平均绩点、已获学分（含计划学分）与专业排名；左侧“课程成绩”列出修读课程、学分、成绩、绩点与状态（通过 / 不及格 / 未出分），右侧“学业档案”给出专业、专业排名、挂科门数、学分进度与成绩分布。",
    "点「我的成绩单」或左侧“我的成绩单”查看完整成绩单；点「选课中心」或「选课记录」进入选课；点「重新载入」刷新数据。",
)
picture("02-学生成绩单.png", "学生成绩单：学籍概览、四项汇总与成绩明细，支持导出 Word / Excel 与打印")
ui_desc(
    "学生本人的成绩单页面。",
    "顶部“学籍概览”给出专业排名、学业状态、已获学分 / 总学分进度、不及格与已出分门数、分数段分布；中部四项汇总为已修课程、已获学分、平均分、平均绩点；下方“成绩明细”逐门列出学时、学分、成绩、绩点，并按分数画出刻尺。",
    "右上角「导出 Word」「导出 Excel」下载存档，「打印成绩单」调用浏览器打印；点击表头「成绩」可按分数排序；「重新加载」刷新。",
)
picture("03-学生选课中心.png", "学生选课中心：左侧已选课程（可退选），右侧可选课程（计划内优先）")
ui_desc(
    "学生选课与退选页面。",
    "顶部四张卡显示已选门数、已选学分、计划内已选与已出分门数；左侧“已选课程”显示每门课的出分状态，未出分课程可退选，已出分课程退选按钮禁用并注“已出分，不可退选”；右侧“可选课程”优先列出培养计划内的课程。",
    "在可选课程行点「选课」（或双击该行）并在确认框确认；在已选课程行点「退选」并确认；「刷新列表」重新加载。",
)
picture("04-学生课程表.png", "学生课程表：按已选课程汇总的周课表，重叠时段自动并排，今日列高亮")
ui_desc(
    "按学生已选课程汇总的周课表（学生视角·我的课程）。",
    "顶部三张卡显示课程门数、上课时段数与周课时；下方是周一至周日 × 第 1–12 节的时间网格，每格显示课程名、教室与周次，同一天重叠的时段自动并排分栏，当天列高亮并标“今日”。",
    "点击左侧菜单「课程表」即自动加载；加选或退选课程后课表随之更新；点「刷新」重新读取。",
)

h("7.3  教师视角", 2)
picture("05-教师工作台.png", "教师工作台（成绩工作台）：五张指标卡、专业学业概览与成绩分布")
ui_desc(
    "教师登录后的“成绩工作台”首页。",
    "五张指标卡显示在册学生、开设课程、选课记录、全校平均分与待录成绩；“专业学业概览”用柱线图对比各专业的平均分与及格率，“成绩分布”环形图给出全校平均分与优秀 / 良好 / 中等 / 及格 / 不及格五档占比；向下滚动还可见优秀学生榜、学业预警、待录成绩与学业结构等面板。",
    "点「录入成绩」或左侧“成绩录入”进入录入页；左侧「课程表」查看全校课表；点「重新载入」刷新数据。",
)
picture("06-教师成绩录入.png", "教师成绩录入：课程选择、出分进度、课程统计、批量录入与花名册导入导出")
ui_desc(
    "教师按课程录入、发布成绩并查看统计的页面。",
    "选择课程后，顶部显示应录人数、已出分、未出分与平均分；工具条可按「全部 / 未出分 / 已出分 / 不及格」筛选；“课程统计”卡给出平均分、及格率、最高分、最低分、已出分人数与五个分数段；下方名单逐行录入 0–100 分并整批保存，保存后通过 SignalR 通知有成绩的学生；还提供「导出花名册」与「导入成绩」。",
    "在下拉框选择课程 → 在“成绩”列输入分数（留空表示未出分）→ 点「保存成绩」并确认；误改可点「重置修改」恢复为已保存的值；点「导出花名册」下载 xlsx，点「导入成绩」选择填好的 xlsx 上传后查看导入结果（读取行数、更新条数、跳过条数与错误明细）。",
)
picture("07-教师课程表.png", "教师课程表（全校排课）：周一至周日 × 1–12 节，7 门课 13 个时段")
ui_desc(
    "教师视角的周课表（教师视角·全校排课）。",
    "汇总全校 7 门课程的 13 个上课时段（26 周课时）；网格展示每门课的课程名、教室与周次，重叠时段自动并排，今日列高亮。",
    "点击左侧「课程表」查看，点「刷新」重新读取；排课由管理员在「课程管理 → 排课」中维护，页面右上角标注当前视角。",
)

h("7.4  管理员视角", 2)
picture("08-管理员工作台.png", "管理员工作台（教务总览）：全校指标卡、专业学业概览与成绩分布")
ui_desc(
    "管理员登录后的“教务总览”首页。",
    "五张指标卡显示在册学生、开设课程、选课记录、全校平均分与待录成绩；“专业学业概览”与“成绩分布”给出各专业均值与全校成绩结构；向下滚动还有优秀学生榜、学业预警、待录成绩与学业结构（按学业状态划分）等洞察面板。",
    "用页头「录入成绩」「学生档案」快捷进入常用页面；左侧菜单分为工作台、基础数据、培养与选课、成绩管理、系统五组；点「重新载入」刷新。",
)
picture("09-学生档案管理.png", "学生档案管理：指标卡、筛选条与学生名册（档案、编辑、重置密码、删除）")
ui_desc(
    "管理员维护学生名册的页面。",
    "顶部四张卡为在册学生（120）、专业覆盖（4）、累计选课（626）、已出分成绩（428）；可按学号或姓名、专业、性别筛选；表格列出版号、姓名、性别、出生日期、专业、账号状态与成绩门数，行内可查看「档案」（学籍与学业画像）、「编辑」、「重置密码」、「删除」，「新建学生档案」新增学生并同步开通登录账号。",
    "输入关键字后点「查询」或按回车；「重置」清空筛选；行内操作按需点击，删除与重置密码均有二次确认。",
)
picture("10-专业目录.png", "专业目录：专业档案与各专业在册规模、平均分、及格率")
ui_desc(
    "维护学院专业目录并查看各专业学业指标的页面。",
    "顶部五张卡为专业总数（4）、在册学生（120）、平均规模（30.0 人 / 专业）、全校平均分（70.8）与平均及格率（66.5%）；表格列出专业编号、名称、在册规模与占比、平均分、及格率与出分成绩占比，行内可「编辑」「删除」；「新建专业」自动生成 4 位编号。",
    "在搜索框输入专业编号或名称后点「查询」；点「新建专业」填写名称提交；删除前二次确认，仍有学生的专业会被拒绝。",
)
picture("11-课程管理.png", "课程管理：课程目录、学分学时汇总与行内“排课”入口")
ui_desc(
    "维护课程目录与排课的页面。",
    "顶部四张卡为课程总数（7）、总学分（28）、总学时（448）、最高学分（5）；表格列出课程编号、名称、学时、学分，行内提供「排课」「编辑」「删除」；「新建课程」自动生成 8 位课程编号，学分保留两位小数。",
    "点行内「排课」在弹窗中维护该课程的上课时间段（星期、起止节次、教室、周次，可用「添加时间段」增加多行），保存即整体覆盖该课排课；已有选课记录的课程不允许删除。",
)
picture("12-培养计划.png", "培养计划：按专业列计划课程、选课人数，支持添加课程、查看名单与移除")
ui_desc(
    "按专业配置培养计划课程的页面。",
    "顶部四张卡为计划课程（7）、计划学分（28）、计划学时（448）、选课人次（160）；选择专业后列出计划内课程的学时、学分与选修人数；「添加课程」可多选课程批量加入并为该专业全体学生补建选课记录；行内「名单」弹出该课程本专业的学生与成绩（可继续点「档案」看画像），「移除」移除计划课程（没有选课学生时禁用，已有成绩时后端拒绝）。",
    "左上角下拉选择专业（或输入课程编号 / 名称）后点「查询」；点「添加课程」勾选课程确认；点「名单」查看学生，点「移除」并在确认框确认。",
)
picture("13-教师账号管理.png", "教师账号管理：账号统计、搜索与新增 / 编辑 / 重置密码 / 停用 / 删除")
ui_desc(
    "管理员维护教师登录账号的页面。",
    "顶部三张卡为账号总数（3）、正常账号（3）、已停用（0）；表格列出工号、姓名、角色、账号状态，行内可「编辑」「重置密码」「停用 / 启用」「删除」；「新增教师」按 4 位工号创建账号，初始密码默认「工号@123」。",
    "在搜索框输入姓名或登录名过滤；点「新增教师」填写工号、姓名与初始密码；停用后该账号无法登录但不删除历史数据。",
)
picture("14-管理员账号管理.png", "管理员账号管理：管理员列表与新增 / 编辑 / 重置密码 / 停用 / 删除")
ui_desc(
    "管理员账号管理页面（与教师账号页共用同一组件，按角色区分字段与提示）。",
    "列出管理员账号的登录名、姓名、角色与账号状态，支持「新增管理员」、编辑、重置密码、停用与删除。",
    "点「新增管理员」填写登录名、姓名与初始密码；行内「停用」切换账号是否可登录；「删除」前二次确认。",
)

h("7.5  公共交互与异常兜底", 2)
picture("15-命令面板.png", "命令面板（Ctrl+K）：按名称筛选当前角色可访问的页面并回车跳转")
ui_desc(
    "任意页面按 Ctrl+K（或点击顶栏“搜索功能与页面”）呼出的全局页面搜索浮层。",
    "按名称模糊筛选当前角色可访问的页面，右侧显示所属分组（如“基础数据”“培养与选课”），回车即可跳转，免去在侧边栏里逐级寻找。",
    "按 Ctrl+K 打开，输入关键字后按 ↑↓ 选择、回车跳转，按 Esc 关闭。",
)
picture("16-页面不存在.png", "404 兜底页：访问未定义路由时提示并提供“返回工作台 / 回到上一页”")
ui_desc(
    "访问未定义路由时的 404 兜底页面。",
    "提示“这份档案不存在”，说明页面可能已被移动、归档或从未建立，并提供两个出口。",
    "点「返回工作台」回到 /dashboard，或点「回到上一页」返回浏览器上一页。",
)

# ---------------------------------------------------------------- 第 8 章

_chapter = 8
h("第 8 章  AI 协作开发过程", 1)

h("8.1  协作模式与工作纪律", 2)
body(
    "本项目的开发过程遵循“人定目标与验收、AI 承担实现与验证”的分工。人负责确认业务规则、"
    "决定技术取舍、检查界面与数据的正确性；AI 负责读代码、改代码、跑命令、看日志、写文档，"
    "并在每一步用真实命令验证结果，而不是只声明完成。"
)
body(
    "12 月 18 日的收尾阶段采用四步工作法：第 0 步“先读再动”——AI 只读不改，通读 README、设计规范、说明书生成脚本、"
    "后端四个工程、测试、前端视图、三个 SQL 脚本与 Git 记录，先交一张“要求 / 知识点 | 现状 | 判定 | 证据”的差距清单表和最多 3 个改动方案；"
    "第 1 步由人确认方案后按“工程底座 → 新增业务单元测试 → 说明书按代码实际口径修正”的顺序实施，"
    "每步都先读目标文件、改完立刻跑 dotnet build / dotnet test / vue-tsc / 冒烟脚本；"
    "第 2 步按最新代码重写说明书并同步重拍截图、导出 PDF；第 3 步交付自检——列文件清单、列“作业要求 → 证据”对照表、"
    "报告实际跑过的命令与结果。每一步改动都按 Git 规范提交（main 放稳定版、dev 整合、任务走 feat 分支、提交信息用「类型: 内容」）。"
)
body(
    "贯穿全过程的纪律有两条最关键：一是“一切以实际命令输出为准”——没跑过的测试、没截到的图不许写进说明书；"
    "二是“未要求改动的文件不动、改前先读目标文件”——避免 AI 顺手重构带来的意外改动。"
)

h("8.2  开发过程：阶段、输入输出与问题解决", 2)
body(
    "表 8-1 按时间顺序列出系统从示例工程一步步走到最终版本的 11 个阶段，每阶段写明输入、输出（做了什么）以及遇到的问题与解决办法；"
    "关键取舍的结论与理由已在 3.5 汇总，这里只在与阶段直接相关处点出。"
)
table(
    ["阶段", "输入", "输出（做了什么）", "遇到的问题与解决"],
    [
        ["① 需求分析与读示例", "老师第 8 课的作业原话、课程 9 周知识点、示例工程 StudentScore.Api 与 crebas.sql", "表 2-1~2-3 的角色、用例、FR 清单；确定“基础信息—人才培养—成绩—用户—看板”五条主线", "示例把实体直接当接口模型、服务直连 SqlSugar，规则无法脱离数据库测试 → 决定拆四工程、规则下沉 Domain；培养计划隐含在 Mark 中 → 新增 MajorCourse 表"],
        ["② 数据库设计", "示例 7 张表；编号规则（专业 4 位、课程 8 位、学号 7 位、雪花主键）", "01_create_database.sql（表、索引、外键、扩展属性）、02_init_data.sql（4 专业 / 7 课程 / 120 学生 / 626 选课）、scripts/gen_init_data.py", "sqlcmd 导入 UTF-8 中文脚本乱码 → 统一加 -f 65001 并使用 N'' 字符串；外键级联的范围逐表确认，Mark 与 Student 之间不设级联以保留服务层控制"],
        ["③ 后端分层与领域规则", "需求清单与 FR 编号", "Domain（9 实体、GradeRules / GpaCalculator / AcademicStanding / IdHelper、8 个仓储接口）、Application（DTO、14 个服务、7 个抽象）、Infrastructure（SqlSugar 仓储、工作单元、JWT、OpenXML、SignalR 通知）、Api（10 个控制器、统一响应、异常中间件、DI 装配）", "雪花 ID（long）直出接口在前端被四舍五入 → IdCamelCaseNamingPolicy 把 long 序列化为字符串，并用单元测试锁定 2^53 边界"],
        ["④ 接口与前端实现", "统一响应体 { code, message, data }、菜单与界面模式约定", "54 个 REST 端点；Vue 3 单页应用：登录、工作台、基础数据、培养与选课、成绩、系统五组页面，路由守卫与按角色菜单", "vue-tsc 报 TS2339（图标组件未显式导入）→ 各视图显式 import；dotnet build 报 MSB3021（dll 被占用）→ 结束残留 dotnet run 进程后重建"],
        ["⑤ 实时通知与文档导出", "第 4 课 SignalR 分组推送、第 3 课 OpenXML“先样式后内容”", "NotificationHub + SignalRScoreNotifier（按 student:{学号} 分组）；OpenXmlTranscriptExporter 生成成绩单 Word / Excel；前端通知模块自动重连", "SignalR WebSocket 握手返回 401（无法带 Authorization 头）→ 查询串 access_token + OnMessageReceived；联调中计划移除返回 29 条与预期 30 不符 → 查明是此前学生已退选，修正断言"],
        ["⑥ 第一轮测试与文档（12-08）", "业务代码", "2 个测试工程 72 个单元测试（Domain 54 + Application 18）；README；gen_manual.py 与首版说明书（9 章、18 表、9 图）", "当时未发现：文档数字靠手写，埋下 72 / 53 / 117 三处不一致；截图脚本只截到视口一角（后查实为 500×320 裁切）"],
        ["⑦ 业务迭代（12-11）：把业务做得更复杂", "作业要求“把业务做得更复杂一些”", "课程表与排课（CourseSchedule 表、03 脚本 13 条排课、ScheduleController、TimetableView）；花名册 xlsx 导出与导入；单课成绩统计；学业画像与学业预警；三角色工作台；Ctrl+K 命令面板；404 兜底页；统一界面视觉与 docs/设计规范.md", "新功能没有配套测试（应用层仍只有 18 例）、说明书未同步；CourseSchedule 外键未级联，删课前必须清排课 → 约定清理顺序并写进冒烟脚本；截取的 v2 截图实为裁切图，当时未察觉"],
        ["⑧ 工程底座补齐（12-18，方案 1）", "第 0 步差距清单与方案 1", "最终开发 目录 git init -b main，基线提交 7f1d035；新建 .gitignore、切出 dev 与 feat/eng-baseline；README 修正（scripts 清单、快速开始三条命令、9 张表、去除不实的 Swagger 说法、补冒烟脚本用法）；tasks.json 的 init-database 追加 03 命令；新增 scripts/smoke_api.py（40 项断言）与 docs/验证记录/接口冒烟运行记录.txt", "冒烟首跑 35/40 失败：三条脚本假设与代码不符（新生自动建档、2026001 本就在名单内、回传 31 行）→ 改断言，并通过接口清理被污染的 2026001 成绩与残留数据，重跑两轮 40/40"],
        ["⑨ 单元测试补齐（12-18，方案 2）", "12-11 新增的四个应用服务", "Fakes.cs 增补内存仓储、工作单元、通知发布器与花名册读写替身；新增 ScheduleServiceTests（23）、MarkRosterServiceTests（8）、CourseStatsServiceTests（7）、StudentProfileServiceTests（7）共 45 个用例；全量 117 个通过；写单元测试运行记录；README 测试数更新为 117（54 + 63）并合入 dev", "首次构建报 CS0535：InMemoryMarkRepository 漏实现 IMarkRepository.DeleteByStudentAsync → 补齐后 dotnet test 全绿；vue-tsc 通过"],
        ["⑩ 说明书重写与截图重拍（12-18，方案 3B + 第 2 步）", "最新代码、dotnet test 实跑输出、v3 截图", "重写 scripts/gen_manual.py 并生成本说明书（9 章、20 表、7 段代码、17 图）与 PDF；新增 scripts/capture_screenshots.mjs 以 1440×900 重拍 17 张截图；3.1 / 9.2 / 9.3 按代码实际口径改写领域层与 SqlSugar 的关系", "v2 截图实测为 500×320 左上角裁切（11 张、缺 06 与三个页面）→ 用本机 Chrome + playwright-core 无头重拍并逐张核对；Word 导出 PDF 前需要先更新目录域，否则目录为占位文字"],
        ["⑪ 交付自检（12-18，第 3 步）", "老师要求的四块内容 + 课程知识点 + 全部验证记录", "改动文件清单（每条一句原因）；“作业要求 → 证据”自检表；实跑命令与结果清单；未决问题清单；dev 合入 main 并打 v1.0 标签", "对“未要求改动的文件不动”的原则做了一次复查：本轮只改 README、tasks.json、Fakes.cs、新增测试/脚本/验证记录/截图与说明书，业务代码零改动"],
    ],
    widths=[2.3, 3.2, 5.4, 4.5],
    caption="开发阶段：输入、输出与问题解决",
    size=8.5,
)

h("8.3  给 AI 下达过的核心命令", 2)
body(
    "老师要求“如实整理下达过哪些指令、哪些最核心”。下面分两部分：第 1–7 条是 12 月 18 日收尾阶段实际发出的指令，"
    "原文保存在项目根目录的《期末大作业-AI提示词.md》与本次对话中，可直接对照；第 8–10 条是此前各次迭代的任务要点，"
    "原始对话没有逐字留存，只依据项目内的 README、docs/设计规范.md、代码注释与提交记录还原其内容，不作为原话引用。"
    "“核心度”按对最终交付的影响评定（★★★ 为最关键）。"
)
quote(
    [
        "主提示词（节选）：“你是我在《复杂信息系统开发（AI 开发方向）》这门课上的期末大作业协作助手。你熟悉 .NET / Vue 全栈开发，"
        "也懂技术文档写作。请按下面的背景、标准、现状和步骤，帮我把「期末大作业」做明白、做完整。”",
        "纪律（节选）：“不编造：没实现的功能、没跑过的测试、没真正截到的图，一律不许写进说明书。一切以实际命令输出为准，"
        "不要‘看起来可以’就交差。不确定的地方先列问题问我，不要自己拍板。”",
    ]
)
table(
    ["序号", "阶段", "我下达的指令（摘录 / 要点）", "AI 做了什么（产出）", "核心度与依据"],
    [
        ["1", "12-18 总纲", "主提示词：给出【一、作业背景】【二、课程知识点（9 周全部要点）】【三、项目现状】【四、步骤：第 0–3 步】【五、纪律】五部分，要求“开始前先用一句话复述你对任务的理解，再按第 0 步开始”。", "先复述任务，再只读通读全项目，产出差距清单（A 类 8 项、K 类 24 项、C 类 12 处）与三个方案", "★★★　原文：期末大作业-AI提示词.md 主提示词；它把评分要求、课程标准和工程纪律一次性交代清楚，是后面所有产出的总约束"],
        ["2", "12-18 第 0 步", "“第 0 步 · 先读再动（只读，不改文件）……输出一张「差距清单表」：要求 / 知识点 | 现状 | 判定（已满足 / 部分满足 / 未满足）| 证据；输出完这步就停，等我确认。”", "只读不改，输出差距清单与三个改动方案，等待确认", "★★★　原文：同上【四、第 0 步】；先看清差距再动手，避免了“AI 直接改文件、改完与要求对不上”的返工"],
        ["3", "12-18 方案确认", "“先不要改任何文件。只输出第 0 步的「差距清单表」，并在表后列出你建议的第 1 步改动方案（最多 3 个，每个含：改什么 / 为什么 / 对齐的课程知识点 / 验收标准）。等我确认。”随后回复“按顺序改”。", "按 方案 1 工程底座 → 方案 2 补单元测试 → 方案 3B（如实写领域层依赖）依次实施，每步提交并合入 dev", "★★★　原文：本次对话；方案 3 在“改代码 3A / 如实写 3B”之间由人拍板选了 3B，体现“业务判断由人决定”"],
        ["4", "12-18 改代码纪律", "“改前先读目标文件；未要求改动的文件不要动；改完用实际命令验证”；“依赖方向：Api → Application → Domain；仓储接口里不出现 SqlSugar 类型；仓储不写业务逻辑；业务规则在 Domain / Service；接口只收发 DTO，实体不出接口”；“数据库访问一律走 SqlSugar ORM……有数据库变更就补 SQL 脚本”；“注释、提交信息用中文”；“新增或修改业务逻辑要补测试（必须有 Assert）；dotnet build、dotnet test 必须全绿，前端 vue-tsc 类型检查通过”。", "方案 1 只动 README、tasks.json 并新增冒烟脚本；方案 2 新增 4 个测试类 45 个有断言、有事实依据的用例，未改任何业务代码；每步跑命令验证", "★★★　原文：同上【四、第 1 步】；把 Repository 五原则、分层依赖纪律变成了可检查的硬约束，也是 117 个单测、40 项冒烟断言的来源"],
        ["5", "12-18 说明书要求", "“必须覆盖老师点名要的四块：(1) 软件界面截图与说明：每张图写清‘这是什么页面、能干什么、怎么操作’；(2) 开发过程：阶段顺序、每阶段的输入与输出、遇到的问题和解决、关键取舍；(3) 给 AI 下达过的命令：依据只能是项目里的文档、README、代码注释、测试记录、git 记录——找不到的就问我，不许编；(4) 心得体会：本学期课程心得 + 使用 AI 开发的体会，要具体、结合项目真实例子，并写清欠缺与日后补充”；“全文数字（测试数、页面数、表数、截图数）、功能、截图必须与最新代码一致；图表按章编号，图题在下、表题在上”。", "重写 gen_manual.py 生成新说明书；重拍 17 张 1440×900 截图；第 7 章逐图三问说明；第 8 章拆出 8.2 / 8.3 / 8.4 / 8.5；数字统一为 117、40、20 表、7 段代码、17 图", "★★★　原文：同上【四、第 2 步】；直接对应评分点，“不许编”与“数字一致”两条决定了第 7、8 章的写法"],
        ["6", "12-18 第 3 步", "“第 3 步 · 交付与自检：列出改动 / 新增的文件清单，每个说一句原因；输出「作业要求 → 证据」自检表（每条要求指向说明书章节 / 代码文件 / 测试用例）；说明实际跑了哪些命令、结果如何；最后说清还有哪些不确定、需要我补充什么。”", "输出文件清单、自检表、命令与结果清单、未决问题清单，并把 dev 合入 main、打 v1.0 标签", "★★　原文：同上【四、第 3 步】；让交付物可验收、可追溯，把不确定项显式留给人工确认"],
        ["7", "12-18 纪律", "“不编造：没实现的功能、没跑过的测试、没真正截到的图，一律不许写进说明书；一切以实际命令输出为准；不确定的地方先列问题问我。”", "说明书中的每个数字都对应 docs/验证记录 下的实跑输出或实拍截图；没重跑的 SignalR 手工联调明确标注为 12-08 的联调记录；没做的敏捷 / 创新创业如实写“未落地”", "★★★　原文：同上【五、纪律】；这条决定了说明书“写了的都有据、没做的敢承认”"],
        ["8", "12-11 界面迭代", "任务要点（据 docs/设计规范.md 还原）：按“学籍档案 / 学术账簿”的统一视觉重做全部页面；只用已安装依赖、不新增 UI 库；页面不直接 axios、不硬编码 /api 前缀；兼容 1280×800 与 1920×1080。", "docs/设计规范.md、src/styles/main.css 的 token 体系、统一页面骨架与 14 个视图的重写", "★★　依据：docs/设计规范.md、frontend/src/styles/main.css；无逐字原始记录"],
        ["9", "12-01 课后重构", "任务要点（据 README 与表 1-1 还原）：按第 7 课“四层职责 + DTO + 依赖注入”拆四工程、实体不出接口；按第 8 课“Repository 五原则、工作单元、测试金字塔”建仓储接口与替身测试。", "Domain / Application / Infrastructure / Api 四工程、8 个仓储接口、7 个应用层抽象、2 个测试工程", "★★　依据：README“说明”、表 1-1、backend/src 目录结构；无逐字原始记录"],
        ["10", "12-11 业务复杂化", "任务要点（据老师第 8 课作业原话与 README 功能清单还原）：在示例基础上“把业务做得更复杂一些”——增加课程表与排课、花名册导入导出、课程统计、学业画像、学业预警、角色化工作台。", "CourseSchedule 表与 03 脚本、ScheduleController 与 TimetableView、MarkRosterService、CourseStatsService、StudentProfileService、Dashboard insights、三角色工作台、Ctrl+K 与 404", "★★　依据：期末大作业-AI提示词.md 附录 A（老师原话）、README 功能清单；无逐字原始记录"],
    ],
    widths=[0.9, 1.7, 5.4, 4.2, 3.2],
    caption="给 AI 下达过的核心命令（1–7 有原文，8–10 为据产出物还原的任务要点）",
    size=8.5,
)
body(
    "回看这些指令，最核心的三条是第 1 条（把评分要求与全部课程知识点写成总纲）、第 4 条（把课程纪律写成可检查的硬约束）"
    "与第 7 条（不编造、以命令输出为准）。它们分别解决了“做对方向”“做对结构”“做得可信”三个问题；"
    "而“先只读、交清单、等确认”的工作方式，则让 AI 的产出始终处在人的验收之下。"
)

h("8.4  使用 AI 开发的体会：具体例子、欠缺与日后补充", 2)
body(
    "第一，AI 适合承担“可验证”的工作，但 AI 写的验证本身也要被验证。12 月 18 日第一次运行接口冒烟脚本时，40 项断言失败了 5 项（35/40）。"
    "一开始容易以为是后端有 bug，逐条对照返回才发现是脚本的假设错了：脚本以为新学生不会自动选课，"
    "但代码里学生一创建就会按培养计划建档；脚本以为 2026001 不在课程名单内，其实专业全体学生都在名单里，"
    "而且脚本还顺手给 2026001 写了一个 70 分；脚本以为花名册回传是 30 行，实际多了测试学生共 31 行。"
    "我们按实际返回改了三条断言，又通过接口把被污染的成绩改回 null、清理了残留数据，再跑两轮才是 40/40。"
    "这件事的教训是：AI 会按“印象”写断言，验证脚本同样要用真实输出校一遍。"
)
body(
    "第二，“看起来完成了”不等于真的完成，文档尤其要有证据链。12 月 11 日留下的 11 张所谓“新界面截图”，"
    "文件都在、README 里也写着实拍，但打开一看全是 500×320 的页面左上角裁切，既看不到表格也看不到图表，还缺了 06 号和三个页面。"
    "这次没有再手工截屏，而是写了 scripts/capture_screenshots.mjs：用本机 Chrome 无头模式、1440×900 视口，"
    "分别以学生、教师、管理员身份登录后逐页截图，脚本还会报告页面异常与失败的接口请求（本次为 0），最后 17 张图逐张人工核对通过。"
    "凡是可以写成脚本的检查，就不该靠记忆和口头保证。"
)
body(
    "第三，补测试不是走过场，它会反过来逼你把口径说清楚。为 12 月 11 日新增的四个服务补 45 个用例时，"
    "第一次构建就报了 CS0535——内存替身漏实现了一个接口方法，是编译器替我们查了漏；"
    "写用例的过程中还得逐个确认“并列名次怎么算”“无成绩的学生排第几、算哪一档”“导入错误超过 20 条怎么展示”，"
    "这些口径不想清楚就没法写出断言。最终 117 个用例全绿，也让我们对“改一处不会弄坏另一处”有了底气。"
)
body(
    "第四，数字口径要有一个唯一来源。收尾前发现三处对不上：README 写 72 个测试（54+18）、旧说明书写 53 个、实跑是 117 个（54+63）。"
    "根因是数字靠手写。现在的做法是：实跑输出先落盘到 docs/验证记录/，README 与说明书引用同一份数字，说明书由脚本生成；"
    "只要重新跑一遍 dotnet test，就能核对全文。"
)
body("在使用 AI 开发这件事上，本项目还有以下欠缺，需要日后补充：")
for item in [
    "领域实体仍带 SqlSugar 特性，Domain 工程引用 SqlSugarCore，“领域层零框架依赖”只是近似；测试集中在领域与应用服务层，控制器与仓储层没有 WebApplicationFactory + 内存库的集成测试。",
    "前端没有单元测试与端到端测试；截图脚本只负责抓图与人工核对，没有断言，不能当作回归测试用。",
    "没有 CI 流水线：dotnet test、vue-tsc、冒烟脚本目前靠本地手动或 VS Code 任务执行；Git 仓库、分支规范与 v1.0 标签是收尾阶段才补齐的，此前没有版本历史可回溯。",
    "早期迭代的对话原文没有完整留存，8.3 中第 8–10 条只能按产出物还原为“任务要点”；需求变更也没有形成正式的用户故事或验收清单。",
    "非功能方面：密码明文、成绩修改无审计日志、无并发编辑控制、无移动端适配，详见 9.3。",
]:
    bullet(item)

h("8.5  本学期课程心得体会", 2)
body(
    "这一学期课程从“人·事·物·约束”讲起，到分层架构、O/R Mapping、Repository、软件测试、Git 与 DevOps，"
    "回头看，最有价值的不是记住某个框架的写法，而是学会用一套方法去拆解和验证一个复杂的系统。"
)
body(
    "第 1 课的“人·事·物·约束”在做需求时最实用：先把“谁在什么约束下做什么事”列清楚，用例与功能需求自然就出来了，"
    "本项目表 2-2、表 2-3 的 FR 编号一直沿用到测试与自检；真正花时间的是约束——比如“已出分不可退选”“排课节次 1–12 且同天同节次不重复”，"
    "它们后来都变成了服务层校验和单元测试。第 2 课的“七字要诀”与“一切都是状态”在写 Mark 表时体会最深："
    "把“选课”与“成绩”合成一张表、用 NULL 区分“未出分”与“0 分”，再把“专业应修课程”拆到 MajorCourse，"
    "一拆一合之间，成绩单、画像、统计的口径才统一得起来。"
)
body(
    "第 3 课的 Web 状态与 OpenXML 让我明白技术选择都有代价：用无状态 JWT 换来了前后端解耦，却要靠停用拦截和较短有效期兜底；"
    "OpenXML“先定义样式再填内容”在导出成绩单、花名册和读回 xlsx 时都得到了印证。第 4、5 课的 SignalR 与抓包让接口不再是黑盒："
    "按 student:{学号} 分组推送解决了“只通知本人”，冒烟脚本则像一次持续的“抓包”，直接调接口验证了 401/403 与返回结构。"
)
body(
    "第 6、7 课的 Git 与分层架构是工程习惯的起点：这次收尾第一次把项目放进真正的仓库，用 main / dev / feat 分支和中文提交信息管理改动，"
    "才体会到“提交是快照、分支是指针”的含义；四层职责与依赖注入在 Program.cs 的注册代码里看得见摸得着。"
    "第 8 课的软件测试、O/R Mapping 与 Repository 是这学期最“硬”的一课：测试金字塔、AAA、"
    "“没有 Assert 的测试等于没测”、Repository 五原则与 ORM 的四个坑，都在这个项目里一一对上了号——"
    "117 个单元测试与 40 项冒烟断言就是照这些原则搭起来的，也让我们踩过 N+1、事务边界、实体直出接口这些坑之后才真正记住它们。"
)
body(
    "第 9 课的 DevOps 与创新创业，我如实说只落地了一半：脚本化的测试、截图与文档生成可以算作“需求 → 自动化测试 → 发布”的本地练习，"
    "但还没有接入 CI/CD；商业模式画布与 5W1H 属于创业训练内容，本作业没有用上。"
    "课程的欠缺也在这里：工程化实践（CI、集成测试、E2E）还需要在以后的项目里补课；"
    "而老师提到的“AI 时代从写代码的人变成验收代码的人”，这一学期下来已经不只是口号——先读再动、拿命令输出说话、不编造结果，"
    "这些习惯比任何一行代码都留得久。"
)

# ---------------------------------------------------------------- 第 9 章

_chapter = 9
h("第 9 章  总结与展望", 1)

h("9.1  完成情况", 2)
table(
    ["课程要求 / 交付项", "完成情况", "说明"],
    [
        ["技术栈：Vue 3 + Element Plus + TS + ASP.NET Core + SqlSugar + SQL Server", "已完成", "前后端分离，端口与代理按要求配置"],
        ["目录结构：docs / frontend / backend / database", "已完成", "另含 scripts、.vscode、.gitignore、.git"],
        ["用例：基础信息、人才培养、成绩管理、用户角色管理", "已完成", "12 个路由页面 + 404 兜底页覆盖全部用例"],
        ["培养计划：按专业置入、人数统计、弹窗名单、只删无成绩记录", "已完成", "见 4.2 与图 7-13"],
        ["选课：学生自选与退选，有成绩不可退", "已完成", "见 4.3 与图 7-4"],
        ["课程表与排课（12-11 新增）", "已完成", "13 条排课；见 4.9、图 7-5 与图 7-8"],
        ["录入成绩：教师按课程录入", "已完成", "支持批量保存、SignalR 通知、课程统计与花名册导入导出，见图 7-7"],
        ["编号规则：专业 4 位、课程 8 位、学号 7 位、雪花主键", "已完成", "见 3.3 与 4 个领域测试类"],
        ["演示数据：3~5 专业、5~8 课程、每专业 30 人、管理员 admin", "已完成", "4 专业、7 课程、120 学生、626 条选课、13 条排课"],
        ["Dashboard：统计数据与图表", "已完成", "overview / charts / insights 与三角色工作台，见 4.8"],
        ["学业画像与学业预警（12-11 新增）", "已完成", "见 4.11、图 7-2、图 7-3 与图 7-10"],
        ["测试与工程规范", "已完成", "117 个单元测试、40 项冒烟断言、vue-tsc 与生产构建通过；Git 分支管理与 v1.0 标签"],
        ["VS Code 一键启动", "已完成", "launch.json + tasks.json（init-database 含 03 排课脚本）"],
        ["说明书四块内容：截图说明 / 开发过程 / AI 指令 / 心得", "已完成", "第 7 章、8.2、8.3、8.4–8.5；全文数字与截图均来自 12-18 实跑实拍"],
    ],
    widths=[8.6, 2.0, 6.4],
    caption="作业要求与交付项完成情况对照",
    size=9.5,
)

h("9.2  课程知识点映射", 2)
body(
    "表 9-2 按课次逐条对照本学期课程内容与本项目的落地情况。凡是本项目没有做或只做了一半的，也都如实写明“未落地 / 部分落地”及原因，"
    "不把没做的事写成做了。"
)
table(
    ["课程内容（课次）", "课堂要点", "本项目落地 / 未落地说明"],
    [
        ["需求分析（第 1 课）", "人·事·物·约束；人+事→用例；约束是难点", "表 2-1~2-3 的角色、用例与 FR 编号；“已出分不可退选”“排课节次 1–12”等约束落到服务校验与单元测试"],
        ["给 AI 提需求与 AI 开发原则（第 1 课）", "7 要素；未要求不动、先读再改、命令验证、注释与代码一致", "期末大作业-AI提示词.md 按 7 要素写【项目现状】；8.1–8.3 的四步工作法与逐条验证记录"],
        ["AI 的“幻觉”与“讨好型人格”（第 1 课）", "一切结论以实际命令、测试结果为准", "冒烟首跑 35/40 失败后不辩解，按实际返回改断言（5.4 第 7 条）；说明书数字全部取自实跑记录"],
        ["关系数据库七字要诀（第 2 课）", "表·增·删·改·查·拆·和；一拆一合保一致", "9 张表（表 3-3）：MajorCourse 把“专业应修课程”从 Mark 中拆出，CourseSchedule 单独存排课；Mark 把“选课 + 成绩”合一，NULL 表示未出分"],
        ["数据映射与 DTO（第 2 课）", "同一事物五种说法；DTO 是层间“集装箱”", "实体只在内层；接口只收发 DTO（Dtos 目录 12 个文件）；IdCamelCaseNamingPolicy 统一字段风格"],
        ["一切都是状态（第 2 课）", "权威来源；数据在数据库→后端→JSON→页面间流转", "看板数字来自数据库聚合查询（overview / charts / insights）；前端不改算口径，只负责渲染"],
        ["界面模式（第 2 课）", "单表 List、List + Detail、级联下拉等", "专业 / 课程列表为单表 List；学生档案与学业画像抽屉为 List + Detail；培养计划“专业下拉 → 计划课程 → 名单弹窗”为级联 + Master-Detail"],
        ["Web 状态与四时代（第 3 课）", "Cookie + Session；SPA 只认 JSON 契约", "采用无状态 JWT（不用 Cookie/Session）；前端只通过 /api 的 JSON 交互；401 统一清理登录态"],
        ["客户端校验可绕过、写操作要幂等（第 3 课）", "服务器必须再校验；重复提交结果一致", "选课、退选、批量保存、建档均在服务端重新校验；AddMissingForMajor / AddPlanForStudent 用 NOT EXISTS 保证重复执行幂等（冒烟 08a、10b 验证）"],
        ["敏捷 Scrum（第 3、5 课）", "用户故事、三角色四事件三工件、燃尽图、看板", "未落地：个人课程作业，未按正式 Scrum 流程开发，仅在 8.2 用阶段—产出表做事后跟踪"],
        ["WinForm 与 ADO.NET（第 3 课）", "WinForm 属性 / 方法 / 事件；DataTable 行状态、事务 ACID、SCOPE_IDENTITY()", "未落地：本项目为 Web 前后端分离，未使用 WinForm，也未手写 ADO.NET；事务 ACID 由工作单元 Begin / Commit / Rollback 在应用服务中体现"],
        ["OpenXML（第 3 课）", "先定义样式再填内容；服务器不装 Office", "4.6：成绩单 Word / Excel 与花名册 xlsx 的导出、xlsx 读取（DocumentFormat.OpenXml 3.5.1）"],
        ["SignalR 实时通讯（第 4 课）", "Hub、长连接、按组推送", "4.7：NotificationHub 仅让学生入组 student:{学号}，SignalRScoreNotifier 推送，前端 withAutomaticReconnect 自动重连"],
        ["抓包读接口（第 5 课）", "请求头、Cookie、响应 JSON", "课堂练习 GetTimeTable 未并入本项目；本项目以接口冒烟脚本直接调接口验证 401/403 与返回结构，原理相通"],
        ["Git（第 6 课）", "三区模型、commit 快照、分支是指针、发布打 tag", "最终开发 为独立 Git 仓库：main（稳定）← dev（集成）← feat/eng-baseline、feat/service-tests；中文提交信息；发布打 v1.0 标签"],
        ["分层架构与框架自动化（第 7 课）", "Controller / Service·Domain / Repository / ORM 四层；DI、约定优于配置、路由注册", "四工程 + 2 测试工程；Program.cs 注册 14 个应用服务与 8 个仓储实现；[Route]/[HttpGet] 特性路由；AddControllers 序列化约定"],
        ["依赖倒置与迪米特法则（第 7 课）", "针对接口编程、构造函数注入", "仓储接口在 Domain、实现只在 Infrastructure；应用服务构造函数只依赖接口，不接触实现类"],
        ["软件测试（第 8 课）", "测试金字塔、AAA、没有 Assert 等于没测、回归测试、CI", "部分落地：117 个单元测试（领域纯函数 + 应用服务内存替身）与 40 项接口冒烟；未落地 CI 流水线、集成测试与 E2E（见 9.3）"],
        ["O/R Mapping（第 8 课）", "六条映射规则、参数化、阻抗失配、四个坑（N+1 / 性能失控 / 实体直出 / 事务边界）", "实体特性映射；SqlQueryAsync 聚合读模型一次查询完成计划人数与看板；接口只出 DTO；工作单元统一事务；领域层仍引用 SqlSugarCore（见 3.1、9.3）"],
        ["Repository（第 8 课）", "五条原则、只为聚合根建仓储、接口在领域层、仓储不写业务", "8 个仓储接口、8 个实现类；仓储只做存取，业务异常在服务层抛出；应用层以接口编程"],
        ["DevOps（第 9 课）", "需求 → 自动化测试 → 不断完善 → 发布", "部分落地：本地脚本化验证（dotnet test、smoke_api.py、capture_screenshots.mjs、gen_manual.py）+ Git；未部署到服务器、未建 CI/CD 流水线"],
        ["创新创业（第 9 课）", "5W1H、创意画布 / 商业模式画布", "未落地：本系统为课程作业，未做商业模式画布与创业分析，如实说明"],
    ],
    widths=[2.8, 4.3, 9.3],
    caption="课程知识点与实现映射（含未落地说明）",
    size=9,
)

h("9.3  不足与改进方向", 2)
for item in [
    "领域层仍引用 SqlSugarCore 5.1.4.222（9 个实体类带 [SugarTable]/[SugarColumn]），未达到“领域层零框架依赖”。后续可改为 Fluent 映射，或把映射配置下沉到 Infrastructure 的 Mapper 类，让 Domain 只保留 POCO。",
    "教师与课程没有归属关系（Course 表没有 TeacherID），任何教师都能给任意课程录分；应增加任课关系并在 MarkController / MarkService 中按任课校验。",
    "密码目前以明文存储，与课程示例保持一致以便演示；生产环境应改为加盐哈希（PBKDF2 / BCrypt），并增加登录失败次数限制。",
    "成绩修改没有保留审计日志，无法追溯谁在何时把多少分改成了多少分；可增加 MarkChangeLog 表，记录操作人、旧值、新值、时间与来源（手工 / 导入）。",
    "列表查询的分页与筛选在服务层用内存过滤实现，数据量增大后应下推到 SQL 并建立组合索引；花名册导入没有并发编辑控制，两人同时导入以最后一次为准。",
    "测试仍缺两类：控制器 / 仓储层的集成测试（WebApplicationFactory + 内存库）与前端单元 / E2E 测试；截图脚本只抓图不算断言，不能当回归测试用。",
    "缺少 CI 流水线：dotnet test、vue-tsc、smoke_api.py 目前靠本地手动或 VS Code 任务执行；Git 远端托管与发布 tag 是收尾阶段才补上的。",
    "前端采用 Element Plus 全量注册，主包 gzip 约 289 kB、Dashboard 分块 gzip 约 195 kB（构建时有 chunk 体积警告）；可引入按需注册，并补移动端适配。",
    "实时通知只覆盖成绩发布（手工保存与导入），未覆盖选课结果、培养计划变更等事件，也不支持离线消息补发。",
]:
    bullet(item)

body(
    "总体而言，本项目在示例系统的基础上完成了架构重构与两轮功能扩展，"
    "把课程中的分层、仓储、ORM、鉴权、文档、实时通讯、测试与版本管理等知识点串成了一条可运行的链路；"
    "说明书中的每个数字、每张截图都能追溯到 2026-12-18 的实跑与实拍记录，也验证了 AI 作为开发伙伴在真实工程中的价值与边界。"
)

OUT.parent.mkdir(parents=True, exist_ok=True)
doc.save(OUT)
print(f"已生成：{OUT}")
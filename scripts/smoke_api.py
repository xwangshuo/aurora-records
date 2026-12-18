#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
接口冒烟脚本（可重复执行）

用途：对运行中的后端做一轮真实链路冒烟，覆盖登录认证、角色越权（401/403）、
课程表、成绩保存与查询、成绩单导出（docx/xlsx）、学业画像、课程统计、花名册导出/导入。

用法：
    python scripts/smoke_api.py
    python scripts/smoke_api.py --base http://localhost:5000

前提：
    1. 已按 README 初始化 StudentDB（01/02/03 三个脚本）；
    2. 后端已在 http://localhost:5000 启动。

说明：
    - 只依赖 Python 标准库；
    - 每次运行前会清理同名的残留测试数据，结束时（含异常退出）自动删除本次创建的
      测试课程、测试学生与测试教师，不改动任何演示数据；
    - 全部断言通过时退出码为 0，否则为 1。
"""

from __future__ import annotations

import argparse
import json
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

# ---------------------------------------------------------------------------
# 本脚本专用的测试数据（与 02 号演示数据不冲突：演示学号 2026001-2026120，教师 1001-1003）
# ---------------------------------------------------------------------------
TEST_TEACHER_LOGIN = "1098"
TEST_TEACHER_NAME = "冒烟测试教师"
TEST_STUDENT_SNO = "2026998"
TEST_STUDENT_NAME = "冒烟测试生"
TEST_COURSE_NAME = "接口冒烟测试课程"
TEST_MAJOR_ID = "1001"
TEST_COURSE_HOURS = 32
TEST_COURSE_CREDIT = 2
TEST_MARK = 88
TEST_CLASSROOM = "教A-101"
TEST_WEEK_RANGE = "1-16周"


class HttpResult:
    """一次 HTTP 调用的结果（不抛异常，状态码由调用方断言）。"""

    def __init__(self, status: int, headers: dict, body: bytes):
        self.status = status
        self.headers = headers
        self.body = body
        self.text = body.decode("utf-8", errors="replace") if body else ""
        try:
            self.json = json.loads(self.text) if self.text else None
        except json.JSONDecodeError:
            self.json = None

    @property
    def code(self):
        return (self.json or {}).get("code")

    @property
    def message(self) -> str:
        return str((self.json or {}).get("message") or "")

    @property
    def data(self):
        return (self.json or {}).get("data")


class ApiClient:
    def __init__(self, base_url: str):
        self.base_url = base_url.rstrip("/")

    def request(
        self,
        method: str,
        path: str,
        token: str | None = None,
        body=None,
        files: tuple[str, bytes, str] | None = None,
    ) -> HttpResult:
        url = self.base_url + path
        headers = {"Accept": "application/json"}
        data = None

        if token:
            headers["Authorization"] = "Bearer " + token

        if files is not None:
            filename, content, content_type = files
            boundary = "----smoke" + uuid.uuid4().hex
            head = (
                f"--{boundary}\r\n"
                f'Content-Disposition: form-data; name="file"; filename="{filename}"\r\n'
                f"Content-Type: {content_type}\r\n\r\n"
            ).encode("utf-8")
            tail = f"\r\n--{boundary}--\r\n".encode("utf-8")
            data = head + content + tail
            headers["Content-Type"] = f"multipart/form-data; boundary={boundary}"
        elif body is not None:
            data = json.dumps(body, ensure_ascii=False).encode("utf-8")
            headers["Content-Type"] = "application/json; charset=utf-8"

        req = urllib.request.Request(url, data=data, headers=headers, method=method)
        try:
            with urllib.request.urlopen(req, timeout=30) as resp:
                return HttpResult(resp.status, dict(resp.headers.items()), resp.read())
        except urllib.error.HTTPError as err:
            return HttpResult(err.code, dict(err.headers.items()), err.read())


class Checker:
    def __init__(self):
        self.rows: list[tuple[bool, str, str]] = []

    def check(self, name: str, condition: bool, detail: str = "") -> bool:
        ok = bool(condition)
        self.rows.append((ok, name, detail))
        mark = "PASS" if ok else "FAIL"
        line = f"[{mark}] {name}"
        if detail and (not ok or "PASS" == mark and detail.startswith("(")):
            line += f" —— {detail}"
        print(line)
        return ok

    def summary(self) -> int:
        passed = sum(1 for ok, _, _ in self.rows if ok)
        failed = len(self.rows) - passed
        print("-" * 68)
        print(f"合计 {len(self.rows)} 项断言：通过 {passed} 项，失败 {failed} 项")
        if failed:
            print("失败明细：")
            for ok, name, detail in self.rows:
                if not ok:
                    print(f"  - {name}：{detail}")
        return 0 if failed == 0 else 1


# ---------------------------------------------------------------------------
# 公共小工具
# ---------------------------------------------------------------------------
def login(api: ApiClient, login_name: str, password: str) -> HttpResult:
    return api.request("POST", "/api/auth/login", body={"loginName": login_name, "password": password})


def find_course_id(api: ApiClient, admin_token: str, course_name: str) -> str | None:
    r = api.request("GET", "/api/course/all", token=admin_token)
    for course in (r.data or []):
        if course.get("courseName") == course_name:
            return course.get("courseId")
    return None


def find_teacher(api: ApiClient, admin_token: str, login_name: str) -> dict | None:
    r = api.request("GET", "/api/user/teachers", token=admin_token)
    for user in (r.data or []):
        if user.get("loginName") == login_name:
            return user
    return None


def student_exists(api: ApiClient, admin_token: str, sno: str) -> bool:
    r = api.request("GET", f"/api/student/{sno}", token=admin_token)
    return r.status == 200 and r.code == 0


def cleanup_test_data(api: ApiClient, admin_token: str, course_id: str | None = None, verbose: bool = True) -> None:
    """清理本脚本的测试数据。任何一步失败都不抛出（清理是尽力而为，主流程会再断言确认）。"""
    notes = []

    # 1) 测试学生：级联删除账号、角色与成绩记录
    if student_exists(api, admin_token, TEST_STUDENT_SNO):
        r = api.request("DELETE", f"/api/student/{TEST_STUDENT_SNO}", token=admin_token)
        notes.append(f"删测试学生 {TEST_STUDENT_SNO} -> code={r.code} {r.message}")

    # 2) 测试课程：先清空排课、再从培养计划移除、最后删课程
    cid = course_id or find_course_id(api, admin_token, TEST_COURSE_NAME)
    if cid:
        r1 = api.request("PUT", f"/api/schedule/course/{cid}", token=admin_token, body={"slots": []})
        notes.append(f"清空排课 {cid} -> code={r1.code} {r1.message}")
        r2 = api.request(
            "DELETE",
            f"/api/training-plan/course?majorId={TEST_MAJOR_ID}&courseId={urllib.parse.quote(cid)}",
            token=admin_token,
        )
        notes.append(f"移除培养计划 {cid} -> code={r2.code} {r2.message}")
        r3 = api.request("DELETE", f"/api/course/{cid}", token=admin_token)
        notes.append(f"删测试课程 {cid} -> code={r3.code} {r3.message}")

    # 3) 测试教师
    teacher = find_teacher(api, admin_token, TEST_TEACHER_LOGIN)
    if teacher:
        r = api.request("DELETE", f"/api/user/{teacher['userId']}", token=admin_token)
        notes.append(f"删测试教师 {TEST_TEACHER_LOGIN} -> code={r.code} {r.message}")

    if verbose:
        for note in notes:
            print(f"[清理] {note}")


# ---------------------------------------------------------------------------
# 主流程
# ---------------------------------------------------------------------------
def run(api: ApiClient, chk: Checker) -> None:
    ctx: dict = {}

    # -- 01 未登录访问受保护接口 → 401 -------------------------------------
    r = api.request("GET", "/api/dashboard/overview")
    chk.check("01 未登录访问受保护接口返回 401", r.status == 401, f"status={r.status}")

    # -- 02 三角色登录 --------------------------------------------------------
    r = api.request("POST", "/api/auth/login", body={"loginName": "admin", "password": "Admin@123"})
    ok = r.status == 200 and r.code == 0 and r.data and r.data.get("roleName") == "系统管理员"
    ctx["admin"] = r.data.get("token") if ok else None
    chk.check("02a 管理员 admin 登录，返回令牌与角色「系统管理员」", ok, f"status={r.status} code={r.code} msg={r.message}")
    if not ctx["admin"]:
        raise RuntimeError("管理员登录失败，后续步骤无法继续（请确认已执行 02_init_data.sql）")
    admin = ctx["admin"]

    r = login(api, "1001", "1001@123")
    ok = r.status == 200 and r.code == 0 and r.data and r.data.get("roleName") == "教师"
    ctx["teacher"] = r.data.get("token") if ok else None
    chk.check("02b 教师 1001 登录，返回角色「教师」", ok, f"status={r.status} code={r.code} msg={r.message}")

    r = login(api, "2026001", "2026001@123")
    ok = r.status == 200 and r.code == 0 and r.data and r.data.get("roleName") == "学生" and r.data.get("sno") == "2026001"
    ctx["student"] = r.data.get("token") if ok else None
    chk.check("02c 学生 2026001 登录，返回角色「学生」与学号", ok, f"status={r.status} code={r.code} msg={r.message}")

    # -- 03 启动前清理残留 + 基线数据计数 -----------------------------------
    cleanup_test_data(api, admin, verbose=True)
    chk.check(
        "03 清理后无同名测试残留（课程 / 教师 / 学生）",
        find_course_id(api, admin, TEST_COURSE_NAME) is None
        and find_teacher(api, admin, TEST_TEACHER_LOGIN) is None
        and not student_exists(api, admin, TEST_STUDENT_SNO),
        "存在上次运行遗留的测试数据",
    )

    r = api.request("GET", "/api/dashboard/overview", token=admin)
    d = r.data or {}
    chk.check(
        "04 看板概览：4 专业 / 7 课程 / 120 学生 / 626 条选课记录",
        r.status == 200
        and r.code == 0
        and d.get("majorCount") == 4
        and d.get("courseCount") == 7
        and d.get("studentCount") == 120
        and d.get("selectionCount") == 626,
        f"data={d}",
    )

    # -- 05 越权：401/403 ----------------------------------------------------
    r = api.request("GET", "/api/student/list", token=ctx["student"])
    chk.check("05a 学生令牌访问管理员接口（/api/student/list）返回 403", r.status == 403, f"status={r.status}")

    if ctx["teacher"]:
        r = api.request("PUT", "/api/schedule/course/10000001", token=ctx["teacher"], body={"slots": []})
        chk.check("05b 教师令牌调用管理员排课接口返回 403", r.status == 403, f"status={r.status}")

    r = api.request("GET", "/api/mark/my-transcript", token=admin)
    chk.check("05c 管理员令牌访问仅学生接口（成绩单）返回 403", r.status == 403, f"status={r.status}")

    # -- 06 管理员创建教师 1098，用默认密码登录 ------------------------------
    r = api.request(
        "POST",
        "/api/user/teacher",
        token=admin,
        body={"loginName": TEST_TEACHER_LOGIN, "name": TEST_TEACHER_NAME, "isAvailable": True},
    )
    chk.check("06a 管理员新增教师 1098", r.status == 200 and r.code == 0, f"status={r.status} code={r.code} msg={r.message}")
    r = login(api, TEST_TEACHER_LOGIN, f"{TEST_TEACHER_LOGIN}@123")
    ok = r.status == 200 and r.code == 0 and r.data and r.data.get("roleName") == "教师"
    chk.check("06b 新教师用默认密码「工号@123」登录成功", ok, f"status={r.status} code={r.code} msg={r.message}")

    # -- 07 管理员新增课程（编号自动生成 8 位） ------------------------------
    r = api.request(
        "POST",
        "/api/course",
        token=admin,
        body={
            "courseName": TEST_COURSE_NAME,
            "hours": TEST_COURSE_HOURS,
            "credit": TEST_COURSE_CREDIT,
        },
    )
    cid = r.data if isinstance(r.data, str) else None
    ctx["course"] = cid
    chk.check(
        "07 管理员新增测试课程，自动生成 8 位课程编号",
        r.status == 200 and r.code == 0 and bool(cid) and len(cid) == 8 and cid.isdigit(),
        f"status={r.status} code={r.code} msg={r.message} data={r.data}",
    )
    if not cid:
        raise RuntimeError("创建测试课程失败，后续步骤无法继续")

    # -- 08 加入培养计划：为专业 1001 的 30 名学生批量建档 --------------------
    r = api.request("GET", "/api/student/list?majorId=1001&page=1&pageSize=10", token=admin)
    major_total = (r.data or {}).get("total")
    r = api.request(
        "POST",
        "/api/training-plan/add-course",
        token=admin,
        body={"majorId": TEST_MAJOR_ID, "courseIds": [cid]},
    )
    chk.check(
        "08a 培养计划加入测试课程，为专业 1001 全体学生建档（返回新增条数 = 学生数）",
        r.status == 200 and r.code == 0 and isinstance(r.data, int) and r.data == major_total == 30,
        f"status={r.status} code={r.code} data={r.data} majorTotal={major_total}",
    )
    r = api.request("GET", f"/api/training-plan/courses?majorId={TEST_MAJOR_ID}", token=admin)
    plan_course = next((c for c in (r.data or []) if c.get("courseId") == cid), None)
    chk.check(
        "08b 培养计划列表包含测试课程，且学生数 ≥ 30",
        plan_course is not None and plan_course.get("studentCount", 0) >= 30,
        f"planCourse={plan_course}",
    )

    # -- 09 管理员新增测试学生 2026998（含账号） ------------------------------
    r = api.request(
        "POST",
        "/api/student",
        token=admin,
        body={
            "sno": TEST_STUDENT_SNO,
            "name": TEST_STUDENT_NAME,
            "gender": "男",
            "birthday": "2005-01-01",
            "majorId": TEST_MAJOR_ID,
            "createAccount": True,
        },
    )
    chk.check("09a 管理员新增测试学生 2026998 并创建登录账号", r.status == 200 and r.code == 0, f"status={r.status} code={r.code} msg={r.message}")
    r = login(api, TEST_STUDENT_SNO, f"{TEST_STUDENT_SNO}@123")
    ok = r.status == 200 and r.code == 0 and r.data and r.data.get("sno") == TEST_STUDENT_SNO
    ctx["test_student"] = r.data.get("token") if ok else None
    chk.check("09b 测试学生用默认密码「学号@123」登录成功", ok, f"status={r.status} code={r.code} msg={r.message}")

    # -- 10 培养计划自动建档 / 重复选课拦截 / 退选 / 再选课 -------------------
    r = api.request("GET", "/api/course-selection/my", token=ctx["test_student"])
    my_rows = r.data or []
    hit = next((c for c in my_rows if c.get("courseId") == cid), None)
    chk.check(
        "10a 新生按培养计划自动建档：我的选课含测试课程（未出分、属计划内）",
        r.status == 200 and hit is not None and hit.get("hasMark") is False and hit.get("inPlan") is True,
        f"hit={hit}",
    )

    r = api.request("POST", "/api/course-selection", token=ctx["test_student"], body={"courseId": cid})
    chk.check("10b 已选修后再选同一门课被拒绝（提示「已选修」）", r.code != 0 and "已选修" in r.message, f"code={r.code} msg={r.message}")

    r = api.request("DELETE", f"/api/course-selection/{cid}", token=ctx["test_student"])
    chk.check("10c 未出分时退选成功", r.status == 200 and r.code == 0, f"status={r.status} code={r.code} msg={r.message}")

    r = api.request("POST", "/api/course-selection", token=ctx["test_student"], body={"courseId": cid})
    chk.check("10d 退选后可自主加选成功", r.status == 200 and r.code == 0, f"status={r.status} code={r.code} msg={r.message}")

    # -- 11 排课与课表（管理员写入，学生/管理员读取） -------------------------
    slots = [
        {"weekday": 1, "startSection": 1, "endSection": 2, "classroom": TEST_CLASSROOM, "weekRange": TEST_WEEK_RANGE},
        {"weekday": 3, "startSection": 3, "endSection": 4, "classroom": TEST_CLASSROOM, "weekRange": TEST_WEEK_RANGE},
    ]
    r = api.request("PUT", f"/api/schedule/course/{cid}", token=admin, body={"slots": slots})
    saved_slots = (r.data or {}).get("slots") or []
    chk.check(
        "11a 管理员为测试课程排 2 个时间段",
        r.status == 200 and r.code == 0 and len(saved_slots) == 2,
        f"status={r.status} code={r.code} msg={r.message} len={len(saved_slots)}",
    )

    bad = [{"weekday": 2, "startSection": 5, "endSection": 3, "classroom": "教B-101", "weekRange": "1-16周"}]
    r = api.request("PUT", f"/api/schedule/course/{cid}", token=admin, body={"slots": bad})
    chk.check("11b 结束节次早于开始节次被拒绝", r.code != 0 and "结束节次" in r.message, f"code={r.code} msg={r.message}")

    r = api.request("GET", "/api/schedule/timetable", token=ctx["test_student"])
    d = r.data or {}
    student_slots = [s for s in (d.get("slots") or []) if s.get("courseId") == cid]
    chk.check(
        "11c 学生课表包含测试课程 2 个时段（且角色为「学生」）",
        r.status == 200 and d.get("role") == "学生" and len(student_slots) == 2,
        f"role={d.get('role')} slots={[s.get('courseId') for s in student_slots]}",
    )

    r = api.request("GET", "/api/schedule/timetable", token=admin)
    d = r.data or {}
    admin_slots = [s for s in (d.get("slots") or []) if s.get("courseId") == cid]
    chk.check("11d 管理员课表（全校）包含测试课程 2 个时段", len(admin_slots) == 2, f"len={len(admin_slots)}")

    # -- 12 成绩录入与校验 ---------------------------------------------------
    r = api.request("GET", f"/api/mark/students?courseId={cid}", token=ctx["teacher"])
    entry_rows = r.data or []
    chk.check(
        "12a 教师按课程加载名单：共 31 人（专业 30 人 + 测试学生），测试学生在名单内",
        r.status == 200 and len(entry_rows) == 31 and any(x.get("sno") == TEST_STUDENT_SNO for x in entry_rows),
        f"len={len(entry_rows)}",
    )

    r = api.request(
        "POST",
        "/api/mark/save",
        token=ctx["teacher"],
        body={"courseId": cid, "items": [{"sno": TEST_STUDENT_SNO, "mark": TEST_MARK}]},
    )
    chk.check(
        "12b 教师保存测试学生成绩 88 分（返回 1 条）",
        r.status == 200 and r.code == 0 and r.data == 1,
        f"status={r.status} code={r.code} msg={r.message} data={r.data}",
    )

    r = api.request(
        "POST",
        "/api/mark/save",
        token=ctx["teacher"],
        body={"courseId": cid, "items": [{"sno": TEST_STUDENT_SNO, "mark": 101}]},
    )
    chk.check("12c 成绩 101 超出 0-100 被拒绝", r.code != 0 and ("0 到 100" in r.message or "0-100" in r.message), f"code={r.code} msg={r.message}")

    r = api.request(
        "POST",
        "/api/mark/save",
        token=ctx["teacher"],
        body={"courseId": cid, "items": [{"sno": "2026120", "mark": 70}]},
    )
    chk.check("12d 名单外学号（2026120 不在该课程名单）保存被拒绝", r.code != 0 and "未选修" in r.message, f"code={r.code} msg={r.message}")

    # -- 13 学生成绩单与 OpenXML 导出 -----------------------------------------
    r = api.request("GET", "/api/mark/my-transcript", token=ctx["test_student"])
    d = r.data or {}
    items = d.get("items") or []
    hit = next((x for x in items if x.get("courseId") == cid), None)
    chk.check(
        "13a 学生成绩单包含测试课程，成绩 88，绩点非空",
        r.status == 200 and hit is not None and hit.get("mark") == TEST_MARK and hit.get("gradePoint") is not None,
        f"hit={hit}",
    )

    for fmt, label in (("docx", "Word"), ("xlsx", "Excel")):
        r = api.request("GET", f"/api/mark/my-transcript/export?format={fmt}", token=ctx["test_student"])
        ctype = (r.headers.get("Content-Type") or "").lower()
        ok = (
            r.status == 200
            and len(r.body) > 1500
            and r.body[:2] == b"PK"
            and ("openxmlformats" in ctype or "octet-stream" in ctype or "spreadsheet" in ctype or "wordprocessing" in ctype)
        )
        chk.check(f"13b 成绩单导出 {label}（. {fmt}）返回有效 OpenXML 文件（{len(r.body)} 字节）", ok, f"status={r.status} ctype={ctype} len={len(r.body)}")

    # -- 14 课程统计 ---------------------------------------------------------
    r = api.request("GET", f"/api/mark/course-stats?courseId={cid}", token=ctx["teacher"])
    s = r.data or {}
    band_map = {b.get("name"): b.get("value") for b in (s.get("bands") or [])}
    chk.check(
        "14 课程统计：已出分 1 人，均分 88，及格率 100，最高/最低 88，80-89 段 1 人",
        r.status == 200
        and s.get("totalCount") == 31
        and s.get("gradedCount") == 1
        and s.get("ungradedCount") == 30
        and s.get("averageScore") == TEST_MARK
        and s.get("passRate") == 100
        and s.get("maxScore") == TEST_MARK
        and s.get("minScore") == TEST_MARK
        and band_map.get("80-89") == 1,
        f"data={ {k: s.get(k) for k in ('totalCount','gradedCount','ungradedCount','averageScore','passRate','maxScore','minScore')} } bands={band_map}",
    )

    # -- 15 学业画像 ---------------------------------------------------------
    r = api.request("GET", "/api/student/me/profile", token=ctx["test_student"])
    p = r.data or {}
    p_student = p.get("student") or {}
    p_academic = p.get("academic") or {}
    p_courses = p.get("courses") or []
    p_hit = next((c for c in p_courses if c.get("courseId") == cid), None)
    chk.check(
        "15a 学生查看本人学业画像：学号为 2026998，已出分 1 门，均分 88，含测试课程成绩",
        r.status == 200
        and p_student.get("sno") == TEST_STUDENT_SNO
        and p_academic.get("gradedCount") == 1
        and p_academic.get("averageScore") == TEST_MARK
        and p_hit is not None
        and p_hit.get("mark") == TEST_MARK,
        f"academic={p_academic}",
    )

    r = api.request("GET", f"/api/student/{TEST_STUDENT_SNO}/profile", token=admin)
    p2 = r.data or {}
    chk.check(
        "15b 管理员查看指定学生学业画像成功（含专业排名与学业状态）",
        r.status == 200
        and (p2.get("academic") or {}).get("majorRank", 0) >= 1
        and bool((p2.get("academic") or {}).get("standing")),
        f"academic={(p2.get('academic') or {})}",
    )

    r = api.request("GET", "/api/student/2026001/profile", token=ctx["test_student"])
    chk.check("15c 学生令牌查看他人学业画像返回 403", r.status == 403, f"status={r.status}")

    # -- 16 花名册导出 / 导入闭环 --------------------------------------------
    r = api.request("GET", f"/api/mark/roster/export?courseId={cid}", token=ctx["teacher"])
    roster_ok = r.status == 200 and len(r.body) > 1500 and r.body[:2] == b"PK"
    chk.check(f"16a 教师导出课程成绩花名册 xlsx（{len(r.body)} 字节）", roster_ok, f"status={r.status} len={len(r.body)}")

    if roster_ok:
        filename = f"{TEST_COURSE_NAME}-成绩花名册.xlsx"
        r = api.request(
            "POST",
            f"/api/mark/roster/import?courseId={cid}",
            token=ctx["teacher"],
            files=(filename, r.body, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
        )
        d = r.data or {}
        chk.check(
            "16b 原样回传花名册导入成功：读取 31 行，更新 1 条（2026998 的 88 分），空成绩跳过 30 条，无错误",
            r.status == 200
            and r.code == 0
            and d.get("totalRows") == 31
            and d.get("updated") == 1
            and d.get("skipped") == 30
            and (d.get("errors") or []) == [],
            f"status={r.status} code={r.code} data={d}",
        )

    # -- 17 已出分后不能退选 -------------------------------------------------
    r = api.request("DELETE", f"/api/course-selection/{cid}", token=ctx["test_student"])
    chk.check("17 已有成绩的课程退选被拒绝（提示「已录入成绩」）", r.code != 0 and "已录入成绩" in r.message, f"code={r.code} msg={r.message}")

    # -- 18 清理并确认 -------------------------------------------------------
    student_token, ctx["test_student"] = ctx["test_student"], None
    del student_token
    cleanup_test_data(api, admin, course_id=cid, verbose=True)
    chk.check(
        "18 清理完成：测试课程 / 测试教师 / 测试学生均已删除，演示数据未被改动",
        find_course_id(api, admin, TEST_COURSE_NAME) is None
        and find_teacher(api, admin, TEST_TEACHER_LOGIN) is None
        and not student_exists(api, admin, TEST_STUDENT_SNO),
        "清理后仍能查到测试数据",
    )

    r = api.request("GET", "/api/dashboard/overview", token=admin)
    d = r.data or {}
    chk.check(
        "19 清理后看板回到基线：4 专业 / 7 课程 / 120 学生 / 626 条选课记录",
        d.get("majorCount") == 4 and d.get("courseCount") == 7 and d.get("studentCount") == 120 and d.get("selectionCount") == 626,
        f"data={d}",
    )


def main() -> int:
    parser = argparse.ArgumentParser(description="学生成绩管理系统接口冒烟脚本")
    parser.add_argument("--base", default="http://localhost:5000", help="后端地址（默认 http://localhost:5000）")
    args = parser.parse_args()

    api = ApiClient(args.base)
    chk = Checker()
    started = time.time()

    # 先探测后端是否可达，避免一串连接错误
    try:
        api.request("GET", "/api/dashboard/overview")
    except urllib.error.URLError as err:
        print(f"[FAIL] 无法连接后端 {args.base}：{err}")
        return 1

    admin_token = None
    try:
        # 记录管理员令牌用于异常退出时的兜底清理
        probe = login(api, "admin", "Admin@123")
        if probe.code == 0 and probe.data:
            admin_token = probe.data.get("token")
        run(api, chk)
    except Exception as exc:  # noqa: BLE001 — 冒烟脚本需要兜底清理后再把异常抛出
        print(f"[ERROR] 主流程异常中止：{exc}")
        chk.rows.append((False, "主流程异常中止", str(exc)))
    finally:
        if admin_token:
            try:
                cleanup_test_data(api, admin_token, verbose=True)
            except Exception as exc:  # noqa: BLE001
                print(f"[清理] 兜底清理失败：{exc}")

    code = chk.summary()
    print(f"耗时 {time.time() - started:.1f} 秒；后端地址 {args.base}")
    print("结论：" + ("全部通过" if code == 0 else "存在失败项，请查看上面的失败明细"))
    return code


if __name__ == "__main__":
    sys.exit(main())
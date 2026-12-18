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


def find_group(data: dict | None, key: str) -> dict | None:
    """按分组 key 从全局搜索响应中取出对应分组。"""
    for group in (data or {}).get("groups") or []:
        if group.get("key") == key:
            return group
    return None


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
    ctx["test_teacher"] = r.data.get("token") if ok else None
    teacher_user = find_teacher(api, admin, TEST_TEACHER_LOGIN)
    ctx["test_teacher_id"] = teacher_user.get("userId") if teacher_user else None
    chk.check(
        "06c 管理员教师列表可查到 1098 及其用户编号",
        bool(teacher_user) and bool(ctx["test_teacher_id"]),
        f"teacher={teacher_user}",
    )

    # -- 07 管理员新增课程（编号自动生成 8 位） ------------------------------
    r = api.request(
        "POST",
        "/api/course",
        token=admin,
        body={
            "courseName": TEST_COURSE_NAME,
            "hours": TEST_COURSE_HOURS,
            "credit": TEST_COURSE_CREDIT,
            "teacherIds": [ctx["test_teacher_id"]],  # 任课教师 = 冒烟测试教师 1098
        },
    )
    cid = r.data if isinstance(r.data, str) else None
    ctx["course"] = cid
    chk.check(
        "07 管理员新增测试课程并指定任课教师，自动生成 8 位课程编号",
        r.status == 200 and r.code == 0 and bool(cid) and len(cid) == 8 and cid.isdigit(),
        f"status={r.status} code={r.code} msg={r.message} data={r.data}",
    )
    if not cid:
        raise RuntimeError("创建测试课程失败，后续步骤无法继续")
    r = api.request("GET", "/api/course/all", token=admin)
    created_course = next((c for c in (r.data or []) if c.get("courseId") == cid), None)
    teachers = (created_course or {}).get("teachers") or []
    chk.check(
        "07b 新课程默认成绩状态为草稿（Draft），任课教师包含 1098",
        created_course is not None
        and created_course.get("gradeStatus") == "Draft"
        and any(t.get("loginName") == TEST_TEACHER_LOGIN for t in teachers),
        f"course={created_course}",
    )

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

    # -- 12 成绩录入与校验（任课教师 1098；新流程：草稿 → 提交审核 → 审核锁定） --
    teacher_token = ctx["test_teacher"]
    r = api.request("GET", f"/api/mark/students?courseId={cid}", token=teacher_token)
    entry_rows = r.data or []
    chk.check(
        "12a 任课教师按课程加载名单：共 31 人（专业 30 人 + 测试学生），测试学生在名单内",
        r.status == 200 and len(entry_rows) == 31 and any(x.get("sno") == TEST_STUDENT_SNO for x in entry_rows),
        f"len={len(entry_rows)}",
    )

    r = api.request(
        "POST",
        "/api/mark/save",
        token=teacher_token,
        body={"courseId": cid, "items": [{"sno": TEST_STUDENT_SNO, "mark": TEST_MARK}]},
    )
    chk.check(
        "12b 任课教师在草稿状态保存测试学生成绩 88 分（返回 1 条）",
        r.status == 200 and r.code == 0 and r.data == 1,
        f"status={r.status} code={r.code} msg={r.message} data={r.data}",
    )

    r = api.request(
        "POST",
        "/api/mark/save",
        token=teacher_token,
        body={"courseId": cid, "items": [{"sno": TEST_STUDENT_SNO, "mark": 101}]},
    )
    chk.check("12c 成绩 101 超出 0-100 被拒绝", r.code != 0 and ("0 到 100" in r.message or "0-100" in r.message), f"code={r.code} msg={r.message}")

    r = api.request(
        "POST",
        "/api/mark/save",
        token=teacher_token,
        body={"courseId": cid, "items": [{"sno": "2026120", "mark": 70}]},
    )
    chk.check("12d 名单外学号（2026120 不在该课程名单）保存被拒绝", r.code != 0 and "未选修" in r.message, f"code={r.code} msg={r.message}")

    # 12e 非任课教师（1002）对该课程的所有管理操作均被服务端拒绝
    r = login(api, "1002", "1002@123")
    teacher2_token = r.data.get("token") if r.code == 0 and r.data else None
    chk.check("12e 非任课教师 1002 登录成功（用于越权对照）", bool(teacher2_token), f"code={r.code} msg={r.message}")
    if teacher2_token:
        denied_msg = "您不是该课程的任课教师"
        r = api.request("GET", f"/api/mark/students?courseId={cid}", token=teacher2_token)
        chk.check("12e-1 非任课教师读取名单 → 403", r.status == 403 and denied_msg in r.message, f"status={r.status} msg={r.message}")
        r = api.request("POST", "/api/mark/save", token=teacher2_token,
                        body={"courseId": cid, "items": [{"sno": TEST_STUDENT_SNO, "mark": 60}]})
        chk.check("12e-2 非任课教师保存成绩 → 403", r.status == 403 and denied_msg in r.message, f"status={r.status} msg={r.message}")
        r = api.request("GET", f"/api/mark/course-stats?courseId={cid}", token=teacher2_token)
        chk.check("12e-3 非任课教师查看课程统计 → 403", r.status == 403 and denied_msg in r.message, f"status={r.status} msg={r.message}")
        r = api.request("GET", f"/api/mark/roster/export?courseId={cid}", token=teacher2_token)
        chk.check("12e-4 非任课教师导出花名册 → 403", r.status == 403 and denied_msg in r.message, f"status={r.status} msg={r.message}")
        r = api.request("POST", f"/api/mark/submit?courseId={cid}", token=teacher2_token)
        chk.check("12e-5 非任课教师提交审核 → 403", r.status == 403 and denied_msg in r.message, f"status={r.status} msg={r.message}")
        r = api.request("GET", f"/api/mark/courses", token=teacher2_token)
        ids2 = [c.get("courseId") for c in (r.data or [])]
        chk.check("12e-6 教师 1002 成绩录入课程列表只含本人任课课程（不含测试课程）",
                  r.status == 200 and cid not in ids2 and "10000003" in ids2, f"ids={ids2}")
        # 12e-7 本人课程但已锁定（种子 10000003）→ 教师不能直接改
        r = api.request("POST", "/api/mark/save", token=teacher2_token,
                        body={"courseId": "10000003", "items": [{"sno": "2026001", "mark": 40}]})
        chk.check("12e-7 教师修改已锁定课程 10000003 的成绩被拒绝（提示已锁定）",
                  r.code != 0 and "已锁定" in r.message, f"code={r.code} msg={r.message}")
    # 验证越权保存未生效
    r = api.request("GET", f"/api/mark/students?courseId={cid}", token=teacher_token)
    mark_now = next((x.get("mark") for x in (r.data or []) if x.get("sno") == TEST_STUDENT_SNO), None)
    chk.check("12e-8 越权保存未落地：测试学生成绩仍为 88", mark_now == TEST_MARK, f"mark={mark_now}")

    # 12f 草稿成绩对学生不可见
    r = api.request("GET", "/api/mark/my-transcript", token=ctx["test_student"])
    hit = next((x for x in (r.data or {}).get("items") or [] if x.get("courseId") == cid), None)
    chk.check("12f 草稿状态学生成绩单不显示成绩（mark 为空）", r.status == 200 and hit is not None and hit.get("mark") is None, f"hit={hit}")

    # 12g/12h 花名册导出与导入（草稿阶段）
    r = api.request("GET", f"/api/mark/roster/export?courseId={cid}", token=teacher_token)
    roster_ok = r.status == 200 and len(r.body) > 1500 and r.body[:2] == b"PK"
    chk.check(f"12g 任课教师导出课程成绩花名册 xlsx（{len(r.body)} 字节）", roster_ok, f"status={r.status} len={len(r.body)}")

    if roster_ok:
        filename = f"{TEST_COURSE_NAME}-成绩花名册.xlsx"
        r = api.request(
            "POST",
            f"/api/mark/roster/import?courseId={cid}",
            token=teacher_token,
            files=(filename, r.body, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
        )
        d = r.data or {}
        chk.check(
            "12h 草稿状态原样回传花名册导入成功：读取 31 行，更新 1 条（2026998 的 88 分），空成绩跳过 30 条，无错误",
            r.status == 200
            and r.code == 0
            and d.get("totalRows") == 31
            and d.get("updated") == 1
            and d.get("skipped") == 30
            and (d.get("errors") or []) == [],
            f"status={r.status} code={r.code} data={d}",
        )

    # 12i ~ 12n 提交审核 → 审核锁定 工作流
    r = api.request("POST", f"/api/mark/submit?courseId={cid}", token=teacher_token)
    chk.check("12i 任课教师提交审核成功 → 待审核（Submitted）",
              r.status == 200 and r.code == 0 and (r.data or {}).get("gradeStatus") == "Submitted",
              f"status={r.status} code={r.code} data={r.data} msg={r.message}")

    r = api.request("GET", "/api/mark/my-transcript", token=ctx["test_student"])
    hit = next((x for x in (r.data or {}).get("items") or [] if x.get("courseId") == cid), None)
    chk.check("12j 待审核状态学生成绩单仍不显示成绩", hit is not None and hit.get("mark") is None, f"hit={hit}")

    r = api.request("POST", "/api/mark/save", token=teacher_token,
                    body={"courseId": cid, "items": [{"sno": TEST_STUDENT_SNO, "mark": 90}]})
    chk.check("12k 待审核期间教师修改成绩被拒绝（提示已提交审核）", r.code != 0 and "已提交审核" in r.message, f"code={r.code} msg={r.message}")

    r = api.request("POST", f"/api/mark/approve?courseId={cid}", token=teacher_token)
    chk.check("12l 教师调用审核通过 → 403", r.status == 403, f"status={r.status} msg={r.message}")

    r = api.request("POST", f"/api/mark/approve?courseId={cid}", token=admin)
    chk.check("12m 管理员审核通过成功 → 已锁定（Locked）",
              r.status == 200 and r.code == 0 and (r.data or {}).get("gradeStatus") == "Locked",
              f"status={r.status} code={r.code} data={r.data} msg={r.message}")

    r = api.request("POST", "/api/mark/save", token=teacher_token,
                    body={"courseId": cid, "items": [{"sno": TEST_STUDENT_SNO, "mark": 90}]})
    chk.check("12n 锁定后教师修改成绩被拒绝（提示已锁定）", r.code != 0 and "已锁定" in r.message, f"code={r.code} msg={r.message}")

    r = api.request("POST", "/api/mark/save", token=admin,
                    body={"courseId": cid, "items": [{"sno": TEST_STUDENT_SNO, "mark": 90}]})
    chk.check("12o 锁定后管理员也不能直接改成绩（提示先退回重审）", r.code != 0 and "退回重审" in r.message, f"code={r.code} msg={r.message}")

    # 12p ~ 12s 退回重审 → 解锁可改 → 重新提交并审核通过
    r = api.request("POST", f"/api/mark/reject?courseId={cid}", token=admin)
    chk.check("12p 管理员退回重审成功 → 草稿（Draft）",
              r.status == 200 and r.code == 0 and (r.data or {}).get("gradeStatus") == "Draft",
              f"status={r.status} code={r.code} data={r.data} msg={r.message}")
    r = api.request("POST", "/api/mark/save", token=teacher_token,
                    body={"courseId": cid, "items": [{"sno": TEST_STUDENT_SNO, "mark": TEST_MARK}]})
    chk.check("12q 退回后任课教师可重新保存成绩", r.status == 200 and r.code == 0 and r.data == 1, f"code={r.code} msg={r.message}")
    r = api.request("POST", f"/api/mark/submit?courseId={cid}", token=teacher_token)
    ok_submit = r.status == 200 and r.code == 0
    r2 = api.request("POST", f"/api/mark/approve?courseId={cid}", token=admin)
    chk.check("12r 再次提交并审核通过 → 已锁定",
              ok_submit and r2.status == 200 and r2.code == 0 and (r2.data or {}).get("gradeStatus") == "Locked",
              f"submit={ok_submit} approve={r2.status}/{r2.code}")

    # -- 13 学生成绩单与 OpenXML 导出 -----------------------------------------
    r = api.request("GET", "/api/mark/my-transcript", token=ctx["test_student"])
    d = r.data or {}
    items = d.get("items") or []
    hit = next((x for x in items if x.get("courseId") == cid), None)
    chk.check(
        "13a 审核锁定后学生成绩单可见测试课程成绩 88，绩点非空",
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
    r = api.request("GET", f"/api/mark/course-stats?courseId={cid}", token=teacher_token)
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

    # -- 16 花名册导出/导入已前移至 12g/12h（需在草稿阶段进行，锁定后禁止覆盖） --

    # -- 17 已出分后不能退选 -------------------------------------------------
    r = api.request("DELETE", f"/api/course-selection/{cid}", token=ctx["test_student"])
    chk.check("17 已有成绩的课程退选被拒绝（提示「已录入成绩」）", r.code != 0 and "已录入成绩" in r.message, f"code={r.code} msg={r.message}")

    # -- 18 全局搜索 ---------------------------------------------------------
    r = api.request("GET", "/api/search?keyword=admin")
    chk.check("18a 匿名访问全局搜索返回 401", r.status == 401, f"status={r.status}")

    r = api.request("GET", "/api/search?keyword=2026001", token=admin)
    student_group = find_group(r.data, "student")
    student_items = (student_group or {}).get("items") or []
    chk.check(
        "18b 管理员搜索学号 2026001：命中 student 分组，条目路由 /basic/student 且 query.sno=2026001",
        r.status == 200
        and r.code == 0
        and student_group is not None
        and student_items
        and student_items[0].get("route") == "/basic/student"
        and (student_items[0].get("query") or {}).get("sno") == "2026001",
        f"data={r.data}",
    )

    r = api.request("GET", f"/api/search?keyword={urllib.parse.quote('冒烟')}", token=ctx["test_teacher"])
    teacher_groups = {g.get("key"): g for g in ((r.data or {}).get("groups") or [])}
    course_items = (teacher_groups.get("course") or {}).get("items") or []
    chk.check(
        "18c 任课教师搜索「冒烟」：命中本人课程分组（label 我的课程），路由 /score/entry，不含 student 分组",
        r.status == 200
        and r.code == 0
        and "course" in teacher_groups
        and (teacher_groups.get("course") or {}).get("label") == "我的课程（成绩录入）"
        and course_items
        and course_items[0].get("route") == "/score/entry"
        and "student" not in teacher_groups,
        f"groups={list(teacher_groups)}",
    )

    r = api.request("GET", f"/api/search?keyword={urllib.parse.quote('冒烟')}", token=ctx["teacher"])
    t1_groups = {g.get("key"): g for g in ((r.data or {}).get("groups") or [])}
    chk.check(
        "18e 非任课教师 1001 搜索「冒烟」：不命中任何课程（看不到他人的教学班）",
        r.status == 200 and r.code == 0 and "course" not in t1_groups,
        f"groups={list(t1_groups)}",
    )

    if teacher2_token:
        r = api.request("GET", f"/api/search?keyword={urllib.parse.quote('数据')}", token=teacher2_token)
        g = find_group(r.data, "course")
        ids = [((i.get("query") or {}).get("courseId")) for i in ((g or {}).get("items") or [])]
        chk.check(
            "18f 教师 1002 搜索「数据」：课程分组仅本人课程（10000003 数据库原理），不含 10000002 数据结构",
            r.status == 200 and ids == ["10000003"],
            f"ids={ids} data={r.data}",
        )

    r = api.request("GET", f"/api/search?keyword={urllib.parse.quote('冒烟')}", token=ctx["test_student"])
    student_search_groups = {g.get("key"): g for g in ((r.data or {}).get("groups") or [])}
    chk.check(
        "18d 测试学生搜索「冒烟」：命中 score 分组，不含 student/account 分组",
        r.status == 200
        and r.code == 0
        and "score" in student_search_groups
        and "student" not in student_search_groups
        and "account" not in student_search_groups,
        f"groups={list(student_search_groups)}",
    )

    # -- 19 公告闭环 ---------------------------------------------------------
    announcement_id = None
    try:
        ts = time.strftime("%Y%m%d%H%M%S")
        title = f"冒烟测试公告-{ts}"
        r = api.request(
            "POST",
            "/api/announcement",
            token=admin,
            body={
                "title": title,
                "category": "教务通知",
                "targetRole": None,
                "content": "这是冒烟脚本自动创建的测试公告，用于校验公告发布、可见性与撤回闭环。",
                "pinned": False,
                "publishNow": False,
            },
        )
        announcement_id = r.data if isinstance(r.data, (int, str)) else None
        chk.check(
            "19a 管理员新建公告（草稿），返回公告 id",
            r.status == 200 and r.code == 0 and announcement_id is not None,
            f"status={r.status} code={r.code} data={r.data}",
        )

        r = api.request(
            "GET",
            f"/api/announcement/list?keyword={urllib.parse.quote(title)}&page=1&pageSize=10",
            token=ctx["test_student"],
        )
        chk.check(
            "19b 草稿公告对学生不可见：列表 total=0",
            r.status == 200 and r.code == 0 and (r.data or {}).get("total") == 0,
            f"data={r.data}",
        )

        if announcement_id is not None:
            r = api.request("POST", f"/api/announcement/{announcement_id}/publish", token=admin)
            chk.check(
                "19c 管理员发布公告成功",
                r.status == 200 and r.code == 0,
                f"status={r.status} code={r.code} msg={r.message}",
            )

            r = api.request(
                "GET",
                f"/api/announcement/list?keyword={urllib.parse.quote(title)}&page=1&pageSize=10",
                token=ctx["test_student"],
            )
            list_data = r.data or {}
            list_ids = [item.get("id") for item in (list_data.get("items") or [])]
            chk.check(
                "19c 发布后学生列表命中公告，详情可访问",
                r.status == 200
                and r.code == 0
                and list_data.get("total", 0) >= 1
                and announcement_id in list_ids,
                f"total={list_data.get('total')} ids={list_ids}",
            )
            r = api.request("GET", f"/api/announcement/{announcement_id}", token=ctx["test_student"])
            chk.check("19c 学生查看公告详情 code=0", r.status == 200 and r.code == 0, f"status={r.status} code={r.code}")

            r = api.request("GET", "/api/announcement/manage", token=ctx["test_student"])
            chk.check("19d 学生访问公告管理接口返回 403", r.status == 403, f"status={r.status}")

            r = api.request("POST", f"/api/announcement/{announcement_id}/withdraw", token=admin)
            chk.check(
                "19e 管理员撤回公告成功",
                r.status == 200 and r.code == 0,
                f"status={r.status} code={r.code} msg={r.message}",
            )
            r = api.request("GET", f"/api/announcement/{announcement_id}", token=ctx["test_student"])
            chk.check(
                "19e 撤回后学生查看详情返回 404 或 code!=0",
                r.status == 404 or r.code != 0,
                f"status={r.status} code={r.code}",
            )
    finally:
        if announcement_id is not None:
            r = api.request("DELETE", f"/api/announcement/{announcement_id}", token=admin)
            chk.check(
                "19f 删除测试公告",
                r.status == 200 and r.code == 0,
                f"status={r.status} code={r.code} msg={r.message}",
            )

    # -- 20 教务设置与选课规则 -----------------------------------------------
    r = api.request("GET", "/api/settings", token=ctx["test_student"])
    chk.check("20a 学生访问教务设置返回 403", r.status == 403, f"status={r.status}")

    r = api.request("GET", "/api/settings", token=admin)
    settings_data = r.data or {}
    chk.check(
        "20a 管理员读取教务设置，学期名称非空",
        r.status == 200 and r.code == 0 and bool(settings_data.get("term")),
        f"data={settings_data}",
    )

    rules_token = ctx["test_student"] or ctx["student"]
    r = api.request("GET", "/api/course-selection/rules", token=rules_token)
    chk.check(
        "20b 测试学生读取选课规则，默认窗口开放",
        r.status == 200 and r.code == 0 and r.data and r.data.get("windowOpen") is True,
        f"data={r.data}",
    )

    original_settings = {
        "term": settings_data.get("term"),
        "selectionWindowStart": settings_data.get("selectionWindowStart"),
        "selectionWindowEnd": settings_data.get("selectionWindowEnd"),
        "maxCredits": settings_data.get("maxCredits"),
    }
    try:
        now_ts = time.time()
        past_start = time.strftime("%Y-%m-%dT%H:%M:%S", time.localtime(now_ts - 2 * 3600))
        past_end = time.strftime("%Y-%m-%dT%H:%M:%S", time.localtime(now_ts - 3600))
        r = api.request(
            "PUT",
            "/api/settings",
            token=admin,
            body={
                "term": original_settings["term"],
                "selectionWindowStart": past_start,
                "selectionWindowEnd": past_end,
                "maxCredits": None,
            },
        )
        chk.check(
            "20c 管理员设置已关闭的选课窗口（过去时间）保存成功",
            r.status == 200 and r.code == 0,
            f"status={r.status} code={r.code} msg={r.message}",
        )

        r = api.request("GET", "/api/course-selection/rules", token=rules_token)
        chk.check(
            "20c 窗口关闭后学生规则 windowOpen=false",
            r.status == 200 and r.code == 0 and r.data and r.data.get("windowOpen") is False,
            f"data={r.data}",
        )

        # 测试学生已选完全部培养计划课程：临时新增一门不在计划内的课程，用于验证“窗口关闭不可选课”
        temp_course_id = None
        try:
            created = api.request(
                "POST",
                "/api/course",
                token=admin,
                body={"courseName": "冒烟规则校验课程", "hours": 16, "credit": 1, "capacity": None},
            )
            if created.status == 200 and created.code == 0 and isinstance(created.data, str):
                temp_course_id = created.data

            avail = api.request("GET", "/api/course-selection/available", token=rules_token)
            avail_items = avail.data or []
            target = next((c for c in avail_items if c.get("courseId") == temp_course_id), None)
            if target:
                r = api.request(
                    "POST",
                    "/api/course-selection",
                    token=rules_token,
                    body={"courseId": target.get("courseId")},
                )
                chk.check(
                    "20c 窗口关闭时选课被拒绝（提示「不在选课开放时间」）",
                    r.code != 0 and "不在选课开放时间" in r.message,
                    f"code={r.code} msg={r.message}",
                )
            else:
                chk.check(
                    "20c 窗口关闭时选课被拒绝（提示「不在选课开放时间」）",
                    False,
                    "无可选课程可断言",
                )
        finally:
            if temp_course_id:
                api.request("DELETE", f"/api/course/{temp_course_id}", token=admin)
    finally:
        restore_body = {
            "term": original_settings["term"],
            "selectionWindowStart": original_settings["selectionWindowStart"],
            "selectionWindowEnd": original_settings["selectionWindowEnd"],
            "maxCredits": original_settings["maxCredits"],
        }
        api.request("PUT", "/api/settings", token=admin, body=restore_body)
        r = api.request("GET", "/api/course-selection/rules", token=rules_token)
        chk.check(
            "20c 恢复教务设置后选课规则 windowOpen=true",
            r.status == 200 and r.code == 0 and r.data and r.data.get("windowOpen") is True,
            f"data={r.data}",
        )

    # -- 21 操作日志 ---------------------------------------------------------
    r = api.request("GET", "/api/audit/list?page=1&pageSize=5", token=admin)
    audit_items = (r.data or {}).get("items") or []
    chk.check(
        "21a 管理员查询操作日志：total>=1，首条含 action/path/success 字段",
        r.status == 200
        and r.code == 0
        and (r.data or {}).get("total", 0) >= 1
        and audit_items
        and all(k in audit_items[0] for k in ("action", "path", "success")),
        f"data={r.data}",
    )

    r = api.request("GET", "/api/audit/list", token=ctx["test_student"])
    chk.check("21b 学生查询操作日志返回 403", r.status == 403, f"status={r.status}")

    r = api.request("GET", f"/api/audit/list?keyword={urllib.parse.quote('发布公告')}&page=1&pageSize=10", token=admin)
    chk.check(
        "21c 按关键词「发布公告」查询到 19c 发布的公告日志",
        r.status == 200 and r.code == 0 and (r.data or {}).get("total", 0) >= 1,
        f"data={r.data}",
    )

    # -- 22 权限加固专项（v9）：看板/课表/搜索范围、先修课、账号安全 ----------
    # 22a 学生不能访问任何看板数据
    student_denied = []
    for path in ("/api/dashboard/overview", "/api/dashboard/charts", "/api/dashboard/course-analysis", "/api/dashboard/insights"):
        r = api.request("GET", path, token=ctx["test_student"])
        student_denied.append(r.status == 403)
    chk.check("22a 学生令牌访问看板 overview/charts/course-analysis/insights 全部 403", all(student_denied), f"{student_denied}")

    if teacher2_token:
        # 22b 教师看板仅本人任课课程（1002：数据库原理 10000003 + 高等数学 10000007）
        r = api.request("GET", "/api/dashboard/overview", token=teacher2_token)
        d = r.data or {}
        chk.check(
            "22b-1 教师 1002 看板概览：仅本人 2 门课程，不返回教师数（teacherCount=0）",
            r.status == 200 and r.code == 0 and d.get("courseCount") == 2 and d.get("teacherCount") == 0,
            f"data={d}",
        )
        r = api.request("GET", "/api/dashboard/charts", token=teacher2_token)
        d = r.data or {}
        names = sorted(x.get("name") for x in (d.get("selectionsByCourse") or []))
        chk.check(
            "22b-2 教师 1002 看板图表：选课分布仅本人课程（数据库原理、高等数学），不含专业均分",
            r.status == 200 and names == sorted(["数据库原理", "高等数学"]) and (d.get("averageByMajor") or []) == [],
            f"names={names} avgByMajor={d.get('averageByMajor')}",
        )
        r = api.request("GET", "/api/dashboard/course-analysis", token=teacher2_token)
        ids = sorted(x.get("courseId") for x in (r.data or []))
        chk.check("22b-3 教师 1002 课程分析仅本人课程 10000003/10000007",
                  r.status == 200 and ids == ["10000003", "10000007"], f"ids={ids}")

        # 22c 教师课表仅本人课程；不能查看他人课程的排课
        r = api.request("GET", "/api/schedule/timetable", token=teacher2_token)
        d = r.data or {}
        ids = sorted({s.get("courseId") for s in (d.get("slots") or [])})
        chk.check(
            "22c-1 教师 1002 课表仅包含本人任课课程（10000003/10000007），不含全校其他课程",
            r.status == 200 and d.get("role") == "教师" and ids == ["10000003", "10000007"],
            f"ids={ids}",
        )
        r = api.request("GET", "/api/schedule/course/10000001", token=teacher2_token)
        chk.check("22c-2 教师 1002 查看非任课课程 10000001 的排课 → 403", r.status == 403, f"status={r.status}")

    # 22d 选课先修规则（学生 2026001：数据库原理 40 分不及格 → 软件工程 10000006 被先修阻断；高等数学 10000007 无先修）
    r = api.request("GET", "/api/course-selection/available", token=ctx["student"])
    avail = {c.get("courseId"): c for c in (r.data or [])}
    sg = avail.get("10000006") or {}
    gs = avail.get("10000007") or {}
    chk.check(
        "22d-1 可选课程列表：软件工程标记先修未通过（须先修《数据库原理》），高等数学无先修限制",
        r.status == 200
        and sg.get("prerequisiteBlocked") is True
        and "数据库原理" in (sg.get("prerequisiteMessage") or "")
        and gs.get("prerequisiteBlocked") is False,
        f"sg={sg} gs={gs}",
    )
    r = api.request("POST", "/api/course-selection", token=ctx["student"], body={"courseId": "10000006"})
    chk.check(
        "22d-2 学生选修为先修未通过的软件工程 → 被拒绝（提示先修课程未通过）",
        r.code != 0 and "先修课程未通过" in r.message and "数据库原理" in r.message,
        f"code={r.code} msg={r.message}",
    )
    r = api.request("POST", "/api/course-selection", token=ctx["student"], body={"courseId": "10000007"})
    added = r.status == 200 and r.code == 0
    chk.check("22d-3 学生选修无先修限制的高等数学成功（测后恢复）", added, f"code={r.code} msg={r.message}")
    if added:
        r = api.request("DELETE", "/api/course-selection/10000007", token=ctx["student"])
        chk.check("22d-4 清理：退选高等数学恢复基线", r.status == 200 and r.code == 0, f"code={r.code} msg={r.message}")

    # 22e 账号停用后旧令牌立即失效（用测试教师 1098，测后恢复）
    if ctx.get("test_teacher_id"):
        r = api.request("POST", f"/api/user/{ctx['test_teacher_id']}/toggle-available", token=admin)
        toggled = r.status == 200 and r.code == 0
        r = api.request("GET", "/api/mark/courses", token=teacher_token)
        chk.check("22e-1 账号停用后旧令牌访问受保护接口立即返回 401", toggled and r.status == 401, f"toggled={toggled} status={r.status}")
        r = api.request("POST", f"/api/user/{ctx['test_teacher_id']}/toggle-available", token=admin)
        ok_restore = r.status == 200 and r.code == 0
        r = api.request("GET", "/api/mark/courses", token=teacher_token)
        chk.check("22e-2 恢复启用后旧令牌重新可用（200）", ok_restore and r.status == 200, f"restore={ok_restore} status={r.status}")

    # 22f 登录失败节流：同一登录名连续 5 次密码错误后第 6 次返回 429（用不存在的登录名，避免锁死演示账号）
    lock_name = "smoke_lock_probe_x"
    statuses = []
    for _ in range(5):
        r = login(api, lock_name, "definitely-wrong")
        statuses.append(r.status)
    r6 = login(api, lock_name, "definitely-wrong")
    chk.check(
        "22f 连续 5 次登录失败（401）后第 6 次返回 429 并提示临时锁定",
        statuses == [401] * 5 and r6.status == 429 and "登录失败次数过多" in r6.message,
        f"statuses={statuses} sixth={r6.status} msg={r6.message}",
    )

    # -- 23 清理并确认 -------------------------------------------------------
    student_token, ctx["test_student"] = ctx["test_student"], None
    del student_token
    cleanup_test_data(api, admin, course_id=cid, verbose=True)
    chk.check(
        "23 清理完成：测试课程 / 测试教师 / 测试学生均已删除，演示数据未被改动",
        find_course_id(api, admin, TEST_COURSE_NAME) is None
        and find_teacher(api, admin, TEST_TEACHER_LOGIN) is None
        and not student_exists(api, admin, TEST_STUDENT_SNO),
        "清理后仍能查到测试数据",
    )

    r = api.request("GET", "/api/dashboard/overview", token=admin)
    d = r.data or {}
    chk.check(
        "24 清理后看板回到基线：4 专业 / 7 课程 / 120 学生 / 626 条选课记录",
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
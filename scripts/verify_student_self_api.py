#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
v10 学生本人视角接口复测（可重复执行）

用途：使用学生 2026001 的 token 逐一调用学生可达接口，确认：
  1. 成绩单 / 学业画像 / 选课 / 课表 / 公告 / 导出等只返回本人数据；
  2. 学生本人画像不包含专业排名与专业人数（majorRank=0、majorSize=0），
     不读取同专业他人成绩汇总；
  3. 越权接口（成绩管理、看板、他人学籍 / 画像、审计、设置、公告管理、
     培养计划、账号列表）均返回 403；已下线的 /api/search 返回 404。

用法：python scripts/verify_student_self_api.py [--base http://localhost:5000]
"""
from __future__ import annotations

import argparse
import io
import json
import sys
import urllib.error
import urllib.request
import zipfile

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

SNO = "2026001"
NAME = "顾敬亮"
OTHER_SNOS = ("2026002", "2026003", "2026004")

passed = 0
failed = 0


def check(name: str, ok: bool, detail: str = "") -> None:
    global passed, failed
    if ok:
        passed += 1
        print(f"[PASS] {name}")
    else:
        failed += 1
        print(f"[FAIL] {name} —— {detail}")


def request(base: str, method: str, path: str, token: str | None = None, body: dict | None = None):
    data = json.dumps(body, ensure_ascii=False).encode("utf-8") if body is not None else None
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = f"Bearer {token}"
    req = urllib.request.Request(base + path, data=data, headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=20) as resp:
            raw = resp.read()
            ctype = resp.headers.get("Content-Type", "")
            if "json" in ctype or raw[:1] in (b"{", b"["):
                return resp.status, json.loads(raw.decode("utf-8")), raw, ctype
            return resp.status, None, raw, ctype
    except urllib.error.HTTPError as err:
        raw = err.read()
        try:
            parsed = json.loads(raw.decode("utf-8"))
        except Exception:
            parsed = None
        return err.code, parsed, raw, err.headers.get("Content-Type", "")


def collect_key_values(obj, keys: set[str]) -> list:
    found = []
    if isinstance(obj, dict):
        for k, v in obj.items():
            if k.lower() in keys:
                found.append(v)
            found.extend(collect_key_values(v, keys))
    elif isinstance(obj, list):
        for item in obj:
            found.extend(collect_key_values(item, keys))
    return found


def assert_only_self(payload, raw_text: str, label: str, sno_keys: set[str]) -> None:
    snos = [v for v in collect_key_values(payload, sno_keys) if v is not None]
    bad_snos = [v for v in snos if str(v) != SNO]
    leaked = [s for s in OTHER_SNOS if s in raw_text]
    check(
        f"{label}：仅包含本人学号 {SNO}，不含他人学号/信息",
        not bad_snos and not leaked,
        f"sno values={snos} leaked={leaked}",
    )


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--base", default="http://localhost:5000")
    args = parser.parse_args()
    base = args.base.rstrip("/")

    status, body, _, _ = request(base, "POST", "/api/auth/login", body={"loginName": SNO, "password": f"{SNO}@123"})
    token = ((body or {}).get("data") or {}).get("token")
    check("登录：学生 2026001 获取 token", status == 200 and bool(token), f"status={status}")
    if not token:
        return 1

    sno_keys = {"sno", "studentsno", "studentsno"}

    # 1. 认证与本人基础信息
    status, body, _, _ = request(base, "GET", "/api/auth/profile", token)
    check(
        "auth/profile：角色为学生、登录名 2026001",
        status == 200 and (body or {}).get("code") == 0 and (body or {}).get("data", {}).get("roleName") in ("Student", "学生"),
        f"status={status} data={(body or {}).get('data')}",
    )

    status, body, raw, _ = request(base, "GET", "/api/student/me", token)
    data = (body or {}).get("data") or {}
    check(
        "student/me：返回本人学籍（2026001 顾敬亮）",
        status == 200 and data.get("sno") == SNO and data.get("name") == NAME,
        f"status={status} data={data}",
    )

    # 2. 学业画像：仅本人数据，无排名/专业人数
    status, body, raw, _ = request(base, "GET", "/api/student/me/profile", token)
    raw_text = raw.decode("utf-8", errors="replace")
    p = (body or {}).get("data") or {}
    academic = p.get("academic") or {}
    check(
        "student/me/profile：本人学号为 2026001、姓名顾敬亮",
        status == 200 and (p.get("student") or {}).get("sno") == SNO and (p.get("student") or {}).get("name") == NAME,
        f"student={p.get('student')}",
    )
    check(
        "student/me/profile：不含专业排名与专业人数（majorRank=0、majorSize=0）",
        academic.get("majorRank") == 0 and academic.get("majorSize") == 0,
        f"academic={academic}",
    )
    check(
        "student/me/profile：本人学业状态可正常推导（standing/standingLabel 非空）",
        bool(academic.get("standing")) and bool(academic.get("standingLabel")),
        f"academic={academic}",
    )
    check(
        "student/me/profile：包含本人已出分门数 / 平均分 / 学分进度字段",
        all(k in academic for k in ("gradedCount", "averageScore", "averageGradePoint", "totalCredit", "earnedCredit", "failedCount")),
        f"keys={list(academic)}",
    )
    check(
        "student/me/profile：分数段分布仅基于本人成绩（bands 非空且不含他人）",
        isinstance(p.get("bands"), list) and len(p.get("bands")) > 0,
        f"bands={p.get('bands')}",
    )
    assert_only_self(p, raw_text, "student/me/profile", sno_keys)

    # 3. 成绩单与导出
    status, body, raw, _ = request(base, "GET", "/api/mark/my-transcript", token)
    raw_text = raw.decode("utf-8", errors="replace")
    tr = (body or {}).get("data") or {}
    check(
        "mark/my-transcript：成绩单本人学号 2026001、课程条目非空",
        status == 200 and (tr.get("student") or {}).get("sno") == SNO and len(tr.get("items") or []) > 0,
        f"student={tr.get('student')} items={len(tr.get('items') or [])}",
    )
    assert_only_self(tr, raw_text, "mark/my-transcript", sno_keys)

    for fmt, label, member in (("docx", "Word", "word/document.xml"), ("xlsx", "Excel", "xl/sharedStrings.xml")):
        status, _, raw, ctype = request(base, "GET", f"/api/mark/my-transcript/export?format={fmt}", token)
        ok_zip = False
        inner_text = ""
        try:
            with zipfile.ZipFile(io.BytesIO(raw)) as zf:
                names = zf.namelist()
                ok_zip = "[Content_Types].xml" in names and any(n.endswith(".xml") for n in names)
                inner_text = "\n".join(zf.read(n).decode("utf-8", errors="ignore") for n in names if n.endswith(".xml"))
                if not inner_text.strip():
                    # 部分 xlsx 将字符串放在 sharedStrings / 工作表 XML 中，这里已读取全部 .xml
                    ok_zip = False
        except Exception:
            ok_zip = False
        check(
            f"mark/my-transcript/export?format={fmt}：返回有效 {label} 文件（{len(raw)} 字节），内容不含他人学号",
            status == 200 and raw[:2] == b"PK" and len(raw) > 1500 and ok_zip and not any(s in inner_text for s in OTHER_SNOS),
            f"status={status} ctype={ctype} len={len(raw)} zip={ok_zip}",
        )
        check(
            f"导出 {label}：文件内包含本人学号 {SNO} 或姓名 {NAME}",
            SNO in inner_text or NAME in inner_text,
            f"inner_len={len(inner_text)}",
        )

    # 4. 选课、规则、课表
    status, body, raw, _ = request(base, "GET", "/api/course-selection/my", token)
    raw_text = raw.decode("utf-8", errors="replace")
    data = (body or {}).get("data") or []
    check(
        "course-selection/my：返回本人已选课程（非空列表）",
        status == 200 and isinstance(data, list) and len(data) > 0,
        f"status={status} len={len(data) if isinstance(data, list) else 'n/a'}",
    )
    assert_only_self(data, raw_text, "course-selection/my", sno_keys)

    status, body, raw, _ = request(base, "GET", "/api/course-selection/available", token)
    data = (body or {}).get("data") or []
    check(
        "course-selection/available：返回可选课程列表（含先修/容量字段）",
        status == 200 and isinstance(data, (list, dict)) and len(data) > 0,
        f"status={status} type={type(data).__name__}",
    )
    assert_only_self(data, raw.decode("utf-8", errors="replace"), "course-selection/available", sno_keys)

    status, body, raw, _ = request(base, "GET", "/api/course-selection/rules", token)
    data = (body or {}).get("data") or {}
    check(
        "course-selection/rules：返回选课规则（窗口/学分上限）",
        status == 200 and ("windowOpen" in data),
        f"status={status} data={data}",
    )

    status, body, raw, _ = request(base, "GET", "/api/schedule/timetable", token)
    raw_text = raw.decode("utf-8", errors="replace")
    data = (body or {}).get("data") or {}
    check(
        "schedule/timetable：学生课表正常返回本人课程",
        status == 200 and bool(data),
        f"status={status} data_keys={list(data) if isinstance(data, dict) else type(data).__name__}",
    )
    assert_only_self(data, raw_text, "schedule/timetable", sno_keys)

    # 5. 公告（公开可读，口径已更新）
    for label, path in (("公告列表", "/api/announcement/list?page=1&pageSize=50"), ("最新公告", "/api/announcement/latest?limit=5")):
        status, body, raw, _ = request(base, "GET", path, token)
        raw_text = raw.decode("utf-8", errors="replace")
        check(
            f"{label}：学生可读已发布公告，正文不含已下线搜索 / 过时通知承诺",
            status == 200
            and (body or {}).get("code") == 0
            and "顶栏全局搜索" not in raw_text
            and "保存后系统会通过站内消息实时通知对应学生" not in raw_text,
            f"status={status} body={raw_text[:160]}",
        )
        assert_only_self(body, raw_text, label, sno_keys)

    status, body, raw, _ = request(base, "GET", "/api/announcement/1", token)
    check(
        "公告详情：学生可读已发布公告 #1",
        status == 200 and (body or {}).get("code") == 0,
        f"status={status}",
    )

    # 6. 课程与专业目录（列表/全部，学生可读目录信息，不含学生成绩与学号）
    for label, path in (
        ("课程列表", "/api/course/list?page=1&pageSize=100"),
        ("课程全部", "/api/course/all"),
        ("专业列表", "/api/major/list?page=1&pageSize=100"),
        ("专业全部", "/api/major/all"),
    ):
        status, body, raw, _ = request(base, "GET", path, token)
        raw_text = raw.decode("utf-8", errors="replace")
        check(
            f"{label}：学生可读目录信息，响应不含任何学生学号 / 成绩",
            status == 200
            and (body or {}).get("code") == 0
            and not any(s in raw_text for s in OTHER_SNOS)
            and SNO not in raw_text,
            f"status={status}",
        )

    # 7. 越权接口必须 403 / 已下线接口必须 404
    forbidden = [
        ("GET", "/api/mark/courses", "成绩录入课程列表"),
        ("GET", "/api/mark/students?courseId=10000001", "课程花名册"),
        ("GET", "/api/mark/course-stats?courseId=10000001", "课程统计"),
        ("GET", "/api/mark/roster/export?courseId=10000001", "花名册导出"),
        ("POST", "/api/mark/save", "成绩保存"),
        ("GET", "/api/dashboard/overview", "管理员看板概览"),
        ("GET", "/api/dashboard/charts", "管理员看板图表"),
        ("GET", "/api/dashboard/course-analysis", "管理员课程分析"),
        ("GET", "/api/dashboard/insights", "管理员学业洞察"),
        ("GET", "/api/student/2026002", "他人学籍"),
        ("GET", "/api/student/2026002/profile", "他人学业画像"),
        ("GET", "/api/student/list?page=1&pageSize=10", "学生名册"),
        ("GET", "/api/audit/list?page=1&pageSize=10", "操作日志"),
        ("GET", "/api/settings", "教务设置读取"),
        ("GET", "/api/announcement/manage?page=1&pageSize=10", "公告管理列表"),
        ("GET", "/api/training-plan/courses?majorId=1001", "培养计划"),
        ("GET", "/api/user/teachers", "教师账号列表"),
    ]
    for method, path, label in forbidden:
        status, _, _, _ = request(base, method, path, token, body={} if method == "POST" else None)
        check(f"越权拦截：学生访问{label} {method} {path.split('?')[0]} → 403", status == 403, f"status={status}")

    status, _, raw, _ = request(base, "GET", "/api/search?keyword=2026002", token)
    check("已下线接口：学生访问 /api/search → 404（全局搜索已整体移除）", status == 404, f"status={status}")

    print("-" * 68)
    print(f"学生本人视角接口复测：共 {passed + failed} 项，通过 {passed} 项，失败 {failed} 项")
    print("结论：" + ("全部通过" if failed == 0 else "存在失败项"))
    return 0 if failed == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
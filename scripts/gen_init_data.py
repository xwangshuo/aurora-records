# -*- coding: utf-8 -*-
"""
学生成绩管理系统 - 初始化数据生成脚本

用途：依据 reference/ 下的姓名库与业务规则，生成 database/02_init_data.sql。
规则：
  - 4 个示例专业（4 位编号）
  - 7 门示例课程（8 位编号）
  - 每个专业 30 名学生，共 120 名；出生日期随机，19-21 岁
  - 姓名取自男/女生姓名库，组合不重复
  - 1 个管理员 admin/Admin@123
  - 3 个教师，工号 4 位，密码 工号@123
  - 学生账号：登录名=学号，密码 学号@123
  - 每个学生 5 门本专业计划课程 + 0–2 门跨专业选修，约 70% 已出分
  - 密码与 C# 端 PasswordHasher 一致：PBKDF2-HMAC-SHA256，16 字节盐、32 字节哈希、
    迭代 100_000 次，存储格式 PBKDF2$<迭代次数>$<盐Base64>$<哈希Base64>
输出：database/02_init_data.sql（UTF-8 带 BOM，CRLF）
"""

import base64
import hashlib
import io
import os
import random

BASE_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REF_DIR = os.path.join(BASE_DIR, 'reference')
OUT_FILE = os.path.join(BASE_DIR, 'database', '02_init_data.sql')

random.seed(20261005)

# 密码哈希参数（须与 backend/src/StudentScore.Domain/Common/PasswordHasher.cs 保持一致）
PBKDF2_ITERATIONS = 100_000
PBKDF2_SALT_SIZE = 16
PBKDF2_HASH_SIZE = 32


def make_password_hasher(salt_rng):
    """生成确定性 PBKDF2 哈希函数：盐由给定的种子随机数发生器顺序派生。"""

    def hash_password(password):
        salt = salt_rng.randbytes(PBKDF2_SALT_SIZE)
        digest = hashlib.pbkdf2_hmac(
            'sha256', password.encode('utf-8'), salt,
            PBKDF2_ITERATIONS, dklen=PBKDF2_HASH_SIZE)
        return 'PBKDF2$%d$%s$%s' % (
            PBKDF2_ITERATIONS,
            base64.b64encode(salt).decode('ascii'),
            base64.b64encode(digest).decode('ascii'))

    return hash_password

# ---------------------------------------------------------------- 基础数据

MAJORS = [
    ('1001', '计算机科学与技术'),
    ('1002', '软件工程'),
    ('1003', '信息管理与信息系统'),
    ('1004', '数据科学与大数据技术'),
]

COURSES = [
    ('10000001', 'C语言程序设计', 64, 4.0),
    ('10000002', '数据结构', 72, 4.5),
    ('10000003', '数据库原理', 64, 4.0),
    ('10000004', '计算机网络', 56, 3.5),
    ('10000005', '操作系统', 64, 4.0),
    ('10000006', '软件工程', 48, 3.0),
    ('10000007', '高等数学', 80, 5.0),
]

TEACHERS = [
    ('1001', '张建国'),
    ('1002', '李慧敏'),
    ('1003', '王振华'),
]

# 任课关系（教师工号 -> 课程号列表）：教师端只能管理本人任课课程的成绩、花名册与统计
COURSE_TEACHERS = [
    ('1001', ['10000001', '10000002']),                          # 张建国：C语言程序设计、数据结构
    ('1002', ['10000003', '10000007']),                          # 李慧敏：数据库原理、高等数学
    ('1003', ['10000004', '10000005', '10000006']),              # 王振华：计算机网络、操作系统、软件工程
]

# 课程先修关系（后续课程号 -> 先修课程号列表）：先修课须已锁定成绩且 >= 60 才可选课
COURSE_PREREQUISITES = [
    ('10000002', ['10000001']),                                  # 数据结构 <- C语言程序设计
    ('10000003', ['10000002']),                                  # 数据库原理 <- 数据结构
    ('10000005', ['10000002']),                                  # 操作系统 <- 数据结构
    ('10000006', ['10000003']),                                  # 软件工程 <- 数据库原理
]

# 种子数据的成绩均为已发布（锁定）成绩；新建课程在后端默认 Draft，经提交审核并锁定后学生端可见
SEED_GRADE_STATUS = 'Locked'

# 雪花 ID 预置值（Roles / Users）。取 19 位雪花风格编号，保证唯一且稳定。
ROLE_ADMIN_ID = 1
ROLE_TEACHER_ID = 2
ROLE_STUDENT_ID = 3

USER_ID_BASE = 1  # 用户 ID 起始值（保持在 JavaScript 安全整数范围内，前端不会丢精度）

ENTRY_YEAR = '2026'


def load_names(filename):
    # 姓名库随脚本放在 scripts/ 下；也兼容放在 reference/ 的旧目录结构。
    for directory in (os.path.dirname(os.path.abspath(__file__)), REF_DIR):
        path = os.path.join(directory, filename)
        if os.path.exists(path):
            with io.open(path, encoding='utf-8') as f:
                return [line.strip() for line in f if line.strip()]
    raise FileNotFoundError('找不到姓名库文件：%s' % filename)


def sql_str(value):
    """转义为 SQL 字符串字面量。"""
    if value is None:
        return 'NULL'
    return "N'" + str(value).replace("'", "''") + "'"


def main():
    males = load_names('男生姓名.txt')
    females = load_names('女生姓名.txt')

    # 每个专业 30 人，共 120 人。按专业顺序轮转分配性别，保证男女均有。
    total_students = len(MAJORS) * 30
    # 男/女姓名池各需要约 60 个，姓名库各 200 个，足够且不重复
    male_pool = list(males)
    female_pool = list(females)
    used_names = set()          # 已使用的 (姓名, 性别) 组合，保证不重复
    random.shuffle(male_pool)
    random.shuffle(female_pool)

    students = []   # (Sno, Name, Gender, Birthday, MajorID)
    seq_by_year = 1

    for mi, (major_id, _major_name) in enumerate(MAJORS):
        for si in range(30):
            # 性别：交替，保证两性都有
            gender = '男' if (si % 2 == 0) else '女'
            pool = male_pool if gender == '男' else female_pool

            name = None
            while pool:
                cand = pool.pop()
                if (cand, gender) not in used_names:
                    name = cand
                    used_names.add((cand, gender))
                    break
            if name is None:
                raise RuntimeError('姓名池不足，无法为全部学生分配不重复姓名')

            sno = ENTRY_YEAR + '%03d' % seq_by_year
            seq_by_year += 1

            # 出生日期：19-21 岁 → 2005-01-01 ~ 2007-12-31
            year = random.choice([2005, 2006, 2007])
            month = random.randint(1, 12)
            day = random.randint(1, 28)
            birthday = '%04d-%02d-%02d' % (year, month, day)

            students.append((sno, name, gender, birthday, major_id))

    # ------------------------------------------------------------ 选课与成绩
    # 专业课程映射：每个专业取 5 门作为本专业培养计划课程
    major_courses = {}
    for i, (major_id, _) in enumerate(MAJORS):
        start = i % len(COURSES)
        picked = [COURSES[(start + k) % len(COURSES)][0] for k in range(5)]
        major_courses[major_id] = picked

    marks = []   # (Sno, CourseID, Mark)
    for (sno, _name, _gender, _bd, major_id) in students:
        # 本专业计划课程（全部计入），再随机补 0-2 门跨专业课程
        course_set = set(major_courses[major_id])
        extra = random.randint(0, 2)
        for _ in range(extra):
            course_set.add(random.choice(COURSES)[0])
        for cid in sorted(course_set):
            # 约 70% 已出分
            if random.random() < 0.7:
                mark = random.randint(40, 100)
            else:
                mark = None
            marks.append((sno, cid, mark))

    # ------------------------------------------------------------ 生成 SQL
    lines = []
    add = lines.append

    add('/*==============================================================*/')
    add('/* 学生成绩管理系统 - 初始化数据脚本                                */')
    add('/* 由 scripts/gen_init_data.py 生成，请勿手工修改                    */')
    add('/* 执行方式: sqlcmd -S . -E -C -i 02_init_data.sql                  */')
    add('/*==============================================================*/')
    add('')
    add('USE [StudentDB]')
    add('GO')
    add('')
    add('/*---------------- 清空数据（按外键依赖逆序） ----------------*/')
    add('DELETE FROM dbo.CourseTeacher')
    add('GO')
    add('DELETE FROM dbo.CoursePrerequisite')
    add('GO')
    add('DELETE FROM dbo.MajorCourse')
    add('GO')
    add('DELETE FROM dbo.[Mark]')
    add('GO')
    add('DELETE FROM dbo.UsersInRoles')
    add('GO')
    add('DELETE FROM dbo.Student')
    add('GO')
    add('DELETE FROM dbo.[Users]')
    add('GO')
    add('DELETE FROM dbo.Course')
    add('GO')
    add('DELETE FROM dbo.Major')
    add('GO')
    add('DELETE FROM dbo.Roles')
    add('GO')
    add('')

    # Roles
    add('/*---------------- 角色 ----------------*/')
    role_rows = [
        (ROLE_ADMIN_ID, '系统管理员'),
        (ROLE_TEACHER_ID, '教师'),
        (ROLE_STUDENT_ID, '学生'),
    ]
    add('INSERT INTO dbo.Roles (RoleID, RoleName) VALUES')
    add(',\n'.join('   (%d, %s)' % (rid, sql_str(rn)) for rid, rn in role_rows))
    add('GO')
    add('')

    # Major
    add('/*---------------- 专业 ----------------*/')
    add('INSERT INTO dbo.Major (MajorID, MajorName) VALUES')
    add(',\n'.join('   (%s, %s)' % (sql_str(mid), sql_str(mn)) for mid, mn in MAJORS))
    add('GO')
    add('')

    # Course
    add('/*---------------- 课程 ----------------*/')
    add('INSERT INTO dbo.Course (CourseID, CourseName, Hours, Credit, GradeStatus) VALUES')
    add(',\n'.join('   (%s, %s, %d, %.2f, %s)' % (sql_str(cid), sql_str(cn), h, cr, sql_str(SEED_GRADE_STATUS))
                   for cid, cn, h, cr in COURSES))
    add('GO')
    add('')

    # Users
    add('/*---------------- 用户（管理员 / 教师 / 学生） ----------------*/')
    user_rows = []
    next_uid = USER_ID_BASE

    # 密码盐使用独立种子随机数发生器，保证重新生成时哈希稳定可复现。
    hash_pw = make_password_hasher(random.Random(20261005))

    admin_uid = next_uid
    next_uid += 1
    user_rows.append((admin_uid, 'admin', hash_pw('Admin@123'), '系统管理员', 1))
    admin_user_id = admin_uid

    teacher_user_ids = []
    for no, tname in TEACHERS:
        user_rows.append((next_uid, no, hash_pw('%s@123' % no), tname, 1))
        teacher_user_ids.append(next_uid)
        next_uid += 1

    student_user_id_map = {}
    for (sno, sname, _g, _bd, _mid) in students:
        user_rows.append((next_uid, sno, hash_pw('%s@123' % sno), sname, 1))
        student_user_id_map[sno] = next_uid
        next_uid += 1

    add('INSERT INTO dbo.[Users] (UserID, LoginName, [Password], [Name], [IsAvailable]) VALUES')
    add(',\n'.join('   (%d, %s, %s, %s, %d)' % (uid, sql_str(ln), sql_str(pw), sql_str(nm), av)
                   for uid, ln, pw, nm, av in user_rows))
    add('GO')
    add('')

    # UsersInRoles
    add('/*---------------- 用户角色关联 ----------------*/')
    add('INSERT INTO dbo.UsersInRoles (RoleID, UserID) VALUES')
    add('   (%d, %d)' % (ROLE_ADMIN_ID, admin_user_id))
    for tuid in teacher_user_ids:
        add('   ,(%d, %d)' % (ROLE_TEACHER_ID, tuid))
    for sno, _n, _g, _bd, _mid in students:
        add('   ,(%d, %d)' % (ROLE_STUDENT_ID, student_user_id_map[sno]))
    add('GO')
    add('')

    # Student
    add('/*---------------- 学生 ----------------*/')
    add('INSERT INTO dbo.Student (Sno, [Name], Gender, Birthday, MajorID) VALUES')
    add(',\n'.join("   (%s, %s, %s, '%s', %s)" % (
        sql_str(sno), sql_str(name), sql_str(gender), bd, sql_str(mid))
        for (sno, name, gender, bd, mid) in students))
    add('GO')
    add('')

    # CourseTeacher（任课关系）
    add('/*---------------- 任课关系：教师 -> 课程 ----------------*/')
    teacher_uid_by_login = {no: uid for (no, _tn), uid in zip(TEACHERS, teacher_user_ids)}
    ct_rows = []
    for t_login, cids in COURSE_TEACHERS:
        for cid in cids:
            ct_rows.append((cid, teacher_uid_by_login[t_login]))
    add('INSERT INTO dbo.CourseTeacher (CourseID, TeacherUserID) VALUES')
    add(',\n'.join('   (%s, %d)' % (sql_str(cid), uid) for cid, uid in ct_rows))
    add('GO')
    add('')

    # CoursePrerequisite（先修关系）
    add('/*---------------- 课程先修关系：后续课程 -> 先修课程 ----------------*/')
    cp_rows = []
    for cid, pre_ids in COURSE_PREREQUISITES:
        for pre in pre_ids:
            cp_rows.append((cid, pre))
    add('INSERT INTO dbo.CoursePrerequisite (CourseID, PrerequisiteCourseID) VALUES')
    add(',\n'.join('   (%s, %s)' % (sql_str(cid), sql_str(pre)) for cid, pre in cp_rows))
    add('GO')
    add('')

    # Mark
    add('/*---------------- 选课 / 成绩 ----------------*/')
    add('INSERT INTO dbo.[Mark] (Sno, CourseID, [Mark]) VALUES')
    add(',\n'.join('   (%s, %s, %s)' % (
        sql_str(sno), sql_str(cid), 'NULL' if mk is None else str(mk))
        for (sno, cid, mk) in marks))
    add('GO')
    add('')
    add('/*---------------- 专业培养计划 ----------------')
    add('  由种子选课记录反推：每个专业实际出现过的课程即视为该专业的培养计划课程。')
    add('  正式使用时由“培养计划维护”页面单独维护。                        */')
    add('INSERT INTO dbo.MajorCourse (MajorID, CourseID)')
    add('SELECT DISTINCT s.MajorID, m.CourseID')
    add('FROM dbo.[Mark] m')
    add('INNER JOIN dbo.Student s ON s.Sno = m.Sno')
    add('GO')
    add('')
    add("PRINT N'StudentDB 初始化数据导入完成。'")
    add('GO')
    add('')

    with io.open(OUT_FILE, 'w', encoding='utf-8-sig', newline='\r\n') as f:
        f.write('\n'.join(lines))

    # 统计
    graded = sum(1 for m in marks if m[2] is not None)
    print('专业数: %d' % len(MAJORS))
    print('课程数: %d' % len(COURSES))
    print('学生数: %d' % len(students))
    print('教师数: %d' % len(TEACHERS))
    print('任课关系: %d（%d 门课程）' % (len(ct_rows), len({c for _t, cs in COURSE_TEACHERS for c in cs})))
    print('先修关系: %d' % len(cp_rows))
    print('用户数: %d' % len(user_rows))
    print('选课记录: %d（已出分 %d，状态 %s）' % (len(marks), graded, SEED_GRADE_STATUS))
    print('输出: %s' % OUT_FILE)


if __name__ == '__main__':
    main()

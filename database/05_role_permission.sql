/*==============================================================*/
/* v9 角色权限加固迁移（幂等，可重复执行）                          */
/* 1) Course.GradeStatus：成绩流程状态 Draft / Submitted / Locked   */
/* 2) CourseTeacher：任课关系（教师只能管理本人任课课程）           */
/* 3) CoursePrerequisite：课程先修关系（选课先修校验）              */
/* 4) 种子数据：3 位教师与 7 门课程的任课关系、4 条先修关系         */
/* 执行：sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -f 65001 -b -i database/05_role_permission.sql */
/*==============================================================*/

USE [StudentDB]
GO

SET NOCOUNT ON
GO

/*---------------- 1. Course.GradeStatus ----------------*/
IF COL_LENGTH('dbo.Course', 'GradeStatus') IS NULL
BEGIN
    ALTER TABLE dbo.Course ADD GradeStatus nvarchar(20) NOT NULL
        CONSTRAINT DF_Course_GradeStatus DEFAULT N'Draft'
    -- 存量课程的成绩均为已发布数据，首次升级时统一视为已锁定
    EXEC(N'UPDATE dbo.Course SET GradeStatus = N''Locked''')
    PRINT N'已新增 Course.GradeStatus，存量课程置为 Locked。'
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Course_GradeStatus' AND parent_object_id = OBJECT_ID('dbo.Course'))
BEGIN
    ALTER TABLE dbo.Course ADD CONSTRAINT CK_Course_GradeStatus
        CHECK (GradeStatus IN (N'Draft', N'Submitted', N'Locked'))
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.extended_properties
               WHERE major_id = OBJECT_ID('dbo.Course') AND minor_id = COLUMNPROPERTY(OBJECT_ID('dbo.Course'), 'GradeStatus', 'ColumnId')
                 AND name = 'MS_Description')
BEGIN
    EXEC sp_addextendedproperty 'MS_Description', N'成绩状态：Draft 草稿 / Submitted 待审核 / Locked 已锁定',
        'SCHEMA', N'dbo', 'TABLE', N'Course', 'COLUMN', N'GradeStatus'
END
GO

/*---------------- 2. CourseTeacher 任课关系 ----------------*/
IF OBJECT_ID('dbo.CourseTeacher', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.CourseTeacher (
       CourseID             nvarchar(16)         NOT NULL,
       TeacherUserID        bigint               NOT NULL,
       CONSTRAINT PK_COURSETeacher PRIMARY KEY (CourseID, TeacherUserID),
       CONSTRAINT FK_CourseTeacher_Course FOREIGN KEY (CourseID)
          REFERENCES dbo.Course (CourseID) ON DELETE CASCADE,
       CONSTRAINT FK_CourseTeacher_User FOREIGN KEY (TeacherUserID)
          REFERENCES dbo.[Users] (UserID) ON DELETE CASCADE
    )
    PRINT N'已创建 CourseTeacher 表。'
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_CourseTeacher_Teacher' AND object_id = OBJECT_ID('dbo.CourseTeacher'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_CourseTeacher_Teacher ON dbo.CourseTeacher (TeacherUserID ASC)
END
GO

IF OBJECT_ID('dbo.CourseTeacher', 'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE major_id = OBJECT_ID('dbo.CourseTeacher') AND minor_id = 0 AND name = 'MS_Description')
BEGIN
    EXEC sp_addextendedproperty 'MS_Description', N'课程任课教师', 'SCHEMA', N'dbo', 'TABLE', N'CourseTeacher'
    EXEC sp_addextendedproperty 'MS_Description', N'课程号', 'SCHEMA', N'dbo', 'TABLE', N'CourseTeacher', 'COLUMN', N'CourseID'
    EXEC sp_addextendedproperty 'MS_Description', N'任课教师用户编号（须为教师角色账号）', 'SCHEMA', N'dbo', 'TABLE', N'CourseTeacher', 'COLUMN', N'TeacherUserID'
END
GO

/*---------------- 3. CoursePrerequisite 先修关系 ----------------*/
IF OBJECT_ID('dbo.CoursePrerequisite', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.CoursePrerequisite (
       CourseID             nvarchar(16)         NOT NULL,
       PrerequisiteCourseID nvarchar(16)         NOT NULL,
       CONSTRAINT PK_CoursePrerequisite PRIMARY KEY (CourseID, PrerequisiteCourseID),
       CONSTRAINT CK_CoursePrerequisite_NotSelf CHECK (CourseID <> PrerequisiteCourseID),
       CONSTRAINT FK_CoursePrerequisite_Course FOREIGN KEY (CourseID)
          REFERENCES dbo.Course (CourseID) ON DELETE CASCADE,
       CONSTRAINT FK_CoursePrerequisite_Pre FOREIGN KEY (PrerequisiteCourseID)
          REFERENCES dbo.Course (CourseID)
    )
    PRINT N'已创建 CoursePrerequisite 表。'
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_CoursePrerequisite_Pre' AND object_id = OBJECT_ID('dbo.CoursePrerequisite'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_CoursePrerequisite_Pre ON dbo.CoursePrerequisite (PrerequisiteCourseID ASC)
END
GO

IF OBJECT_ID('dbo.CoursePrerequisite', 'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE major_id = OBJECT_ID('dbo.CoursePrerequisite') AND minor_id = 0 AND name = 'MS_Description')
BEGIN
    EXEC sp_addextendedproperty 'MS_Description', N'课程先修关系', 'SCHEMA', N'dbo', 'TABLE', N'CoursePrerequisite'
    EXEC sp_addextendedproperty 'MS_Description', N'课程号（后续课程）', 'SCHEMA', N'dbo', 'TABLE', N'CoursePrerequisite', 'COLUMN', N'CourseID'
    EXEC sp_addextendedproperty 'MS_Description', N'先修课程号（须已通过的课程）', 'SCHEMA', N'dbo', 'TABLE', N'CoursePrerequisite', 'COLUMN', N'PrerequisiteCourseID'
END
GO

/*---------------- 4. 种子数据：任课关系 ----------------*/
IF NOT EXISTS (SELECT 1 FROM dbo.CourseTeacher)
BEGIN
    INSERT INTO dbo.CourseTeacher (CourseID, TeacherUserID)
    SELECT m.CourseID, u.UserID
    FROM (VALUES
        (N'10000001', N'1001'),   -- C语言程序设计  张建国
        (N'10000002', N'1001'),   -- 数据结构        张建国
        (N'10000003', N'1002'),   -- 数据库原理      李慧敏
        (N'10000007', N'1002'),   -- 高等数学        李慧敏
        (N'10000004', N'1003'),   -- 计算机网络      王振华
        (N'10000005', N'1003'),   -- 操作系统        王振华
        (N'10000006', N'1003')    -- 软件工程        王振华
    ) AS m (CourseID, LoginName)
    INNER JOIN dbo.Course c ON c.CourseID = m.CourseID
    INNER JOIN dbo.[Users] u ON u.LoginName = m.LoginName
    WHERE NOT EXISTS (SELECT 1 FROM dbo.CourseTeacher ct WHERE ct.CourseID = m.CourseID AND ct.TeacherUserID = u.UserID)
    PRINT N'已写入种子任课关系（3 位教师 / 7 门课程）。'
END
GO

/*---------------- 5. 种子数据：先修关系 ----------------*/
IF NOT EXISTS (SELECT 1 FROM dbo.CoursePrerequisite)
BEGIN
    INSERT INTO dbo.CoursePrerequisite (CourseID, PrerequisiteCourseID)
    SELECT m.CourseID, m.PrerequisiteCourseID
    FROM (VALUES
        (N'10000002', N'10000001'),   -- 数据结构    <- C语言程序设计
        (N'10000003', N'10000002'),   -- 数据库原理  <- 数据结构
        (N'10000005', N'10000002'),   -- 操作系统    <- 数据结构
        (N'10000006', N'10000003')    -- 软件工程    <- 数据库原理
    ) AS m (CourseID, PrerequisiteCourseID)
    INNER JOIN dbo.Course c1 ON c1.CourseID = m.CourseID
    INNER JOIN dbo.Course c2 ON c2.CourseID = m.PrerequisiteCourseID
    WHERE NOT EXISTS (SELECT 1 FROM dbo.CoursePrerequisite cp WHERE cp.CourseID = m.CourseID AND cp.PrerequisiteCourseID = m.PrerequisiteCourseID)
    PRINT N'已写入种子先修关系（4 条）。'
END
GO

PRINT N'05_role_permission.sql 执行完成。'
GO
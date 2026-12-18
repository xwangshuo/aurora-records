/*==============================================================*/
/* 学生成绩管理系统 - 建库建表脚本                                   */
/* DBMS name: Microsoft SQL Server 2016+                         */
/* 依据 reference/crebas.sql 还原，表结构完全一致，仅修正中文注释     */
/*                                                               */
/* 注意：Users 表名及其 Password / Name / IsAvailable 列名均为       */
/* SQL Server 保留字，脚本中全部使用 [方括号] 界定，避免语法歧义。     */
/*                                                               */
/* 执行方式: sqlcmd -S . -E -C -i 01_create_database.sql            */
/*==============================================================*/

USE master
GO

IF DB_ID('StudentDB') IS NOT NULL
BEGIN
    ALTER DATABASE StudentDB SET SINGLE_USER WITH ROLLBACK IMMEDIATE
    DROP DATABASE StudentDB
END
GO

CREATE DATABASE [StudentDB]
GO

USE [StudentDB]
GO

/*==============================================================*/
/* Table: Course   课程                                          */
/*==============================================================*/
CREATE TABLE dbo.Course (
   CourseID             nvarchar(16)         NOT NULL,
   CourseName           nvarchar(50)         NOT NULL,
   Hours                int                  NOT NULL,
   Credit               decimal(8,2)         NOT NULL,
   GradeStatus          nvarchar(20)         NOT NULL CONSTRAINT DF_Course_GradeStatus DEFAULT N'Draft',
   CONSTRAINT PK_COURSE PRIMARY KEY (CourseID),
   CONSTRAINT CK_Course_GradeStatus CHECK (GradeStatus IN (N'Draft', N'Submitted', N'Locked'))
)
GO

EXEC sp_addextendedproperty 'MS_Description', N'课程', 'SCHEMA', N'dbo', 'TABLE', N'Course'
GO
EXEC sp_addextendedproperty 'MS_Description', N'课程号', 'SCHEMA', N'dbo', 'TABLE', N'Course', 'COLUMN', N'CourseID'
GO
EXEC sp_addextendedproperty 'MS_Description', N'课程名称', 'SCHEMA', N'dbo', 'TABLE', N'Course', 'COLUMN', N'CourseName'
GO
EXEC sp_addextendedproperty 'MS_Description', N'学时', 'SCHEMA', N'dbo', 'TABLE', N'Course', 'COLUMN', N'Hours'
GO
EXEC sp_addextendedproperty 'MS_Description', N'学分', 'SCHEMA', N'dbo', 'TABLE', N'Course', 'COLUMN', N'Credit'
GO
EXEC sp_addextendedproperty 'MS_Description', N'成绩状态：Draft 草稿 / Submitted 待审核 / Locked 已锁定', 'SCHEMA', N'dbo', 'TABLE', N'Course', 'COLUMN', N'GradeStatus'
GO

CREATE NONCLUSTERED INDEX IX_Course_CourseName ON dbo.Course (CourseName ASC)
GO

/*==============================================================*/
/* Table: Major   专业                                           */
/*==============================================================*/
CREATE TABLE dbo.Major (
   MajorID              nvarchar(10)         NOT NULL,
   MajorName            nvarchar(50)         NOT NULL,
   CONSTRAINT PK_MAJOR PRIMARY KEY (MajorID)
)
GO

EXEC sp_addextendedproperty 'MS_Description', N'专业', 'SCHEMA', N'dbo', 'TABLE', N'Major'
GO
EXEC sp_addextendedproperty 'MS_Description', N'专业编号', 'SCHEMA', N'dbo', 'TABLE', N'Major', 'COLUMN', N'MajorID'
GO
EXEC sp_addextendedproperty 'MS_Description', N'专业名称', 'SCHEMA', N'dbo', 'TABLE', N'Major', 'COLUMN', N'MajorName'
GO

/*==============================================================*/
/* Table: Roles   角色                                           */
/*==============================================================*/
CREATE TABLE dbo.Roles (
   RoleID               bigint               NOT NULL,
   RoleName             nvarchar(20)         NOT NULL,
   CONSTRAINT PK_ROLES PRIMARY KEY (RoleID)
)
GO

EXEC sp_addextendedproperty 'MS_Description', N'角色', 'SCHEMA', N'dbo', 'TABLE', N'Roles'
GO
EXEC sp_addextendedproperty 'MS_Description', N'角色编号', 'SCHEMA', N'dbo', 'TABLE', N'Roles', 'COLUMN', N'RoleID'
GO
EXEC sp_addextendedproperty 'MS_Description', N'角色名称', 'SCHEMA', N'dbo', 'TABLE', N'Roles', 'COLUMN', N'RoleName'
GO

/*==============================================================*/
/* Table: Users   用户（表名与列名均为保留字，需加 []）              */
/*==============================================================*/
CREATE TABLE dbo.[Users] (
   UserID               bigint               NOT NULL,
   LoginName            nvarchar(20)         NOT NULL,
   [Password]           nvarchar(200)       NOT NULL,
   [Name]               nvarchar(20)         NOT NULL,
   [IsAvailable]        bit                  NOT NULL CONSTRAINT DF_Users_IsAvailable DEFAULT 1,
   CONSTRAINT PK_USERS PRIMARY KEY (UserID)
)
GO

EXEC sp_addextendedproperty 'MS_Description', N'用户', 'SCHEMA', N'dbo', 'TABLE', N'Users'
GO
EXEC sp_addextendedproperty 'MS_Description', N'用户编号', 'SCHEMA', N'dbo', 'TABLE', N'Users', 'COLUMN', N'UserID'
GO
EXEC sp_addextendedproperty 'MS_Description', N'登录名', 'SCHEMA', N'dbo', 'TABLE', N'Users', 'COLUMN', N'LoginName'
GO
EXEC sp_addextendedproperty 'MS_Description', N'密码（PBKDF2 加盐哈希）', 'SCHEMA', N'dbo', 'TABLE', N'Users', 'COLUMN', N'Password'
GO
EXEC sp_addextendedproperty 'MS_Description', N'姓名', 'SCHEMA', N'dbo', 'TABLE', N'Users', 'COLUMN', N'Name'
GO
EXEC sp_addextendedproperty 'MS_Description', N'是否有效', 'SCHEMA', N'dbo', 'TABLE', N'Users', 'COLUMN', N'IsAvailable'
GO

CREATE UNIQUE NONCLUSTERED INDEX IX_Users_LoginName ON dbo.[Users] (LoginName ASC)
GO

CREATE NONCLUSTERED INDEX IX_Users_Login ON dbo.[Users] (LoginName ASC)
GO

/*==============================================================*/
/* Table: UsersInRoles   用户角色                                 */
/*==============================================================*/
CREATE TABLE dbo.UsersInRoles (
   RoleID               bigint               NOT NULL,
   UserID               bigint               NOT NULL,
   CONSTRAINT PK_USERSINROLES PRIMARY KEY (RoleID, UserID)
)
GO

EXEC sp_addextendedproperty 'MS_Description', N'用户角色', 'SCHEMA', N'dbo', 'TABLE', N'UsersInRoles'
GO
EXEC sp_addextendedproperty 'MS_Description', N'角色编号', 'SCHEMA', N'dbo', 'TABLE', N'UsersInRoles', 'COLUMN', N'RoleID'
GO
EXEC sp_addextendedproperty 'MS_Description', N'用户编号', 'SCHEMA', N'dbo', 'TABLE', N'UsersInRoles', 'COLUMN', N'UserID'
GO

CREATE NONCLUSTERED INDEX User_Role_FK ON dbo.UsersInRoles (UserID ASC)
GO

CREATE NONCLUSTERED INDEX Role_User_FK ON dbo.UsersInRoles (RoleID ASC)
GO

/*==============================================================*/
/* Table: Student   学生                                         */
/*==============================================================*/
CREATE TABLE dbo.Student (
   Sno                  nvarchar(16)         NOT NULL,
   [Name]               nvarchar(10)         NOT NULL,
   Gender               nvarchar(2)          NULL,
   Birthday             datetime             NULL,
   MajorID              nvarchar(10)         NOT NULL,
   CONSTRAINT PK_STUDENT PRIMARY KEY (Sno)
)
GO

EXEC sp_addextendedproperty 'MS_Description', N'学生', 'SCHEMA', N'dbo', 'TABLE', N'Student'
GO
EXEC sp_addextendedproperty 'MS_Description', N'学号', 'SCHEMA', N'dbo', 'TABLE', N'Student', 'COLUMN', N'Sno'
GO
EXEC sp_addextendedproperty 'MS_Description', N'姓名', 'SCHEMA', N'dbo', 'TABLE', N'Student', 'COLUMN', N'Name'
GO
EXEC sp_addextendedproperty 'MS_Description', N'性别', 'SCHEMA', N'dbo', 'TABLE', N'Student', 'COLUMN', N'Gender'
GO
EXEC sp_addextendedproperty 'MS_Description', N'出生日期', 'SCHEMA', N'dbo', 'TABLE', N'Student', 'COLUMN', N'Birthday'
GO
EXEC sp_addextendedproperty 'MS_Description', N'专业编号', 'SCHEMA', N'dbo', 'TABLE', N'Student', 'COLUMN', N'MajorID'
GO

CREATE NONCLUSTERED INDEX Major_Student_FK ON dbo.Student (MajorID ASC)
GO

CREATE NONCLUSTERED INDEX IX_Student_Name ON dbo.Student ([Name] ASC)
GO

CREATE NONCLUSTERED INDEX IX_Student_Birthday ON dbo.Student (Birthday ASC)
GO

/*==============================================================*/
/* Table: Mark   成绩（含选课记录，Mark 为 NULL 表示未出分）          */
/*==============================================================*/
CREATE TABLE dbo.Mark (
   Sno                  nvarchar(16)         NOT NULL,
   CourseID             nvarchar(16)         NOT NULL,
   [Mark]               int                  NULL,
   CONSTRAINT PK_MARK PRIMARY KEY (CourseID, Sno)
)
GO

EXEC sp_addextendedproperty 'MS_Description', N'成绩', 'SCHEMA', N'dbo', 'TABLE', N'Mark'
GO
EXEC sp_addextendedproperty 'MS_Description', N'学号', 'SCHEMA', N'dbo', 'TABLE', N'Mark', 'COLUMN', N'Sno'
GO
EXEC sp_addextendedproperty 'MS_Description', N'课程号', 'SCHEMA', N'dbo', 'TABLE', N'Mark', 'COLUMN', N'CourseID'
GO
EXEC sp_addextendedproperty 'MS_Description', N'成绩', 'SCHEMA', N'dbo', 'TABLE', N'Mark', 'COLUMN', N'Mark'
GO

CREATE NONCLUSTERED INDEX Student_Mark_FK ON dbo.Mark (Sno ASC)
GO

CREATE NONCLUSTERED INDEX Course_Mark_FK ON dbo.Mark (CourseID ASC)
GO

CREATE NONCLUSTERED INDEX IX_Mark_Mark ON dbo.Mark ([Mark] ASC)
GO

/*==============================================================*/
/* 表：MajorCourse（专业培养计划）                                 */
/* 说明：显式记录“某专业应修哪些课程”，培养计划维护与选课页的      */
/*       “是否计划内”判断都以此表为准，Mark 行只表达学生选课结果。  */
/*==============================================================*/
CREATE TABLE dbo.MajorCourse (
   MajorID              nvarchar(10)         NOT NULL,
   CourseID             nvarchar(16)         NOT NULL,
   CONSTRAINT PK_MAJORCOURSE PRIMARY KEY (MajorID, CourseID)
)
GO

EXEC sp_addextendedproperty 'MS_Description', N'专业培养计划', 'SCHEMA', N'dbo', 'TABLE', N'MajorCourse'
GO
EXEC sp_addextendedproperty 'MS_Description', N'专业号', 'SCHEMA', N'dbo', 'TABLE', N'MajorCourse', 'COLUMN', N'MajorID'
GO
EXEC sp_addextendedproperty 'MS_Description', N'课程号', 'SCHEMA', N'dbo', 'TABLE', N'MajorCourse', 'COLUMN', N'CourseID'
GO

CREATE NONCLUSTERED INDEX IX_MajorCourse_Course ON dbo.MajorCourse (CourseID ASC)
GO

/*==============================================================*/
/* 外键约束                                                       */
/*==============================================================*/
ALTER TABLE dbo.Mark
   ADD CONSTRAINT FK_MARK_REF_COURSE FOREIGN KEY (CourseID)
      REFERENCES dbo.Course (CourseID)
GO

ALTER TABLE dbo.Mark
   ADD CONSTRAINT FK_MARK_REF_STUDENT FOREIGN KEY (Sno)
      REFERENCES dbo.Student (Sno)
GO

ALTER TABLE dbo.Student
   ADD CONSTRAINT FK_STUDENT_REF_MAJOR FOREIGN KEY (MajorID)
      REFERENCES dbo.Major (MajorID)
GO

ALTER TABLE dbo.UsersInRoles
   ADD CONSTRAINT FK_USERSINROLES_REF_ROLES FOREIGN KEY (RoleID)
      REFERENCES dbo.Roles (RoleID)
GO

ALTER TABLE dbo.UsersInRoles
   ADD CONSTRAINT FK_USERSINROLES_REF_USERS FOREIGN KEY (UserID)
      REFERENCES dbo.[Users] (UserID)
         ON DELETE CASCADE
GO

ALTER TABLE dbo.MajorCourse
   ADD CONSTRAINT FK_MAJORCOURSE_REF_MAJOR FOREIGN KEY (MajorID)
      REFERENCES dbo.Major (MajorID)
         ON DELETE CASCADE
GO

ALTER TABLE dbo.MajorCourse
   ADD CONSTRAINT FK_MAJORCOURSE_REF_COURSE FOREIGN KEY (CourseID)
      REFERENCES dbo.Course (CourseID)
         ON DELETE CASCADE
GO

/*==============================================================*/
/* 表：CourseTeacher（任课关系：哪位教师教哪门课）                 */
/*==============================================================*/
CREATE TABLE dbo.CourseTeacher (
   CourseID             nvarchar(16)         NOT NULL,
   TeacherUserID        bigint               NOT NULL,
   CONSTRAINT PK_COURSETeacher PRIMARY KEY (CourseID, TeacherUserID),
   CONSTRAINT FK_CourseTeacher_Course FOREIGN KEY (CourseID)
      REFERENCES dbo.Course (CourseID) ON DELETE CASCADE,
   CONSTRAINT FK_CourseTeacher_User FOREIGN KEY (TeacherUserID)
      REFERENCES dbo.[Users] (UserID) ON DELETE CASCADE
)
GO

CREATE NONCLUSTERED INDEX IX_CourseTeacher_Teacher ON dbo.CourseTeacher (TeacherUserID ASC)
GO

EXEC sp_addextendedproperty 'MS_Description', N'课程任课教师', 'SCHEMA', N'dbo', 'TABLE', N'CourseTeacher'
GO
EXEC sp_addextendedproperty 'MS_Description', N'课程号', 'SCHEMA', N'dbo', 'TABLE', N'CourseTeacher', 'COLUMN', N'CourseID'
GO
EXEC sp_addextendedproperty 'MS_Description', N'任课教师用户编号（须为教师角色账号）', 'SCHEMA', N'dbo', 'TABLE', N'CourseTeacher', 'COLUMN', N'TeacherUserID'
GO

/*==============================================================*/
/* 表：CoursePrerequisite（课程先修关系）                         */
/*==============================================================*/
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
GO

CREATE NONCLUSTERED INDEX IX_CoursePrerequisite_Pre ON dbo.CoursePrerequisite (PrerequisiteCourseID ASC)
GO

EXEC sp_addextendedproperty 'MS_Description', N'课程先修关系', 'SCHEMA', N'dbo', 'TABLE', N'CoursePrerequisite'
GO
EXEC sp_addextendedproperty 'MS_Description', N'课程号（后续课程）', 'SCHEMA', N'dbo', 'TABLE', N'CoursePrerequisite', 'COLUMN', N'CourseID'
GO
EXEC sp_addextendedproperty 'MS_Description', N'先修课程号（须已通过的课程）', 'SCHEMA', N'dbo', 'TABLE', N'CoursePrerequisite', 'COLUMN', N'PrerequisiteCourseID'
GO

PRINT N'StudentDB 建库建表完成。'
GO

/*==============================================================*/
/* 04 教务能力升级迁移脚本（幂等，可在已有库与新建库上重复执行）      */
/*                                                              */
/* 变更内容：                                                    */
/*   1. Course.Capacity      课程容量上限（NULL 表示不限）         */
/*   2. Announcement         教务公告表                          */
/*   3. SystemSetting        教务设置（学期 / 选课窗口 / 学分上限）  */
/*   4. AuditLog             操作日志（审计）                     */
/*   5. 初始数据：默认学期 + 3 条示例公告（仅空表时写入）           */
/*                                                              */
/* 执行方式: sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -f 65001 -b -i 04_academic_upgrade.sql */
/*==============================================================*/

USE [StudentDB]
GO

/* ---------- 1. Course.Capacity ---------- */
IF COL_LENGTH('dbo.Course', 'Capacity') IS NULL
BEGIN
    ALTER TABLE dbo.Course ADD Capacity int NULL
END
GO

IF COL_LENGTH('dbo.Course', 'Capacity') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.extended_properties
       WHERE major_id = OBJECT_ID('dbo.Course') AND minor_id = COLUMNPROPERTY(OBJECT_ID('dbo.Course'), 'Capacity', 'ColumnId')
         AND name = 'MS_Description')
BEGIN
    EXEC sp_addextendedproperty 'MS_Description', N'课程容量上限（NULL 表示不限）', 'SCHEMA', N'dbo', 'TABLE', N'Course', 'COLUMN', N'Capacity'
END
GO

/* ---------- 2. Announcement ---------- */
IF OBJECT_ID('dbo.Announcement', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Announcement (
       AnnouncementID       bigint IDENTITY(1,1)  NOT NULL,
       Title                nvarchar(100)         NOT NULL,
       Category             nvarchar(20)          NOT NULL,
       TargetRole           nvarchar(20)          NULL,
       Content              nvarchar(max)         NOT NULL,
       IsPinned             bit                   NOT NULL CONSTRAINT DF_Announcement_IsPinned DEFAULT 0,
       Status               nvarchar(16)          NOT NULL CONSTRAINT DF_Announcement_Status DEFAULT 'Draft',
       PublisherID          bigint                NULL,
       PublisherName        nvarchar(20)          NOT NULL CONSTRAINT DF_Announcement_Publisher DEFAULT '',
       PublishedAt          datetime              NULL,
       CreatedAt            datetime              NOT NULL CONSTRAINT DF_Announcement_CreatedAt DEFAULT GETDATE(),
       UpdatedAt            datetime              NOT NULL CONSTRAINT DF_Announcement_UpdatedAt DEFAULT GETDATE(),
       CONSTRAINT PK_ANNOUNCEMENT PRIMARY KEY (AnnouncementID)
    )

    EXEC sp_addextendedproperty 'MS_Description', N'教务公告', 'SCHEMA', N'dbo', 'TABLE', N'Announcement'
    EXEC sp_addextendedproperty 'MS_Description', N'公告编号', 'SCHEMA', N'dbo', 'TABLE', N'Announcement', 'COLUMN', N'AnnouncementID'
    EXEC sp_addextendedproperty 'MS_Description', N'标题', 'SCHEMA', N'dbo', 'TABLE', N'Announcement', 'COLUMN', N'Title'
    EXEC sp_addextendedproperty 'MS_Description', N'分类', 'SCHEMA', N'dbo', 'TABLE', N'Announcement', 'COLUMN', N'Category'
    EXEC sp_addextendedproperty 'MS_Description', N'目标角色（NULL=全体）', 'SCHEMA', N'dbo', 'TABLE', N'Announcement', 'COLUMN', N'TargetRole'
    EXEC sp_addextendedproperty 'MS_Description', N'正文', 'SCHEMA', N'dbo', 'TABLE', N'Announcement', 'COLUMN', N'Content'
    EXEC sp_addextendedproperty 'MS_Description', N'是否置顶', 'SCHEMA', N'dbo', 'TABLE', N'Announcement', 'COLUMN', N'IsPinned'
    EXEC sp_addextendedproperty 'MS_Description', N'状态：Draft/Published/Withdrawn', 'SCHEMA', N'dbo', 'TABLE', N'Announcement', 'COLUMN', N'Status'
    EXEC sp_addextendedproperty 'MS_Description', N'发布人编号', 'SCHEMA', N'dbo', 'TABLE', N'Announcement', 'COLUMN', N'PublisherID'
    EXEC sp_addextendedproperty 'MS_Description', N'发布人姓名', 'SCHEMA', N'dbo', 'TABLE', N'Announcement', 'COLUMN', N'PublisherName'
    EXEC sp_addextendedproperty 'MS_Description', N'发布时间', 'SCHEMA', N'dbo', 'TABLE', N'Announcement', 'COLUMN', N'PublishedAt'
    EXEC sp_addextendedproperty 'MS_Description', N'创建时间', 'SCHEMA', N'dbo', 'TABLE', N'Announcement', 'COLUMN', N'CreatedAt'
    EXEC sp_addextendedproperty 'MS_Description', N'最后更新时间', 'SCHEMA', N'dbo', 'TABLE', N'Announcement', 'COLUMN', N'UpdatedAt'
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Announcement_Status_PublishedAt' AND object_id = OBJECT_ID('dbo.Announcement'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Announcement_Status_PublishedAt
        ON dbo.Announcement (Status ASC, IsPinned DESC, PublishedAt DESC)
END
GO

/* ---------- 3. SystemSetting ---------- */
IF OBJECT_ID('dbo.SystemSetting', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.SystemSetting (
       SettingKey           nvarchar(50)          NOT NULL,
       SettingValue         nvarchar(500)         NULL,
       UpdatedAt            datetime              NOT NULL CONSTRAINT DF_SystemSetting_UpdatedAt DEFAULT GETDATE(),
       CONSTRAINT PK_SYSTEMSETTING PRIMARY KEY (SettingKey)
    )

    EXEC sp_addextendedproperty 'MS_Description', N'系统设置键值表', 'SCHEMA', N'dbo', 'TABLE', N'SystemSetting'
    EXEC sp_addextendedproperty 'MS_Description', N'设置键', 'SCHEMA', N'dbo', 'TABLE', N'SystemSetting', 'COLUMN', N'SettingKey'
    EXEC sp_addextendedproperty 'MS_Description', N'设置值', 'SCHEMA', N'dbo', 'TABLE', N'SystemSetting', 'COLUMN', N'SettingValue'
    EXEC sp_addextendedproperty 'MS_Description', N'更新时间', 'SCHEMA', N'dbo', 'TABLE', N'SystemSetting', 'COLUMN', N'UpdatedAt'
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.SystemSetting WHERE SettingKey = N'academic.term')
BEGIN
    INSERT INTO dbo.SystemSetting (SettingKey, SettingValue, UpdatedAt)
    VALUES (N'academic.term', N'2026-2027 学年第一学期', GETDATE())
END
GO

/* ---------- 4. AuditLog ---------- */
IF OBJECT_ID('dbo.AuditLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLog (
       LogID                bigint IDENTITY(1,1)  NOT NULL,
       CreatedAt            datetime              NOT NULL CONSTRAINT DF_AuditLog_CreatedAt DEFAULT GETDATE(),
       UserID               bigint                NULL,
       LoginName            nvarchar(20)          NOT NULL CONSTRAINT DF_AuditLog_LoginName DEFAULT '',
       [Name]               nvarchar(20)          NOT NULL CONSTRAINT DF_AuditLog_Name DEFAULT '',
       RoleName             nvarchar(20)          NOT NULL CONSTRAINT DF_AuditLog_RoleName DEFAULT '',
       Method               nvarchar(10)          NOT NULL,
       Path                 nvarchar(200)         NOT NULL,
       Action               nvarchar(100)         NOT NULL,
       Detail               nvarchar(300)         NOT NULL CONSTRAINT DF_AuditLog_Detail DEFAULT '',
       StatusCode           int                   NOT NULL,
       Success              bit                   NOT NULL,
       Ip                   nvarchar(45)          NOT NULL CONSTRAINT DF_AuditLog_Ip DEFAULT '',
       DurationMs           int                   NOT NULL CONSTRAINT DF_AuditLog_DurationMs DEFAULT 0,
       CONSTRAINT PK_AUDITLOG PRIMARY KEY (LogID)
    )

    EXEC sp_addextendedproperty 'MS_Description', N'操作日志（审计）', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog'
    EXEC sp_addextendedproperty 'MS_Description', N'日志编号', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'LogID'
    EXEC sp_addextendedproperty 'MS_Description', N'发生时间', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'CreatedAt'
    EXEC sp_addextendedproperty 'MS_Description', N'操作人编号', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'UserID'
    EXEC sp_addextendedproperty 'MS_Description', N'操作人登录名', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'LoginName'
    EXEC sp_addextendedproperty 'MS_Description', N'操作人姓名', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'Name'
    EXEC sp_addextendedproperty 'MS_Description', N'操作人角色', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'RoleName'
    EXEC sp_addextendedproperty 'MS_Description', N'HTTP 方法', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'Method'
    EXEC sp_addextendedproperty 'MS_Description', N'请求路径', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'Path'
    EXEC sp_addextendedproperty 'MS_Description', N'规范化操作名称', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'Action'
    EXEC sp_addextendedproperty 'MS_Description', N'补充说明', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'Detail'
    EXEC sp_addextendedproperty 'MS_Description', N'HTTP 状态码', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'StatusCode'
    EXEC sp_addextendedproperty 'MS_Description', N'是否成功', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'Success'
    EXEC sp_addextendedproperty 'MS_Description', N'来源 IP', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'Ip'
    EXEC sp_addextendedproperty 'MS_Description', N'处理耗时（毫秒）', 'SCHEMA', N'dbo', 'TABLE', N'AuditLog', 'COLUMN', N'DurationMs'
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AuditLog_CreatedAt' AND object_id = OBJECT_ID('dbo.AuditLog'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_AuditLog_CreatedAt ON dbo.AuditLog (CreatedAt DESC)
END
GO

/* ---------- 5. 示例公告（仅空表时写入，便于首次进入公告中心有内容） ---------- */
IF NOT EXISTS (SELECT 1 FROM dbo.Announcement)
BEGIN
    INSERT INTO dbo.Announcement (Title, Category, TargetRole, Content, IsPinned, Status, PublisherID, PublisherName, PublishedAt, CreatedAt, UpdatedAt)
    SELECT N'关于 2026-2027 学年第一学期选课安排的通知', N'选课安排', NULL,
           N'各位同学：' + CHAR(13) + CHAR(10)
         + N'本学期选课将于教务设置中公布的选课时间窗口内开放，请登录系统「选课中心」查看可选课程、容量余量与上课时间冲突提示，并在截止时间前完成选课与退选。' + CHAR(13) + CHAR(10)
         + N'选课结束后，已出分课程不可退选；如需调整培养计划外课程，请以选课中心实时提示为准。',
           1, N'Published', NULL, N'教务处', DATEADD(HOUR, -2, GETDATE()), GETDATE(), GETDATE()
    UNION ALL
    SELECT N'成绩录入与查询功能说明', N'成绩公告', NULL,
           N'教师可在「成绩录入」中按本人任课课程录入或导入成绩，提交并经管理员审核通过（成绩发布）后，系统会通过站内消息通知对应学生。' + CHAR(13) + CHAR(10)
         + N'学生可在「我的成绩单」中查看本人平均分、绩点、学分与课程成绩，并导出 Word / Excel 成绩单；成绩单与学业画像仅展示本人数据，不提供排名或同专业对比。',
           0, N'Published', NULL, N'教务处', DATEADD(DAY, -1, GETDATE()), GETDATE(), GETDATE()
    UNION ALL
    SELECT N'教务系统升级公告：教务设置、操作日志与角色权限上线', N'系统公告', NULL,
           N'本次升级带来以下能力：' + CHAR(13) + CHAR(10)
         + N'1. 教务设置：管理员可维护当前学期、选课时间窗口与选课学分上限；' + CHAR(13) + CHAR(10)
         + N'2. 操作日志：登录、成绩保存、选课、公告发布等关键操作全程留痕，可在「操作日志」中检索；' + CHAR(13) + CHAR(10)
         + N'3. 角色权限：教师仅可管理本人任课课程，成绩需经提交与管理员审核后发布；学生仅可查看本人成绩与个人学业信息。',
           0, N'Published', NULL, N'教务处', DATEADD(DAY, -2, GETDATE()), GETDATE(), GETDATE()
END
GO

PRINT N'04 教务能力升级迁移完成。'
GO
-- =====================================================================
-- 03 课程时间表（CourseSchedule）
-- 一门课程可排多个时间段；星期 1=周一 … 7=周日，节次按每天 12 节编排。
-- 依赖 01_create_database.sql 中的 dbo.Course。
-- =====================================================================
USE StudentDB;
GO

IF OBJECT_ID(N'dbo.CourseSchedule', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CourseSchedule (
       ScheduleID           int                  IDENTITY(1,1) NOT NULL,
       CourseID             nvarchar(16)         NOT NULL,
       Weekday              int                  NOT NULL,
       StartSection         int                  NOT NULL,
       EndSection           int                  NOT NULL,
       Classroom            nvarchar(20)         NOT NULL,
       WeekRange            nvarchar(20)         NOT NULL,
       CONSTRAINT PK_COURSESCHEDULE PRIMARY KEY (ScheduleID),
       CONSTRAINT CK_COURSESCHEDULE_WEEKDAY CHECK (Weekday BETWEEN 1 AND 7),
       CONSTRAINT CK_COURSESCHEDULE_SECTION CHECK (StartSection BETWEEN 1 AND 12 AND EndSection >= StartSection AND EndSection <= 12),
       CONSTRAINT FK_COURSESCHEDULE_COURSE FOREIGN KEY (CourseID) REFERENCES dbo.Course(CourseID)
    );
END
GO

-- 课程号外键列的非聚集索引，便于按课程查询课表；脚本可重复执行，已存在则跳过。
IF NOT EXISTS (SELECT 1 FROM sys.indexes
    WHERE name = N'IX_CourseSchedule_Course' AND object_id = OBJECT_ID(N'dbo.CourseSchedule'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_CourseSchedule_Course ON dbo.CourseSchedule (CourseID ASC);
END
GO

EXEC sp_addextendedproperty 'MS_Description', N'课程时间表', 'SCHEMA', N'dbo', 'TABLE', N'CourseSchedule'
GO
EXEC sp_addextendedproperty 'MS_Description', N'星期（1=周一 … 7=周日）', 'SCHEMA', N'dbo', 'TABLE', N'CourseSchedule', 'COLUMN', N'Weekday'
GO
EXEC sp_addextendedproperty 'MS_Description', N'开始节次', 'SCHEMA', N'dbo', 'TABLE', N'CourseSchedule', 'COLUMN', N'StartSection'
GO
EXEC sp_addextendedproperty 'MS_Description', N'结束节次', 'SCHEMA', N'dbo', 'TABLE', N'CourseSchedule', 'COLUMN', N'EndSection'
GO

-- 演示排课（可重复执行：先清空再写入）
DELETE FROM dbo.CourseSchedule;
GO

INSERT INTO dbo.CourseSchedule (CourseID, Weekday, StartSection, EndSection, Classroom, WeekRange) VALUES
    (N'10000001', 1, 1, 2, N'教A-201', N'1-16周'),
    (N'10000001', 3, 3, 4, N'教A-201', N'1-16周'),
    (N'10000002', 1, 3, 4, N'教A-305', N'1-16周'),
    (N'10000002', 4, 1, 2, N'教A-305', N'1-16周'),
    (N'10000003', 2, 1, 2, N'教B-102', N'1-16周'),
    (N'10000003', 5, 3, 4, N'教B-102', N'1-16周'),
    (N'10000004', 2, 3, 4, N'教B-210', N'1-16周'),
    (N'10000004', 4, 5, 6, N'教B-210', N'1-16周'),
    (N'10000005', 3, 1, 2, N'教A-401', N'1-16周'),
    (N'10000005', 5, 1, 2, N'教A-401', N'1-16周'),
    (N'10000006', 4, 3, 4, N'教A-208', N'1-16周'),
    (N'10000007', 1, 5, 6, N'教C-101', N'1-16周'),
    (N'10000007', 3, 5, 6, N'教C-101', N'1-16周');
GO

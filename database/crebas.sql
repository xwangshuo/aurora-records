/*==============================================================*/
/* DBMS name:      Microsoft SQL Server 2016                    */
/* Created on:     2026/10/4 12:40:48                           */
/*==============================================================*/

-- 历史基线（2026-10-04 PowerDesigner 导出，仅 7 张表，缺 MajorCourse / CourseSchedule 与后续字段），
-- 仅供对照，请勿直接执行；现行初始化脚本为 01 → 02 → 03。


if exists (select 1
   from sys.sysreferences r join sys.sysobjects o on (o.id = r.constid and o.type = 'F')
   where r.fkeyid = object_id('Mark') and o.name = 'FK_MARK_REF_COURSE')
alter table Mark
   drop constraint FK_MARK_REF_COURSE
go

if exists (select 1
   from sys.sysreferences r join sys.sysobjects o on (o.id = r.constid and o.type = 'F')
   where r.fkeyid = object_id('Mark') and o.name = 'FK_MARK_REF_STUDENT')
alter table Mark
   drop constraint FK_MARK_REF_STUDENT
go

if exists (select 1
   from sys.sysreferences r join sys.sysobjects o on (o.id = r.constid and o.type = 'F')
   where r.fkeyid = object_id('Student') and o.name = 'FK_STUDENT_REF_MAJOR')
alter table Student
   drop constraint FK_STUDENT_REF_MAJOR
go

if exists (select 1
   from sys.sysreferences r join sys.sysobjects o on (o.id = r.constid and o.type = 'F')
   where r.fkeyid = object_id('UsersInRoles') and o.name = 'FK_USERSINROLES_REF_ROLES')
alter table UsersInRoles
   drop constraint FK_USERSINROLES_REF_ROLES
go

if exists (select 1
   from sys.sysreferences r join sys.sysobjects o on (o.id = r.constid and o.type = 'F')
   where r.fkeyid = object_id('UsersInRoles') and o.name = 'FK_USERSINROLES_REF_USERS')
alter table UsersInRoles
   drop constraint FK_USERSINROLES_REF_USERS
go

if exists (select 1
            from  sysindexes
           where  id    = object_id('Course')
            and   name  = 'IX_Course_CourseName'
            and   indid > 0
            and   indid < 255)
   drop index Course.IX_Course_CourseName
go

if exists (select 1
            from  sysobjects
           where  id = object_id('Course')
            and   type = 'U')
   drop table Course
go

if exists (select 1
            from  sysobjects
           where  id = object_id('Major')
            and   type = 'U')
   drop table Major
go

if exists (select 1
            from  sysindexes
           where  id    = object_id('Mark')
            and   name  = 'IX_Mark_Mark'
            and   indid > 0
            and   indid < 255)
   drop index Mark.IX_Mark_Mark
go

if exists (select 1
            from  sysindexes
           where  id    = object_id('Mark')
            and   name  = 'Course_Mark_FK'
            and   indid > 0
            and   indid < 255)
   drop index Mark.Course_Mark_FK
go

if exists (select 1
            from  sysindexes
           where  id    = object_id('Mark')
            and   name  = 'Student_Mark_FK'
            and   indid > 0
            and   indid < 255)
   drop index Mark.Student_Mark_FK
go

if exists (select 1
            from  sysobjects
           where  id = object_id('Mark')
            and   type = 'U')
   drop table Mark
go

if exists (select 1
            from  sysobjects
           where  id = object_id('Roles')
            and   type = 'U')
   drop table Roles
go

if exists (select 1
            from  sysindexes
           where  id    = object_id('Student')
            and   name  = 'IX_Student_Birthday'
            and   indid > 0
            and   indid < 255)
   drop index Student.IX_Student_Birthday
go

if exists (select 1
            from  sysindexes
           where  id    = object_id('Student')
            and   name  = 'IX_Student_Name'
            and   indid > 0
            and   indid < 255)
   drop index Student.IX_Student_Name
go

if exists (select 1
            from  sysindexes
           where  id    = object_id('Student')
            and   name  = 'Major_Student_FK'
            and   indid > 0
            and   indid < 255)
   drop index Student.Major_Student_FK
go

if exists (select 1
            from  sysobjects
           where  id = object_id('Student')
            and   type = 'U')
   drop table Student
go

if exists (select 1
            from  sysindexes
           where  id    = object_id('Users')
            and   name  = 'IX_Users_Login'
            and   indid > 0
            and   indid < 255)
   drop index Users.IX_Users_Login
go

if exists (select 1
            from  sysindexes
           where  id    = object_id('Users')
            and   name  = 'IX_Users_LoginName'
            and   indid > 0
            and   indid < 255)
   drop index Users.IX_Users_LoginName
go

if exists (select 1
            from  sysobjects
           where  id = object_id('Users')
            and   type = 'U')
   drop table Users
go

if exists (select 1
            from  sysindexes
           where  id    = object_id('UsersInRoles')
            and   name  = 'Role_User_FK'
            and   indid > 0
            and   indid < 255)
   drop index UsersInRoles.Role_User_FK
go

if exists (select 1
            from  sysindexes
           where  id    = object_id('UsersInRoles')
            and   name  = 'User_Role_FK'
            and   indid > 0
            and   indid < 255)
   drop index UsersInRoles.User_Role_FK
go

if exists (select 1
            from  sysobjects
           where  id = object_id('UsersInRoles')
            and   type = 'U')
   drop table UsersInRoles
go

/*==============================================================*/
/* Table: Course                                                */
/*==============================================================*/
create table Course (
   CourseID             nvarchar(16)         not null,
   CourseName           nvarchar(50)         not null,
   Hours                int                  not null,
   Credit               decimal(8,2)         not null,
   constraint PK_COURSE primary key (CourseID)
)
go

if exists (select 1 from  sys.extended_properties
           where major_id = object_id('Course') and minor_id = 0)
begin 
   declare @CurrentUser sysname 
select @CurrentUser = user_name() 
execute sp_dropextendedproperty 'MS_Description',  
   'schema', @CurrentUser, 'table', 'Course' 
 
end 


select @CurrentUser = user_name() 
execute sp_addextendedproperty 'MS_Description',  
   '�γ�', 
   'schema', @CurrentUser, 'table', 'Course'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Course')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'CourseID')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Course', 'column', 'CourseID'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '�γ̺�',
   'schema', @CurrentUser, 'table', 'Course', 'column', 'CourseID'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Course')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'CourseName')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Course', 'column', 'CourseName'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '�γ�����',
   'schema', @CurrentUser, 'table', 'Course', 'column', 'CourseName'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Course')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'Hours')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Course', 'column', 'Hours'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   'ѧʱ',
   'schema', @CurrentUser, 'table', 'Course', 'column', 'Hours'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Course')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'Credit')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Course', 'column', 'Credit'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   'ѧ��',
   'schema', @CurrentUser, 'table', 'Course', 'column', 'Credit'
go

/*==============================================================*/
/* Index: IX_Course_CourseName                                  */
/*==============================================================*/




create nonclustered index IX_Course_CourseName on Course (CourseName ASC)
go

/*==============================================================*/
/* Table: Major                                                 */
/*==============================================================*/
create table Major (
   MajorID              nvarchar(10)         not null,
   MajorName            nvarchar(50)         not null,
   constraint PK_MAJOR primary key (MajorID)
)
go

if exists (select 1 from  sys.extended_properties
           where major_id = object_id('Major') and minor_id = 0)
begin 
   declare @CurrentUser sysname 
select @CurrentUser = user_name() 
execute sp_dropextendedproperty 'MS_Description',  
   'schema', @CurrentUser, 'table', 'Major' 
 
end 


select @CurrentUser = user_name() 
execute sp_addextendedproperty 'MS_Description',  
   'רҵ', 
   'schema', @CurrentUser, 'table', 'Major'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Major')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'MajorID')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Major', 'column', 'MajorID'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   'רҵ���',
   'schema', @CurrentUser, 'table', 'Major', 'column', 'MajorID'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Major')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'MajorName')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Major', 'column', 'MajorName'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   'רҵ����',
   'schema', @CurrentUser, 'table', 'Major', 'column', 'MajorName'
go

/*==============================================================*/
/* Table: Mark                                                  */
/*==============================================================*/
create table Mark (
   Sno                  nvarchar(16)         not null,
   CourseID             nvarchar(16)         not null,
   Mark                 int                  null,
   constraint PK_MARK primary key (CourseID, Sno)
)
go

if exists (select 1 from  sys.extended_properties
           where major_id = object_id('Mark') and minor_id = 0)
begin 
   declare @CurrentUser sysname 
select @CurrentUser = user_name() 
execute sp_dropextendedproperty 'MS_Description',  
   'schema', @CurrentUser, 'table', 'Mark' 
 
end 


select @CurrentUser = user_name() 
execute sp_addextendedproperty 'MS_Description',  
   '�ɼ�', 
   'schema', @CurrentUser, 'table', 'Mark'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Mark')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'Sno')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Mark', 'column', 'Sno'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   'ѧ��',
   'schema', @CurrentUser, 'table', 'Mark', 'column', 'Sno'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Mark')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'CourseID')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Mark', 'column', 'CourseID'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '�γ̺�',
   'schema', @CurrentUser, 'table', 'Mark', 'column', 'CourseID'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Mark')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'Mark')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Mark', 'column', 'Mark'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '�ɼ�',
   'schema', @CurrentUser, 'table', 'Mark', 'column', 'Mark'
go

/*==============================================================*/
/* Index: Student_Mark_FK                                       */
/*==============================================================*/




create nonclustered index Student_Mark_FK on Mark (Sno ASC)
go

/*==============================================================*/
/* Index: Course_Mark_FK                                        */
/*==============================================================*/




create nonclustered index Course_Mark_FK on Mark (CourseID ASC)
go

/*==============================================================*/
/* Index: IX_Mark_Mark                                          */
/*==============================================================*/




create nonclustered index IX_Mark_Mark on Mark (Mark ASC)
go

/*==============================================================*/
/* Table: Roles                                                 */
/*==============================================================*/
create table Roles (
   RoleID               bigint               not null,
   RoleName             nvarchar(20)         not null,
   constraint PK_ROLES primary key (RoleID)
)
go

if exists (select 1 from  sys.extended_properties
           where major_id = object_id('Roles') and minor_id = 0)
begin 
   declare @CurrentUser sysname 
select @CurrentUser = user_name() 
execute sp_dropextendedproperty 'MS_Description',  
   'schema', @CurrentUser, 'table', 'Roles' 
 
end 


select @CurrentUser = user_name() 
execute sp_addextendedproperty 'MS_Description',  
   '��ɫ', 
   'schema', @CurrentUser, 'table', 'Roles'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Roles')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'RoleID')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Roles', 'column', 'RoleID'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '��ɫ���',
   'schema', @CurrentUser, 'table', 'Roles', 'column', 'RoleID'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Roles')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'RoleName')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Roles', 'column', 'RoleName'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '��ɫ����',
   'schema', @CurrentUser, 'table', 'Roles', 'column', 'RoleName'
go

/*==============================================================*/
/* Table: Student                                               */
/*==============================================================*/
create table Student (
   Sno                  nvarchar(16)         not null,
   Name                 nvarchar(10)         not null,
   Gender               nvarchar(2)          null,
   Birthday             datetime             null,
   MajorID              nvarchar(10)         not null,
   constraint PK_STUDENT primary key (Sno)
)
go

if exists (select 1 from  sys.extended_properties
           where major_id = object_id('Student') and minor_id = 0)
begin 
   declare @CurrentUser sysname 
select @CurrentUser = user_name() 
execute sp_dropextendedproperty 'MS_Description',  
   'schema', @CurrentUser, 'table', 'Student' 
 
end 


select @CurrentUser = user_name() 
execute sp_addextendedproperty 'MS_Description',  
   'ѧ��', 
   'schema', @CurrentUser, 'table', 'Student'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Student')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'Sno')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Student', 'column', 'Sno'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   'ѧ��',
   'schema', @CurrentUser, 'table', 'Student', 'column', 'Sno'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Student')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'Name')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Student', 'column', 'Name'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '����',
   'schema', @CurrentUser, 'table', 'Student', 'column', 'Name'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Student')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'Gender')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Student', 'column', 'Gender'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '�Ա�',
   'schema', @CurrentUser, 'table', 'Student', 'column', 'Gender'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Student')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'Birthday')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Student', 'column', 'Birthday'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '��������',
   'schema', @CurrentUser, 'table', 'Student', 'column', 'Birthday'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Student')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'MajorID')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Student', 'column', 'MajorID'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   'רҵ���',
   'schema', @CurrentUser, 'table', 'Student', 'column', 'MajorID'
go

/*==============================================================*/
/* Index: Major_Student_FK                                      */
/*==============================================================*/




create nonclustered index Major_Student_FK on Student (MajorID ASC)
go

/*==============================================================*/
/* Index: IX_Student_Name                                       */
/*==============================================================*/




create nonclustered index IX_Student_Name on Student (Name ASC)
go

/*==============================================================*/
/* Index: IX_Student_Birthday                                   */
/*==============================================================*/




create nonclustered index IX_Student_Birthday on Student (Birthday ASC)
go

/*==============================================================*/
/* Table: Users                                                 */
/*==============================================================*/
create table Users (
   UserID               bigint               not null,
   LoginName            nvarchar(20)         not null,
   Password             nvarchar(50)         not null,
   Name                 nvarchar(20)         not null,
   IsAvailable          bit                  not null default 1,
   constraint PK_USERS primary key (UserID)
)
go

if exists (select 1 from  sys.extended_properties
           where major_id = object_id('Users') and minor_id = 0)
begin 
   declare @CurrentUser sysname 
select @CurrentUser = user_name() 
execute sp_dropextendedproperty 'MS_Description',  
   'schema', @CurrentUser, 'table', 'Users' 
 
end 


select @CurrentUser = user_name() 
execute sp_addextendedproperty 'MS_Description',  
   '�û�', 
   'schema', @CurrentUser, 'table', 'Users'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Users')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'UserID')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Users', 'column', 'UserID'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '�û����',
   'schema', @CurrentUser, 'table', 'Users', 'column', 'UserID'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Users')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'LoginName')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Users', 'column', 'LoginName'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '��¼��',
   'schema', @CurrentUser, 'table', 'Users', 'column', 'LoginName'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Users')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'Password')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Users', 'column', 'Password'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '����',
   'schema', @CurrentUser, 'table', 'Users', 'column', 'Password'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Users')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'Name')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Users', 'column', 'Name'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '����',
   'schema', @CurrentUser, 'table', 'Users', 'column', 'Name'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('Users')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'IsAvailable')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'Users', 'column', 'IsAvailable'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '�Ƿ���Ч',
   'schema', @CurrentUser, 'table', 'Users', 'column', 'IsAvailable'
go

/*==============================================================*/
/* Index: IX_Users_LoginName                                    */
/*==============================================================*/




create unique nonclustered index IX_Users_LoginName on Users (LoginName ASC)
go

/*==============================================================*/
/* Index: IX_Users_Login                                        */
/*==============================================================*/




create nonclustered index IX_Users_Login on Users (LoginName ASC,
  Password ASC)
go

/*==============================================================*/
/* Table: UsersInRoles                                          */
/*==============================================================*/
create table UsersInRoles (
   RoleID               bigint               not null,
   UserID               bigint               not null,
   constraint PK_USERSINROLES primary key (RoleID, UserID)
)
go

if exists (select 1 from  sys.extended_properties
           where major_id = object_id('UsersInRoles') and minor_id = 0)
begin 
   declare @CurrentUser sysname 
select @CurrentUser = user_name() 
execute sp_dropextendedproperty 'MS_Description',  
   'schema', @CurrentUser, 'table', 'UsersInRoles' 
 
end 


select @CurrentUser = user_name() 
execute sp_addextendedproperty 'MS_Description',  
   '�û���ɫ', 
   'schema', @CurrentUser, 'table', 'UsersInRoles'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('UsersInRoles')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'RoleID')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'UsersInRoles', 'column', 'RoleID'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '��ɫ���',
   'schema', @CurrentUser, 'table', 'UsersInRoles', 'column', 'RoleID'
go

if exists(select 1 from sys.extended_properties p where
      p.major_id = object_id('UsersInRoles')
  and p.minor_id = (select c.column_id from sys.columns c where c.object_id = p.major_id and c.name = 'UserID')
)
begin
   declare @CurrentUser sysname
select @CurrentUser = user_name()
execute sp_dropextendedproperty 'MS_Description', 
   'schema', @CurrentUser, 'table', 'UsersInRoles', 'column', 'UserID'

end


select @CurrentUser = user_name()
execute sp_addextendedproperty 'MS_Description', 
   '�û����',
   'schema', @CurrentUser, 'table', 'UsersInRoles', 'column', 'UserID'
go

/*==============================================================*/
/* Index: User_Role_FK                                          */
/*==============================================================*/




create nonclustered index User_Role_FK on UsersInRoles (UserID ASC)
go

/*==============================================================*/
/* Index: Role_User_FK                                          */
/*==============================================================*/




create nonclustered index Role_User_FK on UsersInRoles (RoleID ASC)
go

alter table Mark
   add constraint FK_MARK_REF_COURSE foreign key (CourseID)
      references Course (CourseID)
go

alter table Mark
   add constraint FK_MARK_REF_STUDENT foreign key (Sno)
      references Student (Sno)
go

alter table Student
   add constraint FK_STUDENT_REF_MAJOR foreign key (MajorID)
      references Major (MajorID)
go

alter table UsersInRoles
   add constraint FK_USERSINROLES_REF_ROLES foreign key (RoleID)
      references Roles (RoleID)
go

alter table UsersInRoles
   add constraint FK_USERSINROLES_REF_USERS foreign key (UserID)
      references Users (UserID)
         on delete cascade
go


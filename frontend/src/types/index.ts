// 与后端 Models 对应的 TypeScript 类型定义

/** 统一响应结构 */
export interface ApiResult<T = unknown> {
  code: number
  message: string
  data: T
}

/** 分页结果 */
export interface PagedResult<T> {
  total: number
  items: T[]
}

/** 分页查询参数 */
export interface PageQuery {
  page: number
  pageSize: number
  keyword?: string
}

/** 角色标识（作为路由 meta.roles 的取值） */
export const RoleNames = {
  Admin: '系统管理员',
  Teacher: '教师',
  Student: '学生',
} as const

/** 登录响应 */
export interface LoginResponse {
  token: string
  userId: number
  loginName: string
  name: string
  roleName: string
  sno?: string | null
}

/** 专业 */
export interface Major {
  majorId: string
  majorName: string
}

/** 课程任课教师 */
export interface CourseTeacher {
  userId: number
  loginName: string
  name: string
}

/** 课程 */
export interface Course {
  courseId: string
  courseName: string
  hours: number
  credit: number
  /** 课程容量上限；null 表示不限容量 */
  capacity?: number | null
  /** 成绩状态：Draft 草稿 / Submitted 待审核 / Locked 已锁定 */
  gradeStatus?: string
  /** 任课教师列表（管理员维护） */
  teachers?: CourseTeacher[]
}

/** 学生列表项 */
export interface StudentItem {
  sno: string
  name: string
  gender?: string | null
  birthday?: string | null
  majorId: string
  majorName: string
  hasAccount: boolean
  markCount: number
}

/** 培养计划课程行 */
export interface TrainingPlanCourse {
  courseId: string
  courseName: string
  hours: number
  credit: number
  studentCount: number
}

/** 培养计划学生行 */
export interface TrainingPlanStudent {
  sno: string
  name: string
  gender?: string | null
  majorName: string
  mark?: number | null
}

/** 我的选课记录 */
export interface MySelection {
  courseId: string
  courseName: string
  hours: number
  credit: number
  mark?: number | null
  hasMark: boolean
  inPlan: boolean
  /** 成绩状态：Draft / Submitted / Locked；仅 Locked 时成绩可见 */
  gradeStatus?: string
}

/** 可选课程 */
export interface AvailableCourse {
  courseId: string
  courseName: string
  hours: number
  credit: number
  inPlan: boolean
  /** 课程容量上限；null 表示不限容量 */
  capacity?: number | null
  /** 当前已选人数 */
  enrolledCount: number
  /** 剩余名额；不限容量时为 null */
  remaining?: number | null
  /** 是否已满员 */
  full: boolean
  /** 与已选课程的上课时间冲突说明；无冲突为 null */
  conflict?: string | null
  /** 先修课程未通过（已选/未选该课程时后端阻断选课） */
  prerequisiteBlocked?: boolean
  /** 未满足的先修课程说明，如「《数据库原理》」 */
  prerequisiteMessage?: string | null
}

/** 选课规则与当前状态（学生端选课中心顶部提示） */
export interface SelectionRules {
  /** 当前是否处于可选/可退时间窗口内（未配置窗口时为 true） */
  windowOpen: boolean
  /** 是否配置了选课时间窗口（开始或结束时间任一非空） */
  windowConfigured: boolean
  startsAt?: string | null
  endsAt?: string | null
  /** 选课学分上限；null 表示不限制 */
  maxCredits?: number | null
  /** 当前已选课程总学分 */
  selectedCredits: number
  /** 剩余可选学分；未设上限时为 null */
  remainingCredits?: number | null
  /** 服务器当前时间 */
  serverTime: string
  /** 面向学生的规则说明，例如「选课进行中，截止 2026-12-20 23:59」 */
  message: string
}

/** 成绩单行 */
export interface TranscriptItem {
  courseId: string
  courseName: string
  hours: number
  credit: number
  mark?: number | null
  gradePoint?: number | null
}

/** 成绩单 */
export interface Transcript {
  student: {
    sno: string
    name: string
    gender?: string | null
    majorName: string
  }
  items: TranscriptItem[]
  totalCredit: number
  earnedCredit: number
  averageScore: number
  averageGradePoint: number
}

/** 录入成绩：课程与进度 */
export interface MarkCourse {
  courseId: string
  courseName: string
  totalCount: number
  gradedCount: number
  /** 成绩状态：Draft / Submitted / Locked */
  gradeStatus?: string
  /** 成绩状态中文：草稿 / 待审核 / 已锁定 */
  gradeStatusLabel?: string
}

/** 成绩状态流转结果（提交审核 / 审核通过 / 退回重审） */
export interface GradeStatusResult {
  courseId: string
  gradeStatus: string
  gradeStatusLabel: string
}

/** 录入成绩：学生行 */
export interface MarkEntry {
  sno: string
  name: string
  gender?: string | null
  majorName: string
  mark?: number | null
}

/** 用户列表项 */
export interface UserItem {
  userId: number
  loginName: string
  name: string
  roleName: string
  isAvailable: boolean
}

/** 看板统计卡片 */
export interface DashboardOverview {
  majorCount: number
  courseCount: number
  studentCount: number
  teacherCount: number
  selectionCount: number
  gradedCount: number
  averageScore: number
}

/** 名称-数值对 */
export interface NameValue {
  name: string
  value: number
}

/** 看板图表数据 */
export interface DashboardCharts {
  studentsByMajor: NameValue[]
  selectionsByCourse: NameValue[]
  averageByMajor: NameValue[]
  scoreDistribution: NameValue[]
}

/** 课程成绩分析（看板扩展指标） */
export interface CourseAnalysis {
  courseId: string
  courseName: string
  average: number
  passRate: number
  max: number
  min: number
  total: number
}

/** 学业状态枚举（后端 AcademicStanding） */
export type Standing = 'Excellent' | 'Good' | 'Attention' | 'HighRisk'

/** 看板洞察：优秀学生 */
export interface TopStudent {
  sno: string
  name: string
  majorName?: string | null
  averageScore: number
  gradedCount: number
}

/** 看板洞察：学业预警学生 */
export interface AtRiskStudent {
  sno: string
  name: string
  majorName?: string | null
  failedCount: number
  averageScore: number
  standing: Standing | string
  standingLabel: string
}

/** 看板洞察：专业学业统计 */
export interface MajorStats {
  majorId: string
  majorName: string
  studentCount: number
  averageScore: number
  passRate: number
}

/** 看板洞察：待录成绩课程 */
export interface UngradedCourse {
  courseId: string
  courseName: string
  totalCount: number
  gradedCount: number
  ungradedCount: number
}

/** 看板学业洞察 */
export interface DashboardInsights {
  topStudents: TopStudent[]
  atRiskStudents: AtRiskStudent[]
  majorStats: MajorStats[]
  ungradedCourses: UngradedCourse[]
  standingSummary: NameValue[]
}

/** 学生画像：基本信息 */
export interface ProfileStudent {
  sno: string
  name: string
  gender?: string | null
  birthday?: string | null
  majorId: string
  majorName?: string | null
  hasAccount: boolean
}

/** 学生画像：学业汇总 */
export interface ProfileAcademic {
  gradedCount: number
  plannedCount: number
  failedCount: number
  averageScore: number
  averageGradePoint: number
  totalCredit: number
  earnedCredit: number
  majorRank: number
  majorSize: number
  standing: Standing | string
  standingLabel: string
}

/** 学生画像：课程成绩行 */
export interface ProfileCourse {
  courseId: string
  courseName: string
  hours?: number | null
  credit?: number | null
  mark?: number | null
  gradePoint?: number | null
  inPlan: boolean
  hasMark: boolean
  passed: boolean
}

/** 学生学业画像 */
export interface StudentProfile {
  student: ProfileStudent
  academic: ProfileAcademic
  bands: NameValue[]
  courses: ProfileCourse[]
}

/** 单门课程成绩统计 */
export interface CourseStats {
  courseId: string
  courseName: string
  totalCount: number
  gradedCount: number
  ungradedCount: number
  averageScore: number
  passRate: number
  maxScore: number
  minScore: number
  bands: NameValue[]
}

/** 花名册导入结果 */
export interface RosterImportResult {
  totalRows: number
  updated: number
  skipped: number
  errors: string[]
}

/** 一个排课时间段 */
export interface ScheduleSlot {
  scheduleId: number
  courseId: string
  weekday: number
  startSection: number
  endSection: number
  classroom: string
  weekRange: string
}

/** 周课表中的一个时间段（含课程信息） */
export interface TimetableSlot {
  courseId: string
  courseName: string
  credit: number | null
  weekday: number
  startSection: number
  endSection: number
  classroom: string
  weekRange: string
}

/** 当前角色可见的周课表 */
export interface Timetable {
  role: string
  slots: TimetableSlot[]
}

/** 某门课程的排课信息 */
export interface CourseSchedule {
  courseId: string
  courseName: string
  slots: ScheduleSlot[]
}

/** 保存排课的时间段输入 */
export interface ScheduleSlotInput {
  weekday: number
  startSection: number
  endSection: number
  classroom: string
  weekRange: string
}

/* ===================== 全局搜索 ===================== */

/** 全局搜索单条结果 */
export interface SearchItem {
  /** 结果唯一标识（DOM key 用），例如 student:2026001 */
  id: string
  /** 主标题，如学生姓名、课程名、公告标题 */
  title: string
  /** 副标题，如「软件工程 · 2026001」「3 学分 · 48 学时」 */
  subtitle: string
  /** 右侧增强信息（可为空） */
  meta?: string | null
  /** 点击后跳转的路由路径 */
  route: string
  /** 点击后附加的查询参数，如 { sno: '2026001' } */
  query?: Record<string, string> | null
}

/** 全局搜索结果分组 */
export interface SearchGroup {
  /** 分组键：student / course / major / account / score / announcement */
  key: string
  /** 分组显示名，如「学生档案」 */
  label: string
  /** 该分组实际命中总数（可能大于 items.length） */
  total: number
  items: SearchItem[]
}

/** 全局搜索响应 */
export interface SearchResponse {
  keyword: string
  /** 本次返回的结果条目总数 */
  total: number
  groups: SearchGroup[]
}

/* ===================== 教务公告 ===================== */

/** 公告状态：草稿 / 已发布 / 已撤回 */
export type AnnouncementStatus = 'Draft' | 'Published' | 'Withdrawn'

/** 公告分类（前后端共用口径） */
export const AnnouncementCategories = [
  '教务通知',
  '选课安排',
  '考试安排',
  '成绩公告',
  '系统公告',
] as const

/** 公告目标角色：null 表示全体 */
export type AnnouncementTargetRole = string | null

/** 教务公告 */
export interface AnnouncementItem {
  id: number
  title: string
  category: string
  /** null = 全体可见；否则为角色名（系统管理员 / 教师 / 学生） */
  targetRole?: string | null
  /** 列表摘要（纯文本，前端取 content 前若干字） */
  summary: string
  content: string
  pinned: boolean
  status: AnnouncementStatus | string
  publisherName: string
  publishedAt?: string | null
  createdAt: string
  updatedAt: string
}

/** 新建 / 编辑公告的请求体 */
export interface AnnouncementInput {
  title: string
  category: string
  targetRole?: string | null
  content: string
  pinned: boolean
  /** 仅新建时生效：true 表示保存后立即发布 */
  publishNow?: boolean
}

/* ===================== 教务设置 ===================== */

/** 系统教务设置（管理员维护） */
export interface SystemSettings {
  /** 当前学期名称，如「2026-2027 学年第一学期」 */
  term: string
  /** 选课开放开始时间，格式 YYYY-MM-DDTHH:mm:ss；null 表示不限制 */
  selectionWindowStart?: string | null
  /** 选课开放结束时间，格式 YYYY-MM-DDTHH:mm:ss；null 表示不限制 */
  selectionWindowEnd?: string | null
  /** 选课学分上限；null 表示不限制 */
  maxCredits?: number | null
  updatedAt?: string | null
}

/* ===================== 操作日志（审计） ===================== */

/** 一条操作日志 */
export interface AuditLogItem {
  id: number
  createdAt: string
  userId?: number | null
  loginName: string
  name: string
  roleName: string
  /** HTTP 方法：POST / PUT / DELETE / PATCH */
  method: string
  /** 请求路径，如 /api/mark/save */
  path: string
  /** 规范化后的操作名称，如「保存成绩」 */
  action: string
  /** 补充说明（如课程名、学号、公告标题等） */
  detail: string
  statusCode: number
  success: boolean
  ip: string
  durationMs: number
}

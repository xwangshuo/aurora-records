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

/** 课程 */
export interface Course {
  courseId: string
  courseName: string
  hours: number
  credit: number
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
}

/** 可选课程 */
export interface AvailableCourse {
  courseId: string
  courseName: string
  hours: number
  credit: number
  inPlan: boolean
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

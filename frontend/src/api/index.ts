import http, { request } from './http'
import { filenameFromDisposition } from '@/utils/download'
import type {
  AnnouncementInput,
  AnnouncementItem,
  AuditLogItem,
  AvailableCourse,
  Course,
  CourseAnalysis,
  CourseStats,
  DashboardCharts,
  DashboardInsights,
  DashboardOverview,
  GradeStatusResult,
  LoginResponse,
  Major,
  MarkCourse,
  MarkEntry,
  MySelection,
  NameValue,
  PagedResult,
  RosterImportResult,
  ScheduleSlotInput,
  SearchResponse,
  SelectionRules,
  SystemSettings,
  Timetable,
  CourseSchedule,
  StudentItem,
  StudentProfile,
  TrainingPlanCourse,
  TrainingPlanStudent,
  Transcript,
  UserItem,
} from '@/types'

/** 认证相关接口 */
export const authApi = {
  login: (loginName: string, password: string) =>
    request<LoginResponse>(http.post('/auth/login', { loginName, password })),
  profile: () => request<LoginResponse>(http.get('/auth/profile')),
  changePassword: (oldPassword: string, newPassword: string) =>
    request<null>(http.post('/auth/change-password', { oldPassword, newPassword })),
}

/** 专业管理 */
export const majorApi = {
  list: (params: { page: number; pageSize: number; keyword?: string }) =>
    request<PagedResult<Major>>(http.get('/major/list', { params })),
  all: () => request<Major[]>(http.get('/major/all')),
  create: (data: { majorId?: string; majorName: string }) => request<string>(http.post('/major', data)),
  update: (id: string, data: { majorName: string }) => request<null>(http.put(`/major/${id}`, data)),
  remove: (id: string) => request<null>(http.delete(`/major/${id}`)),
}

/** 学生管理 */
export const studentApi = {
  list: (params: {
    page: number
    pageSize: number
    keyword?: string
    majorId?: string
    gender?: string
  }) => request<PagedResult<StudentItem>>(http.get('/student/list', { params })),
  detail: (sno: string) => request<StudentItem>(http.get(`/student/${sno}`)),
  /** 学生学业画像：管理员可查看任意学生 */
  profile: (sno: string) => request<StudentProfile>(http.get(`/student/${sno}/profile`)),
  /** 当前登录学生的学业画像 */
  myProfile: () => request<StudentProfile>(http.get('/student/me/profile')),
  me: () => request<StudentItem>(http.get('/student/me')),
  create: (data: {
    sno: string
    name: string
    gender?: string
    birthday?: string
    majorId: string
    createAccount: boolean
    password?: string
  }) => request<null>(http.post('/student', data)),
  update: (
    sno: string,
    data: { name: string; gender?: string; birthday?: string; majorId: string },
  ) => request<null>(http.put(`/student/${sno}`, { ...data, sno })),
  remove: (sno: string) => request<null>(http.delete(`/student/${sno}`)),
  resetPassword: (sno: string, newPassword?: string) =>
    request<null>(http.post(`/student/${sno}/reset-password`, { newPassword })),
}

/** 课程管理 */
export const courseApi = {
  list: (params: { page: number; pageSize: number; keyword?: string }) =>
    request<PagedResult<Course>>(http.get('/course/list', { params })),
  all: () => request<Course[]>(http.get('/course/all')),
  create: (data: {
    courseId?: string
    courseName: string
    hours: number
    credit: number
    capacity?: number | null
    /** 任课教师用户编号列表（管理员指定） */
    teacherIds?: number[]
  }) => request<string>(http.post('/course', data)),
  update: (
    id: string,
    data: {
      courseName: string
      hours: number
      credit: number
      capacity?: number | null
      /** 任课教师用户编号列表；不传则保持原任课关系不变 */
      teacherIds?: number[]
    },
  ) => request<null>(http.put(`/course/${id}`, data)),
  remove: (id: string) => request<null>(http.delete(`/course/${id}`)),
}

/** 课程时间表 */
export const scheduleApi = {
  timetable: () => request<Timetable>(http.get('/schedule/timetable')),
  course: (courseId: string) =>
    request<CourseSchedule>(http.get(`/schedule/course/${courseId}`)),
  saveCourse: (courseId: string, slots: ScheduleSlotInput[]) =>
    request<CourseSchedule>(http.put(`/schedule/course/${courseId}`, { slots })),
}

/** 培养计划维护 */
export const trainingPlanApi = {
  courses: (majorId: string) =>
    request<TrainingPlanCourse[]>(http.get('/training-plan/courses', { params: { majorId } })),
  addCourse: (majorId: string, courseIds: string[]) =>
    request<number>(http.post('/training-plan/add-course', { majorId, courseIds })),
  removeCourse: (majorId: string, courseId: string) =>
    request<number>(http.delete('/training-plan/course', { params: { majorId, courseId } })),
  students: (majorId: string, courseId: string) =>
    request<TrainingPlanStudent[]>(
      http.get('/training-plan/students', { params: { majorId, courseId } }),
    ),
}

/** 选课（学生） */
export const selectionApi = {
  my: () => request<MySelection[]>(http.get('/course-selection/my')),
  available: () => request<AvailableCourse[]>(http.get('/course-selection/available')),
  rules: () => request<SelectionRules>(http.get('/course-selection/rules')),
  select: (courseId: string) => request<null>(http.post('/course-selection', { courseId })),
  unselect: (courseId: string) => request<null>(http.delete(`/course-selection/${courseId}`)),
}

/** 成绩（教师录入 / 学生成绩单） */
export const markApi = {
  courses: () => request<MarkCourse[]>(http.get('/mark/courses')),
  students: (courseId: string) =>
    request<MarkEntry[]>(http.get('/mark/students', { params: { courseId } })),
  save: (courseId: string, items: { sno: string; mark: number | null }[]) =>
    request<number>(http.post('/mark/save', { courseId, items })),
  myTranscript: () => request<Transcript>(http.get('/mark/my-transcript')),
  /** 下载成绩单（OpenXML 生成 Word/Excel），返回二进制 Blob */
  exportTranscript: async (format: 'docx' | 'xlsx'): Promise<Blob> => {
    const response = await http.get<Blob>('/mark/my-transcript/export', {
      params: { format },
      responseType: 'blob',
    })
    return response.data
  },
  /** 下载课程花名册（xlsx），同时解析后端返回的文件名 */
  exportRoster: async (courseId: string): Promise<{ blob: Blob; filename: string }> => {
    const response = await http.get<Blob>('/mark/roster/export', {
      params: { courseId },
      responseType: 'blob',
    })
    const filename =
      filenameFromDisposition(response.headers['content-disposition'] as string | undefined) ??
      `成绩花名册-${courseId}.xlsx`
    return { blob: response.data, filename }
  },
  /** 上传已填写的花名册并批量导入成绩 */
  importRoster: (courseId: string, file: File) => {
    const form = new FormData()
    form.append('file', file)
    return request<RosterImportResult>(
      http.post('/mark/roster/import', form, { params: { courseId } }),
    )
  },
  /** 单门课程成绩统计 */
  courseStats: (courseId: string) =>
    request<CourseStats>(http.get('/mark/course-stats', { params: { courseId } })),
  /** 提交审核：任课教师/管理员将草稿成绩提交教务审核 */
  submit: (courseId: string) =>
    request<GradeStatusResult>(http.post('/mark/submit', null, { params: { courseId } })),
  /** 审核通过（仅管理员）：待审核 → 已锁定，并向学生发布成绩 */
  approve: (courseId: string) =>
    request<GradeStatusResult>(http.post('/mark/approve', null, { params: { courseId } })),
  /** 退回重审（仅管理员）：待审核/已锁定 → 草稿 */
  reject: (courseId: string) =>
    request<GradeStatusResult>(http.post('/mark/reject', null, { params: { courseId } })),
}

/** 用户与角色管理 */
export const userApi = {
  teachers: () => request<UserItem[]>(http.get('/user/teachers')),
  createTeacher: (data: {
    loginName: string
    name: string
    password?: string
    isAvailable: boolean
  }) => request<null>(http.post('/user/teacher', { ...data, userId: 0 })),
  updateTeacher: (data: { userId: number; loginName: string; name: string; isAvailable: boolean }) =>
    request<null>(http.put('/user/teacher', data)),
  admins: () => request<UserItem[]>(http.get('/user/admins')),
  createAdmin: (data: {
    loginName: string
    name: string
    password?: string
    isAvailable: boolean
  }) => request<null>(http.post('/user/admin', { ...data, userId: 0 })),
  updateAdmin: (data: { userId: number; loginName: string; name: string; isAvailable: boolean }) =>
    request<null>(http.put('/user/admin', data)),
  remove: (userId: number) => request<null>(http.delete(`/user/${userId}`)),
  resetPassword: (userId: number, newPassword?: string) =>
    request<null>(http.post(`/user/${userId}/reset-password`, { newPassword })),
  toggle: (userId: number) => request<null>(http.post(`/user/${userId}/toggle-available`)),
}

/** 看板 */
export const dashboardApi = {
  overview: () => request<DashboardOverview>(http.get('/dashboard/overview')),
  charts: () => request<DashboardCharts>(http.get('/dashboard/charts')),
  courseAnalysis: () => request<CourseAnalysis[]>(http.get('/dashboard/course-analysis')),
  /** 学业洞察：优秀学生、预警名单、专业统计、待录课程、学业状态分布 */
  insights: () => request<DashboardInsights>(http.get('/dashboard/insights')),
}

/** 全局搜索：按当前登录角色聚合检索学生、课程、专业、账号、成绩与公告 */
export const searchApi = {
  search: (keyword: string, limit = 5) =>
    request<SearchResponse>(http.get('/search', { params: { keyword, limit } })),
}

/** 教务公告：全员可读已发布公告，管理员维护全部公告 */
export const announcementApi = {
  /** 已发布且当前角色可见的公告（分页） */
  list: (params: { page: number; pageSize: number; keyword?: string; category?: string }) =>
    request<PagedResult<AnnouncementItem>>(http.get('/announcement/list', { params })),
  /** 管理视图：全部状态（草稿/已发布/已撤回），仅管理员 */
  manage: (params: {
    page: number
    pageSize: number
    keyword?: string
    category?: string
    status?: string
  }) => request<PagedResult<AnnouncementItem>>(http.get('/announcement/manage', { params })),
  detail: (id: number) => request<AnnouncementItem>(http.get(`/announcement/${id}`)),
  latest: (limit = 5) =>
    request<AnnouncementItem[]>(http.get('/announcement/latest', { params: { limit } })),
  create: (data: AnnouncementInput) => request<number>(http.post('/announcement', data)),
  update: (id: number, data: AnnouncementInput) =>
    request<null>(http.put(`/announcement/${id}`, data)),
  publish: (id: number) => request<null>(http.post(`/announcement/${id}/publish`)),
  withdraw: (id: number) => request<null>(http.post(`/announcement/${id}/withdraw`)),
  remove: (id: number) => request<null>(http.delete(`/announcement/${id}`)),
}

/** 教务设置（管理员）：当前学期、选课时间窗口、选课学分上限 */
export const settingsApi = {
  get: () => request<SystemSettings>(http.get('/settings')),
  update: (data: SystemSettings) => request<null>(http.put('/settings', data)),
}

/** 操作日志（管理员） */
export const auditApi = {
  list: (params: {
    page: number
    pageSize: number
    keyword?: string
    success?: boolean | null
    from?: string
    to?: string
  }) => request<PagedResult<AuditLogItem>>(http.get('/audit/list', { params })),
}

export type { NameValue }

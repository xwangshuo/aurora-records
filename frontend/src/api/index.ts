import http, { request } from './http'
import { filenameFromDisposition } from '@/utils/download'
import type {
  AvailableCourse,
  Course,
  CourseAnalysis,
  CourseStats,
  DashboardCharts,
  DashboardInsights,
  DashboardOverview,
  LoginResponse,
  Major,
  MarkCourse,
  MarkEntry,
  MySelection,
  NameValue,
  PagedResult,
  RosterImportResult,
  ScheduleSlotInput,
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
  create: (data: { courseId?: string; courseName: string; hours: number; credit: number }) =>
    request<string>(http.post('/course', data)),
  update: (id: string, data: { courseName: string; hours: number; credit: number }) =>
    request<null>(http.put(`/course/${id}`, data)),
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

export type { NameValue }

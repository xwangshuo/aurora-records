import { createRouter, createWebHashHistory, type RouteRecordRaw } from 'vue-router'
import { RoleNames } from '@/types'
import { useUserStore } from '@/stores/user'

// meta.roles 用于控制菜单可见性与路由访问权限
declare module 'vue-router' {
  interface RouteMeta {
    title: string
    icon?: string
    roles?: string[]
    hidden?: boolean
  }
}

const routes: RouteRecordRaw[] = [
  {
    path: '/login',
    name: 'Login',
    component: () => import('@/views/LoginView.vue'),
    meta: { title: '登录', hidden: true },
  },
  {
    path: '/',
    component: () => import('@/layout/MainLayout.vue'),
    redirect: '/dashboard',
    children: [
      {
        path: 'dashboard',
        name: 'Dashboard',
        component: () => import('@/views/DashboardView.vue'),
        meta: { title: '工作台', icon: 'DataLine' },
      },
      {
        path: 'notice',
        name: 'NoticeCenter',
        component: () => import('@/views/notice/NoticeCenterView.vue'),
        meta: { title: '教务公告', icon: 'Notification' },
      },
      {
        path: 'basic/major',
        name: 'Major',
        component: () => import('@/views/basic/MajorView.vue'),
        meta: { title: '专业目录', icon: 'School', roles: [RoleNames.Admin] },
      },
      {
        path: 'basic/student',
        name: 'Student',
        component: () => import('@/views/basic/StudentView.vue'),
        meta: { title: '学生档案', icon: 'User', roles: [RoleNames.Admin] },
      },
      {
        path: 'basic/course',
        name: 'Course',
        component: () => import('@/views/basic/CourseView.vue'),
        meta: { title: '课程管理', icon: 'Notebook', roles: [RoleNames.Admin] },
      },
      {
        path: 'schedule',
        name: 'Timetable',
        component: () => import('@/views/schedule/TimetableView.vue'),
        meta: {
          title: '课程表',
          icon: 'Calendar',
          roles: [RoleNames.Admin, RoleNames.Teacher, RoleNames.Student],
        },
      },
      {
        path: 'training/plan',
        name: 'TrainingPlan',
        component: () => import('@/views/training/TrainingPlanView.vue'),
        meta: { title: '培养计划', icon: 'Files', roles: [RoleNames.Admin] },
      },
      {
        path: 'training/selection',
        name: 'Selection',
        component: () => import('@/views/training/SelectionView.vue'),
        meta: { title: '选课中心', icon: 'Checked', roles: [RoleNames.Student] },
      },
      {
        path: 'score/entry',
        name: 'MarkEntry',
        component: () => import('@/views/score/MarkEntryView.vue'),
        meta: { title: '成绩录入', icon: 'EditPen', roles: [RoleNames.Teacher, RoleNames.Admin] },
      },
      {
        path: 'score/transcript',
        name: 'Transcript',
        component: () => import('@/views/score/TranscriptView.vue'),
        meta: { title: '我的成绩单', icon: 'Document', roles: [RoleNames.Student] },
      },
      {
        path: 'system/announcement',
        name: 'SystemAnnouncement',
        component: () => import('@/views/system/AnnouncementManageView.vue'),
        meta: { title: '公告管理', icon: 'Promotion', roles: [RoleNames.Admin] },
      },
      {
        path: 'system/settings',
        name: 'SystemSettings',
        component: () => import('@/views/system/SettingsView.vue'),
        meta: { title: '教务设置', icon: 'Setting', roles: [RoleNames.Admin] },
      },
      {
        path: 'system/audit',
        name: 'SystemAudit',
        component: () => import('@/views/system/AuditLogView.vue'),
        meta: { title: '操作日志', icon: 'Memo', roles: [RoleNames.Admin] },
      },
      {
        path: 'system/admin',
        name: 'SystemAdmin',
        component: () => import('@/views/system/AdminView.vue'),
        meta: { title: '管理员账号', icon: 'Avatar', roles: [RoleNames.Admin] },
      },
      {
        path: 'system/teacher',
        name: 'SystemTeacher',
        component: () => import('@/views/system/TeacherView.vue'),
        meta: { title: '教师账号', icon: 'UserFilled', roles: [RoleNames.Admin] },
      },
    ],
  },
  {
    path: '/:pathMatch(.*)*',
    name: 'NotFound',
    component: () => import('@/views/NotFoundView.vue'),
    meta: { title: '页面不存在', hidden: true },
  },
]

const router = createRouter({
  history: createWebHashHistory(),
  routes,
})

// 全局前置守卫：未登录跳登录页；角色不符回首页
router.beforeEach((to) => {
  const store = useUserStore()

  if (to.path === '/login') {
    return store.isLoggedIn ? { path: '/dashboard' } : true
  }

  if (!store.isLoggedIn) {
    return { path: '/login', query: { redirect: to.fullPath } }
  }

  const allowed = to.meta.roles
  if (allowed && allowed.length > 0 && !allowed.includes(store.roleName)) {
    return { path: '/dashboard' }
  }

  return true
})

export default router

/** 菜单项定义 */
export interface MenuItem {
  path: string
  title: string
  icon: string
  /** 可见角色（不设置表示所有角色可见） */
  roles?: string[]
}

/** 菜单分组定义：按菜单层级组织，供侧边栏渲染 */
export interface MenuGroup {
  title: string
  icon: string
  children: MenuItem[]
}

export const menuGroups: MenuGroup[] = [
  {
    title: '工作台',
    icon: 'DataLine',
    children: [
      { path: '/dashboard', title: '工作台', icon: 'DataLine' },
      { path: '/notice', title: '教务公告', icon: 'Notification' },
    ],
  },
  {
    title: '基础数据',
    icon: 'School',
    children: [
      { path: '/basic/major', title: '专业目录', icon: 'School', roles: [RoleNames.Admin] },
      { path: '/basic/student', title: '学生档案', icon: 'User', roles: [RoleNames.Admin] },
      { path: '/basic/course', title: '课程管理', icon: 'Notebook', roles: [RoleNames.Admin] },
    ],
  },
  {
    title: '培养与选课',
    icon: 'Files',
    children: [
      { path: '/training/plan', title: '培养计划', icon: 'Files', roles: [RoleNames.Admin] },
      {
        path: '/schedule',
        title: '课程表',
        icon: 'Calendar',
        roles: [RoleNames.Admin, RoleNames.Teacher, RoleNames.Student],
      },
      { path: '/training/selection', title: '选课中心', icon: 'Checked', roles: [RoleNames.Student] },
    ],
  },
  {
    title: '成绩管理',
    icon: 'EditPen',
    children: [
      { path: '/score/entry', title: '成绩录入', icon: 'EditPen', roles: [RoleNames.Teacher, RoleNames.Admin] },
      { path: '/score/transcript', title: '我的成绩单', icon: 'Document', roles: [RoleNames.Student] },
    ],
  },
  {
    title: '系统',
    icon: 'Avatar',
    children: [
      { path: '/system/announcement', title: '公告管理', icon: 'Promotion', roles: [RoleNames.Admin] },
      { path: '/system/settings', title: '教务设置', icon: 'Setting', roles: [RoleNames.Admin] },
      { path: '/system/audit', title: '操作日志', icon: 'Memo', roles: [RoleNames.Admin] },
      { path: '/system/admin', title: '管理员账号', icon: 'Avatar', roles: [RoleNames.Admin] },
      { path: '/system/teacher', title: '教师账号', icon: 'UserFilled', roles: [RoleNames.Admin] },
    ],
  },
]

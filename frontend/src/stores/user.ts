import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { authApi } from '@/api'
import { TOKEN_KEY } from '@/api/http'
import { RoleNames, type LoginResponse } from '@/types'

const USER_KEY = 'student-score-user'

/**
 * 用户状态：令牌、当前用户信息与角色判定。
 */
export const useUserStore = defineStore('user', () => {
  const token = ref<string>(localStorage.getItem(TOKEN_KEY) || '')
  const user = ref<LoginResponse | null>(readStoredUser())

  function readStoredUser(): LoginResponse | null {
    const raw = localStorage.getItem(USER_KEY)
    if (!raw) return null
    try {
      return JSON.parse(raw) as LoginResponse
    } catch {
      return null
    }
  }

  const isLoggedIn = computed(() => Boolean(token.value))
  const roleName = computed(() => user.value?.roleName ?? '')
  /**
   * 角色标识：与路由 meta.roles 中的取值保持一致。
   * 后端返回的 roleName 即为「系统管理员 / 教师 / 学生」，直接复用该值。
   */
  const roleKey = computed(() => roleName.value)
  const isAdmin = computed(() => roleName.value === RoleNames.Admin)
  const isTeacher = computed(() => roleName.value === RoleNames.Teacher)
  const isStudent = computed(() => roleName.value === RoleNames.Student)
  const displayName = computed(() => user.value?.name ?? '')

  /** 登录 */
  async function login(loginName: string, password: string): Promise<LoginResponse> {
    const result = await authApi.login(loginName, password)
    setLogin(result.token, result)
    return result
  }

  /** 写入登录状态（供登录页调用） */
  function setLogin(newToken: string, newUser: LoginResponse): void {
    token.value = newToken
    user.value = newUser
    localStorage.setItem(TOKEN_KEY, newToken)
    localStorage.setItem(USER_KEY, JSON.stringify(newUser))
  }

  /** 退出登录 */
  function logout(): void {
    token.value = ''
    user.value = null
    localStorage.removeItem(TOKEN_KEY)
    localStorage.removeItem(USER_KEY)
  }

  /** 刷新当前用户信息（用于角色变化或页面刷新后校验） */
  async function refreshProfile(): Promise<void> {
    const result = await authApi.profile()
    // profile 不返回 token，保留本地已有令牌
    user.value = { ...result, token: token.value }
    localStorage.setItem(USER_KEY, JSON.stringify(user.value))
  }

  return {
    token,
    user,
    isLoggedIn,
    roleName,
    roleKey,
    isAdmin,
    isTeacher,
    isStudent,
    displayName,
    login,
    setLogin,
    logout,
    refreshProfile,
  }
})

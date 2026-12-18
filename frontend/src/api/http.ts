import axios, { type AxiosInstance, type AxiosResponse } from 'axios'
import { ElMessage } from 'element-plus'
import type { ApiResult } from '@/types'

/** 令牌在 localStorage 中的键名 */
export const TOKEN_KEY = 'student-score-token'

/** 本地缓存的当前用户信息键名 */
const USER_KEY = 'student-score-user'

/** 清除本地登录态（令牌与用户缓存） */
export function clearSession(): void {
  localStorage.removeItem(TOKEN_KEY)
  localStorage.removeItem(USER_KEY)
}

/**
 * Axios 实例：所有请求走 /api 前缀，由 Vite proxy 转发到后端。
 */
const http: AxiosInstance = axios.create({
  baseURL: '/api',
  timeout: 20000,
})

// 请求拦截：附加 Bearer 令牌
http.interceptors.request.use((config) => {
  const token = localStorage.getItem(TOKEN_KEY)
  if (token) {
    config.headers.Authorization = `Bearer ${token}`
  }
  return config
})

// 响应拦截：统一拆包与错误提示
http.interceptors.response.use(
  (response: AxiosResponse<ApiResult>) => {
    const payload = response.data
    if (payload && typeof payload.code === 'number' && payload.code !== 0) {
      ElMessage.error(payload.message || '请求失败')
      return Promise.reject(new Error(payload.message))
    }
    return response
  },
  async (error) => {
    const status = error?.response?.status
    let message: string | undefined = error?.response?.data?.message

    // Blob 请求（成绩单/花名册导出）失败时，后端返回的是 JSON 错误体而非字符串
    if (error?.response?.data instanceof Blob) {
      try {
        const text = await error.response.data.text()
        message = JSON.parse(text)?.message ?? message
      } catch {
        // 非 JSON 响应则回退到通用提示
      }
    }

    if (status === 401) {
      clearSession()
      // 避免登录页自身触发跳转；同时重置 Pinia 中的令牌，
      // 否则路由守卫会依据内存中残留的 token 把 /login 重定向回看板，形成循环。
      if (!window.location.hash.includes('/login')) {
        const { useUserStore } = await import('@/stores/user')
        useUserStore().logout()
        ElMessage.error(message || '登录已失效，请重新登录')
        window.location.hash = '#/login'
      }
      return Promise.reject(error)
    }

    if (status === 403) {
      ElMessage.error(message || '无权限访问该功能')
      return Promise.reject(error)
    }

    ElMessage.error(message || '网络异常，请稍后重试')
    return Promise.reject(error)
  },
)

/** 发起请求并返回业务数据 */
export async function request<T>(promise: Promise<AxiosResponse<ApiResult<T>>>): Promise<T> {
  const response = await promise
  return response.data.data
}

export default http

import { defineStore } from 'pinia'
import { computed, ref } from 'vue'

/** 单条站内消息（来源于成绩发布 / 公告发布 SignalR 推送，按登录账号存放在本地） */
export interface AppNotification {
  id: string
  title: string
  message: string
  /** ISO 时间字符串 */
  time: string
  read: boolean
  courseId?: string
  courseName?: string
  /** 关联公告 ID；存在时点击跳转到公告详情 */
  announcementId?: number
}

const STORAGE_PREFIX = 'student-score-notifications:'
const MAX_ITEMS = 30

function storageKey(scope: string): string {
  return `${STORAGE_PREFIX}${scope}`
}

function readStored(scope: string): AppNotification[] {
  try {
    const raw = localStorage.getItem(storageKey(scope))
    if (!raw) return []
    const parsed = JSON.parse(raw) as unknown
    if (!Array.isArray(parsed)) return []
    return (parsed as AppNotification[])
      .filter((item) => item && typeof item.id === 'string' && typeof item.message === 'string')
      .slice(0, MAX_ITEMS)
  } catch {
    return []
  }
}

/**
 * 站内消息通知：按登录账号（loginName）分开存放在 localStorage。
 * 成绩发布等实时提醒写入这里，顶部铃铛展示未读数与消息列表。
 */
export const useNotificationStore = defineStore('notifications', () => {
  const scope = ref('')
  const items = ref<AppNotification[]>([])

  const unreadCount = computed(() => items.value.filter((item) => !item.read).length)

  function persist(): void {
    if (!scope.value) return
    try {
      localStorage.setItem(storageKey(scope.value), JSON.stringify(items.value))
    } catch {
      // 本地存储不可用时只保留内存态，不影响主流程
    }
  }

  /** 绑定当前登录账号；退出登录传空串清空内存态，不删除该账号的历史消息 */
  function bind(nextScope: string): void {
    if (nextScope === scope.value) return
    scope.value = nextScope
    items.value = nextScope ? readStored(nextScope) : []
  }

  /** 写入一条新消息；同一课程/同一公告、同一文案在 10 秒内重复到达时合并，避免重复刷屏 */
  function push(payload: {
    title?: string
    message: string
    courseId?: string
    courseName?: string
    announcementId?: number
    time?: string
  }): void {
    if (!scope.value || !payload.message) return
    const time = payload.time ?? new Date().toISOString()
    const timeMs = new Date(time).getTime()
    const duplicate = items.value.find(
      (item) =>
        item.announcementId === payload.announcementId &&
        (payload.announcementId != null ||
          (item.courseId === payload.courseId && item.message === payload.message)) &&
        Number.isFinite(timeMs) &&
        Math.abs(new Date(item.time).getTime() - timeMs) < 10_000,
    )
    if (duplicate) return

    const item: AppNotification = {
      id: `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
      title: payload.title ?? '成绩发布',
      message: payload.message,
      time,
      read: false,
      courseId: payload.courseId,
      courseName: payload.courseName,
      announcementId: payload.announcementId,
    }
    items.value = [item, ...items.value].slice(0, MAX_ITEMS)
    persist()
  }

  function markRead(id: string): void {
    let changed = false
    items.value = items.value.map((item) => {
      if (item.id !== id || item.read) return item
      changed = true
      return { ...item, read: true }
    })
    if (changed) persist()
  }

  function markAllRead(): void {
    if (!items.value.some((item) => !item.read)) return
    items.value = items.value.map((item) => (item.read ? item : { ...item, read: true }))
    persist()
  }

  function remove(id: string): void {
    const next = items.value.filter((item) => item.id !== id)
    if (next.length === items.value.length) return
    items.value = next
    persist()
  }

  function clearAll(): void {
    if (items.value.length === 0) return
    items.value = []
    persist()
  }

  return { scope, items, unreadCount, bind, push, markRead, markAllRead, remove, clearAll }
})
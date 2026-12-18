import * as signalR from '@microsoft/signalr'
import { ElNotification } from 'element-plus'
import { TOKEN_KEY } from '@/api/http'
import router from '@/router'
import { useUserStore } from '@/stores/user'
import { useNotificationStore } from '@/stores/notifications'

/**
 * 成绩发布 / 公告发布实时通知（SignalR）。
 * 登录后建立到 /hubs/notification 的长连接：
 * - 教师保存成绩后，对应学生会立即收到「成绩已发布」的提示；
 * - 管理员发布公告后，目标角色（全体或指定角色）会收到公告提醒。
 * 不需要刷新页面。
 */
let connection: signalR.HubConnection | null = null
let starting = false

/** 公告推送载荷（字段缺失时容错，不崩溃） */
interface AnnouncementPayload {
  id?: number
  title?: string
  category?: string
  summary?: string
  targetRole?: string | null
  publishedAt?: string
}

/** 成绩推送载荷 */
interface ScorePayload {
  courseId?: string
  courseName?: string
  message: string
  publishedAt?: string
}

/** 建立连接（幂等：已连接或正在连接时直接返回） */
export async function startRealtimeNotification(): Promise<void> {
  const token = localStorage.getItem(TOKEN_KEY)
  if (!token || connection || starting) {
    return
  }

  starting = true
  const hub = new signalR.HubConnectionBuilder()
    .withUrl('/hubs/notification', {
      // WebSocket 无法带请求头，这里通过查询串 access_token 传递令牌
      accessTokenFactory: () => localStorage.getItem(TOKEN_KEY) || '',
    })
    .withAutomaticReconnect()
    .configureLogging(signalR.LogLevel.Warning)
    .build()

  hub.on('scorePublished', (payload: ScorePayload) => {
    // 先写入站内消息（顶部铃铛），再弹一次即时提醒
    useNotificationStore().push({
      title: '成绩发布',
      message: payload.message,
      courseId: payload.courseId,
      courseName: payload.courseName,
      time: payload.publishedAt,
    })
    ElNotification({
      title: '成绩发布',
      message: payload.message,
      type: 'success',
      duration: 6000,
      customClass: 'ledger-notification',
    })
  })

  const announcementHandler = (payload: AnnouncementPayload) => {
    // 角色过滤：targetRole 为 null 表示全体；非空且不等于当前角色则忽略
    const userStore = useUserStore()
    const targetRole = payload?.targetRole
    if (targetRole && targetRole !== userStore.roleName) return

    const announcementId = typeof payload?.id === 'number' ? payload.id : undefined
    const title = payload.title ?? '教务公告'
    const summary = payload.summary ?? ''
    const headline = summary || title

    const notificationStore = useNotificationStore()
    notificationStore.push({
      title: payload.category ? `教务公告 · ${payload.category}` : '教务公告',
      message: headline,
      announcementId,
      time: payload.publishedAt,
    })

    ElNotification({
      title,
      message: headline,
      type: 'info',
      duration: 8000,
      customClass: 'ledger-notification',
      onClick: () => {
        if (announcementId == null) return
        const target = notificationStore.items.find((n) => n.announcementId === announcementId)
        if (target) notificationStore.markRead(target.id)
        void router.push({ path: '/notice', query: { id: String(announcementId) } })
      },
    })
  }
  hub.on('announcementPublished', announcementHandler)

  try {
    await hub.start()
    connection = hub
  } catch (error) {
    // 实时通知失败不应影响主流程，仅记录日志，下次登录仍会重试
    console.warn('SignalR 连接失败：', error)
    connection = null
  } finally {
    starting = false
  }
}

/** 断开连接（退出登录时调用） */
export async function stopRealtimeNotification(): Promise<void> {
  if (!connection) {
    return
  }
  connection.off('scorePublished')
  connection.off('announcementPublished')
  try {
    await connection.stop()
  } finally {
    connection = null
  }
}
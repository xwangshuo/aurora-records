import * as signalR from '@microsoft/signalr'
import { ElNotification } from 'element-plus'
import { TOKEN_KEY } from '@/api/http'
import { useNotificationStore } from '@/stores/notifications'

/**
 * 成绩发布实时通知（SignalR）。
 * 登录后建立到 /hubs/notification 的长连接，教师保存成绩后，
 * 对应学生会立即收到「成绩已发布」的提示，不需要刷新页面。
 */
let connection: signalR.HubConnection | null = null
let starting = false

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

  hub.on(
    'scorePublished',
    (payload: {
      courseId?: string
      courseName?: string
      message: string
      publishedAt?: string
    }) => {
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
    },
  )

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
  try {
    await connection.stop()
  } finally {
    connection = null
  }
}
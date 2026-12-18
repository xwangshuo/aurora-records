<script setup lang="ts">
// 应用根组件：承载路由出口，并根据登录状态维护 SignalR 实时通知连接
import { watch } from 'vue'
import { useUserStore } from '@/stores/user'
import { useNotificationStore } from '@/stores/notifications'
import { startRealtimeNotification, stopRealtimeNotification } from '@/realtime/notification'

const userStore = useUserStore()
const notificationStore = useNotificationStore()

watch(
  () => [userStore.token, userStore.user?.loginName ?? ''] as const,
  ([token, loginName]) => {
    // 铃铛消息按登录账号隔离存放；退出登录时解绑，不删除该账号的历史消息
    notificationStore.bind(token ? loginName || userStore.user?.sno || '' : '')
    if (token) {
      void startRealtimeNotification()
    } else {
      void stopRealtimeNotification()
    }
  },
  { immediate: true },
)
</script>

<template>
  <router-view />
</template>
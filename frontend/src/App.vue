<script setup lang="ts">
// 应用根组件：承载路由出口，并根据登录状态维护 SignalR 实时通知连接
import { onMounted, watch } from 'vue'
import { useUserStore } from '@/stores/user'
import { startRealtimeNotification, stopRealtimeNotification } from '@/realtime/notification'

const userStore = useUserStore()

watch(
  () => userStore.token,
  (token) => {
    if (token) {
      void startRealtimeNotification()
    } else {
      void stopRealtimeNotification()
    }
  },
  { immediate: true },
)

onMounted(() => {
  if (userStore.token) {
    void startRealtimeNotification()
  }
})
</script>

<template>
  <router-view />
</template>
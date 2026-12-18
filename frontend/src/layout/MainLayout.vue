<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import {
  ArrowDown,
  ArrowRight,
  Bell,
  Close,
  Expand,
  Fold,
  Search,
  SwitchButton,
} from '@element-plus/icons-vue'
import { ElMessage } from 'element-plus'
import { menuGroups, type MenuGroup, type MenuItem } from '../router'
import { useUserStore } from '../stores/user'
import { useNotificationStore, type AppNotification } from '../stores/notifications'

const route = useRoute()
const router = useRouter()
const userStore = useUserStore()
const notificationStore = useNotificationStore()

const SIDEBAR_KEY = 'srm-sidebar-collapsed'

const collapsed = ref(localStorage.getItem(SIDEBAR_KEY) === '1')
const mobileOpen = ref(false)
const commandOpen = ref(false)
const commandQuery = ref('')
const commandIndex = ref(0)
const commandInput = ref<{ focus: () => void } | null>(null)
const noticeOpen = ref(false)

const navGroups = computed<MenuGroup[]>(() =>
  menuGroups
    .map((group) => ({
      ...group,
      children: group.children.filter(
        (item) => !item.roles?.length || item.roles.includes(userStore.roleName),
      ),
    }))
    .filter((group) => group.children.length > 0),
)

const commandItems = computed(() => {
  const all: Array<MenuItem & { group: string }> = navGroups.value.flatMap((group) =>
    group.children.map((item) => ({ ...item, group: group.title })),
  )
  const keyword = commandQuery.value.trim().toLowerCase()
  if (!keyword) return all
  return all.filter(
    (item) =>
      item.title.toLowerCase().includes(keyword) || item.group.toLowerCase().includes(keyword),
  )
})

const activeGroup = computed(() =>
  navGroups.value.find((group) => group.children.some((item) => item.path === route.path)),
)

const pageLabel = computed(() => (route.meta.title as string) || '工作台')

const today = new Intl.DateTimeFormat('zh-CN', {
  year: 'numeric',
  month: 'long',
  day: 'numeric',
  weekday: 'long',
}).format(new Date())

const initials = computed(() => (userStore.displayName || '学').trim().slice(0, 1))

watch(collapsed, (value) => {
  localStorage.setItem(SIDEBAR_KEY, value ? '1' : '0')
})

watch(
  () => route.path,
  () => {
    mobileOpen.value = false
  },
)

watch(commandOpen, async (value) => {
  if (!value) return
  commandQuery.value = ''
  commandIndex.value = 0
  await nextTick()
  commandInput.value?.focus()
})

watch(commandQuery, () => {
  commandIndex.value = 0
})

function toggleSidebar() {
  if (window.matchMedia('(max-width: 900px)').matches) {
    mobileOpen.value = !mobileOpen.value
    return
  }
  collapsed.value = !collapsed.value
}

function openCommand() {
  commandOpen.value = true
}

function runCommand(item: MenuItem) {
  commandOpen.value = false
  if (item.path !== route.path) router.push(item.path)
}

function onCommandKey(event: KeyboardEvent) {
  if (event.key === 'ArrowDown') {
    event.preventDefault()
    commandIndex.value = (commandIndex.value + 1) % Math.max(commandItems.value.length, 1)
  } else if (event.key === 'ArrowUp') {
    event.preventDefault()
    commandIndex.value =
      (commandIndex.value - 1 + Math.max(commandItems.value.length, 1)) %
      Math.max(commandItems.value.length, 1)
  } else if (event.key === 'Enter') {
    event.preventDefault()
    const item = commandItems.value[commandIndex.value]
    if (item) runCommand(item)
  }
}

function handleLogout() {
  userStore.logout()
  ElMessage.success('已退出登录')
  router.replace('/login')
}

const noticeAria = computed(() =>
  notificationStore.unreadCount > 0
    ? `消息通知，${notificationStore.unreadCount} 条未读`
    : '消息通知，暂无未读',
)

const noticeEmptyHint = computed(() =>
  userStore.isStudent
    ? '教师发布成绩后，提醒会第一时间出现在这里'
    : '暂无新提醒，有消息时会第一时间出现在这里',
)

function formatNoticeTime(iso: string): string {
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return ''
  const diff = Date.now() - date.getTime()
  if (diff < 0 && diff > -60_000) return '刚刚'
  if (diff >= 0 && diff < 60_000) return '刚刚'
  if (diff >= 0 && diff < 3_600_000) return `${Math.floor(diff / 60_000)} 分钟前`
  const now = new Date()
  const hhmm = `${String(date.getHours()).padStart(2, '0')}:${String(date.getMinutes()).padStart(2, '0')}`
  if (date.toDateString() === now.toDateString()) return `今天 ${hhmm}`
  const md = `${date.getMonth() + 1} 月 ${date.getDate()} 日`
  return date.getFullYear() === now.getFullYear() ? `${md} ${hhmm}` : `${date.getFullYear()} 年 ${md}`
}

function openNotice(item: AppNotification) {
  notificationStore.markRead(item.id)
  noticeOpen.value = false
  // 成绩发布类消息直达成绩单页面（仅学生可见），其余保持当前页
  if (item.courseId && userStore.isStudent && route.path !== '/score/transcript') {
    void router.push('/score/transcript')
  }
}

function handleShortcut(event: KeyboardEvent) {
  if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
    event.preventDefault()
    openCommand()
  }
  if (event.key === 'Escape' && commandOpen.value) {
    commandOpen.value = false
  }
}

onMounted(() => window.addEventListener('keydown', handleShortcut))
onUnmounted(() => window.removeEventListener('keydown', handleShortcut))
</script>

<template>
  <div class="shell" :class="{ 'shell--collapsed': collapsed, 'shell--mobile-open': mobileOpen }">
    <!-- 左侧悬浮极光导航卡 -->
    <aside class="rail">
      <div class="rail__nebula" aria-hidden="true"></div>

      <RouterLink to="/dashboard" class="brand">
        <span class="brand__mark" aria-hidden="true">
          <svg viewBox="0 0 40 40" width="34" height="34" fill="none">
            <defs>
              <linearGradient id="aurora-a" x1="4" y1="4" x2="36" y2="30" gradientUnits="userSpaceOnUse">
                <stop offset="0" stop-color="#7dd3fc" />
                <stop offset="0.52" stop-color="#818cf8" />
                <stop offset="1" stop-color="#c084fc" />
              </linearGradient>
              <linearGradient id="aurora-b" x1="36" y1="16" x2="10" y2="38" gradientUnits="userSpaceOnUse">
                <stop offset="0" stop-color="#f0abfc" />
                <stop offset="0.55" stop-color="#a78bfa" />
                <stop offset="1" stop-color="#60a5fa" />
              </linearGradient>
            </defs>
            <path
              d="M20.4 4.2c7 1.6 12 6.4 13.4 13.4-3.6-5.2-8.6-8.2-14.6-9.2-4.4-.7-8.4.2-11.2 2.2 2.8-4.4 7.4-7 12.4-6.4Z"
              fill="url(#aurora-a)"
            />
            <path
              d="M35.8 21.6c-.9 7.2-6 12.2-13 14-5 1.3-9.8.7-12.8-1.1 5.2.4 10.8-.7 15.6-4 4-2.7 8.2-5.7 10.2-8.9Z"
              fill="url(#aurora-b)"
            />
            <path
              d="M7.4 28.2c-3-4.2-3.8-9.3-1.8-13.8 1 5 3.8 9 7.8 11.8 3 2.1 7 3.4 10 3.8-5.2 1.6-12 .8-16-1.8Z"
              fill="url(#aurora-a)"
              opacity="0.88"
            />
          </svg>
        </span>
        <span class="brand__text">
          <span class="brand__name">学籍档案</span>
          <span class="brand__sub">AURORA RECORDS</span>
        </span>
      </RouterLink>

      <nav class="nav">
        <template v-for="group in navGroups" :key="group.title">
          <p class="nav__group">{{ group.title }}</p>
          <RouterLink
            v-for="item in group.children"
            :key="item.path"
            :to="item.path"
            class="nav__link"
            :class="{ 'nav__link--active': route.path === item.path }"
            :title="item.title"
          >
            <el-icon class="nav__icon">
              <component :is="item.icon" />
            </el-icon>
            <span class="nav__label">{{ item.title }}</span>
          </RouterLink>
        </template>
      </nav>

      <div class="rail__foot">
        <div class="rail__meta">
          <span class="rail__dot live-dot"></span>
          <span>2026 学年 · 数据实时</span>
        </div>

        <el-dropdown trigger="click" popper-class="rail-user-menu" placement="top-start">
          <button class="rail-user" type="button">
            <span class="rail-user__avatar">{{ initials }}</span>
            <span class="rail-user__meta">
              <span class="rail-user__name">{{ userStore.displayName }}</span>
              <span class="rail-user__role">{{ userStore.roleName }}</span>
            </span>
            <el-icon class="rail-user__caret"><ArrowDown /></el-icon>
          </button>
          <template #dropdown>
            <el-dropdown-menu>
              <el-dropdown-item disabled>
                {{ userStore.user?.sno ? `学号 ${userStore.user.sno}` : '账号已登录' }}
              </el-dropdown-item>
              <el-dropdown-item divided @click="handleLogout">
                <el-icon><SwitchButton /></el-icon>
                退出登录
              </el-dropdown-item>
            </el-dropdown-menu>
          </template>
        </el-dropdown>

        <button class="rail__toggle" type="button" @click="collapsed = !collapsed">
          <el-icon><Expand v-if="collapsed" /><Fold v-else /></el-icon>
          <span>{{ collapsed ? '展开导航' : '收起导航' }}</span>
        </button>
      </div>
    </aside>

    <!-- 右侧玻璃主窗口 -->
    <div class="stage">
      <div class="stage__aura" aria-hidden="true">
        <i class="stage__blob stage__blob--a"></i>
        <i class="stage__blob stage__blob--b"></i>
        <i class="stage__blob stage__blob--c"></i>
      </div>
      <header class="topbar">
        <div class="topbar__left">
          <button class="topbar__icon-btn topbar__menu-btn" type="button" aria-label="切换侧栏" @click="toggleSidebar">
            <el-icon><Expand v-if="collapsed" /><Fold v-else /></el-icon>
          </button>
          <button class="search-pill" type="button" @click="openCommand">
            <el-icon><Search /></el-icon>
            <span>搜索学生、课程、成绩…</span>
            <kbd>Ctrl K</kbd>
          </button>
          <div class="crumbs">
            <span class="crumbs__group">{{ activeGroup?.title ?? '学籍档案' }}</span>
            <span class="crumbs__sep">/</span>
            <span class="crumbs__leaf">{{ pageLabel }}</span>
          </div>
        </div>

        <div class="topbar__right">
          <span class="topbar__date">{{ today }}</span>
          <el-popover
            v-model:visible="noticeOpen"
            trigger="click"
            placement="bottom-end"
            :width="368"
            :offset="12"
            :show-arrow="false"
            popper-class="notice-popover"
          >
            <template #reference>
              <button
                class="topbar__icon-btn topbar__bell"
                type="button"
                :aria-label="noticeAria"
                :aria-expanded="noticeOpen"
              >
                <el-icon><Bell /></el-icon>
                <span v-if="notificationStore.unreadCount > 0" class="topbar__bell-badge">
                  {{ notificationStore.unreadCount > 99 ? '99+' : notificationStore.unreadCount }}
                </span>
              </button>
            </template>

            <div class="notice-panel" role="dialog" aria-label="消息通知">
              <header class="notice-panel__head">
                <div class="notice-panel__heading">
                  <strong>消息通知</strong>
                  <span v-if="notificationStore.unreadCount > 0">
                    {{ notificationStore.unreadCount }} 条未读
                  </span>
                </div>
                <button
                  v-if="notificationStore.unreadCount > 0"
                  type="button"
                  class="notice-panel__action"
                  @click="notificationStore.markAllRead()"
                >
                  全部已读
                </button>
              </header>

              <ul v-if="notificationStore.items.length > 0" class="notice-panel__list">
                <li
                  v-for="item in notificationStore.items"
                  :key="item.id"
                  class="notice-panel__item"
                  :class="{ 'is-unread': !item.read }"
                >
                  <button type="button" class="notice-panel__main" @click="openNotice(item)">
                    <span class="notice-panel__dot" aria-hidden="true"></span>
                    <span class="notice-panel__copy">
                      <span class="notice-panel__title">{{ item.title }}</span>
                      <span class="notice-panel__message">{{ item.message }}</span>
                      <span class="notice-panel__time">{{ formatNoticeTime(item.time) }}</span>
                    </span>
                  </button>
                  <button
                    type="button"
                    class="notice-panel__dismiss"
                    aria-label="删除这条通知"
                    title="删除"
                    @click="notificationStore.remove(item.id)"
                  >
                    <el-icon><Close /></el-icon>
                  </button>
                </li>
              </ul>

              <div v-else class="notice-panel__empty">
                <span class="notice-panel__empty-icon" aria-hidden="true">
                  <el-icon><Bell /></el-icon>
                </span>
                <p>暂无消息通知</p>
                <span>{{ noticeEmptyHint }}</span>
              </div>

              <footer v-if="notificationStore.items.length > 0" class="notice-panel__foot">
                <span>共 {{ notificationStore.items.length }} 条消息</span>
                <button type="button" class="notice-panel__action" @click="notificationStore.clearAll()">
                  清空全部
                </button>
              </footer>
            </div>
          </el-popover>
          <el-dropdown trigger="click" popper-class="user-menu">
            <button class="user-chip" type="button">
              <span class="user-chip__avatar">{{ initials }}</span>
              <span class="user-chip__name">{{ userStore.displayName }}</span>
              <el-icon class="user-chip__caret"><ArrowDown /></el-icon>
            </button>
            <template #dropdown>
              <el-dropdown-menu>
                <el-dropdown-item disabled>
                  {{ userStore.user?.sno ? `学号 ${userStore.user.sno}` : '账号已登录' }}
                </el-dropdown-item>
                <el-dropdown-item divided @click="handleLogout">
                  <el-icon><SwitchButton /></el-icon>
                  退出登录
                </el-dropdown-item>
              </el-dropdown-menu>
            </template>
          </el-dropdown>
        </div>
      </header>

      <main class="stage__content">
        <RouterView v-slot="{ Component }">
          <Transition name="page" mode="out-in">
            <component :is="Component" />
          </Transition>
        </RouterView>
      </main>
    </div>

    <div v-if="mobileOpen" class="shell__scrim" @click="mobileOpen = false"></div>

    <el-dialog
      v-model="commandOpen"
      class="command-dialog"
      width="560px"
      :show-close="false"
      append-to-body
      @keydown="onCommandKey"
    >
      <div class="command">
        <div class="command__input">
          <el-icon><Search /></el-icon>
          <input
            ref="commandInput"
            v-model="commandQuery"
            type="text"
            placeholder="输入页面名称，回车跳转"
            aria-label="搜索页面"
          />
          <kbd>ESC</kbd>
        </div>
        <ul class="command__list">
          <li
            v-for="(item, index) in commandItems"
            :key="item.path"
            class="command__item"
            :class="{ 'command__item--active': index === commandIndex }"
            @mouseenter="commandIndex = index"
            @click="runCommand(item)"
          >
            <el-icon><component :is="item.icon" /></el-icon>
            <span class="command__title">{{ item.title }}</span>
            <span class="command__group">{{ item.group }}</span>
            <el-icon class="command__go"><ArrowRight /></el-icon>
          </li>
          <li v-if="commandItems.length === 0" class="command__empty">没有匹配的页面</li>
        </ul>
      </div>
    </el-dialog>
  </div>
</template>

<style scoped>
.shell {
  display: flex;
  gap: 12px;
  height: 100vh;
  padding: 18px 20px;
  overflow: hidden;
}

/* ============ 左侧极光导航卡 ============ */
.rail {
  position: relative;
  display: flex;
  flex-direction: column;
  flex-shrink: 0;
  width: 218px;
  padding: 20px 12px 14px;
  color: rgba(226, 230, 250, 0.72);
  background:
    radial-gradient(120% 46% at 50% 100%, rgba(56, 189, 248, 0.22), transparent 66%),
    radial-gradient(110% 40% at 50% 0%, rgba(139, 92, 246, 0.32), transparent 68%),
    linear-gradient(178deg, #232a66 0%, #171c45 34%, #0f1433 70%, #0d1230 100%);
  border: 1px solid rgba(255, 255, 255, 0.1);
  border-radius: 28px;
  box-shadow: 0 36px 70px -34px rgba(15, 19, 48, 0.78), inset 0 1px 0 rgba(255, 255, 255, 0.12);
  transition: width 0.24s var(--ease-out), transform 0.24s var(--ease-out);
  overflow: hidden;
}

/* 星云纹理：星点 + 斜向极光带 */
.rail__nebula {
  position: absolute;
  inset: 0;
  pointer-events: none;
  opacity: 0.9;
  animation: nebula-breathe 9s ease-in-out infinite;
  background-image:
    radial-gradient(1.4px 1.4px at 24% 18%, rgba(255, 255, 255, 0.85), transparent),
    radial-gradient(1.2px 1.2px at 72% 26%, rgba(255, 255, 255, 0.7), transparent),
    radial-gradient(1.6px 1.6px at 38% 62%, rgba(190, 220, 255, 0.8), transparent),
    radial-gradient(1.2px 1.2px at 82% 74%, rgba(255, 255, 255, 0.6), transparent),
    radial-gradient(1.4px 1.4px at 56% 88%, rgba(196, 181, 253, 0.75), transparent),
    radial-gradient(1.2px 1.2px at 16% 84%, rgba(255, 255, 255, 0.55), transparent),
    radial-gradient(2px 2px at 66% 46%, rgba(255, 255, 255, 0.45), transparent),
    linear-gradient(132deg, transparent 38%, rgba(129, 140, 248, 0.16) 47%, rgba(56, 189, 248, 0.12) 52%, transparent 62%);
}

.brand {
  position: relative;
  display: flex;
  align-items: center;
  gap: 11px;
  padding: 4px 8px 18px;
  color: #f4f6ff;
}

.brand:hover {
  color: #ffffff;
}

.brand__mark {
  position: relative;
  display: grid;
  place-items: center;
  width: 40px;
  height: 40px;
  flex-shrink: 0;
  border-radius: 14px;
  background: radial-gradient(circle at 30% 25%, rgba(125, 211, 252, 0.34), rgba(99, 102, 241, 0.24) 60%, rgba(139, 92, 246, 0.14));
  box-shadow: 0 8px 18px -10px rgba(99, 102, 241, 0.72), inset 0 1px 0 rgba(255, 255, 255, 0.26);
  isolation: isolate;
}

/* 外圈光晕：只动 opacity / transform（合成层），像呼吸一样缓慢亮起再暗下去 */
.brand__mark::before {
  content: '';
  position: absolute;
  inset: -7px;
  z-index: -1;
  border-radius: 20px;
  background: radial-gradient(circle at 50% 50%, rgba(129, 140, 248, 0.6) 0%, rgba(139, 92, 246, 0.3) 45%, transparent 72%);
  filter: blur(7px);
  opacity: 0.18;
  transform: scale(0.9);
  will-change: opacity, transform;
  animation: brand-halo 7.2s cubic-bezier(0.45, 0.05, 0.55, 0.95) infinite;
  pointer-events: none;
}

/* 内层柔光：醒来时轻轻铺一层高光，而不是整块亮度闪烁 */
.brand__mark::after {
  content: '';
  position: absolute;
  inset: 0;
  z-index: 0;
  border-radius: inherit;
  background: radial-gradient(circle at 30% 25%, rgba(255, 255, 255, 0.32), rgba(191, 219, 254, 0.12) 45%, transparent 70%);
  opacity: 0;
  will-change: opacity;
  animation: brand-wash 7.2s cubic-bezier(0.45, 0.05, 0.55, 0.95) infinite;
  pointer-events: none;
}

.brand__mark svg {
  position: relative;
  z-index: 1;
  transform-origin: center;
  will-change: transform;
  animation: brand-breathe 7.2s cubic-bezier(0.45, 0.05, 0.55, 0.95) infinite;
}

@keyframes brand-halo {
  0%,
  100% {
    opacity: 0.18;
    transform: scale(0.9);
  }
  50% {
    opacity: 0.78;
    transform: scale(1.08);
  }
}

@keyframes brand-wash {
  0%,
  100% {
    opacity: 0;
  }
  50% {
    opacity: 1;
  }
}

@keyframes brand-breathe {
  0%,
  100% {
    transform: scale(1);
  }
  50% {
    transform: scale(1.035);
  }
}

.brand__text {
  display: flex;
  flex-direction: column;
  gap: 2px;
  white-space: nowrap;
  overflow: hidden;
}

.brand__name {
  font-family: var(--font-serif);
  font-size: 18px;
  font-weight: 800;
  letter-spacing: 0.12em;
  background: linear-gradient(96deg, #ffffff 20%, #c7d2fe 70%, #a5b4fc 100%);
  -webkit-background-clip: text;
  background-clip: text;
  color: transparent;
}

.brand__sub {
  font-size: 8.5px;
  letter-spacing: 0.24em;
  color: rgba(190, 200, 250, 0.5);
}

.nav {
  position: relative;
  flex: 1;
  padding: 4px 2px 8px;
  overflow-y: auto;
  overflow-x: hidden;
}

.nav::-webkit-scrollbar {
  width: 4px;
}

.nav__group {
  margin: 13px 12px 6px;
  font-size: 10px;
  letter-spacing: 0.2em;
  color: rgba(186, 196, 250, 0.4);
  white-space: nowrap;
}

.nav__group:first-child {
  margin-top: 4px;
}

.nav__link {
  position: relative;
  display: flex;
  align-items: center;
  gap: 11px;
  height: 42px;
  padding: 0 13px;
  margin-bottom: 4px;
  border: 1px solid transparent;
  border-radius: 14px;
  color: rgba(214, 220, 250, 0.74);
  font-size: 14px;
  white-space: nowrap;
  transition: background-color 0.18s ease, color 0.18s ease, box-shadow 0.18s ease,
    transform 0.2s var(--ease-out);
}

.nav__link:hover {
  background: rgba(255, 255, 255, 0.07);
  color: #ffffff;
  transform: translateX(2px);
}

.nav__link--active {
  background: linear-gradient(96deg, #7c5cf6 0%, #6366f1 34%, #4f7df9 64%, #7c5cf6 100%);
  background-size: 260% 100%;
  border-color: rgba(255, 255, 255, 0.22);
  color: #ffffff;
  font-weight: 600;
  box-shadow: 0 14px 28px -10px rgba(99, 102, 241, 0.85), 0 0 0 4px rgba(99, 102, 241, 0.14),
    inset 0 1px 0 rgba(255, 255, 255, 0.35);
  animation: nav-flow 6.5s linear infinite;
}

@keyframes nav-flow {
  0% {
    background-position: 0% 50%;
  }
  100% {
    background-position: 260% 50%;
  }
}

.nav__link--active::before {
  content: "";
  position: absolute;
  left: -10px;
  top: 50%;
  width: 3px;
  height: 24px;
  border-radius: 3px;
  transform: translateY(-50%);
  background: linear-gradient(180deg, #7dd3fc, #a78bfa);
  box-shadow: 0 0 12px 2px rgba(125, 211, 252, 0.85);
}

.nav__link--active:hover {
  background: linear-gradient(96deg, #8a6dfa 0%, #7381f5 52%, #5e8dfb 100%);
}

.nav__link--active .nav__icon {
  color: #ffffff;
}

.nav__icon {
  font-size: 17px;
  flex-shrink: 0;
  color: rgba(196, 206, 252, 0.66);
}

.nav__label {
  overflow: hidden;
  text-overflow: ellipsis;
}

.rail__foot {
  position: relative;
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding-top: 10px;
  border-top: 1px solid rgba(210, 220, 255, 0.12);
}

.rail__meta {
  display: flex;
  align-items: center;
  gap: 7px;
  padding: 0 10px;
  font-size: 10.5px;
  letter-spacing: 0.06em;
  color: rgba(190, 200, 250, 0.5);
  white-space: nowrap;
  overflow: hidden;
}

.rail__dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: #5eead4;
  flex-shrink: 0;
  animation: rail-dot-pulse 2.8s ease-out infinite;
}

@keyframes rail-dot-pulse {
  0% {
    box-shadow: 0 0 0 0 rgba(94, 234, 212, 0.6), 0 0 10px 1px rgba(94, 234, 212, 0.6);
  }
  70% {
    box-shadow: 0 0 0 7px rgba(94, 234, 212, 0), 0 0 10px 1px rgba(94, 234, 212, 0.35);
  }
  100% {
    box-shadow: 0 0 0 0 rgba(94, 234, 212, 0), 0 0 10px 1px rgba(94, 234, 212, 0.6);
  }
}

@keyframes nebula-breathe {
  0%,
  100% {
    opacity: 0.78;
  }
  50% {
    opacity: 1;
  }
}

.rail-user {
  display: flex;
  align-items: center;
  gap: 9px;
  width: 100%;
  padding: 8px 9px;
  border: 1px solid rgba(255, 255, 255, 0.14);
  border-radius: 16px;
  background: linear-gradient(140deg, rgba(255, 255, 255, 0.13), rgba(255, 255, 255, 0.05));
  color: #ffffff;
  cursor: pointer;
  box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.16);
  transition: background-color 0.18s ease, border-color 0.18s ease;
}

.rail-user:hover {
  border-color: rgba(255, 255, 255, 0.26);
  background: linear-gradient(140deg, rgba(255, 255, 255, 0.2), rgba(255, 255, 255, 0.08));
}

.rail-user__avatar {
  display: grid;
  place-items: center;
  width: 34px;
  height: 34px;
  flex-shrink: 0;
  border-radius: 50%;
  font-family: var(--font-serif);
  font-size: 14px;
  font-weight: 700;
  color: #ffffff;
  background: linear-gradient(140deg, #60a5fa 0%, #818cf8 52%, #c084fc 100%);
  box-shadow: 0 8px 16px -6px rgba(99, 102, 241, 0.9), inset 0 1px 0 rgba(255, 255, 255, 0.4);
}

.rail-user__meta {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  min-width: 0;
  gap: 1px;
  flex: 1;
}

.rail-user__name {
  max-width: 100%;
  font-size: 13px;
  font-weight: 600;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.rail-user__role {
  font-size: 10.5px;
  color: rgba(196, 206, 252, 0.6);
  white-space: nowrap;
}

.rail-user__caret {
  font-size: 11px;
  color: rgba(196, 206, 252, 0.6);
}

.rail__toggle {
  display: flex;
  align-items: center;
  gap: 9px;
  width: 100%;
  height: 30px;
  padding: 0 10px;
  border: 0;
  border-radius: 10px;
  background: transparent;
  color: rgba(196, 206, 252, 0.52);
  font-size: 12px;
  cursor: pointer;
  white-space: nowrap;
}

.rail__toggle:hover {
  background: rgba(255, 255, 255, 0.07);
  color: #ffffff;
}

/* 收起态 */
.shell--collapsed .rail {
  width: 80px;
  padding-inline: 12px;
}

.shell--collapsed .brand {
  justify-content: center;
  padding-inline: 0;
}

.shell--collapsed .brand__text,
.shell--collapsed .nav__group,
.shell--collapsed .nav__label,
.shell--collapsed .rail__meta,
.shell--collapsed .rail__toggle span,
.shell--collapsed .rail-user__meta,
.shell--collapsed .rail-user__caret {
  display: none;
}

.shell--collapsed .nav__link {
  justify-content: center;
  padding: 0;
}

.shell--collapsed .nav__link--active::before {
  display: none;
}

.shell--collapsed .rail-user {
  justify-content: center;
  padding: 8px 0;
}

.shell--collapsed .rail__toggle {
  justify-content: center;
  padding: 0;
}

/* ============ 右侧玻璃主窗口 ============ */
.stage {
  position: relative;
  display: flex;
  flex-direction: column;
  flex: 1;
  min-width: 0;
  border: 1px solid rgba(255, 255, 255, 0.7);
  border-radius: 28px;
  background: linear-gradient(168deg, rgba(255, 255, 255, 0.58) 0%, rgba(255, 255, 255, 0.36) 46%, rgba(246, 247, 255, 0.44) 100%);
  -webkit-backdrop-filter: blur(24px) saturate(1.3);
  backdrop-filter: blur(24px) saturate(1.3);
  box-shadow: 0 40px 90px -46px rgba(38, 44, 110, 0.55), inset 0 1px 0 rgba(255, 255, 255, 0.9);
  overflow: hidden;
}

/* 主窗口内的环境极光：三团柔光缓慢漂移、呼吸（仅 transform/opacity，位于内容下层） */
.stage__aura {
  position: absolute;
  inset: 0;
  z-index: 0;
  pointer-events: none;
  overflow: hidden;
  border-radius: inherit;
}

.stage__blob {
  position: absolute;
  display: block;
  border-radius: 50%;
  filter: blur(46px);
  opacity: 0.55;
  will-change: transform, opacity;
}

.stage__blob--a {
  top: -16%;
  right: -8%;
  width: 46%;
  height: 58%;
  background: radial-gradient(circle at 40% 40%, rgba(167, 139, 250, 0.55), rgba(139, 92, 246, 0.16) 58%, transparent 72%);
  animation: aura-float-a 26s cubic-bezier(0.45, 0.05, 0.55, 0.95) infinite alternate;
}

.stage__blob--b {
  left: -10%;
  bottom: -22%;
  width: 44%;
  height: 56%;
  background: radial-gradient(circle at 50% 50%, rgba(56, 210, 238, 0.46), rgba(59, 130, 246, 0.14) 58%, transparent 72%);
  animation: aura-float-b 32s cubic-bezier(0.45, 0.05, 0.55, 0.95) infinite alternate;
  opacity: 0.46;
}

.stage__blob--c {
  right: 8%;
  bottom: -18%;
  width: 34%;
  height: 44%;
  background: radial-gradient(circle at 50% 50%, rgba(244, 114, 182, 0.4), rgba(192, 132, 252, 0.16) 58%, transparent 74%);
  animation: aura-float-c 22s cubic-bezier(0.45, 0.05, 0.55, 0.95) infinite alternate;
  opacity: 0.42;
}

@keyframes aura-float-a {
  0% {
    transform: translate3d(0, 0, 0) scale(1);
    opacity: 0.5;
  }
  100% {
    transform: translate3d(-6%, 7%, 0) scale(1.12);
    opacity: 0.72;
  }
}

@keyframes aura-float-b {
  0% {
    transform: translate3d(0, 0, 0) scale(1.04);
    opacity: 0.42;
  }
  100% {
    transform: translate3d(8%, -6%, 0) scale(0.94);
    opacity: 0.62;
  }
}

@keyframes aura-float-c {
  0% {
    transform: translate3d(0, 0, 0) scale(0.96);
    opacity: 0.36;
  }
  100% {
    transform: translate3d(-7%, -5%, 0) scale(1.1);
    opacity: 0.6;
  }
}

.topbar {
  position: relative;
  z-index: 2;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 18px;
  flex-shrink: 0;
  height: 76px;
  padding: 0 28px 0 22px;
}

.topbar__left,
.topbar__right {
  display: flex;
  align-items: center;
  gap: 12px;
  min-width: 0;
}

.topbar__icon-btn {
  position: relative;
  display: grid;
  place-items: center;
  width: 38px;
  height: 38px;
  flex-shrink: 0;
  border: 1px solid rgba(255, 255, 255, 0.7);
  border-radius: 50%;
  background: rgba(255, 255, 255, 0.55);
  color: var(--ink-2);
  font-size: 16px;
  cursor: pointer;
  transition: background-color 0.18s ease, color 0.18s ease, box-shadow 0.18s ease;
}

.topbar__icon-btn:hover {
  background: #ffffff;
  color: var(--jade);
  box-shadow: 0 8px 18px -10px rgba(91, 108, 245, 0.55);
}

.topbar__menu-btn {
  display: none;
}

.topbar__bell-badge {
  position: absolute;
  top: -3px;
  right: -3px;
  min-width: 17px;
  height: 17px;
  padding: 0 4px;
  display: grid;
  place-items: center;
  border-radius: 999px;
  border: 1.5px solid #ffffff;
  background: linear-gradient(135deg, #fb7185 0%, #f43f5e 100%);
  color: #ffffff;
  font-size: 10px;
  font-weight: 700;
  line-height: 1;
  letter-spacing: 0;
  box-shadow: 0 4px 10px -4px rgba(244, 63, 94, 0.65);
  pointer-events: none;
}

.search-pill {
  display: flex;
  align-items: center;
  gap: 9px;
  width: 330px;
  height: 42px;
  padding: 0 10px 0 16px;
  border: 1px solid rgba(255, 255, 255, 0.9);
  border-radius: 999px;
  background: rgba(255, 255, 255, 0.6);
  color: var(--ink-4);
  font-size: 13px;
  cursor: pointer;
  box-shadow: inset 0 1px 2px rgba(60, 70, 140, 0.06), 0 8px 20px -18px rgba(40, 46, 110, 0.4);
  transition: background-color 0.18s ease, box-shadow 0.18s ease;
}

.search-pill:hover {
  background: rgba(255, 255, 255, 0.86);
  box-shadow: 0 0 0 3px rgba(99, 102, 241, 0.12), inset 0 1px 2px rgba(60, 70, 140, 0.06);
  color: var(--ink-3);
}

.search-pill .el-icon {
  font-size: 15px;
}

.search-pill span {
  flex: 1;
  text-align: left;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.search-pill kbd {
  padding: 2px 7px;
  border: 1px solid rgba(120, 128, 200, 0.18);
  border-radius: 8px;
  background: rgba(255, 255, 255, 0.72);
  font-family: var(--font-sans);
  font-size: 10px;
  color: var(--ink-4);
}

.crumbs {
  display: flex;
  align-items: baseline;
  gap: 7px;
  padding-left: 6px;
  font-size: 12.5px;
  white-space: nowrap;
  overflow: hidden;
}

.crumbs__group {
  color: var(--ink-4);
}

.crumbs__sep {
  color: rgba(166, 172, 200, 0.6);
}

.crumbs__leaf {
  color: var(--ink-2);
  font-weight: 600;
}

.topbar__date {
  font-size: 12px;
  color: var(--ink-3);
  white-space: nowrap;
  font-variant-numeric: tabular-nums;
}

.user-chip {
  display: flex;
  align-items: center;
  gap: 9px;
  height: 42px;
  padding: 0 10px 0 5px;
  border: 1px solid transparent;
  border-radius: 999px;
  background: transparent;
  cursor: pointer;
  color: var(--ink);
  transition: background-color 0.18s ease, border-color 0.18s ease;
}

.user-chip:hover {
  border-color: rgba(255, 255, 255, 0.9);
  background: rgba(255, 255, 255, 0.62);
}

.user-chip__avatar {
  display: grid;
  place-items: center;
  width: 34px;
  height: 34px;
  border-radius: 50%;
  background: linear-gradient(140deg, #60a5fa 0%, #818cf8 52%, #c084fc 100%);
  color: #ffffff;
  font-family: var(--font-serif);
  font-size: 14px;
  font-weight: 700;
  box-shadow: 0 8px 16px -6px rgba(99, 102, 241, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.4);
}

.user-chip__name {
  font-size: 13px;
  font-weight: 600;
  max-width: 96px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.user-chip__caret {
  font-size: 11px;
  color: var(--ink-4);
}

.stage__content {
  position: relative;
  z-index: 1;
  flex: 1;
  min-height: 0;
  overflow-y: auto;
  overflow-x: hidden;
  padding: 6px 0 26px;
  scrollbar-gutter: stable;
}

.stage__content::-webkit-scrollbar {
  width: 8px;
}

.stage__content::-webkit-scrollbar-thumb {
  background: rgba(120, 128, 200, 0.32);
  border: 2px solid transparent;
  background-clip: content-box;
  border-radius: 8px;
}

.shell__scrim {
  position: fixed;
  inset: 0;
  z-index: 25;
  background: rgba(20, 26, 56, 0.45);
  backdrop-filter: blur(2px);
}

/* ============ 页面切换（景深回焦 + 轻微上浮） ============ */
.page-enter-active {
  transition: opacity 0.34s var(--ease-out), transform 0.34s var(--ease-out), filter 0.34s var(--ease-out);
}

.page-leave-active {
  transition: opacity 0.16s ease, transform 0.16s ease, filter 0.16s ease;
}

.page-enter-from {
  opacity: 0;
  transform: translate3d(0, 12px, 0) scale(0.992);
  filter: blur(8px);
}

.page-leave-to {
  opacity: 0;
  transform: translate3d(0, -6px, 0) scale(0.996);
  filter: blur(4px);
}

/* ============ 命令面板 ============ */
.command__input {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 4px 2px 14px;
  border-bottom: 1px solid var(--hairline);
  color: var(--ink-4);
}

.command__input input {
  flex: 1;
  border: 0;
  outline: 0;
  background: transparent;
  font-family: var(--font-sans);
  font-size: 14.5px;
  color: var(--ink);
}

.command__input input::placeholder {
  color: var(--ink-4);
}

.command__input kbd {
  padding: 1px 6px;
  border: 1px solid var(--hairline);
  border-radius: 6px;
  font-size: 10px;
  color: var(--ink-4);
  background: var(--paper-warm);
}

.command__list {
  list-style: none;
  margin: 0;
  padding: 8px 0 0;
  max-height: 340px;
  overflow-y: auto;
}

.command__item {
  display: flex;
  align-items: center;
  gap: 11px;
  height: 42px;
  padding: 0 10px;
  border-radius: 10px;
  cursor: pointer;
  color: var(--ink-2);
  font-size: 13.5px;
}

.command__item--active {
  background: var(--jade-soft);
  color: var(--jade-strong);
}

.command__title {
  font-weight: 500;
}

.command__group {
  margin-left: auto;
  font-size: 11px;
  color: var(--ink-4);
}

.command__go {
  font-size: 12px;
  color: var(--ink-4);
}

.command__empty {
  padding: 22px 10px;
  text-align: center;
  font-size: 12.5px;
  color: var(--ink-3);
}

/* ============ 响应式 ============ */
@media (max-width: 1220px) {
  .topbar__date,
  .crumbs {
    display: none;
  }

  .search-pill {
    width: 260px;
  }
}

@media (max-width: 1000px) {
  .topbar__menu-btn {
    display: grid;
  }

  .search-pill {
    width: 210px;
  }
}

@media (max-width: 900px) {
  .shell {
    padding: 12px;
  }

  .rail {
    position: fixed;
    top: 12px;
    bottom: 12px;
    left: 12px;
    z-index: 30;
    width: 218px;
    transform: translateX(calc(-100% - 24px));
    box-shadow: 24px 0 60px -40px rgba(16, 21, 46, 0.8);
  }

  .shell--mobile-open .rail {
    transform: translateX(0);
  }

  .shell--collapsed .rail {
    width: 218px;
    padding-inline: 12px;
  }

  .shell--collapsed .brand {
    justify-content: flex-start;
    padding-inline: 8px;
  }

  .shell--collapsed .brand__text,
  .shell--collapsed .nav__group,
  .shell--collapsed .nav__label,
  .shell--collapsed .rail__meta,
  .shell--collapsed .rail__toggle span,
  .shell--collapsed .rail-user__meta,
  .shell--collapsed .rail-user__caret {
    display: initial;
  }

  .shell--collapsed .brand__text {
    display: flex;
  }

  .shell--collapsed .nav__link {
    justify-content: flex-start;
    padding: 0 13px;
  }

  .shell--collapsed .rail-user {
    justify-content: flex-start;
    padding: 8px 9px;
  }

  .topbar {
    padding: 0 16px;
    height: 66px;
  }

  .search-pill {
    width: 180px;
  }

  .user-chip__name {
    display: none;
  }
}
</style>

<style>
.command-dialog .el-dialog__header {
  padding: 0;
}

.command-dialog .el-dialog__body {
  padding: 18px 18px 12px;
}

.user-menu .el-dropdown-menu__item,
.rail-user-menu .el-dropdown-menu__item {
  min-width: 168px;
}

/* 顶部铃铛消息面板（el-popover 挂在 body 下，需全局样式） */
.notice-popover.el-popover.el-popper {
  padding: 0;
  overflow: hidden;
  border: 1px solid var(--glass-border);
  border-radius: 20px;
  background: linear-gradient(158deg, rgba(255, 255, 255, 0.97) 0%, rgba(255, 255, 255, 0.9) 100%);
  -webkit-backdrop-filter: var(--glass-blur);
  backdrop-filter: var(--glass-blur);
  box-shadow: 0 24px 60px -26px rgba(40, 46, 110, 0.5), 0 2px 8px rgba(40, 46, 110, 0.06);
}

.notice-panel {
  display: flex;
  flex-direction: column;
  max-height: 460px;
}

.notice-panel__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 15px 16px 12px 18px;
  border-bottom: 1px solid rgba(60, 70, 140, 0.08);
}

.notice-panel__heading {
  display: flex;
  align-items: baseline;
  gap: 8px;
  min-width: 0;
}

.notice-panel__heading strong {
  font-family: var(--font-serif);
  font-size: 15px;
  font-weight: 700;
  color: var(--ink);
  letter-spacing: 0.02em;
}

.notice-panel__heading span {
  font-size: 12px;
  color: var(--jade);
  white-space: nowrap;
}

.notice-panel__action {
  flex-shrink: 0;
  border: 0;
  background: transparent;
  padding: 4px 8px;
  border-radius: 8px;
  font-size: 12px;
  color: var(--jade);
  cursor: pointer;
  white-space: nowrap;
  transition: background-color 0.16s ease, color 0.16s ease;
}

.notice-panel__action:hover {
  background: var(--jade-soft);
  color: var(--jade-strong);
}

.notice-panel__list {
  flex: 1;
  margin: 0;
  padding: 6px;
  list-style: none;
  overflow-y: auto;
}

.notice-panel__item {
  display: flex;
  align-items: flex-start;
  gap: 2px;
  border-radius: 14px;
  transition: background-color 0.16s ease;
}

.notice-panel__item:hover {
  background: rgba(255, 255, 255, 0.85);
}

.notice-panel__item.is-unread {
  background: rgba(91, 91, 240, 0.06);
}

.notice-panel__item.is-unread:hover {
  background: rgba(91, 91, 240, 0.1);
}

.notice-panel__main {
  flex: 1;
  min-width: 0;
  display: flex;
  align-items: flex-start;
  gap: 10px;
  padding: 10px 8px 10px 10px;
  border: 0;
  background: transparent;
  text-align: left;
  cursor: pointer;
  font: inherit;
  color: inherit;
}

.notice-panel__dot {
  width: 7px;
  height: 7px;
  margin-top: 5px;
  flex-shrink: 0;
  border-radius: 50%;
  background: transparent;
}

.notice-panel__item.is-unread .notice-panel__dot {
  background: #f43f5e;
  box-shadow: 0 0 0 3px rgba(244, 63, 94, 0.12);
}

.notice-panel__copy {
  display: flex;
  flex-direction: column;
  gap: 3px;
  min-width: 0;
}

.notice-panel__title {
  font-size: 13px;
  font-weight: 600;
  color: var(--ink);
}

.notice-panel__message {
  font-size: 12.5px;
  line-height: 1.55;
  color: var(--ink-2);
  word-break: break-word;
}

.notice-panel__time {
  font-size: 11.5px;
  color: var(--ink-4);
}

.notice-panel__dismiss {
  flex-shrink: 0;
  margin-top: 5px;
  width: 26px;
  height: 26px;
  display: grid;
  place-items: center;
  border: 0;
  border-radius: 8px;
  background: transparent;
  color: var(--ink-4);
  cursor: pointer;
  opacity: 0;
  transition: opacity 0.16s ease, background-color 0.16s ease, color 0.16s ease;
}

.notice-panel__item:hover .notice-panel__dismiss,
.notice-panel__dismiss:focus-visible {
  opacity: 1;
}

.notice-panel__dismiss:hover {
  background: var(--seal-soft);
  color: var(--seal);
}

.notice-panel__empty {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 6px;
  padding: 32px 24px 34px;
  text-align: center;
}

.notice-panel__empty-icon {
  width: 44px;
  height: 44px;
  margin-bottom: 4px;
  display: grid;
  place-items: center;
  border-radius: 50%;
  background: var(--jade-soft);
  color: var(--jade);
  font-size: 20px;
}

.notice-panel__empty p {
  margin: 0;
  font-size: 13.5px;
  font-weight: 600;
  color: var(--ink);
}

.notice-panel__empty > span:last-child {
  font-size: 12px;
  color: var(--ink-4);
}

.notice-panel__foot {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 9px 12px 10px 18px;
  border-top: 1px solid rgba(60, 70, 140, 0.08);
  font-size: 12px;
  color: var(--ink-4);
}
</style>
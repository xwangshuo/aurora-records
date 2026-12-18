<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import {
  ArrowDown,
  ArrowRight,
  Expand,
  Fold,
  Search,
  SwitchButton,
} from '@element-plus/icons-vue'
import { ElMessage } from 'element-plus'
import { menuGroups, type MenuGroup, type MenuItem } from '../router'
import { useUserStore } from '../stores/user'

const route = useRoute()
const router = useRouter()
const userStore = useUserStore()

const SIDEBAR_KEY = 'srm-sidebar-collapsed'

const collapsed = ref(localStorage.getItem(SIDEBAR_KEY) === '1')
const mobileOpen = ref(false)
const commandOpen = ref(false)
const commandQuery = ref('')
const commandIndex = ref(0)
const commandInput = ref<{ focus: () => void } | null>(null)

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

const roleTone = computed(() => {
  if (userStore.isAdmin) return 'pill--danger'
  if (userStore.isTeacher) return 'pill--warn'
  return 'pill--success'
})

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
    <aside class="shell__aside">
      <RouterLink to="/dashboard" class="brand">
        <span class="brand__mark">学</span>
        <span class="brand__text">
          <span class="brand__name">学籍档案</span>
          <span class="brand__sub">STUDENT RECORDS</span>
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
            <span class="nav__tick" aria-hidden="true"></span>
          </RouterLink>
        </template>
      </nav>

      <div class="aside__foot">
        <div class="aside__meta">
          <span class="aside__dot"></span>
          <span>2026 学年 · 数据实时</span>
        </div>
        <button class="aside__toggle" type="button" @click="collapsed = !collapsed">
          <el-icon><Expand v-if="collapsed" /><Fold v-else /></el-icon>
          <span>{{ collapsed ? '展开侧栏' : '收起侧栏' }}</span>
        </button>
      </div>
    </aside>

    <div class="shell__main">
      <header class="topbar">
        <div class="topbar__left">
          <button class="topbar__icon-btn" type="button" aria-label="切换侧栏" @click="toggleSidebar">
            <el-icon><Expand v-if="collapsed" /><Fold v-else /></el-icon>
          </button>
          <div class="crumbs">
            <span class="crumbs__group">{{ activeGroup?.title ?? '学籍档案' }}</span>
            <span class="crumbs__sep">/</span>
            <span class="crumbs__leaf">{{ pageLabel }}</span>
          </div>
        </div>

        <div class="topbar__right">
          <span class="topbar__date">{{ today }}</span>
          <button class="search-trigger" type="button" @click="openCommand">
            <el-icon><Search /></el-icon>
            <span>搜索功能与页面</span>
            <kbd>Ctrl K</kbd>
          </button>
          <span class="topbar__divider"></span>
          <el-dropdown trigger="click" popper-class="user-menu">
            <button class="user-chip" type="button">
              <span class="user-chip__avatar">{{ initials }}</span>
              <span class="user-chip__meta">
                <span class="user-chip__name">{{ userStore.displayName }}</span>
                <span class="pill" :class="roleTone">{{ userStore.roleName }}</span>
              </span>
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

      <main class="shell__content">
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
  min-height: 100vh;
}

/* ============ 侧栏（悬浮深靛圆角导航卡） ============ */
.shell__aside {
  position: fixed;
  inset: 16px auto 16px 16px;
  z-index: 30;
  display: flex;
  flex-direction: column;
  width: 236px;
  padding: 22px 14px 18px;
  background: linear-gradient(168deg, #1d2450 0%, #141a38 52%, #10152e 100%);
  color: rgba(226, 230, 250, 0.72);
  border: 1px solid rgba(255, 255, 255, 0.09);
  border-radius: 24px;
  box-shadow: 0 28px 64px -32px rgba(16, 21, 46, 0.65),
    inset 0 1px 0 rgba(255, 255, 255, 0.07);
  transition: width 0.24s var(--ease-out), transform 0.24s var(--ease-out);
  overflow: hidden;
}

.shell__aside::before {
  content: "";
  position: absolute;
  inset: 0;
  pointer-events: none;
  background:
    radial-gradient(70% 34% at 50% 0%, rgba(139, 124, 255, 0.22), transparent 70%),
    radial-gradient(60% 28% at 50% 100%, rgba(34, 184, 207, 0.12), transparent 70%),
    linear-gradient(rgba(255, 255, 255, 0.024) 1px, transparent 1px),
    linear-gradient(90deg, rgba(255, 255, 255, 0.018) 1px, transparent 1px);
  background-size: 100% 100%, 100% 100%, 100% 44px, 44px 100%;
}

.brand {
  position: relative;
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 2px 8px 20px;
  color: #f2f4ff;
  border-bottom: 1px solid rgba(226, 230, 250, 0.12);
}

.brand:hover {
  color: #f2f4ff;
}

.brand__mark {
  display: grid;
  place-items: center;
  width: 38px;
  height: 38px;
  flex-shrink: 0;
  font-family: var(--font-serif);
  font-size: 18px;
  font-weight: 700;
  color: #ffffff;
  background: var(--grad-primary);
  border-radius: 12px;
  box-shadow: 0 8px 20px -8px rgba(91, 91, 240, 0.8),
    inset 0 1px 0 rgba(255, 255, 255, 0.3);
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
  font-size: 17px;
  font-weight: 700;
  letter-spacing: 0.1em;
}

.brand__sub {
  font-size: 9px;
  letter-spacing: 0.22em;
  color: rgba(226, 230, 250, 0.42);
}

.nav {
  position: relative;
  flex: 1;
  padding-top: 14px;
  overflow-y: auto;
  overflow-x: hidden;
}

.nav::-webkit-scrollbar {
  width: 4px;
}

.nav__group {
  margin: 14px 10px 7px;
  font-size: 10.5px;
  letter-spacing: 0.18em;
  color: rgba(226, 230, 250, 0.34);
  white-space: nowrap;
}

.nav__group:first-child {
  margin-top: 2px;
}

.nav__link {
  position: relative;
  display: flex;
  align-items: center;
  gap: 11px;
  height: 40px;
  padding: 0 12px;
  margin-bottom: 3px;
  border-radius: 12px;
  color: rgba(226, 230, 250, 0.74);
  font-size: 13.5px;
  white-space: nowrap;
  transition: background-color 0.18s ease, color 0.18s ease, box-shadow 0.18s ease;
}

.nav__link:hover {
  background: rgba(255, 255, 255, 0.07);
  color: #f2f4ff;
}

.nav__link--active {
  background: var(--grad-primary);
  color: #ffffff;
  font-weight: 500;
  box-shadow: 0 10px 22px -8px rgba(91, 91, 240, 0.75),
    inset 0 1px 0 rgba(255, 255, 255, 0.25);
}

.nav__link--active:hover {
  background: var(--grad-primary-hover);
}

.nav__link--active .nav__icon {
  color: #ffffff;
}

.nav__tick {
  display: none;
}

.nav__icon {
  font-size: 16px;
  flex-shrink: 0;
  color: rgba(226, 230, 250, 0.56);
}

.nav__label {
  overflow: hidden;
  text-overflow: ellipsis;
}

.aside__foot {
  position: relative;
  padding-top: 12px;
  border-top: 1px solid rgba(226, 230, 250, 0.12);
}

.aside__meta {
  display: flex;
  align-items: center;
  gap: 7px;
  padding: 0 10px 10px;
  font-size: 10.5px;
  letter-spacing: 0.08em;
  color: rgba(226, 230, 250, 0.42);
  white-space: nowrap;
  overflow: hidden;
}

.aside__dot {
  width: 5px;
  height: 5px;
  border-radius: 50%;
  background: #5eead4;
  box-shadow: 0 0 0 3px rgba(94, 234, 212, 0.16);
  flex-shrink: 0;
}

.aside__toggle {
  display: flex;
  align-items: center;
  gap: 9px;
  width: 100%;
  height: 32px;
  padding: 0 10px;
  border: 0;
  border-radius: 10px;
  background: transparent;
  color: rgba(226, 230, 250, 0.52);
  font-size: 12px;
  cursor: pointer;
  white-space: nowrap;
}

.aside__toggle:hover {
  background: rgba(255, 255, 255, 0.06);
  color: #f2f4ff;
}

/* 收起态 */
.shell--collapsed .shell__aside {
  width: 76px;
  padding-inline: 12px;
}

.shell--collapsed .brand {
  justify-content: center;
  padding-inline: 0;
}

.shell--collapsed .brand__text,
.shell--collapsed .nav__group,
.shell--collapsed .nav__label,
.shell--collapsed .aside__meta,
.shell--collapsed .aside__toggle span {
  display: none;
}

.shell--collapsed .nav__link {
  justify-content: center;
  padding: 0;
}

/* ============ 主区域 ============ */
.shell__main {
  flex: 1;
  min-width: 0;
  margin-left: 268px;
  display: flex;
  flex-direction: column;
  transition: margin-left 0.24s var(--ease-out);
}

.shell--collapsed .shell__main {
  margin-left: 108px;
}

.topbar {
  position: sticky;
  top: 12px;
  z-index: 20;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 20px;
  height: 60px;
  margin: 16px 16px 0;
  padding: 0 20px 0 16px;
  background: rgba(255, 255, 255, 0.66);
  -webkit-backdrop-filter: blur(16px);
  backdrop-filter: blur(16px);
  border: 1px solid rgba(255, 255, 255, 0.85);
  border-radius: 18px;
  box-shadow: 0 0 0 1px rgba(99, 108, 180, 0.06), 0 16px 36px -28px rgba(35, 42, 90, 0.35);
}

.topbar__left,
.topbar__right {
  display: flex;
  align-items: center;
  gap: 14px;
  min-width: 0;
}

.topbar__icon-btn {
  display: grid;
  place-items: center;
  width: 32px;
  height: 32px;
  border: 1px solid transparent;
  border-radius: 10px;
  background: transparent;
  color: var(--ink-3);
  cursor: pointer;
}

.topbar__icon-btn:hover {
  border-color: var(--hairline);
  color: var(--ink);
  background: var(--surface);
}

.crumbs {
  display: flex;
  align-items: baseline;
  gap: 8px;
  font-size: 12.5px;
  white-space: nowrap;
  overflow: hidden;
}

.crumbs__group {
  color: var(--ink-4);
}

.crumbs__sep {
  color: var(--hairline-strong);
}

.crumbs__leaf {
  color: var(--ink-2);
  font-weight: 500;
}

.topbar__date {
  font-size: 12px;
  color: var(--ink-4);
  white-space: nowrap;
  font-variant-numeric: tabular-nums;
}

.search-trigger {
  display: flex;
  align-items: center;
  gap: 8px;
  height: 34px;
  padding: 0 8px 0 12px;
  border: 1px solid var(--hairline);
  border-radius: 12px;
  background: rgba(255, 255, 255, 0.8);
  color: var(--ink-4);
  font-size: 12.5px;
  cursor: pointer;
  min-width: 208px;
}

.search-trigger:hover {
  border-color: var(--hairline-strong);
  color: var(--ink-3);
}

.search-trigger kbd {
  margin-left: auto;
  padding: 1px 5px;
  border: 1px solid var(--hairline);
  border-radius: 6px;
  background: var(--paper-warm);
  font-family: var(--font-sans);
  font-size: 10px;
  color: var(--ink-4);
}

.topbar__divider {
  width: 1px;
  height: 22px;
  background: var(--hairline);
}

.user-chip {
  display: flex;
  align-items: center;
  gap: 9px;
  padding: 3px 6px 3px 3px;
  border: 1px solid transparent;
  border-radius: 12px;
  background: transparent;
  cursor: pointer;
  color: var(--ink);
}

.user-chip:hover {
  border-color: var(--hairline);
  background: var(--surface);
}

.user-chip__avatar {
  display: grid;
  place-items: center;
  width: 32px;
  height: 32px;
  border-radius: 50%;
  background: var(--grad-primary);
  color: #ffffff;
  font-family: var(--font-serif);
  font-size: 14px;
  font-weight: 600;
  box-shadow: 0 6px 14px -6px rgba(91, 91, 240, 0.6);
}

.user-chip__meta {
  display: flex;
  align-items: center;
  gap: 7px;
}

.user-chip__name {
  font-size: 12.5px;
  font-weight: 500;
  max-width: 96px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.user-chip__caret {
  font-size: 11px;
  color: var(--ink-4);
}

.shell__content {
  flex: 1;
  min-width: 0;
}

.shell__scrim {
  position: fixed;
  inset: 0;
  z-index: 25;
  background: rgba(20, 26, 56, 0.45);
  backdrop-filter: blur(2px);
}

/* ============ 页面切换 ============ */
.page-enter-active,
.page-leave-active {
  transition: opacity 0.18s ease, transform 0.18s ease;
}

.page-enter-from {
  opacity: 0;
  transform: translateY(6px);
}

.page-leave-to {
  opacity: 0;
  transform: translateY(-3px);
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
@media (max-width: 1100px) {
  .topbar__date {
    display: none;
  }

  .search-trigger {
    min-width: 0;
    width: 34px;
    padding: 0;
    justify-content: center;
  }

  .search-trigger span,
  .search-trigger kbd {
    display: none;
  }
}

@media (max-width: 900px) {
  .shell__aside {
    transform: translateX(calc(-100% - 24px));
    width: 236px;
    box-shadow: 24px 0 60px -40px rgba(16, 21, 46, 0.8);
  }

  .shell--mobile-open .shell__aside {
    transform: translateX(0);
  }

  .shell--collapsed .shell__aside {
    width: 236px;
  }

  .shell--collapsed .brand {
    justify-content: flex-start;
    padding-inline: 8px;
  }

  .shell--collapsed .brand__text,
  .shell--collapsed .nav__group,
  .shell--collapsed .nav__label,
  .shell--collapsed .aside__meta,
  .shell--collapsed .aside__toggle span {
    display: initial;
  }

  .shell--collapsed .brand__text {
    display: flex;
  }

  .shell--collapsed .nav__link {
    justify-content: flex-start;
    padding: 0 12px;
  }

  .shell__main,
  .shell--collapsed .shell__main {
    margin-left: 0;
  }

  .topbar {
    margin: 12px 12px 0;
    padding: 0 14px;
  }

  .user-chip__meta {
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

.user-menu .el-dropdown-menu__item {
  min-width: 168px;
}
</style>
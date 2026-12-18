<script setup lang="ts">
import { computed, nextTick, onUnmounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { searchApi } from '@/api'
import { menuGroups, type MenuItem } from '@/router'
import { useUserStore } from '@/stores/user'
import type { SearchGroup } from '@/types'

const props = defineProps<{ modelValue: boolean }>()
const emit = defineEmits<{ 'update:modelValue': [boolean] }>()

const visible = computed({
  get: () => props.modelValue,
  set: (v: boolean) => emit('update:modelValue', v),
})

const router = useRouter()
const userStore = useUserStore()

const RECENT_KEY = 'srm-global-search-recent'
const MAX_RECENT = 8
const DEBOUNCE_MS = 250

const inputRef = ref<HTMLInputElement | null>(null)
const query = ref('')
const groups = ref<SearchGroup[]>([])
const loading = ref(false)
const error = ref('')
const activeIndex = ref(0)
const recent = ref<string[]>(loadRecent())

let timer: number | undefined
let requestSeq = 0

/** 分组键 → Element Plus 图标名（全局已注册） */
const GROUP_ICON: Record<string, string> = {
  student: 'User',
  course: 'Reading',
  major: 'School',
  account: 'Avatar',
  score: 'DocumentChecked',
  announcement: 'Bell',
}

function groupIcon(key: string): string {
  return GROUP_ICON[key] ?? 'Collection'
}

/** 当前角色可见的功能导航 */
const navItems = computed<MenuItem[]>(() =>
  menuGroups.flatMap((group) =>
    group.children.filter((item) => !item.roles?.length || item.roles.includes(userStore.roleName)),
  ),
)

/** 关键词命中的功能导航（client-side 过滤，追加到结果末尾） */
const navMatches = computed<MenuItem[]>(() => {
  const keyword = query.value.trim().toLowerCase()
  if (!keyword) return []
  return navItems.value.filter(
    (item) =>
      item.title.toLowerCase().includes(keyword) ||
      navGroupLabel(item.path).toLowerCase().includes(keyword),
  )
})

interface FlatItem {
  id: string
  title: string
  subtitle: string
  meta?: string | null
  route: string
  query?: Record<string, string> | null
}

/** 扁平化的结果项（后端结果 + 命中的功能导航），用于键盘循环 */
const flatItems = computed<FlatItem[]>(() => {
  const results: FlatItem[] = groups.value.flatMap((group) =>
    (group.items ?? []).map((item) => ({
      id: item.id,
      title: item.title,
      subtitle: item.subtitle,
      meta: item.meta,
      route: item.route,
      query: item.query,
    })),
  )
  const nav: FlatItem[] = navMatches.value.map((item) => ({
    id: item.path,
    title: item.title,
    subtitle: navGroupLabel(item.path),
    route: item.path,
    query: {},
  }))
  return [...results, ...nav]
})

const flatIndexMap = computed(() => {
  const map = new Map<string, number>()
  flatItems.value.forEach((item, index) => map.set(item.id, index))
  return map
})

function flatIndexOf(id: string): number {
  return flatIndexMap.value.get(id) ?? -1
}

function navGroupLabel(path: string): string {
  const group = menuGroups.find((g) => g.children.some((item) => item.path === path))
  return group?.title ?? ''
}

/* ---------- 最近搜索 ---------- */

function loadRecent(): string[] {
  try {
    const raw = localStorage.getItem(RECENT_KEY)
    if (!raw) return []
    const parsed: unknown = JSON.parse(raw)
    if (!Array.isArray(parsed)) return []
    return parsed.filter((x): x is string => typeof x === 'string').slice(0, MAX_RECENT)
  } catch {
    return []
  }
}

function recordRecent(keyword: string): void {
  const kw = keyword.trim()
  if (!kw) return
  const next = [kw, ...recent.value.filter((r) => r.toLowerCase() !== kw.toLowerCase())].slice(
    0,
    MAX_RECENT,
  )
  recent.value = next
  try {
    localStorage.setItem(RECENT_KEY, JSON.stringify(next))
  } catch {
    // 存储不可用时仅保留内存态
  }
}

function clearRecent(): void {
  recent.value = []
  try {
    localStorage.removeItem(RECENT_KEY)
  } catch {
    // ignore
  }
}

function searchRecent(keyword: string): void {
  // 关键词未变化时 watcher 不会触发，直接发起检索；否则由 query watcher 防抖后检索
  if (query.value === keyword) {
    void runSearch(keyword)
  } else {
    query.value = keyword
  }
}

/* ---------- 检索链路 ---------- */

function clearTimer(): void {
  if (timer !== undefined) {
    window.clearTimeout(timer)
    timer = undefined
  }
}

function watchQuery(): void {
  clearTimer()
  const keyword = query.value.trim()
  if (!keyword) {
    groups.value = []
    loading.value = false
    error.value = ''
    activeIndex.value = 0
    return
  }
  loading.value = true
  error.value = ''
  timer = window.setTimeout(() => void runSearch(keyword), DEBOUNCE_MS)
}

async function runSearch(keyword: string): Promise<void> {
  const seq = ++requestSeq
  try {
    const resp = await searchApi.search(keyword)
    // 旧响应丢弃：竞态防护
    if (seq !== requestSeq) return
    groups.value = resp?.groups ?? []
    loading.value = false
    activeIndex.value = 0
  } catch {
    if (seq !== requestSeq) return
    groups.value = []
    loading.value = false
    error.value = '检索教务数据失败，请稍后重试'
  }
}

function retry(): void {
  const keyword = query.value.trim()
  if (keyword) void runSearch(keyword)
}

/* ---------- 打开结果 ---------- */

function openItem(item: FlatItem | undefined): void {
  if (!item) return
  recordRecent(query.value)
  void router.push({ path: item.route, query: item.query ?? {} })
  close()
}

function openNav(item: MenuItem): void {
  recordRecent(query.value)
  void router.push(item.path)
  close()
}

function close(): void {
  emit('update:modelValue', false)
}

/* ---------- 键盘操作 ---------- */

function onKeydown(event: KeyboardEvent): void {
  if (event.key === 'ArrowDown') {
    event.preventDefault()
    const len = Math.max(flatItems.value.length, 1)
    activeIndex.value = (activeIndex.value + 1) % len
  } else if (event.key === 'ArrowUp') {
    event.preventDefault()
    const len = Math.max(flatItems.value.length, 1)
    activeIndex.value = (activeIndex.value - 1 + len) % len
  } else if (event.key === 'Enter') {
    event.preventDefault()
    openItem(flatItems.value[activeIndex.value])
  }
}

function activateItem(id: string): void {
  const index = flatIndexOf(id)
  if (index >= 0) activeIndex.value = index
}

/* ---------- 弹窗显隐：聚焦 / 清理状态 ---------- */

function resetState(): void {
  query.value = ''
  groups.value = []
  loading.value = false
  error.value = ''
  activeIndex.value = 0
}

watch(
  () => props.modelValue,
  async (open) => {
    if (open) {
      resetState()
      await nextTick()
      inputRef.value?.focus()
    } else {
      clearTimer()
      resetState()
    }
  },
)

watch(query, watchQuery)

watch(activeIndex, async (index) => {
  if (index < 0) return
  await nextTick()
  document
    .querySelector('.gs-dialog .gs__item--active')
    ?.scrollIntoView({ block: 'nearest' })
})

onUnmounted(clearTimer)

/* ---------- 标题命中片段高亮 ---------- */

interface HighlightPart {
  text: string
  hit: boolean
}

function highlightText(text: string): HighlightPart[] {
  const keyword = query.value.trim()
  if (!keyword) return [{ text, hit: false }]
  const lower = text.toLowerCase()
  const k = keyword.toLowerCase()
  const parts: HighlightPart[] = []
  let i = 0
  while (i < text.length) {
    const idx = lower.indexOf(k, i)
    if (idx === -1) {
      parts.push({ text: text.slice(i), hit: false })
      break
    }
    if (idx > i) parts.push({ text: text.slice(i, idx), hit: false })
    parts.push({ text: text.slice(idx, idx + k.length), hit: true })
    i = idx + k.length
  }
  return parts
}
</script>

<template>
  <el-dialog
    v-model="visible"
    class="command-dialog gs-dialog"
    width="640px"
    top="8vh"
    :show-close="false"
    append-to-body
  >
    <div class="gs">
      <div class="gs__input">
        <el-icon class="gs__input-icon"><Search /></el-icon>
        <input
          ref="inputRef"
          v-model="query"
          type="text"
          placeholder="搜索学生、课程、专业、账号、课程成绩、公告…"
          aria-label="全局搜索学生、课程、专业、账号、课程成绩、公告"
          @keydown="onKeydown"
        />
        <button
          v-if="query"
          type="button"
          class="gs__clear"
          aria-label="清除输入"
          @click="query = ''"
        >
          <el-icon><Close /></el-icon>
        </button>
        <kbd>ESC</kbd>
      </div>

      <!-- 空关键词初始态：最近搜索 + 功能导航 -->
      <div v-if="!query.trim()" class="gs__body">
        <section v-if="recent.length" class="gs__section">
          <header class="gs__section-head">
            <span>最近搜索</span>
            <button type="button" class="gs__link" @click="clearRecent">清空</button>
          </header>
          <div class="gs__chips">
            <button
              v-for="item in recent"
              :key="item"
              type="button"
              class="gs__chip"
              @click="searchRecent(item)"
            >
              {{ item }}
            </button>
          </div>
        </section>

        <section class="gs__section">
          <header class="gs__section-head"><span>功能导航</span></header>
          <ul class="gs__nav-list">
            <li
              v-for="item in navItems"
              :key="item.path"
              class="gs__nav-item"
              @click="openNav(item)"
            >
              <el-icon class="gs__nav-icon"><component :is="item.icon" /></el-icon>
              <span class="gs__nav-title">{{ item.title }}</span>
              <span class="gs__nav-group">{{ navGroupLabel(item.path) }}</span>
            </li>
          </ul>
        </section>

        <p class="gs__hint">支持学号/姓名、课程号/课程名、专业、账号、公告标题</p>
      </div>

      <!-- 检索态 -->
      <div v-else class="gs__body">
        <div v-if="loading" class="gs__status">正在检索教务数据…</div>

        <div v-else-if="error" class="gs__status gs__status--error">
          <span>{{ error }}</span>
          <button type="button" class="gs__retry" @click="retry">重试</button>
        </div>

        <template v-else>
          <div v-if="flatItems.length === 0" class="gs__status">没有匹配的结果</div>

          <ul v-else class="gs__list" role="listbox">
            <template v-for="group in groups" :key="group.key">
              <li class="gs__group-head">
                <el-icon><component :is="groupIcon(group.key)" /></el-icon>
                <span>{{ group.label }}</span>
                <span class="gs__group-total">{{ group.total }}</span>
              </li>
              <li
                v-for="item in group.items"
                :key="item.id"
                role="option"
                class="gs__item"
                :class="{ 'gs__item--active': flatIndexOf(item.id) === activeIndex }"
                @mouseenter="activateItem(item.id)"
                @click="openItem(flatItems[flatIndexOf(item.id)])"
              >
                <el-icon class="gs__item-icon">
                  <component :is="groupIcon(group.key)" />
                </el-icon>
                <span class="gs__item-main">
                  <span class="gs__item-title">
                    <template v-for="(part, index) in highlightText(item.title)" :key="index">
                      <mark v-if="part.hit">{{ part.text }}</mark>
                      <template v-else>{{ part.text }}</template>
                    </template>
                  </span>
                  <span class="gs__item-subtitle">{{ item.subtitle }}</span>
                </span>
                <span v-if="item.meta" class="gs__item-meta">{{ item.meta }}</span>
              </li>
            </template>

            <template v-if="navMatches.length">
              <li class="gs__group-head">
                <el-icon><Menu /></el-icon>
                <span>功能导航</span>
                <span class="gs__group-total">{{ navMatches.length }}</span>
              </li>
              <li
                v-for="item in navMatches"
                :key="item.path"
                role="option"
                class="gs__item"
                :class="{ 'gs__item--active': flatIndexOf(item.path) === activeIndex }"
                @mouseenter="activateItem(item.path)"
                @click="openNav(item)"
              >
                <el-icon class="gs__item-icon"><component :is="item.icon" /></el-icon>
                <span class="gs__item-main">
                  <span class="gs__item-title">{{ item.title }}</span>
                  <span class="gs__item-subtitle">{{ navGroupLabel(item.path) }}</span>
                </span>
              </li>
            </template>
          </ul>
        </template>
      </div>
    </div>
  </el-dialog>
</template>

<style>
/* 弹窗挂在 body 下，使用非 scoped 全局样式，沿用现有 command-dialog 观感 */
.gs-dialog .el-dialog__header {
  padding: 0;
}

.gs-dialog .el-dialog__body {
  padding: 16px 18px 14px;
}

.gs {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.gs__input {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 4px 2px 12px;
  border-bottom: 1px solid var(--hairline);
  color: var(--ink-4);
}

.gs__input-icon {
  font-size: 16px;
  flex-shrink: 0;
}

.gs__input input {
  flex: 1;
  min-width: 0;
  border: 0;
  outline: 0;
  background: transparent;
  font-family: var(--font-sans);
  font-size: 14.5px;
  color: var(--ink);
}

.gs__input input::placeholder {
  color: var(--ink-4);
}

.gs__clear {
  display: grid;
  place-items: center;
  width: 26px;
  height: 26px;
  border: 0;
  border-radius: 8px;
  background: transparent;
  color: var(--ink-4);
  cursor: pointer;
}

.gs__clear:hover {
  background: var(--jade-soft);
  color: var(--jade-strong);
}

.gs__input kbd {
  padding: 1px 6px;
  border: 1px solid var(--hairline);
  border-radius: 6px;
  font-size: 10px;
  color: var(--ink-4);
  background: var(--paper-warm);
}

.gs__body {
  display: flex;
  flex-direction: column;
  gap: 14px;
  max-height: 380px;
  overflow-y: auto;
}

.gs__section {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.gs__section-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  font-size: 11px;
  letter-spacing: 0.12em;
  color: var(--ink-4);
}

.gs__link {
  border: 0;
  background: transparent;
  padding: 2px 6px;
  border-radius: 8px;
  font-size: 11px;
  color: var(--jade);
  cursor: pointer;
}

.gs__link:hover {
  background: var(--jade-soft);
  color: var(--jade-strong);
}

.gs__chips {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.gs__chip {
  padding: 6px 12px;
  border: 1px solid var(--hairline);
  border-radius: 999px;
  background: var(--paper-warm);
  color: var(--ink-2);
  font-size: 12.5px;
  cursor: pointer;
  transition: background-color 0.16s ease, border-color 0.16s ease, color 0.16s ease;
}

.gs__chip:hover {
  border-color: rgba(91, 91, 240, 0.3);
  background: var(--jade-soft);
  color: var(--jade-strong);
}

.gs__nav-list,
.gs__list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.gs__nav-item,
.gs__item {
  display: flex;
  align-items: center;
  gap: 11px;
  min-height: 42px;
  padding: 6px 10px;
  border-radius: 10px;
  cursor: pointer;
  color: var(--ink-2);
  font-size: 13.5px;
}

.gs__nav-item:hover,
.gs__item--active {
  background: var(--jade-soft);
  color: var(--jade-strong);
}

.gs__nav-icon,
.gs__item-icon {
  font-size: 16px;
  flex-shrink: 0;
  color: var(--ink-3);
}

.gs__nav-item:hover .gs__nav-icon,
.gs__item--active .gs__item-icon {
  color: var(--jade-strong);
}

.gs__nav-title,
.gs__item-title {
  font-weight: 500;
  color: var(--ink);
}

.gs__nav-item:hover .gs__nav-title,
.gs__item--active .gs__item-title {
  color: var(--jade-strong);
}

.gs__nav-group,
.gs__item-subtitle {
  margin-left: auto;
  font-size: 11.5px;
  color: var(--ink-4);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.gs__item-main {
  display: flex;
  flex-direction: column;
  gap: 2px;
  min-width: 0;
  flex: 1;
}

.gs__item-meta {
  flex-shrink: 0;
  font-size: 11.5px;
  color: var(--ink-3);
  white-space: nowrap;
}

.gs__item-title mark {
  padding: 0 1px;
  border-radius: 4px;
  background: rgba(91, 91, 240, 0.16);
  color: var(--jade-strong);
}

.gs__group-head {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 8px 10px 4px;
  font-size: 11.5px;
  font-weight: 600;
  letter-spacing: 0.08em;
  color: var(--ink-3);
}

.gs__group-total {
  margin-left: auto;
  font-size: 11px;
  font-weight: 500;
  color: var(--ink-4);
}

.gs__status {
  padding: 26px 10px;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 10px;
  text-align: center;
  font-size: 12.5px;
  color: var(--ink-3);
}

.gs__status--error {
  flex-direction: column;
  gap: 10px;
  color: var(--seal);
}

.gs__retry {
  padding: 6px 14px;
  border: 1px solid var(--seal-soft);
  border-radius: 10px;
  background: var(--seal-soft);
  color: var(--seal);
  font-size: 12px;
  cursor: pointer;
}

.gs__retry:hover {
  background: var(--seal);
  color: #ffffff;
}

.gs__hint {
  margin: 0;
  padding: 4px 2px 2px;
  font-size: 11.5px;
  color: var(--ink-4);
}
</style>

<script setup lang="ts">
// 教务公告中心（全角色）：阅读已发布公告，支持关键词 / 分类筛选、分页、详情弹窗与深链同步。
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { Bell, Document, Refresh, Search, Warning } from '@element-plus/icons-vue'
import { announcementApi } from '@/api'
import { AnnouncementCategories, type AnnouncementItem } from '@/types'

const route = useRoute()
const router = useRouter()

const PAGE_SIZE = 8

const loading = ref(false)
const error = ref(false)
const list = ref<AnnouncementItem[]>([])
const total = ref(0)

const query = reactive({
  page: 1,
  keyword: '',
  category: '',
})

/* ---------- 详情弹窗 ---------- */
const detailVisible = ref(false)
const detailLoading = ref(false)
const detailError = ref(false)
const detailItem = ref<AnnouncementItem | null>(null)

const hasFilter = computed(() => Boolean(query.keyword.trim() || query.category))

/* 分类 → 彩色胶囊色调（与现有 pill 语义色保持同一对比度口径） */
const CATEGORY_CLASS: Record<string, string> = {
  教务通知: 'cat-edu',
  选课安排: 'cat-course',
  考试安排: 'cat-exam',
  成绩公告: 'cat-grade',
  系统公告: 'cat-sys',
}

function categoryClass(category?: string): string {
  return CATEGORY_CLASS[category ?? ''] ?? 'cat-sys'
}

/** 目标角色展示：null / 空串表示全体可见 */
function targetRoleText(role?: string | null): string {
  return role || '全体'
}

function formatDateTime(value?: string | null): string {
  if (!value) return '—'
  const d = new Date(value)
  if (Number.isNaN(d.getTime())) return '—'
  const pad = (n: number): string => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}`
}

/* ---------- 列表加载 ---------- */
async function loadData(): Promise<void> {
  loading.value = true
  error.value = false
  try {
    const res = await announcementApi.list({
      page: query.page,
      pageSize: PAGE_SIZE,
      keyword: query.keyword.trim() || undefined,
      category: query.category || undefined,
    })
    list.value = res.items
    total.value = res.total
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
    error.value = true
  } finally {
    loading.value = false
  }
}

function handleSearch(): void {
  query.page = 1
  void loadData()
}

function handleReset(): void {
  query.keyword = ''
  query.category = ''
  query.page = 1
  void loadData()
}

/* ---------- 详情与深链 ---------- */
async function openDetail(id: number): Promise<void> {
  if (!Number.isFinite(id) || id <= 0) return
  if (detailItem.value?.id === id) {
    detailVisible.value = true
    return
  }
  detailVisible.value = true
  detailLoading.value = true
  detailError.value = false
  detailItem.value = null
  try {
    detailItem.value = await announcementApi.detail(id)
    if (route.query.id !== String(id)) {
      await router.replace({ query: { id: String(id) } })
    }
  } catch {
    detailError.value = true
  } finally {
    detailLoading.value = false
  }
}

async function closeDetail(): Promise<void> {
  detailVisible.value = false
  if (route.query.id) {
    await router.replace({ query: {} })
  }
}

/** 弹窗关闭前回调：先清理 URL 上的 id，再执行默认关闭 */
function handleBeforeClose(done: () => void): void {
  void closeDetail().finally(done)
}

/** 详情失败后的重试：仅解析合法数字 id，非法 id 不请求 */
function retryDetail(): void {
  const raw = route.query.id
  const id = typeof raw === 'string' ? Number(raw) : NaN
  if (Number.isFinite(id) && id > 0) void openDetail(id)
}

/** 弹窗关闭后清空本地详情，避免下次打开闪现上一条内容 */
function onDetailClosed(): void {
  detailItem.value = null
  detailError.value = false
}

/** 读取 URL query.id：合法数字才请求；非法 id 忽略，不破坏列表 */
function syncFromRoute(): void {
  const raw = route.query.id
  if (typeof raw === 'string' && raw !== '') {
    const id = Number(raw)
    if (Number.isFinite(id) && id > 0) {
      void openDetail(id)
      return
    }
  }
  if (detailVisible.value) detailVisible.value = false
}

watch(() => route.query.id, () => syncFromRoute())

onMounted(() => {
  void loadData()
  syncFromRoute()
})
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in">
      <div class="page-head__main">
        <span class="eyebrow-line">NOTICE CENTER</span>
        <h1 class="page-head__title">教务公告</h1>
        <p class="page-head__desc">及时了解选课、考试、成绩与教务安排</p>
      </div>
    </header>

    <div class="filter-bar rise-in" style="--rise-delay: 80ms">
      <el-input
        v-model="query.keyword"
        placeholder="搜索公告标题或分类"
        clearable
        :prefix-icon="Search"
        @keyup.enter="handleSearch"
        @clear="handleSearch"
      />
      <el-select v-model="query.category" placeholder="全部分类" clearable>
        <el-option v-for="c in AnnouncementCategories" :key="c" :label="c" :value="c" />
      </el-select>
      <el-button type="primary" :icon="Search" @click="handleSearch">查询</el-button>
      <el-button :icon="Refresh" @click="handleReset">重置</el-button>
      <span class="filter-spacer" />
      <span class="text-soft num" style="font-size: 12px">共 {{ total }} 条</span>
    </div>

    <section class="panel panel--flush rise-in" style="--rise-delay: 140ms">
      <div class="panel__head">
        <div class="panel__titles">
          <h2 class="panel__title">公告列表</h2>
          <p class="panel__sub">置顶公告优先展示，点击卡片查看正文</p>
        </div>
      </div>

      <div v-loading="loading && list.length > 0" class="panel__body notice-body">
        <el-skeleton v-if="loading && list.length === 0" :rows="4" animated />

        <template v-else-if="list.length > 0">
          <div class="notice-list stagger">
            <article
              v-for="item in list"
              :key="item.id"
              class="notice-card"
              :class="{ 'is-pinned': item.pinned }"
              role="button"
              tabindex="0"
              @click="openDetail(item.id)"
              @keydown.enter="openDetail(item.id)"
            >
              <div class="notice-card__top">
                <span v-if="item.pinned" class="pill pill--warn">
                  <span class="pill__dot" />置顶
                </span>
                <span class="pill" :class="categoryClass(item.category)">{{ item.category }}</span>
              </div>
              <h3 class="notice-card__title">{{ item.title }}</h3>
              <p class="notice-card__summary">{{ item.summary }}</p>
              <div class="notice-card__meta">
                <span class="meta-item">
                  <el-icon><Bell /></el-icon>
                  {{ item.publisherName }}
                </span>
                <span class="meta-item num">{{ formatDateTime(item.publishedAt) }}</span>
                <span class="meta-item">面向：{{ targetRoleText(item.targetRole) }}</span>
              </div>
            </article>
          </div>
        </template>

        <div v-else-if="error" class="empty-block">
          <div class="empty-block__icon"><el-icon><Warning /></el-icon></div>
          <div class="empty-block__title">公告加载失败</div>
          <p class="empty-block__desc">请检查网络后重试；若持续失败，请联系教务管理员。</p>
          <el-button text type="primary" @click="loadData">重新加载</el-button>
        </div>

        <div v-else class="empty-block">
          <div class="empty-block__icon"><el-icon><Document /></el-icon></div>
          <div class="empty-block__title">
            {{ hasFilter ? '未找到匹配公告' : '暂无公告' }}
          </div>
          <p class="empty-block__desc">
            {{
              hasFilter
                ? '换个关键词或分类再试，或清空当前搜索条件。'
                : '新的教务公告发布后会在这里展示。'
            }}
          </p>
          <el-button v-if="hasFilter" link type="primary" @click="handleReset">清空搜索条件</el-button>
        </div>
      </div>

      <div v-if="!error && total > PAGE_SIZE" class="pagination-bar">
        <el-pagination
          v-model:current-page="query.page"
          background
          layout="total, prev, pager, next"
          :total="total"
          :page-size="PAGE_SIZE"
          @current-change="loadData"
        />
      </div>
    </section>

    <el-dialog
      v-model="detailVisible"
      :title="detailItem?.title ?? '公告详情'"
      width="620px"
      destroy-on-close
      :before-close="handleBeforeClose"
      @closed="onDetailClosed"
    >
      <div v-loading="detailLoading" class="detail-body">
        <template v-if="detailItem">
          <div class="detail-head">
            <span class="pill" :class="categoryClass(detailItem.category)">{{ detailItem.category }}</span>
            <span v-if="detailItem.pinned" class="pill pill--warn">
              <span class="pill__dot" />置顶
            </span>
          </div>
          <div class="detail-submeta">
            <span>{{ detailItem.publisherName }}</span>
            <span class="num">{{ formatDateTime(detailItem.publishedAt) }}</span>
            <span>面向：{{ targetRoleText(detailItem.targetRole) }}</span>
          </div>
          <div class="detail-content">{{ detailItem.content }}</div>
        </template>

        <div v-else-if="detailError" class="empty-block">
          <div class="empty-block__icon"><el-icon><Warning /></el-icon></div>
          <div class="empty-block__title">公告详情加载失败</div>
          <p class="empty-block__desc">该公告可能已撤回或不存在，请返回列表查看。</p>
          <el-button text type="primary" :loading="detailLoading" @click="retryDetail">
            重试
          </el-button>
        </div>
      </div>
    </el-dialog>
  </div>
</template>

<style scoped>
.notice-body {
  min-height: 220px;
}

.notice-list {
  display: grid;
  gap: 14px;
}

.notice-card {
  position: relative;
  overflow: hidden;
  padding: 18px 20px 16px;
  background: var(--glass-bg);
  -webkit-backdrop-filter: var(--glass-blur);
  backdrop-filter: var(--glass-blur);
  border: 1px solid var(--glass-border);
  border-radius: var(--radius-m);
  box-shadow: var(--shadow-1), inset 0 1px 0 rgba(255, 255, 255, 0.9);
  cursor: pointer;
  transition: box-shadow 0.18s ease, transform 0.18s var(--ease-out), border-color 0.18s ease;
}

.notice-card::before {
  content: '';
  position: absolute;
  top: 0;
  bottom: 0;
  left: 0;
  width: 3px;
  background: transparent;
}

.notice-card.is-pinned {
  background: linear-gradient(158deg, rgba(253, 242, 223, 0.72) 0%, rgba(255, 255, 255, 0.66) 100%);
}

.notice-card.is-pinned::before {
  background: var(--grad-amber);
}

@media (hover: hover) {
  .notice-card:hover {
    transform: translateY(-2px);
    box-shadow: var(--shadow-2), inset 0 1px 0 rgba(255, 255, 255, 0.9);
  }
}

.notice-card:focus-visible {
  outline: 2px solid var(--jade);
  outline-offset: 2px;
}

.notice-card__top {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
  margin-bottom: 10px;
}

.notice-card__title {
  font-family: var(--font-serif);
  font-size: 16.5px;
  font-weight: 800;
  line-height: 1.35;
  color: var(--ink);
  margin-bottom: 6px;
  transition: color 0.16s ease;
}

@media (hover: hover) {
  .notice-card:hover .notice-card__title {
    color: var(--jade-strong);
  }
}

.notice-card__summary {
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
  font-size: 13px;
  line-height: 1.7;
  color: var(--ink-3);
  margin-bottom: 12px;
}

.notice-card__meta {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 16px;
  font-size: 12px;
  color: var(--ink-3);
}

.meta-item {
  display: inline-flex;
  align-items: center;
  gap: 5px;
}

/* 分类彩色胶囊 */
.cat-edu {
  color: #2682a5;
  background: #e7f4fa;
  border-color: #c8e5f1;
}

.cat-course {
  color: #0e8565;
  background: #e4f6f0;
  border-color: #c4e9dd;
}

.cat-exam {
  color: #b5710e;
  background: #fdf2df;
  border-color: #f3ddb2;
}

.cat-grade {
  color: #c73a3f;
  background: #ffecec;
  border-color: #f6cfd0;
}

.cat-sys {
  color: #5b5bf0;
  background: #ededff;
  border-color: #d8d6ff;
}

.detail-body {
  min-height: 180px;
}

.detail-head {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
}

.detail-submeta {
  display: flex;
  flex-wrap: wrap;
  gap: 16px;
  margin: 12px 0 16px;
  padding-bottom: 14px;
  border-bottom: 1px solid var(--hairline);
  font-size: 12.5px;
  color: var(--ink-3);
}

.detail-content {
  max-height: 38vh;
  overflow-y: auto;
  font-size: 14px;
  line-height: 1.85;
  color: var(--ink-2);
  white-space: pre-wrap;
  word-break: break-word;
}
</style>

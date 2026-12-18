<script setup lang="ts">
// 操作日志（管理员）：登录、成绩保存、选课、公告发布等关键操作全程留痕，支持关键词、结果与时间范围筛选。
import { computed, onMounted, ref } from 'vue'
import {
  CircleCheck,
  Clock,
  Document,
  List,
  Lock,
  Refresh,
  Search,
  Timer,
  User,
  View,
} from '@element-plus/icons-vue'
import { auditApi } from '@/api'
import type { AuditLogItem } from '@/types'

const loading = ref(false)
const loadError = ref(false)
const list = ref<AuditLogItem[]>([])
const total = ref(0)

const page = ref(1)
const pageSize = ref(20)

const keyword = ref('')
const successFilter = ref<'' | 'true' | 'false'>('')
const dateRange = ref<[string, string] | null>(null)

/** 详情弹窗当前日志与可见性 */
const current = ref<AuditLogItem | null>(null)
const detailVisible = ref(false)

/** 归一化时间：容错毫秒后缀 / 空格分隔，统一截取 YYYY-MM-DDTHH:mm:ss */
function normalizeIso(value?: string | null): string | null {
  if (!value) return null
  const normalized = value.trim().replace(' ', 'T')
  const match = normalized.match(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}/)
  return match ? match[0] : null
}

/** 展示用时间：YYYY-MM-DD HH:mm:ss，空值显示 — */
function formatDateTime(value?: string | null): string {
  const iso = normalizeIso(value)
  return iso ? iso.replace('T', ' ') : '—'
}

const METHOD_TAG: Record<string, 'primary' | 'success' | 'warning' | 'danger' | 'info'> = {
  GET: 'info',
  POST: 'success',
  PUT: 'warning',
  DELETE: 'danger',
  PATCH: 'primary',
}

function methodTag(method: string): 'primary' | 'success' | 'warning' | 'danger' | 'info' {
  return METHOD_TAG[method] ?? 'info'
}

/** 是否存在筛选条件（用于空状态区分「暂无日志」与「未找到匹配记录」） */
const hasFilter = computed(() => {
  return Boolean(keyword.value.trim()) || successFilter.value !== '' || Boolean(dateRange.value?.length)
})

async function loadData(): Promise<void> {
  loading.value = true
  loadError.value = false
  try {
    const res = await auditApi.list({
      page: page.value,
      pageSize: pageSize.value,
      keyword: keyword.value.trim() || undefined,
      success:
        successFilter.value === 'true' ? true : successFilter.value === 'false' ? false : undefined,
      from: dateRange.value?.[0] || undefined,
      to: dateRange.value?.[1] || undefined,
    })
    list.value = res.items
    total.value = res.total
  } catch {
    // http 拦截器已弹错，这里仅保留错误态供重试
    loadError.value = true
  } finally {
    loading.value = false
  }
}

/** 查询：回到第一页再拉取 */
function handleSearch(): void {
  page.value = 1
  loadData()
}

/** 重置全部筛选条件并重新查询 */
function handleReset(): void {
  keyword.value = ''
  successFilter.value = ''
  dateRange.value = null
  page.value = 1
  loadData()
}

function openDetail(row: AuditLogItem): void {
  current.value = row
  detailVisible.value = true
}

function closeDetail(): void {
  detailVisible.value = false
  current.value = null
}

function formatDuration(ms?: number | null): string {
  if (ms === null || ms === undefined || !Number.isFinite(Number(ms))) return '—'
  return `${Number(ms)} ms`
}

onMounted(loadData)
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in">
      <div class="page-head__main">
        <span class="eyebrow-line">AUDIT TRAIL</span>
        <h1 class="page-head__title">操作日志</h1>
        <p class="page-head__desc">登录、成绩保存、选课、公告发布等关键操作全程留痕，可按操作人、结果与时间范围追溯。</p>
      </div>
      <div class="page-head__actions">
        <el-button :icon="Refresh" :loading="loading" @click="loadData">刷新</el-button>
      </div>
    </header>

    <div class="filter-bar rise-in" style="--rise-delay: 100ms">
      <el-input
        v-model="keyword"
        placeholder="操作人 / 操作 / 路径 / 详情"
        clearable
        :prefix-icon="Search"
        @keyup.enter="handleSearch"
        @clear="handleSearch"
      />
      <el-select v-model="successFilter" placeholder="结果" clearable>
        <el-option label="全部" value="" />
        <el-option label="成功" value="true" />
        <el-option label="失败" value="false" />
      </el-select>
      <el-date-picker
        v-model="dateRange"
        type="datetimerange"
        value-format="YYYY-MM-DDTHH:mm:ss"
        start-placeholder="开始时间"
        end-placeholder="结束时间"
        range-separator="至"
        :default-time="[new Date(2026, 0, 1, 0, 0, 0), new Date(2026, 0, 1, 23, 59, 59)]"
        class="range-picker"
      />
      <el-button type="primary" :icon="Search" @click="handleSearch">查询</el-button>
      <el-button :icon="Refresh" @click="handleReset">重置</el-button>
      <span class="filter-spacer" />
      <span class="text-soft num filter-count">共 {{ total }} 条记录</span>
    </div>

    <section class="panel panel--flush rise-in" style="--rise-delay: 160ms">
      <div class="panel__head">
        <div class="panel__titles">
          <h2 class="panel__title">日志列表</h2>
          <p class="panel__sub">按操作时间倒序排列，点击「详情」查看完整请求信息</p>
        </div>
      </div>

      <div v-if="loadError && list.length === 0" class="empty-block">
        <span class="empty-block__icon"><el-icon><Document /></el-icon></span>
        <p class="empty-block__title">操作日志加载失败</p>
        <p class="empty-block__desc">请检查网络后重试；若持续失败，请联系系统管理员。</p>
        <el-button text type="primary" :icon="Refresh" @click="loadData">重新加载</el-button>
      </div>

      <template v-else>
        <el-table v-loading="loading" :data="list" class="audit-table">
          <el-table-column label="时间" width="156" prop="createdAt">
            <template #default="{ row }">
              <span class="num cell-time">{{ formatDateTime(row.createdAt) }}</span>
            </template>
          </el-table-column>

          <el-table-column label="操作人" min-width="130">
            <template #default="{ row }">
              <div class="user-cell">
                <span class="user-cell__name">{{ row.name || '匿名用户' }}</span>
                <span v-if="row.loginName" class="user-cell__login num">{{ row.loginName }}</span>
              </div>
            </template>
          </el-table-column>

          <el-table-column label="角色" width="118" align="center">
            <template #default="{ row }">
              <span v-if="row.roleName" class="pill pill--neutral">{{ row.roleName }}</span>
              <span v-else class="text-soft">—</span>
            </template>
          </el-table-column>

          <el-table-column label="操作" min-width="120">
            <template #default="{ row }">
              <span class="action-name">{{ row.action || '—' }}</span>
            </template>
          </el-table-column>

          <el-table-column label="请求" min-width="180">
            <template #default="{ row }">
              <div class="req-cell">
                <el-tag size="small" :type="methodTag(row.method)" class="method-tag">
                  {{ row.method || '—' }}
                </el-tag>
                <span class="req-path" :title="row.path">{{ row.path || '—' }}</span>
              </div>
            </template>
          </el-table-column>

          <el-table-column label="结果" width="132" align="center">
            <template #default="{ row }">
              <span class="pill" :class="row.success ? 'pill--success' : 'pill--danger'">
                <span class="pill__dot" />{{ row.success ? '成功' : '失败' }}
              </span>
              <span class="status-code num">{{ row.statusCode }}</span>
            </template>
          </el-table-column>

          <el-table-column label="耗时" width="84" align="right">
            <template #default="{ row }">
              <span class="num cell-duration">{{ formatDuration(row.durationMs) }}</span>
            </template>
          </el-table-column>

          <el-table-column label="操作" width="90" align="right">
            <template #default="{ row }">
              <el-button link type="primary" :icon="View" @click="openDetail(row)">详情</el-button>
            </template>
          </el-table-column>

          <template #empty>
            <div class="empty-block">
              <span class="empty-block__icon"><el-icon><List /></el-icon></span>
              <p class="empty-block__title">
                {{ hasFilter ? '未找到匹配记录' : '暂无操作日志' }}
              </p>
              <p class="empty-block__desc">
                {{
                  hasFilter
                    ? '调整关键词、结果或时间范围后重新查询。'
                    : '登录与关键业务操作产生记录后，会在这里集中展示。'
                }}
              </p>
            </div>
          </template>
        </el-table>

        <div class="pagination-bar">
          <el-pagination
            v-model:current-page="page"
            v-model:page-size="pageSize"
            background
            :total="total"
            :page-sizes="[20, 50, 100]"
            layout="total, sizes, prev, pager, next"
            @current-change="loadData"
            @size-change="handleSearch"
          />
        </div>
      </template>
    </section>

    <el-dialog
      v-model="detailVisible"
      title="操作详情"
      width="560px"
      destroy-on-close
      :close-on-click-modal="false"
      @closed="closeDetail"
    >
      <div v-if="current" class="detail-body">
        <div class="detail-row">
          <span class="detail-label"><el-icon><Clock /></el-icon>时间</span>
          <span class="detail-value num">{{ formatDateTime(current.createdAt) }}</span>
        </div>

        <div class="detail-row">
          <span class="detail-label"><el-icon><User /></el-icon>操作人</span>
          <span class="detail-value">
            {{ current.name || '匿名用户' }}
            <span v-if="current.loginName" class="detail-sub num">（{{ current.loginName }}）</span>
          </span>
        </div>

        <div class="detail-row">
          <span class="detail-label"><el-icon><Lock /></el-icon>角色 / 编号</span>
          <span class="detail-value">
            {{ current.roleName || '—' }}
            <span class="detail-sub num">· 用户编号 {{ current.userId ?? '—' }}</span>
          </span>
        </div>

        <div class="detail-row">
          <span class="detail-label"><el-icon><Document /></el-icon>动作</span>
          <span class="detail-value">{{ current.action || '—' }}</span>
        </div>

        <div class="detail-row">
          <span class="detail-label"><el-icon><List /></el-icon>请求</span>
          <span class="detail-value req-detail">
            <el-tag size="small" :type="methodTag(current.method)" class="method-tag">
              {{ current.method || '—' }}
            </el-tag>
            <span class="num">{{ current.path || '—' }}</span>
          </span>
        </div>

        <div class="detail-row">
          <span class="detail-label"><el-icon><CircleCheck /></el-icon>结果</span>
          <span class="detail-value">
            <span class="pill" :class="current.success ? 'pill--success' : 'pill--danger'">
              <span class="pill__dot" />{{ current.success ? '成功' : '失败' }}
            </span>
            <span class="detail-sub num">状态码 {{ current.statusCode }}</span>
          </span>
        </div>

        <div class="detail-row">
          <span class="detail-label"><el-icon><Timer /></el-icon>耗时</span>
          <span class="detail-value num">{{ formatDuration(current.durationMs) }}</span>
        </div>

        <div class="detail-row">
          <span class="detail-label"><el-icon><Lock /></el-icon>IP 地址</span>
          <span class="detail-value num">{{ current.ip || '—' }}</span>
        </div>

        <div class="detail-row detail-row--block">
          <span class="detail-label"><el-icon><Document /></el-icon>补充说明</span>
          <span class="detail-detail">
            {{ current.detail?.trim() || '无补充说明' }}
          </span>
        </div>
      </div>

      <template #footer>
        <el-button @click="detailVisible = false">关闭</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.filter-count {
  font-size: 12px;
}

.range-picker {
  width: 320px;
  max-width: 100%;
}

.audit-table {
  width: 100%;
}

.user-cell {
  display: flex;
  flex-direction: column;
  gap: 2px;
  min-width: 0;
}

.user-cell__name {
  color: var(--ink);
  font-weight: 600;
  line-height: 1.35;
}

.user-cell__login {
  font-size: 11.5px;
  color: var(--ink-4);
}

.action-name {
  color: var(--ink);
  font-weight: 600;
}

.req-cell {
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
}

.method-tag {
  flex-shrink: 0;
  font-weight: 600;
}

.req-path {
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-family: var(--font-sans);
  color: var(--ink-2);
}

.status-code {
  margin-left: 6px;
  font-size: 11.5px;
  color: var(--ink-4);
}

.cell-time,
.cell-duration {
  color: var(--ink-2);
}

/* ---------- 详情弹窗 ---------- */
.detail-body {
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.detail-row {
  display: flex;
  align-items: baseline;
  gap: 12px;
}

.detail-row--block {
  flex-direction: column;
  gap: 6px;
}

.detail-label {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  flex-shrink: 0;
  width: 92px;
  font-size: 12.5px;
  color: var(--ink-3);
}

.detail-value {
  min-width: 0;
  color: var(--ink);
  font-size: 13.5px;
}

.detail-sub {
  margin-left: 6px;
  font-size: 11.5px;
  color: var(--ink-4);
}

.req-detail {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
}

.detail-detail {
  padding: 10px 12px;
  border-radius: var(--radius-s);
  background: var(--paper-warm);
  border: 1px solid var(--hairline);
  white-space: pre-wrap;
  word-break: break-all;
  font-family: var(--font-sans);
  font-size: 12.5px;
  line-height: 1.7;
  color: var(--ink-2);
}

@media (max-width: 760px) {
  .range-picker {
    width: 100%;
  }
}
</style>

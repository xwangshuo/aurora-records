<script setup lang="ts">
// 专业管理：专业目录查询、在册规模与学业指标统计、新增、编辑、删除
import { computed, nextTick, onMounted, reactive, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { ElMessage, ElMessageBox, type FormInstance, type FormRules } from 'element-plus'
import { Files, Medal, Plus, Refresh, Search, Star, Ticket, UserFilled } from '@element-plus/icons-vue'
import { dashboardApi, majorApi } from '@/api'
import { useCountUp } from '@/composables/useCountUp'
import type { DashboardInsights, Major, MajorStats } from '@/types'

const loading = ref(false)
const firstLoading = ref(true)
const list = ref<Major[]>([])
const total = ref(0)

/** 专业全量目录（指标条中的专业总数） */
const allMajors = ref<Major[]>([])
const directoryReady = ref(false)

/** 学业洞察：覆盖全部专业的在册人数、平均分与及格率 */
const insights = ref<DashboardInsights | null>(null)
const statsReady = ref(false)
const statsLoading = ref(false)
const statsError = ref(false)

const query = reactive({
  page: 1,
  pageSize: 10,
  keyword: '',
})

const dialogVisible = ref(false)
const dialogMode = ref<'create' | 'edit'>('create')
const formRef = ref<FormInstance>()
const submitting = ref(false)

const form = reactive({
  majorId: '',
  majorName: '',
})

const rules: FormRules = {
  majorId: [
    { required: true, whitespace: true, message: '请填写专业编号', trigger: 'blur' },
    { pattern: /^\d{4}$/, message: '专业编号为 4 位数字，例如 1001', trigger: 'blur' },
  ],
  majorName: [
    { required: true, whitespace: true, message: '请填写专业名称', trigger: 'blur' },
    { max: 50, message: '专业名称最多 50 个字符', trigger: 'blur' },
  ],
}

/** 专业编号 → 学业统计，避免按名称匹配造成重名/缺失 */
const majorStatsById = computed<Map<string, MajorStats>>(() => {
  const map = new Map<string, MajorStats>()
  for (const item of insights.value?.majorStats ?? []) map.set(item.majorId, item)
  return map
})

const majorCount = computed(() => {
  if (directoryReady.value) return allMajors.value.length
  return insights.value?.majorStats.length ?? 0
})

const majorCountReady = computed(() => directoryReady.value || statsReady.value)

const totalStudents = computed(() =>
  (insights.value?.majorStats ?? []).reduce((sum, item) => sum + item.studentCount, 0),
)

const averageSize = computed(() =>
  majorCount.value > 0 ? totalStudents.value / majorCount.value : 0,
)

const maxStudentCount = computed(() =>
  Math.max(1, ...(insights.value?.majorStats ?? []).map((item) => item.studentCount)),
)

/** 有已出分成绩的专业：接口在无成绩时平均分与及格率均返回 0 */
const gradedMajorStats = computed(() =>
  (insights.value?.majorStats ?? []).filter((item) => hasGradeData(item)),
)

function hasGradeData(stat?: MajorStats): boolean {
  return stat !== undefined && (stat.averageScore > 0 || stat.passRate > 0)
}

const gradedWeight = computed(() =>
  gradedMajorStats.value.reduce((sum, item) => sum + Math.max(1, item.studentCount), 0),
)

/** 全校平均分：按各专业在册人数对专业均分加权（仅计已出分专业） */
const weightedAverageScore = computed(() => {
  if (gradedWeight.value === 0) return 0
  const sum = gradedMajorStats.value.reduce(
    (acc, item) => acc + item.averageScore * Math.max(1, item.studentCount),
    0,
  )
  return sum / gradedWeight.value
})

/** 全校平均及格率：按各专业在册人数对专业及格率加权（仅计已出分专业） */
const weightedPassRate = computed(() => {
  if (gradedWeight.value === 0) return 0
  const sum = gradedMajorStats.value.reduce(
    (acc, item) => acc + item.passRate * Math.max(1, item.studentCount),
    0,
  )
  return sum / gradedWeight.value
})

/* 极光动效 · KPI 数字滚动计数（单位保留在相邻 span） */
const majorCountText = useCountUp(
  () => (majorCountReady.value ? majorCount.value : null),
  { decimals: 0, delay: 120, duration: 1100 },
)
const totalStudentsText = useCountUp(
  () => (statsReady.value ? totalStudents.value : null),
  { decimals: 0, delay: 180, duration: 1100 },
)
const averageSizeText = useCountUp(
  () =>
    statsReady.value && majorCount.value > 0 ? averageSize.value : null,
  { decimals: 1, delay: 240, duration: 1100 },
)
const weightedAvgText = useCountUp(
  () =>
    statsReady.value && gradedMajorStats.value.length > 0
      ? weightedAverageScore.value
      : null,
  { decimals: 1, delay: 300, duration: 1100 },
)
const passRateKpiText = useCountUp(
  () =>
    statsReady.value && gradedMajorStats.value.length > 0
      ? weightedPassRate.value
      : null,
  { decimals: 1, delay: 360, duration: 1100 },
)

const statsNote = computed(() => {
  if (statsLoading.value) return '正在汇总统计'
  if (!statsReady.value) return '统计暂不可用'
  if (gradedMajorStats.value.length === 0) return '暂无已出分专业'
  return '仅计已出分专业'
})

const statsAlertText = computed(() =>
  statsReady.value
    ? '学业统计刷新失败，当前展示上一次的统计结果；专业目录维护不受影响。'
    : '学业统计暂不可用，平均分与及格率显示为 —；专业目录维护不受影响。',
)

function statOf(majorId: string): MajorStats | undefined {
  return majorStatsById.value.get(majorId)
}

function hasGradeDataOf(majorId: string): boolean {
  return hasGradeData(statOf(majorId))
}

/** 某专业的在册人数；统计不可用或未匹配到该专业时按 0 处理 */
function studentCountOf(majorId: string): number {
  return statOf(majorId)?.studentCount ?? 0
}

/** 该专业占全部在册学生的比例（百分比，保留一位小数） */
function shareOf(majorId: string): string {
  if (totalStudents.value === 0) return '0.0'
  return ((studentCountOf(majorId) / totalStudents.value) * 100).toFixed(1)
}

/** 规模条按「人数最多的专业」归一化，仅表达相对大小 */
function barWidthOf(majorId: string): string {
  const width = (studentCountOf(majorId) / maxStudentCount.value) * 100
  return `${Math.min(100, Math.max(0, width))}%`
}

/** 专业均分；无已出分成绩时显示 — 而非 0 */
function averageText(majorId: string): string {
  const stat = statOf(majorId)
  if (stat === undefined || !hasGradeData(stat)) return '—'
  return stat.averageScore.toFixed(1)
}

/** 专业及格率；无已出分成绩时显示 — 而非 0 */
function passRateText(majorId: string): string {
  const stat = statOf(majorId)
  if (stat === undefined || !hasGradeData(stat)) return '—'
  return `${stat.passRate.toFixed(1)}%`
}

function passBarWidth(majorId: string): string {
  const stat = statOf(majorId)
  const value = stat === undefined ? 0 : Math.min(100, Math.max(0, stat.passRate))
  return `${value}%`
}

function passBarTone(majorId: string): string {
  const stat = statOf(majorId)
  if (stat === undefined) return 'score-bar__fill--muted'
  if (stat.passRate < 60) return 'score-bar__fill--danger'
  if (stat.passRate < 85) return 'score-bar__fill--warn'
  return ''
}

const rangeText = computed(() => {
  if (total.value === 0) return '0'
  const start = (query.page - 1) * query.pageSize + 1
  const end = Math.min(query.page * query.pageSize, total.value)
  return `${start}–${end}`
})

/** 查询列表 */
async function loadData(): Promise<void> {
  loading.value = true
  try {
    const res = await majorApi.list({
      page: query.page,
      pageSize: query.pageSize,
      keyword: query.keyword.trim() || undefined,
    })
    list.value = res.items
    total.value = res.total
  } catch {
    // 请求层已提示，保留上一次的数据
  } finally {
    loading.value = false
    firstLoading.value = false
  }
}

/**
 * 加载专业目录与学业洞察。
 * 两个请求各自成败：统计失败时主表仍可正常维护，指标与新增列降级为 —。
 */
async function loadDirectory(): Promise<void> {
  statsLoading.value = true
  statsError.value = false
  try {
    const [majorsResult, insightsResult] = await Promise.allSettled([
      majorApi.all(),
      dashboardApi.insights(),
    ])

    if (majorsResult.status === 'fulfilled') {
      allMajors.value = majorsResult.value
      directoryReady.value = true
    } else {
      directoryReady.value = false
    }

    if (insightsResult.status === 'fulfilled') {
      insights.value = insightsResult.value
      statsReady.value = true
    } else {
      statsError.value = true
      // 刷新失败时保留上一次统计，首次失败则显示 — 并给出提示
      statsReady.value = insights.value !== null
    }
  } finally {
    statsLoading.value = false
  }
}

async function refreshAll(): Promise<void> {
  await Promise.all([loadData(), loadDirectory()])
}

function handleSearch(): void {
  query.page = 1
  loadData()
}

function handleReset(): void {
  query.keyword = ''
  query.page = 1
  loadData()
}

function openCreate(): void {
  dialogMode.value = 'create'
  form.majorId = ''
  form.majorName = ''
  dialogVisible.value = true
  nextTick(() => formRef.value?.clearValidate())
}

function openEdit(row: Major): void {
  dialogMode.value = 'edit'
  form.majorId = row.majorId
  form.majorName = row.majorName
  dialogVisible.value = true
  nextTick(() => formRef.value?.clearValidate())
}

/** 提交表单；失败时保留弹窗内容 */
async function handleSubmit(): Promise<void> {
  if (!formRef.value) return
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) return

  submitting.value = true
  try {
    if (dialogMode.value === 'create') {
      await majorApi.create({
        majorId: form.majorId.trim(),
        majorName: form.majorName.trim(),
      })
      ElMessage.success('专业已创建')
    } else {
      await majorApi.update(form.majorId, { majorName: form.majorName.trim() })
      ElMessage.success('专业信息已更新')
    }
    dialogVisible.value = false
    await refreshAll()
  } catch {
    // 请求层已提示，弹窗保持打开
  } finally {
    submitting.value = false
  }
}

/** 删除专业：二次确认，说明对培养计划的连带影响 */
async function handleDelete(row: Major): Promise<void> {
  const confirmed = await ElMessageBox.confirm(
    `删除专业「${row.majorName}（${row.majorId}）」后，该专业下的培养计划课程会一并移除。已关联的学生需先调整专业。`,
    '删除专业',
    {
      type: 'warning',
      confirmButtonText: '确认删除',
      cancelButtonText: '取消',
      distinguishCancelAndClose: true,
    },
  ).catch(() => false)
  if (!confirmed) return

  try {
    await majorApi.remove(row.majorId)
    ElMessage.success('专业已删除')
    if (list.value.length === 1 && query.page > 1) query.page -= 1
    await refreshAll()
  } catch {
    // 请求层已提示
  }
}

/** 全局搜索深链：路由 query.keyword 作为搜索关键词过滤专业列表 */
const route = useRoute()

/** 安全读取路由 query：兼容 string | string[] | 空值 */
function extractQuery(source: unknown): string {
  if (Array.isArray(source)) return typeof source[0] === 'string' ? source[0] : ''
  return typeof source === 'string' ? source : ''
}

function applyMajorLink(): void {
  const keyword = extractQuery(route.query.keyword)
  if (keyword && keyword !== query.keyword) {
    query.keyword = keyword
    query.page = 1
    loadData()
  }
}

watch(() => route.query.keyword, () => applyMajorLink())

onMounted(() => {
  loadData()
  loadDirectory()
  applyMajorLink()
})
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in" style="--rise-delay: 40ms">
      <div class="page-head__main">
        <span class="eyebrow-line">学籍档案 · 专业</span>
        <h1 class="page-head__title">专业目录</h1>
        <p class="page-head__desc">
          维护学院开设专业的编号与名称，并按学业洞察汇总各专业的在册规模、平均分与及格率。
        </p>
      </div>
      <div class="page-head__actions">
        <el-button type="primary" :icon="Plus" @click="openCreate">新建专业</el-button>
      </div>
    </header>

    <section class="metric-strip rise-in stagger" style="--cols: 5">
      <div class="metric metric--rich hover-lift">
        <span class="metric__icon is-violet"><el-icon><Files /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">专业总数</span></div>
          <div class="metric__value num">
            {{ majorCountText
            }}<span v-if="majorCountReady" class="metric__unit">个</span>
          </div>
          <div class="metric__note">归属与培养计划</div>
        </div>
      </div>
      <div class="metric metric--rich hover-lift">
        <span class="metric__icon is-cyan"><el-icon><UserFilled /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">在册学生</span></div>
          <div class="metric__value num">
            {{ totalStudentsText
            }}<span v-if="statsReady" class="metric__unit">人</span>
          </div>
          <div class="metric__note">按专业归属汇总</div>
        </div>
      </div>
      <div class="metric metric--rich hover-lift">
        <span class="metric__icon is-amber"><el-icon><Ticket /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">平均规模</span></div>
          <div class="metric__value num">
            {{ averageSizeText
            }}<span v-if="statsReady && majorCount > 0" class="metric__unit">人/专业</span>
          </div>
          <div class="metric__note">各专业人数均值</div>
        </div>
      </div>
      <div class="metric metric--rich hover-lift">
        <span class="metric__icon is-mint"><el-icon><Medal /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">全校平均分</span></div>
          <div class="metric__value num">
            {{ weightedAvgText
            }}<span v-if="statsReady && gradedMajorStats.length > 0" class="metric__unit">分</span>
          </div>
          <div class="metric__note">{{ statsNote }}</div>
        </div>
      </div>
      <div class="metric metric--rich hover-lift">
        <span class="metric__icon is-pink"><el-icon><Star /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">平均及格率</span></div>
          <div class="metric__value num">
            {{ passRateKpiText
            }}<span v-if="statsReady && gradedMajorStats.length > 0" class="metric__unit">%</span>
          </div>
          <div class="metric__note">按在册人数加权</div>
        </div>
      </div>
    </section>

    <el-alert
      v-if="statsError && !statsLoading"
      class="stats-alert"
      type="warning"
      :title="statsReady ? '学业统计刷新失败' : '学业统计暂不可用'"
      :closable="false"
      show-icon
    >
      <template #default>
        <div class="stats-alert__body">
          <span>{{ statsAlertText }}</span>
          <el-button link type="primary" :loading="statsLoading" @click="loadDirectory">
            重新加载统计
          </el-button>
        </div>
      </template>
    </el-alert>

    <div class="filter-bar rise-in" style="--rise-delay: 110ms">
      <div class="filter-field filter-field--grow">
        <span class="filter-field__label">关键词</span>
        <el-input
          v-model="query.keyword"
          placeholder="搜索专业编号或名称"
          clearable
          :prefix-icon="Search"
          @keyup.enter="handleSearch"
          @clear="handleSearch"
        />
      </div>
      <div class="filter-bar__actions">
        <el-button type="primary" :icon="Search" @click="handleSearch">搜索</el-button>
        <el-button :icon="Refresh" @click="handleReset">重置</el-button>
      </div>
      <span class="filter-spacer" />
      <span class="text-soft num filter-count">共 {{ total }} 条</span>
    </div>

    <section class="panel panel--flush rise-in" style="--rise-delay: 160ms">
      <div class="panel__head">
        <div class="panel__titles">
          <h2 class="panel__title">专业档案</h2>
          <p class="panel__sub">
            按专业编号升序 · 规模与学业指标来自学业洞察，仅统计已出分学生
          </p>
        </div>
        <div class="panel__actions">
          <span class="text-soft panel-note">编号一经建立即与学籍记录绑定</span>
        </div>
      </div>

      <div v-if="firstLoading" class="skeleton-wrap">
        <el-skeleton :rows="4" animated />
      </div>

      <div v-else-if="list.length === 0" class="empty-block">
        <span class="empty-block__icon">
          <el-icon><Files /></el-icon>
        </span>
        <p class="empty-block__title">
          {{ query.keyword ? '没有匹配的专业' : '专业目录还是空的' }}
        </p>
        <p class="empty-block__desc">
          {{
            query.keyword
              ? '换个专业编号或名称再试，或清空当前搜索条件。'
              : '新建第一个专业后，这里会记录编号、名称与在册规模。'
          }}
        </p>
        <el-button v-if="query.keyword" link type="primary" @click="handleReset">
          清空搜索条件
        </el-button>
        <el-button v-else link type="primary" :icon="Plus" @click="openCreate">
          新建专业
        </el-button>
      </div>

      <template v-else>
        <el-table v-loading="loading" :data="list" row-key="majorId" class="major-table" style="width: 100%">
          <el-table-column label="专业编号" width="150">
            <template #default="{ row }">
              <span class="num cell-code">{{ row.majorId }}</span>
            </template>
          </el-table-column>
          <el-table-column label="专业名称" min-width="220">
            <template #default="{ row }">
              <div class="major-cell">
                <span class="major-cell__chip" aria-hidden="true">
                  <el-icon><Files /></el-icon>
                </span>
                <span class="major-cell__name">{{ row.majorName }}</span>
              </div>
            </template>
          </el-table-column>
          <el-table-column label="在册规模" min-width="240">
            <template #default="{ row }">
              <div v-if="statsReady" class="scale-cell">
                <div class="scale-cell__top">
                  <span class="num scale-cell__value">{{ studentCountOf(row.majorId) }}</span>
                  <span class="scale-cell__unit">人</span>
                  <span class="num scale-cell__share">占 {{ shareOf(row.majorId) }}%</span>
                </div>
                <div class="score-bar" aria-hidden="true">
                  <div
                    class="score-bar__fill bar-grow"
                    :class="{ 'score-bar__fill--muted': studentCountOf(row.majorId) === 0 }"
                    :style="{ width: barWidthOf(row.majorId) }"
                  />
                </div>
              </div>
              <span v-else class="text-soft">—</span>
            </template>
          </el-table-column>
          <el-table-column label="平均分" width="112" align="right" header-align="right">
            <template #default="{ row }">
              <div class="avg-cell">
                <span class="num avg-cell__value">{{ averageText(row.majorId) }}</span>
                <span v-if="hasGradeDataOf(row.majorId)" class="cell-unit">分</span>
              </div>
            </template>
          </el-table-column>
          <el-table-column label="及格率" min-width="190">
            <template #default="{ row }">
              <div v-if="hasGradeDataOf(row.majorId)" class="pass-cell">
                <div class="pass-cell__top">
                  <span class="num pass-cell__value">{{ passRateText(row.majorId) }}</span>
                  <span class="pass-cell__note">已出分成绩 ≥60 分占比</span>
                </div>
                <div
                  class="score-bar score-bar--thin"
                  role="img"
                  :aria-label="`及格率 ${passRateText(row.majorId)}`"
                >
                  <div
                    class="score-bar__fill bar-grow"
                    :class="passBarTone(row.majorId)"
                    :style="{ width: passBarWidth(row.majorId) }"
                  />
                </div>
              </div>
              <span v-else class="text-soft">—</span>
            </template>
          </el-table-column>
          <el-table-column label="操作" width="150" align="right" header-align="right" fixed="right">
            <template #default="{ row }">
              <div class="row-actions">
                <el-button link type="primary" @click="openEdit(row)">编辑</el-button>
                <el-button link type="danger" @click="handleDelete(row)">删除</el-button>
              </div>
            </template>
          </el-table-column>
        </el-table>

        <div class="pagination-bar">
          <span class="text-soft num pagination-hint">
            显示第 {{ rangeText }} 条，共 {{ total }} 条
          </span>
          <el-pagination
            v-model:current-page="query.page"
            v-model:page-size="query.pageSize"
            background
            :total="total"
            :page-sizes="[10, 20, 50]"
            :pager-count="5"
            layout="prev, pager, next, sizes"
            @current-change="loadData"
            @size-change="handleSearch"
          />
        </div>
      </template>
    </section>

    <el-dialog
      v-model="dialogVisible"
      :title="dialogMode === 'create' ? '新建专业' : '编辑专业'"
      width="520px"
      destroy-on-close
      :close-on-click-modal="false"
    >
      <p class="dialog-lead">
        {{
          dialogMode === 'create'
            ? '专业编号用于学生归属与培养计划，创建后不可修改。'
            : '专业编号与历史学籍记录绑定，本次仅可修改专业名称。'
        }}
      </p>
      <el-form
        ref="formRef"
        :model="form"
        :rules="rules"
        label-position="top"
        @submit.prevent="handleSubmit"
      >
        <el-form-item label="专业编号" prop="majorId">
          <el-input
            v-model="form.majorId"
            class="num"
            :disabled="dialogMode === 'edit'"
            placeholder="4 位数字，如 1001"
            maxlength="4"
          />
          <span class="form-hint">与学号、培养计划关联，创建后不可修改。</span>
        </el-form-item>
        <el-form-item label="专业名称" prop="majorName">
          <el-input
            v-model="form.majorName"
            placeholder="如 信息管理与信息系统"
            maxlength="50"
          />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible = false">取消</el-button>
        <el-button type="primary" :loading="submitting" @click="handleSubmit">
          {{ dialogMode === 'create' ? '创建专业' : '保存修改' }}
        </el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
/* ---------- 筛选栏 ---------- */
.filter-count {
  font-size: 12px;
}

.filter-field {
  display: flex;
  flex-direction: column;
  gap: 5px;
  min-width: 150px;
}

.filter-field--grow {
  flex: 1 1 260px;
}

.filter-field__label {
  padding-left: 2px;
  font-size: 11px;
  letter-spacing: 0.04em;
  color: var(--ink-3);
}

.filter-field :deep(.el-input) {
  width: 100%;
}

.filter-bar__actions {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-left: 4px;
}

/* ---------- 富指标卡（五列收紧，避免数值折行 / note 被裁切） ---------- */
.metric--rich {
  gap: 12px;
  padding: 16px 16px;
}

.metric--rich .metric__icon {
  width: 44px;
  height: 44px;
  border-radius: 14px;
  font-size: 20px;
}

.metric--rich .metric__value {
  font-size: 28px;
  white-space: nowrap;
}

.metric__note {
  overflow: visible;
  white-space: normal;
  line-height: 1.5;
}

.panel-note {
  font-size: 12px;
}

.stats-alert {
  margin-bottom: 16px;
}

.stats-alert__body {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  font-size: 12.5px;
  line-height: 1.6;
}

.pagination-hint {
  margin-right: auto;
  font-size: 12px;
}

.skeleton-wrap {
  padding: 22px;
}

/* ---------- 极光动效：图标 / 行入场 / 生长条 / 目录徽标 ---------- */
.metric--rich .metric__icon {
  transition: transform 200ms var(--ease-out);
}

@media (hover: hover) {
  .metric--rich:hover .metric__icon {
    transform: scale(1.08);
  }
}

@keyframes aurora-row-enter {
  from {
    opacity: 0;
    transform: translateY(8px);
  }
  to {
    opacity: 1;
    transform: translateY(0);
  }
}

.major-table :deep(.el-table__row) {
  animation: aurora-row-enter 0.36s var(--ease-out) both;
}

.major-table :deep(.el-table__row:nth-child(1)) {
  animation-delay: 0ms;
}

.major-table :deep(.el-table__row:nth-child(2)) {
  animation-delay: 30ms;
}

.major-table :deep(.el-table__row:nth-child(3)) {
  animation-delay: 60ms;
}

.major-table :deep(.el-table__row:nth-child(4)) {
  animation-delay: 90ms;
}

.major-table :deep(.el-table__row:nth-child(5)) {
  animation-delay: 120ms;
}

.major-table :deep(.el-table__row:nth-child(6)) {
  animation-delay: 150ms;
}

.major-table :deep(.el-table__row:nth-child(7)) {
  animation-delay: 180ms;
}

.major-table :deep(.el-table__row:nth-child(8)) {
  animation-delay: 210ms;
}

.major-table :deep(.el-table__row:nth-child(9)) {
  animation-delay: 240ms;
}

.major-table :deep(.el-table__row:nth-child(10)) {
  animation-delay: 270ms;
}

.major-cell__chip {
  transition: transform 200ms var(--ease-out), box-shadow 200ms var(--ease-out);
}

@media (hover: hover) {
  .major-cell:hover .major-cell__chip {
    transform: scale(1.08);
  }
}

@keyframes aurora-bar-grow {
  from {
    transform: scaleX(0);
  }
  to {
    transform: scaleX(1);
  }
}

.bar-grow {
  transform-origin: left center;
  animation: aurora-bar-grow 0.6s var(--ease-out) both;
}

/* ---------- 专业表格 ---------- */
.major-table :deep(td.el-table__cell) {
  padding: 13px 0;
}

.cell-code {
  letter-spacing: 0.06em;
  color: var(--ink-2);
}

.major-cell {
  display: flex;
  align-items: center;
  gap: 11px;
  min-width: 0;
}

.major-cell__chip {
  flex: none;
  display: grid;
  place-items: center;
  width: 36px;
  height: 36px;
  border-radius: 12px;
  color: #ffffff;
  font-size: 17px;
  background: var(--grad-violet);
  box-shadow: 0 10px 18px -10px rgba(139, 92, 246, 0.7),
    inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.major-cell__name {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-weight: 600;
  color: var(--ink);
}

.cell-unit {
  margin-left: 3px;
  font-size: 11.5px;
  color: var(--ink-4);
}

.scale-cell {
  min-width: 150px;
}

.scale-cell__top {
  display: flex;
  align-items: baseline;
  gap: 5px;
  margin-bottom: 6px;
}

.scale-cell__value {
  font-family: var(--font-serif);
  font-size: 17px;
  font-weight: 700;
  line-height: 1.1;
  color: var(--ink);
}

.scale-cell__unit {
  font-size: 11.5px;
  color: var(--ink-3);
}

.scale-cell__share {
  margin-left: auto;
  font-size: 11.5px;
  color: var(--ink-4);
}

.avg-cell {
  display: flex;
  align-items: baseline;
  justify-content: flex-end;
  gap: 2px;
}

.avg-cell__value {
  font-family: var(--font-serif);
  font-size: 17px;
  font-weight: 700;
  line-height: 1.2;
  color: var(--ink);
}

.pass-cell {
  min-width: 140px;
}

.pass-cell__top {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 8px;
  margin-bottom: 6px;
}

.pass-cell__value {
  font-size: 12.5px;
  font-weight: 600;
  color: var(--ink-2);
}

.pass-cell__note {
  font-size: 10.5px;
  color: var(--ink-4);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.score-bar--thin {
  height: 4px;
}

.row-actions {
  display: flex;
  flex-wrap: wrap;
  justify-content: flex-end;
  gap: 2px 12px;
}

.row-actions :deep(.el-button) {
  margin-left: 0;
  font-weight: 600;
}

.row-actions :deep(.el-button--primary) {
  background-image: var(--grad-primary);
  -webkit-background-clip: text;
  background-clip: text;
  color: transparent;
}

.row-actions :deep(.el-button--primary:hover) {
  background-image: var(--grad-primary-hover);
  -webkit-background-clip: text;
  background-clip: text;
  color: transparent;
}

.dialog-lead {
  margin-bottom: 14px;
  font-size: 12.5px;
  line-height: 1.7;
  color: var(--ink-3);
}

.form-hint {
  display: block;
  margin-top: 6px;
  font-size: 11.5px;
  line-height: 1.6;
  color: var(--ink-4);
}

/* 5 列指标条在窄屏折成 2 列时补齐第 5 项的分隔线 */
@media (max-width: 1180px) {
  .metric:nth-child(3),
  .metric:nth-child(5) {
    border-left: 0;
  }

  .metric:nth-child(3),
  .metric:nth-child(4),
  .metric:nth-child(5) {
    border-top: 1px solid var(--hairline);
  }
}
</style>

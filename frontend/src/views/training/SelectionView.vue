<script setup lang="ts">
// 选课（学生）：已选课程与可选课程双区展示，计划内课程优先，已出分课程不可退选。
import { computed, onMounted, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import {
  ChatDotRound,
  Checked,
  Collection,
  DataAnalysis,
  Grid,
  Medal,
  Notebook,
  Refresh,
  School,
  Setting,
  Tickets,
} from '@element-plus/icons-vue'
import { selectionApi } from '@/api'
import { useCountUp } from '@/composables/useCountUp'
import type { AvailableCourse, MySelection, SelectionRules } from '@/types'

const myLoading = ref(false)
const myError = ref(false)
const my = ref<MySelection[]>([])

const availableLoading = ref(false)
const availableError = ref(false)
const available = ref<AvailableCourse[]>([])

/** 选课规则与开放窗口；接口失败时降级为不阻断页面，按钮按可操作处理 */
const rules = ref<SelectionRules | null>(null)
const rulesLoading = ref(false)
const rulesError = ref(false)

/** 正在选课/退选的课程 ID，用于行内按钮 loading 与防重复提交 */
const actionCourseId = ref('')

function formatCredit(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—'
  return String(Math.round(value * 100) / 100)
}

/** 规则时间格式化：后端返回 ISO 字符串，统一展示为 YYYY-MM-DD HH:mm */
function formatRuleTime(value?: string | null): string {
  if (!value || value.startsWith('0001')) return '—'
  return value.replace('T', ' ').slice(0, 16)
}

/** 窗口是否开放；规则未加载/接口失败时按开放处理，避免误锁选课 */
const windowOpen = computed(() => rules.value?.windowOpen ?? true)

/** 窗口状态标签与样式：未设置 / 进行中 / 已截止 / 规则不可用 */
const ruleStatus = computed<{ label: string; tone: 'success' | 'danger' | 'warn' | 'neutral' | 'info' }>(() => {
  const current = rules.value
  if (!current) return { label: '规则暂不可用', tone: 'warn' }
  if (!current.windowConfigured) return { label: '未设置选课窗口', tone: 'neutral' }
  return current.windowOpen
    ? { label: '选课进行中', tone: 'success' }
    : { label: '选课已截止', tone: 'danger' }
})

const rulePillClass = computed(() => {
  switch (ruleStatus.value.tone) {
    case 'success':
      return 'pill--success'
    case 'danger':
      return 'pill--danger'
    case 'warn':
      return 'pill--warn'
    case 'neutral':
      return 'pill--neutral'
    default:
      return 'pill--info'
  }
})

const ruleAlertType = computed<'success' | 'warning' | 'error' | 'info'>(() => {
  if (rulesError.value) return 'warning'
  switch (ruleStatus.value.tone) {
    case 'success':
      return 'success'
    case 'danger':
      return 'error'
    case 'warn':
      return 'warning'
    default:
      return 'info'
  }
})

/** 课程容量展示：不限容量时显示「不限容量」，否则展示已选/上限与剩余名额 */
function capacityText(course: AvailableCourse): string {
  if (course.capacity === null || course.capacity === undefined) return '不限容量'
  const remaining =
    course.remaining === null || course.remaining === undefined ? '' : ` · 剩 ${course.remaining}`
  return `${course.enrolledCount}/${course.capacity} 人${remaining}`
}

/** 选课按钮是否禁用：窗口关闭 / 满员 / 时间冲突 / 先修课程未通过 */
function selectDisabled(course: AvailableCourse): boolean {
  return (
    !windowOpen.value ||
    course.full ||
    Boolean(course.conflict) ||
    Boolean(course.prerequisiteBlocked)
  )
}

/** 禁用原因文案，配合 el-tooltip 展示 */
function selectDisabledReason(course: AvailableCourse): string {
  if (!windowOpen.value) return '当前不在选课开放时间内'
  if (course.prerequisiteBlocked) {
    return `先修课程未通过：须先修读并通过${course.prerequisiteMessage || '课程先修要求'}`
  }
  if (course.full) return '名额已满'
  if (course.conflict) return course.conflict
  return ''
}

/** 退选按钮是否禁用：窗口关闭或已出分 */
function unselectDisabled(course: MySelection): boolean {
  return !windowOpen.value || course.hasMark
}

function unselectDisabledReason(course: MySelection): string {
  if (course.hasMark) return '已出分，不可退选'
  return '选课通道已关闭'
}

/** 计划内课程优先，其次按课程名排序 */
const sortedMy = computed(() =>
  [...my.value].sort((a, b) => {
    if (a.inPlan !== b.inPlan) return a.inPlan ? -1 : 1
    return a.courseName.localeCompare(b.courseName, 'zh-CN')
  })
)

const sortedAvailable = computed(() =>
  [...available.value].sort((a, b) => {
    if (a.inPlan !== b.inPlan) return a.inPlan ? -1 : 1
    return a.courseName.localeCompare(b.courseName, 'zh-CN')
  })
)

const selectedCount = computed(() => my.value.length)
const selectedCredit = computed(() =>
  my.value.reduce((sum, item) => sum + (Number(item.credit) || 0), 0)
)
const selectedCreditText = computed(() => formatCredit(selectedCredit.value))
const planSelectedCount = computed(() => my.value.filter((item) => item.inPlan).length)
const gradedCount = computed(() => my.value.filter((item) => item.hasMark).length)

/* 极光动效 · KPI 数字滚动：挂载后从 0 缓动到目标值 */
const selectedCountText = useCountUp(() => selectedCount.value)
const selectedCreditUpText = useCountUp(() => selectedCredit.value, { decimals: 1, trimZeros: true })
const planSelectedText = useCountUp(() => planSelectedCount.value)
const gradedText = useCountUp(() => gradedCount.value)
const planSelectedPercent = computed(() =>
  selectedCount.value === 0
    ? 0
    : Math.round((planSelectedCount.value / selectedCount.value) * 100)
)

const planAvailableCount = computed(
  () => available.value.filter((item) => item.inPlan).length
)
const planAvailableCredit = computed(() =>
  available.value
    .filter((item) => item.inPlan)
    .reduce((sum, item) => sum + (Number(item.credit) || 0), 0)
)

/** 卡片图标与渐变色轮换：紫 / 青 / 粉 / 薄荷 / 琥珀 */
const cardIcons = [Notebook, DataAnalysis, ChatDotRound, Grid, Setting, Collection]
const cardGradients = ['is-violet', 'is-cyan', 'is-pink', 'is-mint', 'is-amber']

function cardIcon(index: number) {
  return cardIcons[index % cardIcons.length]
}

function cardGradient(index: number) {
  return cardGradients[index % cardGradients.length]
}

/** 加载已选课程 */
async function loadMy(): Promise<void> {
  myLoading.value = true
  myError.value = false
  try {
    my.value = await selectionApi.my()
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
    myError.value = true
  } finally {
    myLoading.value = false
  }
}

/** 加载可选课程 */
async function loadAvailable(): Promise<void> {
  availableLoading.value = true
  availableError.value = false
  try {
    available.value = await selectionApi.available()
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
    availableError.value = true
  } finally {
    availableLoading.value = false
  }
}

/** 加载选课规则与开放窗口；失败仅标记降级，不阻断已选/可选列表展示 */
async function loadRules(): Promise<void> {
  rulesLoading.value = true
  rulesError.value = false
  try {
    rules.value = await selectionApi.rules()
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
    rulesError.value = true
  } finally {
    rulesLoading.value = false
  }
}

/** 操作成功后同时刷新两侧列表与规则（学分上限、剩余名额随之更新） */
async function refreshAll(): Promise<void> {
  await Promise.all([loadMy(), loadAvailable(), loadRules()])
}

/** 选课 */
async function handleSelect(course: AvailableCourse): Promise<void> {
  if (actionCourseId.value) return
  if (course.prerequisiteBlocked) {
    ElMessage.warning(`先修课程未通过：须先修读并通过${course.prerequisiteMessage || '课程先修要求'}`)
    return
  }
  if (!windowOpen.value || course.full || course.conflict) return
  try {
    await ElMessageBox.confirm(
      `确认选修「${course.courseName}」？该课程 ${formatCredit(course.credit)} 学分、${course.hours} 学时，属于${course.inPlan ? '计划内' : '计划外'}课程。`,
      '选课确认',
      {
        confirmButtonText: '确认选课',
        cancelButtonText: '取消',
        type: 'info',
      }
    )
  } catch {
    return
  }

  actionCourseId.value = course.courseId
  try {
    await selectionApi.select(course.courseId)
    ElMessage.success(`已选修「${course.courseName}」`)
    await refreshAll()
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
  } finally {
    actionCourseId.value = ''
  }
}

/** 退选；已出分课程由按钮禁用兜底，这里再做一次校验 */
async function handleUnselect(course: MySelection): Promise<void> {
  if (actionCourseId.value) return
  if (course.hasMark) {
    ElMessage.warning('该课程已出分，不能退选')
    return
  }
  try {
    await ElMessageBox.confirm(
      `确认退选「${course.courseName}」？退选后如需恢复，需要重新选课。`,
      '退选确认',
      {
        confirmButtonText: '确认退选',
        cancelButtonText: '取消',
        type: 'warning',
      }
    )
  } catch {
    return
  }

  actionCourseId.value = course.courseId
  try {
    await selectionApi.unselect(course.courseId)
    ElMessage.success(`已退选「${course.courseName}」`)
    await refreshAll()
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
  } finally {
    actionCourseId.value = ''
  }
}

onMounted(refreshAll)
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in">
      <div class="page-head__main">
        <span class="eyebrow-line">学籍档案 · 选课</span>
        <h1 class="page-head__title">选课中心</h1>
        <p class="page-head__desc">
          已选课程与可选课程分开列示；教学计划内课程优先展示，先修课程未通过不可选修，已出分（审核发布后）课程不可退选。
        </p>
      </div>
      <div class="page-head__actions">
        <el-button
          :icon="Refresh"
          :loading="myLoading || availableLoading"
          @click="refreshAll"
        >
          刷新列表
        </el-button>
      </div>
    </header>

    <el-alert
      v-if="rules || rulesError"
      class="rules-banner"
      :type="ruleAlertType"
      :closable="false"
      show-icon
    >
      <template #title>
        <div class="rules-banner__head">
          <span class="pill" :class="rulePillClass">{{ ruleStatus.label }}</span>
          <span v-if="rules" class="rules-banner__msg">{{ rules.message }}</span>
          <span v-else class="text-soft">选课规则暂不可用，可稍后点击「刷新列表」重试。</span>
        </div>
        <div v-if="rules" class="rules-banner__meta">
          <span>
            开放时间：{{ formatRuleTime(rules.startsAt) }} ~ {{ formatRuleTime(rules.endsAt) }}
          </span>
          <span>已选学分：{{ formatCredit(rules.selectedCredits) }}</span>
          <span>
            学分上限：{{
              rules.maxCredits === null || rules.maxCredits === undefined
                ? '不限'
                : formatCredit(rules.maxCredits)
            }}
          </span>
          <span>
            剩余可选：{{
              rules.remainingCredits === null || rules.remainingCredits === undefined
                ? '不限'
                : formatCredit(rules.remainingCredits)
            }}
          </span>
          <span>选课规则：先修课程须已修读且成绩合格（教务审核发布后）</span>
        </div>
      </template>
    </el-alert>

    <section class="metric-strip reveal" style="--cols: 4">
      <div class="metric metric--rich">
        <span class="metric__icon is-violet"><el-icon><Notebook /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">已选门数</span></div>
          <div class="metric__value num">
            {{ selectedCountText }}<span class="metric__unit">门</span>
          </div>
          <div class="metric__note">计划内 {{ planSelectedCount }} 门</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-pink"><el-icon><Tickets /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">已选学分</span></div>
          <div class="metric__value num">
            {{ selectedCreditUpText }}<span class="metric__unit">学分</span>
          </div>
          <div class="metric__note">
            <template v-if="rules">
              上限 {{
                rules.maxCredits === null || rules.maxCredits === undefined
                  ? '不限'
                  : formatCredit(rules.maxCredits)
              }} · 剩余 {{
                rules.remainingCredits === null || rules.remainingCredits === undefined
                  ? '不限'
                  : formatCredit(rules.remainingCredits)
              }}
            </template>
            <template v-else>按已选课程合计</template>
          </div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-cyan"><el-icon><School /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">计划内已选</span></div>
          <div class="metric__value num">
            {{ planSelectedText }}<span class="metric__unit">门</span>
          </div>
          <div class="metric__note">占已选 {{ planSelectedPercent }}%</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-mint"><el-icon><Medal /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">已出分门数</span></div>
          <div class="metric__value num">
            {{ gradedText }}<span class="metric__unit">门</span>
          </div>
          <div class="metric__note">已出分课程不可退选</div>
        </div>
      </div>
    </section>

    <div class="selection-grid">
      <section class="panel panel--flush rise-in" style="--rise-delay: 60ms">
        <div class="panel__head">
          <div class="panel__titles">
            <h2 class="panel__title">已选课程</h2>
            <p class="panel__sub">
              共 {{ selectedCount }} 门 · 合计 {{ selectedCreditText }} 学分；已出分课程不可退选
            </p>
          </div>
          <div class="panel__actions">
            <span v-if="selectedCount" class="pill pill--success">
              <span class="pill__dot" />已选 {{ selectedCount }} 门
            </span>
            <span v-else class="pill pill--neutral">
              <span class="pill__dot" />未选课
            </span>
          </div>
        </div>

        <div class="panel__body" v-loading="myLoading && my.length > 0">
          <el-skeleton
            v-if="myLoading && my.length === 0"
            class="table-skeleton"
            :rows="4"
            animated
          />

          <template v-else-if="sortedMy.length > 0">
            <div class="sel-list stagger">
              <article
                v-for="(row, index) in sortedMy"
                :key="row.courseId"
                class="sel-card sheen"
                :style="{ '--card-delay': `${Math.min(index, 11) * 55}ms` }"
              >
                <span class="sel-card__icon" :class="cardGradient(index)">
                  <el-icon :size="22"><component :is="cardIcon(index)" /></el-icon>
                </span>
                <div class="sel-card__main">
                  <div class="sel-card__top">
                    <span class="sel-card__name">{{ row.courseName }}</span>
                    <span
                      v-if="row.hasMark"
                      class="pill pill--success"
                    >
                      <span class="pill__dot" />已出分
                    </span>
                    <span v-else class="pill pill--warn">
                      <span class="pill__dot" />未出分
                    </span>
                  </div>
                  <div class="sel-card__bottom">
                    <span class="sel-card__code num">{{ row.courseId }}</span>
                    <span class="sel-card__meta num">
                      {{ formatCredit(row.credit) }} 学分 · {{ row.hours }} 学时
                    </span>
                  </div>
                </div>
                <div class="sel-card__action">
                  <el-tooltip
                    :content="unselectDisabledReason(row)"
                    :disabled="!unselectDisabled(row)"
                    placement="top"
                  >
                    <el-button
                      link
                      type="danger"
                      :loading="actionCourseId === row.courseId"
                      :disabled="
                        unselectDisabled(row) || (!!actionCourseId && actionCourseId !== row.courseId)
                      "
                      @click="handleUnselect(row)"
                    >
                      退选
                    </el-button>
                  </el-tooltip>
                </div>
              </article>
            </div>

            <div class="selection-foot">
              <span>
                共 {{ selectedCount }} 门 · 合计
                <span class="num">{{ selectedCreditText }}</span> 学分
              </span>
              <span class="text-soft">
                已出分 <span class="num">{{ gradedCount }}</span> 门
              </span>
            </div>
          </template>

          <div v-else-if="myError" class="empty-block">
            <div class="empty-block__icon"><el-icon><Checked /></el-icon></div>
            <div class="empty-block__title">已选课程加载失败</div>
            <p class="empty-block__desc">请检查网络后重试；若持续失败，请联系教务管理员。</p>
            <el-button text type="primary" @click="loadMy">重新加载</el-button>
          </div>

          <div v-else class="empty-block">
            <div class="empty-block__icon"><el-icon><Checked /></el-icon></div>
            <div class="empty-block__title">还没有选课</div>
            <p class="empty-block__desc">
              从右侧可选课程中挑选本学期课程；计划内课程会优先展示。
            </p>
          </div>
        </div>
      </section>

      <section class="panel panel--flush rise-in" style="--rise-delay: 130ms">
        <div class="panel__head">
          <div class="panel__titles">
            <h2 class="panel__title">可选课程</h2>
            <p class="panel__sub">计划内课程优先展示 · 共 {{ available.length }} 门 · 先修未通过课程不可选修</p>
          </div>
          <div class="panel__actions">
            <span class="pill pill--success">
              <span class="pill__dot" />计划内 {{ planAvailableCount }} 门
            </span>
          </div>
        </div>

        <div class="panel__body" v-loading="availableLoading && available.length > 0">
          <el-skeleton
            v-if="availableLoading && available.length === 0"
            class="table-skeleton"
            :rows="4"
            animated
          />

          <template v-else-if="sortedAvailable.length > 0">
            <div class="sel-list stagger">
              <article
                v-for="(row, index) in sortedAvailable"
                :key="row.courseId"
                class="sel-card sheen"
                :style="{ '--card-delay': `${Math.min(index, 11) * 55}ms` }"
                @dblclick="handleSelect(row)"
              >
                <span class="sel-card__icon" :class="cardGradient(index)">
                  <el-icon :size="22"><component :is="cardIcon(index)" /></el-icon>
                </span>
                <div class="sel-card__main">
                  <div class="sel-card__top">
                    <span class="sel-card__name">{{ row.courseName }}</span>
                    <span v-if="row.inPlan" class="pill pill--success">
                      <span class="pill__dot" />计划内
                    </span>
                    <span v-else class="pill pill--neutral">
                      <span class="pill__dot" />计划外
                    </span>
                    <span v-if="row.full" class="pill pill--danger">
                      <span class="pill__dot" />已满
                    </span>
                    <span v-if="row.prerequisiteBlocked" class="pill pill--danger">
                      <span class="pill__dot" />先修未通过
                    </span>
                  </div>
                  <div class="sel-card__bottom">
                    <span class="sel-card__code num">{{ row.courseId }}</span>
                    <span class="sel-card__meta num">
                      {{ formatCredit(row.credit) }} 学分 · {{ row.hours }} 学时
                    </span>
                    <span class="sel-card__meta num">{{ capacityText(row) }}</span>
                  </div>
                  <div v-if="row.prerequisiteBlocked" class="sel-card__conflict">
                    先修课程未通过：须先修读并通过{{ row.prerequisiteMessage || '课程先修要求' }}
                  </div>
                  <div v-if="row.conflict" class="sel-card__conflict">{{ row.conflict }}</div>
                </div>
                <div class="sel-card__action">
                  <el-tooltip
                    :content="selectDisabledReason(row)"
                    :disabled="!selectDisabled(row)"
                    placement="top"
                  >
                    <el-button
                      link
                      type="primary"
                      :loading="actionCourseId === row.courseId"
                      :disabled="
                        selectDisabled(row) || (!!actionCourseId && actionCourseId !== row.courseId)
                      "
                      @click="handleSelect(row)"
                    >
                      选课
                    </el-button>
                  </el-tooltip>
                </div>
              </article>
            </div>

            <div class="selection-foot">
              <span>可选 {{ available.length }} 门</span>
              <span class="text-soft">
                计划内合计
                <span class="num">{{ formatCredit(planAvailableCredit) }}</span> 学分
              </span>
            </div>
          </template>

          <div v-else-if="availableError" class="empty-block">
            <div class="empty-block__icon"><el-icon><Notebook /></el-icon></div>
            <div class="empty-block__title">可选课程加载失败</div>
            <p class="empty-block__desc">请检查网络后重试；若持续失败，请联系教务管理员。</p>
            <el-button text type="primary" @click="loadAvailable">重新加载</el-button>
          </div>

          <div v-else class="empty-block">
            <div class="empty-block__icon"><el-icon><Notebook /></el-icon></div>
            <div class="empty-block__title">暂无可选课程</div>
            <p class="empty-block__desc">
              所有课程都已选修，或课程库尚未维护；培养计划内的课程会优先出现在这里。
            </p>
          </div>
        </div>
      </section>
    </div>
  </div>
</template>

<style scoped>
.metric-strip {
  margin-bottom: 16px;
}

.selection-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 16px;
  align-items: start;
}

/* 覆盖全局 .panel + .panel 的纵向间距，网格内由 gap 负责 */
.selection-grid > .panel + .panel {
  margin-top: 0;
}

.table-skeleton {
  padding: 20px 22px;
}

.sel-list {
  display: grid;
  gap: 12px;
}

.sel-card {
  position: relative;
  overflow: hidden;
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 14px 16px;
  background: var(--glass-bg);
  -webkit-backdrop-filter: var(--glass-blur);
  backdrop-filter: var(--glass-blur);
  border: 1px solid var(--glass-border);
  border-radius: var(--radius-m);
  box-shadow: var(--shadow-1), inset 0 1px 0 rgba(255, 255, 255, 0.9);
  transition: box-shadow 0.18s ease, transform 0.16s var(--ease-out);
}

.sel-card:hover {
  box-shadow: var(--glow-soft), inset 0 1px 0 rgba(255, 255, 255, 0.9);
  transform: translateY(-1px);
}

/* 图标块反馈：卡片悬浮时轻微放大并旋转小角度 */
.sel-card__icon {
  transition: transform 200ms var(--ease-out);
}

.sel-card:hover .sel-card__icon {
  transform: scale(1.08) rotate(-3deg);
}

/* 选课 / 退选按钮反馈 */
.sel-card__action .el-button {
  transition: color 0.18s var(--ease-out), transform 0.16s var(--ease-out);
}

.sel-card__action .el-button:active {
  transform: scale(0.94);
}

.sel-card__icon {
  display: grid;
  place-items: center;
  width: 46px;
  height: 46px;
  flex-shrink: 0;
  border-radius: 14px;
  color: #ffffff;
  background: var(--grad-violet);
  box-shadow: 0 10px 18px -8px rgba(139, 92, 246, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.sel-card__icon.is-violet {
  background: var(--grad-violet);
}

.sel-card__icon.is-cyan {
  background: var(--grad-cyan);
  box-shadow: 0 10px 18px -8px rgba(59, 130, 246, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.sel-card__icon.is-pink {
  background: var(--grad-pink);
  box-shadow: 0 10px 18px -8px rgba(244, 114, 182, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.sel-card__icon.is-mint {
  background: var(--grad-mint);
  box-shadow: 0 10px 18px -8px rgba(16, 185, 129, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.sel-card__icon.is-amber {
  background: var(--grad-amber);
  box-shadow: 0 10px 18px -8px rgba(251, 146, 60, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.sel-card__main {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 5px;
}

.sel-card__top {
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
  flex-wrap: wrap;
}

.sel-card__name {
  font-family: var(--font-serif);
  font-size: 15px;
  font-weight: 700;
  color: var(--ink);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.sel-card__bottom {
  display: flex;
  align-items: center;
  gap: 12px;
  min-width: 0;
  flex-wrap: wrap;
}

.sel-card__code {
  font-size: 11px;
  letter-spacing: 0.03em;
  color: var(--ink-4);
}

.sel-card__meta {
  font-size: 12px;
  color: var(--ink-3);
}

.sel-card__action {
  flex-shrink: 0;
}

.rules-banner {
  margin-bottom: 16px;
  border-radius: var(--radius-m);
}

.rules-banner__head {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 10px;
}

.rules-banner__msg {
  font-size: 12.5px;
  color: var(--ink-2);
}

.rules-banner__meta {
  display: flex;
  flex-wrap: wrap;
  gap: 6px 16px;
  margin-top: 6px;
  font-size: 12px;
  color: var(--ink-3);
}

.sel-card__conflict {
  font-size: 11.5px;
  line-height: 1.4;
  color: var(--warn);
}

.selection-foot {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 12px 20px;
  border-top: 1px solid var(--hairline);
  font-size: 12px;
  color: var(--ink-3);
}

@media (max-width: 1180px) {
  .selection-grid {
    grid-template-columns: 1fr;
  }
}

@media (max-width: 760px) {
  .selection-foot {
    flex-direction: column;
    align-items: flex-start;
    gap: 4px;
  }
}
</style>

<script setup lang="ts">
// 学生管理：学籍档案检索、分页、新建、编辑、删除、账号状态、密码重置与学业画像
import { computed, nextTick, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage, ElMessageBox, type FormInstance, type FormRules } from 'element-plus'
import { Medal, Plus, Refresh, School, Search, Tickets, UserFilled } from '@element-plus/icons-vue'
import { dashboardApi, majorApi, studentApi } from '@/api'
import { useCountUp } from '@/composables/useCountUp'
import type {
  DashboardOverview,
  Major,
  ProfileCourse,
  StudentItem,
  StudentProfile,
} from '@/types'

const loading = ref(false)
const firstLoading = ref(true)
const list = ref<StudentItem[]>([])
const total = ref(0)
const majorOptions = ref<Major[]>([])
const majorsReady = ref(false)
const overview = ref<DashboardOverview | null>(null)
const statsReady = ref(false)

/* 极光动效 · KPI 数字滚动计数（单位保留在相邻 span） */
const studentCountText = useCountUp(
  () => (statsReady.value && overview.value ? overview.value.studentCount : null),
  { decimals: 0, delay: 120, duration: 1100 },
)
const majorCountText = useCountUp(
  () => (majorsReady.value ? majorOptions.value.length : null),
  { decimals: 0, delay: 180, duration: 1100 },
)
const selectionCountText = useCountUp(
  () => (statsReady.value && overview.value ? overview.value.selectionCount : null),
  { decimals: 0, delay: 240, duration: 1100 },
)
const gradedCountText = useCountUp(
  () => (statsReady.value && overview.value ? overview.value.gradedCount : null),
  { decimals: 0, delay: 300, duration: 1100 },
)

const query = reactive({
  page: 1,
  pageSize: 10,
  keyword: '',
  majorId: '',
  gender: '',
})

const dialogVisible = ref(false)
const dialogMode = ref<'create' | 'edit'>('create')
const formRef = ref<FormInstance>()
const submitting = ref(false)

const form = reactive({
  sno: '',
  name: '',
  gender: '男',
  birthday: '' as string | null,
  majorId: '',
  createAccount: true,
  password: '',
})

const detailVisible = ref(false)
const detailLoading = ref(false)
/** 基础学籍：先以列表行兜底，detail 成功后替换 */
const detail = ref<StudentItem | null>(null)
/** 学业画像：单独失败时降级为仅展示基础学籍 */
const profile = ref<StudentProfile | null>(null)
const detailError = ref(false)
const profileError = ref(false)
/** 快速切换学生时丢弃过期响应 */
const detailRequestId = ref(0)

/** 全局搜索深链：路由 query.sno 定位学生档案 */
const route = useRoute()
const router = useRouter()
/** 最近一次由 query.sno 打开详情的学号，避免重复触发 */
const lastOpenedSno = ref('')

/** 安全读取路由 query：兼容 string | string[] | 空值 */
function extractQuery(source: unknown): string {
  if (Array.isArray(source)) return typeof source[0] === 'string' ? source[0] : ''
  return typeof source === 'string' ? source : ''
}

interface BaseRecord {
  sno: string
  name: string
  gender?: string | null
  birthday?: string | null
  majorId: string
  majorName: string
  hasAccount: boolean
}

interface BandRow {
  name: string
  value: number
  percent: number
  width: string
  fillClass: string
}

const rules: FormRules = {
  sno: [
    { required: true, whitespace: true, message: '请填写学号', trigger: 'blur' },
    {
      pattern: /^[A-Za-z0-9]{4,20}$/,
      message: '学号为 4–20 位数字或字母',
      trigger: 'blur',
    },
  ],
  name: [
    { required: true, whitespace: true, message: '请填写姓名', trigger: 'blur' },
    { max: 20, message: '姓名最多 20 个字符', trigger: 'blur' },
  ],
  gender: [{ required: true, message: '请选择性别', trigger: 'change' }],
  majorId: [{ required: true, message: '请选择所属专业', trigger: 'change' }],
  password: [
    {
      validator: (_rule, value: string, callback) => {
        if (!value) {
          callback()
          return
        }
        if (value.length < 6 || value.length > 20) {
          callback(new Error('密码长度需为 6–20 位'))
          return
        }
        callback()
      },
      trigger: 'blur',
    },
  ],
}

/** 头像渐变：按姓名散列取极光配色，保证同人同色 */
const avatarPalette = [
  'var(--grad-cyan)',
  'var(--grad-violet)',
  'var(--grad-pink)',
  'var(--grad-mint)',
  'var(--grad-amber)',
  'linear-gradient(135deg, #3b82f6 0%, #6366f1 100%)',
]

function avatarGrad(name: string): string {
  let hash = 0
  for (const ch of name) hash = (hash * 31 + ch.charCodeAt(0)) >>> 0
  return avatarPalette[hash % avatarPalette.length]
}

const hasFilter = computed(() => Boolean(query.keyword || query.majorId || query.gender))

const rangeText = computed(() => {
  if (total.value === 0) return '0'
  const start = (query.page - 1) * query.pageSize + 1
  const end = Math.min(query.page * query.pageSize, total.value)
  return `${start}–${end}`
})

/** 基础信息优先取画像接口（最新），其次取 detail，最后回落到列表快照 */
const baseRecord = computed<BaseRecord | null>(() => {
  const student = profile.value?.student
  if (student) {
    return {
      sno: student.sno,
      name: student.name,
      gender: student.gender,
      birthday: student.birthday,
      majorId: student.majorId,
      majorName: student.majorName ?? detail.value?.majorName ?? '专业未登记',
      hasAccount: student.hasAccount,
    }
  }
  if (detail.value) {
    return {
      sno: detail.value.sno,
      name: detail.value.name,
      gender: detail.value.gender,
      birthday: detail.value.birthday,
      majorId: detail.value.majorId,
      majorName: detail.value.majorName,
      hasAccount: detail.value.hasAccount,
    }
  }
  return null
})

const academic = computed(() => profile.value?.academic ?? null)
const profileCourses = computed<ProfileCourse[]>(() => profile.value?.courses ?? [])
const hasGrades = computed(() => (academic.value?.gradedCount ?? 0) > 0)
const standingLabel = computed(() => academic.value?.standingLabel ?? '未评估')

const averageScoreText = computed(() => {
  const value = academic.value
  if (!value || value.gradedCount === 0 || !Number.isFinite(value.averageScore)) return '—'
  return value.averageScore.toFixed(1)
})

const averageGpaText = computed(() => {
  const value = academic.value
  if (!value || value.gradedCount === 0 || !Number.isFinite(value.averageGradePoint)) return '—'
  return value.averageGradePoint.toFixed(2)
})

const gradedCountNote = computed(() => {
  const value = academic.value
  if (!value || value.gradedCount === 0) return '暂无已出分课程'
  return `加权口径 · 已出分 ${value.gradedCount} 门`
})

const rankText = computed(() => {
  const value = academic.value
  if (!value || value.majorRank <= 0) return '—'
  return String(value.majorRank)
})

const rankNote = computed(() => {
  const value = academic.value
  if (!value || value.majorRank <= 0) return '无已出分成绩，暂不参与排名'
  return `同专业 ${value.majorSize} 人 · 并列共享名次`
})

const gradedPlanText = computed(() => {
  const value = academic.value
  if (!value) return '—'
  return `${value.gradedCount} / ${value.plannedCount}`
})

const failedCountText = computed(() => {
  const value = academic.value
  if (!value) return '—'
  return String(value.failedCount)
})

const earnedCreditText = computed(() => formatCredit(academic.value?.earnedCredit))
const totalCreditText = computed(() => formatCredit(academic.value?.totalCredit))
const hasCreditPlan = computed(() => (academic.value?.totalCredit ?? 0) > 0)

const creditPercent = computed(() => {
  const value = academic.value
  if (!value || !(value.totalCredit > 0)) return 0
  const percent = (value.earnedCredit / value.totalCredit) * 100
  return Math.min(100, Math.max(0, percent))
})

const bandRows = computed<BandRow[]>(() => {
  const source = profile.value?.bands ?? []
  const totalCount = source.reduce((sum, band) => sum + band.value, 0)
  return source.map((band, index) => {
    const percent = totalCount > 0 ? (band.value / totalCount) * 100 : 0
    return {
      name: band.name,
      value: band.value,
      percent,
      width: `${Math.min(100, Math.max(0, percent))}%`,
      fillClass: bandFillClass(index),
    }
  })
})

const bandTotal = computed(() =>
  (profile.value?.bands ?? []).reduce((sum, band) => sum + band.value, 0),
)

const gradedCourseCount = computed(
  () =>
    profileCourses.value.filter(
      (course) => course.mark !== null && course.mark !== undefined,
    ).length,
)

function accountPillClass(hasAccount: boolean): string {
  return hasAccount ? 'pill--success' : 'pill--neutral'
}

function standingPillClass(standing?: string | null): string {
  switch (standing) {
    case 'Excellent':
      return 'pill--success'
    case 'Good':
      return 'pill--info'
    case 'Attention':
      return 'pill--warn'
    case 'HighRisk':
      return 'pill--danger'
    default:
      return 'pill--neutral'
  }
}

function standingSealClass(standing?: string | null): string {
  switch (standing) {
    case 'Excellent':
      return 'record-seal--ok'
    case 'Good':
      return 'record-seal--good'
    case 'Attention':
      return 'record-seal--warn'
    case 'HighRisk':
      return 'record-seal--danger'
    default:
      return 'record-seal--neutral'
  }
}

function bandFillClass(index: number): string {
  if (index === 1) return 'band-row__fill--mid'
  if (index === 2 || index === 3) return 'band-row__fill--warn'
  if (index === 4) return 'band-row__fill--danger'
  return ''
}

function courseStatusLabel(course: ProfileCourse): string {
  if (!course.hasMark || course.mark === null || course.mark === undefined) return '未出分'
  return course.passed ? '通过' : '不及格'
}

function coursePillClass(course: ProfileCourse): string {
  if (!course.hasMark || course.mark === null || course.mark === undefined) {
    return 'pill--neutral'
  }
  return course.passed ? 'pill--success' : 'pill--danger'
}

function markClass(course: ProfileCourse): string {
  if (course.mark === null || course.mark === undefined) return ''
  if (course.mark < 60) return 'record-mark--danger'
  if (course.mark < 75) return 'record-mark--warn'
  return ''
}

function formatDate(value?: string | null): string {
  if (!value || value.startsWith('0001')) return '—'
  return value.slice(0, 10)
}

function formatCredit(value?: number | null): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—'
  return String(Math.round(value * 100) / 100)
}

function formatGradePoint(value?: number | null): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—'
  return value.toFixed(2)
}

async function loadData(): Promise<void> {
  loading.value = true
  try {
    const res = await studentApi.list({
      page: query.page,
      pageSize: query.pageSize,
      keyword: query.keyword.trim() || undefined,
      majorId: query.majorId || undefined,
      gender: query.gender || undefined,
    })
    list.value = res.items
    total.value = res.total
  } catch {
    // 请求层已提示，保留上一次数据
  } finally {
    loading.value = false
    firstLoading.value = false
  }
}

async function loadMajors(): Promise<void> {
  try {
    majorOptions.value = await majorApi.all()
    majorsReady.value = true
  } catch {
    majorOptions.value = []
    majorsReady.value = false
  }
}

async function loadStats(): Promise<void> {
  try {
    overview.value = await dashboardApi.overview()
    statsReady.value = true
  } catch {
    overview.value = null
    statsReady.value = false
  }
}

async function refreshAll(): Promise<void> {
  await Promise.all([loadData(), loadStats(), loadMajors()])
}

function handleSearch(): void {
  query.page = 1
  loadData()
}

function handleReset(): void {
  query.keyword = ''
  query.majorId = ''
  query.gender = ''
  query.page = 1
  loadData()
}

function openCreate(): void {
  dialogMode.value = 'create'
  form.sno = ''
  form.name = ''
  form.gender = '男'
  form.birthday = ''
  form.majorId = majorOptions.value[0]?.majorId ?? ''
  form.createAccount = true
  form.password = ''
  dialogVisible.value = true
  nextTick(() => formRef.value?.clearValidate())
}

function openEdit(row: StudentItem): void {
  dialogMode.value = 'edit'
  form.sno = row.sno
  form.name = row.name
  form.gender = row.gender || '男'
  form.birthday = row.birthday || ''
  form.majorId = row.majorId
  form.createAccount = row.hasAccount
  form.password = ''
  dialogVisible.value = true
  nextTick(() => formRef.value?.clearValidate())
}

async function handleSubmit(): Promise<void> {
  if (!formRef.value) return
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) return

  submitting.value = true
  try {
    if (dialogMode.value === 'create') {
      await studentApi.create({
        sno: form.sno.trim(),
        name: form.name.trim(),
        gender: form.gender,
        birthday: form.birthday || undefined,
        majorId: form.majorId,
        createAccount: form.createAccount,
        password: form.createAccount ? form.password || undefined : undefined,
      })
      ElMessage.success(
        form.createAccount ? '学生档案已创建，登录账号已开通' : '学生档案已创建',
      )
    } else {
      await studentApi.update(form.sno, {
        name: form.name.trim(),
        gender: form.gender,
        birthday: form.birthday || undefined,
        majorId: form.majorId,
      })
      ElMessage.success('学生信息已更新')
    }
    dialogVisible.value = false
    await refreshAll()
  } catch {
    // 请求层已提示，弹窗保持打开
  } finally {
    submitting.value = false
  }
}

/** 重置密码：留空使用后端默认密码「学号@123」 */
async function handleResetPassword(row: StudentItem): Promise<void> {
  const result = await ElMessageBox.prompt(
    `将为「${row.name}（${row.sno}）」重置登录密码。留空则重置为默认密码「学号@123」。`,
    '重置登录密码',
    {
      confirmButtonText: '确认重置',
      cancelButtonText: '取消',
      inputPlaceholder: '留空即使用默认密码',
      inputType: 'password',
      inputValidator: (value: string) => {
        const text = (value ?? '').trim()
        if (!text) return true
        return text.length >= 6 && text.length <= 20 ? true : '密码需为 6–20 位'
      },
    },
  ).catch(() => null)
  if (!result) return

  try {
    await studentApi.resetPassword(row.sno, result.value?.trim() || undefined)
    ElMessage.success(
      result.value?.trim() ? '登录密码已重置' : '已重置为默认密码「学号@123」',
    )
  } catch {
    // 请求层已提示
  }
}

async function handleDelete(row: StudentItem): Promise<void> {
  const confirmed = await ElMessageBox.confirm(
    `删除「${row.name}（${row.sno}）」的学籍档案后不可恢复，其选课与成绩记录可能同时失效。`,
    '删除学生档案',
    {
      type: 'warning',
      confirmButtonText: '确认删除',
      cancelButtonText: '取消',
      distinguishCancelAndClose: true,
    },
  ).catch(() => false)
  if (!confirmed) return

  try {
    await studentApi.remove(row.sno)
    ElMessage.success('学生档案已删除')
    if (list.value.length === 1 && query.page > 1) query.page -= 1
    await refreshAll()
  } catch {
    // 请求层已提示
  }
}

/**
 * 打开学业画像：并行加载基础学籍与画像。
 * 任一接口失败都不关闭弹窗：detail 失败用列表快照兜底，profile 失败降级为基础档案。
 */
async function openDetail(row: StudentItem): Promise<void> {
  const requestId = ++detailRequestId.value
  detailVisible.value = true
  detailLoading.value = true
  detail.value = row
  profile.value = null
  detailError.value = false
  profileError.value = false

  try {
    const [detailResult, profileResult] = await Promise.allSettled([
      studentApi.detail(row.sno),
      studentApi.profile(row.sno),
    ])
    if (requestId !== detailRequestId.value) return

    if (detailResult.status === 'fulfilled') {
      detail.value = detailResult.value
    } else {
      detailError.value = true
    }

    if (profileResult.status === 'fulfilled') {
      profile.value = profileResult.value
    } else {
      profileError.value = true
    }
  } finally {
    if (requestId === detailRequestId.value) detailLoading.value = false
  }
}

function reloadProfile(): void {
  if (detail.value) openDetail(detail.value)
}

/** 深链：按学号拉取完整学籍并打开详情；不存在时友好提示，不白屏 */
async function openStudentByLink(sno: string): Promise<void> {
  if (!sno || sno === lastOpenedSno.value) return
  try {
    const detailResult = await studentApi.detail(sno)
    lastOpenedSno.value = sno
    await openDetail(detailResult)
  } catch {
    // http 拦截器已提示后端 message；此处补充面向深链的兜底说明
    ElMessage.warning('未找到该学生档案')
  }
}

function applyStudentLink(): void {
  openStudentByLink(extractQuery(route.query.sno))
}

watch(() => route.query.sno, (value) => openStudentByLink(extractQuery(value)))

watch(detailVisible, (visible) => {
  if (!visible) {
    lastOpenedSno.value = ''
    // 详情关闭后清理已消费的 sno 查询参数，避免刷新或重复进入时再次弹窗
    if (route.query.sno) {
      router.replace({ query: { ...route.query, sno: undefined } })
    }
  }
})

onMounted(() => {
  loadData()
  loadMajors()
  loadStats()
  applyStudentLink()
})
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in" style="--rise-delay: 40ms">
      <div class="page-head__main">
        <span class="eyebrow-line">学籍档案 · 学生</span>
        <h1 class="page-head__title">学生名册</h1>
        <p class="page-head__desc">
          按学号、姓名、专业与性别检索学生档案，维护基础信息，查看账号开通状态并重置登录密码。
        </p>
      </div>
      <div class="page-head__actions">
        <el-button type="primary" :icon="Plus" @click="openCreate">新建学生档案</el-button>
      </div>
    </header>

    <section class="metric-strip rise-in stagger" style="--cols: 4">
      <div class="metric metric--rich hover-lift">
        <span class="metric__icon is-cyan"><el-icon><UserFilled /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">在册学生</span></div>
          <div class="metric__value num">
            {{ studentCountText
            }}<span v-if="statsReady && overview" class="metric__unit">人</span>
          </div>
          <div class="metric__note">学生基础库全量人数</div>
        </div>
      </div>
      <div class="metric metric--rich hover-lift">
        <span class="metric__icon is-violet"><el-icon><School /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">专业覆盖</span></div>
          <div class="metric__value num">
            {{ majorCountText
            }}<span v-if="majorsReady" class="metric__unit">个</span>
          </div>
          <div class="metric__note">归档专业实时更新</div>
        </div>
      </div>
      <div class="metric metric--rich hover-lift">
        <span class="metric__icon is-pink"><el-icon><Tickets /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">累计选课</span></div>
          <div class="metric__value num">
            {{ selectionCountText
            }}<span v-if="statsReady && overview" class="metric__unit">条</span>
          </div>
          <div class="metric__note">学生选课记录总数</div>
        </div>
      </div>
      <div class="metric metric--rich hover-lift">
        <span class="metric__icon is-mint"><el-icon><Medal /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">已出分成绩</span></div>
          <div class="metric__value num">
            {{ gradedCountText
            }}<span v-if="statsReady && overview" class="metric__unit">条</span>
          </div>
          <div class="metric__note">已计入绩点的记录</div>
        </div>
      </div>
    </section>

    <div class="filter-bar rise-in" style="--rise-delay: 110ms">
      <div class="filter-field filter-field--grow">
        <span class="filter-field__label">关键词</span>
        <el-input
          v-model="query.keyword"
          placeholder="搜索学号、姓名或关键词"
          clearable
          :prefix-icon="Search"
          @keyup.enter="handleSearch"
          @clear="handleSearch"
        />
      </div>
      <div class="filter-field">
        <span class="filter-field__label">专业</span>
        <el-select
          v-model="query.majorId"
          placeholder="全部专业"
          clearable
          @change="handleSearch"
        >
          <el-option
            v-for="m in majorOptions"
            :key="m.majorId"
            :label="m.majorName"
            :value="m.majorId"
          />
          <template #empty>
            <p class="select-empty">暂无可选专业</p>
          </template>
        </el-select>
      </div>
      <div class="filter-field filter-field--sm">
        <span class="filter-field__label">性别</span>
        <el-select
          v-model="query.gender"
          placeholder="全部性别"
          clearable
          @change="handleSearch"
        >
          <el-option label="男" value="男" />
          <el-option label="女" value="女" />
        </el-select>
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
          <h2 class="panel__title">学生档案</h2>
          <p class="panel__sub">按学号升序 · 账号由管理员开通，密码可随时重置</p>
        </div>
        <div class="panel__actions">
          <span class="text-soft panel-note">点击「档案」查看学籍与学业画像</span>
        </div>
      </div>

      <div v-if="firstLoading" class="skeleton-wrap">
        <el-skeleton :rows="4" animated />
      </div>

      <div v-else-if="list.length === 0" class="empty-block">
        <span class="empty-block__icon">
          <el-icon><UserFilled /></el-icon>
        </span>
        <p class="empty-block__title">
          {{ hasFilter ? '没有符合条件的学生' : '名册还是空的' }}
        </p>
        <p class="empty-block__desc">
          {{
            hasFilter
              ? '调整学号、专业或性别筛选后再试，或清空当前条件。'
              : '新建学生档案后，这里会记录学号、专业与账号状态。'
          }}
        </p>
        <el-button v-if="hasFilter" link type="primary" @click="handleReset">
          清空筛选条件
        </el-button>
        <el-button v-else link type="primary" :icon="Plus" @click="openCreate">
          新建学生档案
        </el-button>
      </div>

      <template v-else>
        <el-table v-loading="loading" :data="list" row-key="sno" class="roster-table" style="width: 100%">
          <el-table-column label="学号" width="130">
            <template #default="{ row }">
              <span class="num cell-code">{{ row.sno }}</span>
            </template>
          </el-table-column>
          <el-table-column label="姓名" min-width="180">
            <template #default="{ row }">
              <div class="student-cell">
                <span
                  class="student-cell__avatar"
                  :style="{ background: avatarGrad(row.name) }"
                  aria-hidden="true"
                >
                  {{ row.name.slice(0, 1) }}
                </span>
                <div class="student-cell__main">
                  <span class="cell-name">{{ row.name }}</span>
                  <span class="student-cell__meta">{{ row.gender || '性别未登记' }}</span>
                </div>
              </div>
            </template>
          </el-table-column>
          <el-table-column label="出生日期" width="116">
            <template #default="{ row }">
              <span class="num text-soft">{{ formatDate(row.birthday) }}</span>
            </template>
          </el-table-column>
          <el-table-column label="专业" min-width="190">
            <template #default="{ row }">
              <div class="major-cell">
                <span class="major-cell__name">{{ row.majorName }}</span>
                <span class="num major-cell__code">{{ row.majorId }}</span>
              </div>
            </template>
          </el-table-column>
          <el-table-column label="账号" width="96" align="center">
            <template #default="{ row }">
              <span class="pill" :class="accountPillClass(row.hasAccount)">
                <span class="pill__dot" />{{ row.hasAccount ? '已开通' : '未开通' }}
              </span>
            </template>
          </el-table-column>
          <el-table-column label="成绩" width="86" align="right">
            <template #default="{ row }">
              <span class="num cell-mark">{{ row.markCount ?? 0 }}</span>
              <span class="cell-unit">门</span>
            </template>
          </el-table-column>
          <el-table-column label="操作" width="228" align="right" header-align="right" fixed="right">
            <template #default="{ row }">
              <div class="row-actions">
                <el-button link type="primary" @click="openDetail(row)">档案</el-button>
                <el-button link type="primary" @click="openEdit(row)">编辑</el-button>
                <el-button link type="primary" @click="handleResetPassword(row)">
                  重置密码
                </el-button>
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
      :title="dialogMode === 'create' ? '新建学生档案' : '编辑学生信息'"
      width="520px"
      destroy-on-close
      :close-on-click-modal="false"
    >
      <p class="dialog-lead">
        {{
          dialogMode === 'create'
            ? '学号用于登录与成绩归属，创建后不可修改；专业决定培养计划与选课范围。'
            : '学号与历史选课、成绩绑定，本次仅可修改姓名、性别、出生日期与专业。'
        }}
      </p>
      <el-form
        ref="formRef"
        :model="form"
        :rules="rules"
        label-position="top"
        @submit.prevent="handleSubmit"
      >
        <el-row :gutter="14">
          <el-col :span="12">
            <el-form-item label="学号" prop="sno">
              <el-input
                v-model="form.sno"
                class="num"
                :disabled="dialogMode === 'edit'"
                placeholder="4–20 位数字或字母"
                maxlength="20"
              />
            </el-form-item>
          </el-col>
          <el-col :span="12">
            <el-form-item label="姓名" prop="name">
              <el-input v-model="form.name" placeholder="真实姓名" maxlength="20" />
            </el-form-item>
          </el-col>
        </el-row>

        <el-form-item label="性别" prop="gender">
          <el-radio-group v-model="form.gender">
            <el-radio value="男">男</el-radio>
            <el-radio value="女">女</el-radio>
          </el-radio-group>
        </el-form-item>

        <el-form-item label="出生日期" prop="birthday">
          <el-date-picker
            v-model="form.birthday"
            type="date"
            value-format="YYYY-MM-DD"
            placeholder="未填写"
            style="width: 100%"
          />
        </el-form-item>

        <el-form-item label="所属专业" prop="majorId">
          <el-select
            v-model="form.majorId"
            placeholder="选择专业"
            filterable
            style="width: 100%"
          >
            <el-option
              v-for="m in majorOptions"
              :key="m.majorId"
              :label="`${m.majorName}（${m.majorId}）`"
              :value="m.majorId"
            />
            <template #empty>
              <p class="select-empty">暂无专业，请先在「专业管理」中新建</p>
            </template>
          </el-select>
        </el-form-item>

        <div v-if="dialogMode === 'create'" class="form-section">
          <div class="form-section__head">
            <span class="form-section__title">登录账号</span>
            <span class="form-section__hint">可选</span>
          </div>
          <el-form-item label="同步开通账号">
            <div class="switch-line">
              <el-switch v-model="form.createAccount" />
              <span class="form-hint">
                开启后学生可用学号登录；不填密码时默认密码为「学号@123」。
              </span>
            </div>
          </el-form-item>
          <el-form-item v-if="form.createAccount" label="初始密码" prop="password">
            <el-input
              v-model="form.password"
              show-password
              maxlength="20"
              placeholder="留空则使用「学号@123」"
            />
          </el-form-item>
        </div>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible = false">取消</el-button>
        <el-button type="primary" :loading="submitting" @click="handleSubmit">
          {{ dialogMode === 'create' ? '创建档案' : '保存修改' }}
        </el-button>
      </template>
    </el-dialog>

    <el-dialog
      v-model="detailVisible"
      class="profile-dialog"
      title="学籍档案"
      width="min(860px, 92vw)"
      top="5vh"
      destroy-on-close
    >
      <template #header>
        <div class="record-title">
          <span class="record-title__eyebrow">ACADEMIC RECORD · 学业画像</span>
          <span class="record-title__main">学籍档案</span>
        </div>
      </template>

      <div class="record-scroll">
        <div v-if="detailLoading" class="record-loading">
          <el-skeleton :rows="7" animated />
          <p class="record-loading__hint">正在读取学籍与学业记录…</p>
        </div>

        <template v-else>
          <el-alert
            v-if="profileError"
            class="record-alert"
            type="warning"
            title="学业画像加载失败"
            :closable="false"
            show-icon
          >
            <template #default>
              <div class="record-alert__body">
                <span>
                  {{
                    detailError
                      ? '基础信息接口也未响应，以下展示列表中最近一次同步的记录。'
                      : '已降级显示基础学籍信息，成绩、排名与分数段暂不可用。'
                  }}
                </span>
                <el-button link type="primary" @click="reloadProfile">重试</el-button>
              </div>
            </template>
          </el-alert>

          <el-alert
            v-else-if="detailError"
            class="record-alert"
            type="info"
            title="基础学籍信息未能刷新"
            :closable="false"
            show-icon
          >
            <template #default>
              <span>当前信息来自学业画像接口，可能与列表快照存在细微差异。</span>
            </template>
          </el-alert>

          <section v-if="baseRecord" class="record-identity">
            <div class="record-identity__seal" aria-hidden="true">
              {{ baseRecord.name.slice(0, 1) }}
            </div>
            <div class="record-identity__main">
              <div class="record-identity__name-line">
                <span class="record-identity__name">{{ baseRecord.name }}</span>
                <span class="num record-identity__sno">学号 {{ baseRecord.sno }}</span>
              </div>
              <div class="record-identity__meta">
                <span>{{ baseRecord.majorName }}</span>
                <span class="num record-identity__code">{{ baseRecord.majorId }}</span>
                <span class="meta-sep" aria-hidden="true">·</span>
                <span>{{ baseRecord.gender || '性别未登记' }}</span>
                <span class="meta-sep" aria-hidden="true">·</span>
                <span>出生 {{ formatDate(baseRecord.birthday) }}</span>
              </div>
            </div>
            <div class="record-identity__status">
              <span class="pill" :class="accountPillClass(baseRecord.hasAccount)">
                <span class="pill__dot" />{{
                  baseRecord.hasAccount ? '账号已开通' : '账号未开通'
                }}
              </span>
              <span
                v-if="academic"
                class="record-seal"
                :class="standingSealClass(academic.standing)"
              >
                <span class="record-seal__label">学业状态</span>
                <span class="record-seal__value">{{ standingLabel }}</span>
              </span>
            </div>
          </section>

          <template v-if="profile">
            <section class="record-section">
              <div class="record-section__head">
                <div class="record-section__headline">
                  <h3 class="record-section__title">学业汇总</h3>
                  <span class="pill" :class="standingPillClass(academic?.standing)">
                    <span class="pill__dot" />{{ standingLabel }}
                  </span>
                </div>
                <span class="record-section__hint">绩点 5 分制 · 均分按已出分课程加权</span>
              </div>

              <div class="record-stats">
                <div class="record-stat">
                  <span class="record-stat__label">平均分</span>
                  <span class="record-stat__value num">
                    {{ averageScoreText }}
                    <span v-if="hasGrades" class="record-stat__unit">分</span>
                  </span>
                  <span class="record-stat__note">{{ gradedCountNote }}</span>
                </div>
                <div class="record-stat">
                  <span class="record-stat__label">平均绩点</span>
                  <span class="record-stat__value num">
                    {{ averageGpaText }}
                    <span v-if="hasGrades" class="record-stat__unit">绩点</span>
                  </span>
                  <span class="record-stat__note">已出分课程 · 学分加权</span>
                </div>
                <div class="record-stat">
                  <span class="record-stat__label">专业排名</span>
                  <span class="record-stat__value num">
                    {{ rankText }}
                    <span
                      v-if="academic && academic.majorRank > 0"
                      class="record-stat__sub num"
                    >
                      / {{ academic.majorSize }}
                    </span>
                  </span>
                  <span class="record-stat__note">{{ rankNote }}</span>
                </div>
                <div class="record-stat">
                  <span class="record-stat__label">已获学分</span>
                  <span class="record-stat__value num">
                    {{ earnedCreditText }}
                    <span v-if="hasCreditPlan" class="record-stat__unit">学分</span>
                  </span>
                  <span class="record-stat__note">应修 {{ totalCreditText }} 学分</span>
                  <div
                    v-if="hasCreditPlan"
                    class="score-bar record-stat__bar"
                    role="img"
                    :aria-label="`学分进度 ${creditPercent.toFixed(0)}%`"
                  >
                    <div
                      class="score-bar__fill bar-grow"
                      style="--grow-delay: 120ms"
                      :style="{ width: `${creditPercent}%` }"
                    />
                  </div>
                </div>
                <div class="record-stat">
                  <span class="record-stat__label">出分进度</span>
                  <span class="record-stat__value num">
                    {{ gradedPlanText }}
                    <span v-if="academic" class="record-stat__unit">门</span>
                  </span>
                  <span class="record-stat__note">已出分 / 计划课程</span>
                </div>
                <div class="record-stat">
                  <span class="record-stat__label">挂科门数</span>
                  <span
                    class="record-stat__value num"
                    :class="{ 'record-stat__value--danger': (academic?.failedCount ?? 0) > 0 }"
                  >
                    {{ failedCountText }}
                    <span v-if="academic" class="record-stat__unit">门</span>
                  </span>
                  <span class="record-stat__note">成绩低于 60 分的已出分课程</span>
                </div>
              </div>
            </section>

            <section class="record-section">
              <div class="record-section__head">
                <h3 class="record-section__title">分数段分布</h3>
                <span class="record-section__hint">已出分 {{ bandTotal }} 门 · 占比按门数计算</span>
              </div>
              <div v-if="bandTotal > 0" class="band-list">
                <div v-for="band in bandRows" :key="band.name" class="band-row">
                  <span class="num band-row__name">{{ band.name }}</span>
                  <div
                    class="band-row__bar"
                    role="img"
                    :aria-label="`${band.name} ${band.value} 门，占 ${band.percent.toFixed(0)}%`"
                  >
                    <div
                      class="band-row__fill bar-grow"
                      :class="band.fillClass"
                      :style="{ width: band.width }"
                    />
                  </div>
                  <span class="num band-row__value">
                    {{ band.value }}<span class="band-row__unit">门</span>
                  </span>
                  <span class="num band-row__pct">{{ band.percent.toFixed(0) }}%</span>
                </div>
              </div>
              <p v-else class="record-inline-empty">
                暂无已出分成绩，出分后将按 90–100 / 80–89 / 70–79 / 60–69 / 不及格 五段展示分布。
              </p>
            </section>

            <section class="record-section">
              <div class="record-section__head">
                <h3 class="record-section__title">课程成绩</h3>
                <span class="record-section__hint">
                  共 {{ profileCourses.length }} 门 · 已出分 {{ gradedCourseCount }} 门
                </span>
              </div>
              <p v-if="profileCourses.length === 0" class="record-inline-empty">
                该学生暂无选课或培养计划课程记录。
              </p>
              <template v-else>
                <el-table
                  :data="profileCourses"
                  row-key="courseId"
                  max-height="300"
                  class="record-table"
                  style="width: 100%"
                >
                  <el-table-column label="课程" min-width="230">
                    <template #default="{ row }">
                      <div class="record-course">
                        <span class="record-course__name" :title="row.courseName">
                          {{ row.courseName }}
                        </span>
                        <span class="num record-course__code">{{ row.courseId }}</span>
                        <span class="plan-tag" :class="{ 'plan-tag--soft': !row.inPlan }">
                          {{ row.inPlan ? '计划内' : '计划外' }}
                        </span>
                      </div>
                    </template>
                  </el-table-column>
                  <el-table-column label="学时" width="72" align="center">
                    <template #default="{ row }">
                      <span class="num">{{ row.hours ?? '—' }}</span>
                    </template>
                  </el-table-column>
                  <el-table-column label="学分" width="72" align="center">
                    <template #default="{ row }">
                      <span class="num">{{ formatCredit(row.credit) }}</span>
                    </template>
                  </el-table-column>
                  <el-table-column label="成绩" width="84" align="center">
                    <template #default="{ row }">
                      <span class="num record-mark" :class="markClass(row)">
                        {{ row.mark !== null && row.mark !== undefined ? row.mark : '—' }}
                      </span>
                    </template>
                  </el-table-column>
                  <el-table-column label="绩点" width="76" align="center">
                    <template #default="{ row }">
                      <span class="num">{{ formatGradePoint(row.gradePoint) }}</span>
                    </template>
                  </el-table-column>
                  <el-table-column label="状态" width="94" align="center">
                    <template #default="{ row }">
                      <span class="pill" :class="coursePillClass(row)">
                        <span class="pill__dot" />{{ courseStatusLabel(row) }}
                      </span>
                    </template>
                  </el-table-column>
                </el-table>
                <p class="record-footnote">
                  状态口径：未出分＝尚未录入成绩；不及格＝低于 60 分；通过＝已出分且不低于 60 分。计划内标记表示课程属于该专业培养计划。
                </p>
              </template>
            </section>
          </template>

          <p v-else class="record-inline-empty record-inline-empty--tall">
            学业画像暂不可用，仅展示基础学籍信息。可点击上方「重试」再次加载。
          </p>
        </template>
      </div>

      <template #footer>
        <div class="record-footer">
          <span class="record-footer__hint">数据来自学籍库、选课与成绩记录</span>
          <el-button @click="detailVisible = false">关闭</el-button>
        </div>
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
  flex: 1 1 220px;
}

.filter-field--sm {
  min-width: 120px;
}

.filter-field__label {
  padding-left: 2px;
  font-size: 11px;
  letter-spacing: 0.04em;
  color: var(--ink-3);
}

.filter-field :deep(.el-input),
.filter-field :deep(.el-select) {
  width: 100%;
}

.filter-bar__actions {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-left: 4px;
}

.select-empty {
  margin: 0;
  padding: 16px 12px;
  text-align: center;
  font-size: 12px;
  line-height: 1.6;
  color: var(--ink-4);
}

.metric__note {
  overflow: visible;
  white-space: normal;
  line-height: 1.5;
}

.panel-note {
  font-size: 12px;
}

.pagination-hint {
  margin-right: auto;
  font-size: 12px;
}

.skeleton-wrap {
  padding: 22px;
}

/* ---------- 极光动效：图标 / 行入场 / 生长条 / 头像 ---------- */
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

.roster-table :deep(.el-table__row) {
  animation: aurora-row-enter 0.36s var(--ease-out) both;
}

.roster-table :deep(.el-table__row:nth-child(1)) {
  animation-delay: 0ms;
}

.roster-table :deep(.el-table__row:nth-child(2)) {
  animation-delay: 30ms;
}

.roster-table :deep(.el-table__row:nth-child(3)) {
  animation-delay: 60ms;
}

.roster-table :deep(.el-table__row:nth-child(4)) {
  animation-delay: 90ms;
}

.roster-table :deep(.el-table__row:nth-child(5)) {
  animation-delay: 120ms;
}

.roster-table :deep(.el-table__row:nth-child(6)) {
  animation-delay: 150ms;
}

.roster-table :deep(.el-table__row:nth-child(7)) {
  animation-delay: 180ms;
}

.roster-table :deep(.el-table__row:nth-child(8)) {
  animation-delay: 210ms;
}

.roster-table :deep(.el-table__row:nth-child(9)) {
  animation-delay: 240ms;
}

.roster-table :deep(.el-table__row:nth-child(10)) {
  animation-delay: 270ms;
}

.student-cell__avatar {
  transition: transform 200ms var(--ease-out), box-shadow 200ms var(--ease-out);
}

@media (hover: hover) {
  .student-cell:hover .student-cell__avatar {
    transform: scale(1.06);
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
  animation-delay: var(--grow-delay, 0ms);
}

.band-list .band-row:nth-child(1) .bar-grow {
  animation-delay: 60ms;
}

.band-list .band-row:nth-child(2) .bar-grow {
  animation-delay: 110ms;
}

.band-list .band-row:nth-child(3) .bar-grow {
  animation-delay: 160ms;
}

.band-list .band-row:nth-child(4) .bar-grow {
  animation-delay: 210ms;
}

.band-list .band-row:nth-child(5) .bar-grow {
  animation-delay: 260ms;
}

/* ---------- 名册表格 ---------- */
.roster-table :deep(td.el-table__cell) {
  padding: 13px 0;
}

.cell-code {
  letter-spacing: 0.05em;
  color: var(--ink-2);
}

.student-cell {
  display: flex;
  align-items: center;
  gap: 11px;
  min-width: 0;
}

.student-cell__avatar {
  flex: none;
  display: grid;
  place-items: center;
  width: 40px;
  height: 40px;
  border-radius: 50%;
  color: #ffffff;
  font-family: var(--font-serif);
  font-size: 16px;
  font-weight: 700;
  line-height: 1;
  box-shadow: 0 8px 16px -8px rgba(76, 78, 170, 0.6),
    inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.student-cell__main {
  display: flex;
  flex-direction: column;
  gap: 2px;
  min-width: 0;
}

.cell-name {
  font-weight: 600;
  letter-spacing: 0.01em;
  color: var(--ink);
}

.student-cell__meta {
  font-size: 11.5px;
  color: var(--ink-4);
}

.cell-mark {
  font-family: var(--font-serif);
  font-size: 16px;
  font-weight: 600;
  color: var(--ink);
}

.cell-unit {
  margin-left: 3px;
  font-size: 11.5px;
  color: var(--ink-4);
}

.major-cell {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 2px;
  min-width: 0;
}

.major-cell__name {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  max-width: 100%;
  color: var(--ink-2);
}

.major-cell__code {
  flex: none;
  font-size: 11.5px;
  color: var(--ink-4);
}

.row-actions {
  display: flex;
  flex-wrap: nowrap;
  justify-content: flex-end;
  gap: 4px 10px;
  white-space: nowrap;
}

.row-actions :deep(.el-button) {
  margin-left: 0;
  font-weight: 600;
  white-space: nowrap;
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

.form-section {
  margin-top: 6px;
  padding-top: 14px;
  border-top: 1px dashed var(--hairline);
}

.form-section__head {
  display: flex;
  align-items: baseline;
  gap: 8px;
  margin-bottom: 10px;
}

.form-section__title {
  font-family: var(--font-serif);
  font-size: 14px;
  font-weight: 600;
  color: var(--ink);
}

.form-section__hint {
  font-size: 11px;
  color: var(--ink-4);
}

.switch-line {
  display: flex;
  align-items: center;
  gap: 10px;
}

.form-hint {
  font-size: 11.5px;
  line-height: 1.6;
  color: var(--ink-4);
}

/* ==========================================================================
   学籍档案弹窗
   ========================================================================== */

.record-title {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.record-title__eyebrow {
  font-size: 9.5px;
  letter-spacing: 0.22em;
  color: var(--ink-4);
}

.record-title__main {
  font-family: var(--font-serif);
  font-size: 22px;
  font-weight: 600;
  line-height: 1.2;
  letter-spacing: 0.01em;
  color: var(--ink);
}

.record-scroll {
  max-height: 68vh;
  overflow-y: auto;
  padding-right: 6px;
  margin-right: -6px;
}

.record-loading {
  padding: 8px 0 20px;
}

.record-loading__hint {
  margin-top: 10px;
  font-size: 12px;
  color: var(--ink-4);
  text-align: center;
}

.record-alert {
  margin-bottom: 14px;
}

.record-alert__body {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  font-size: 12.5px;
  line-height: 1.6;
}

.record-identity {
  display: flex;
  align-items: center;
  gap: 15px;
  padding: 16px 18px;
  background: var(--paper-warm);
  border: 1px solid var(--hairline);
  border-left: 2px solid var(--brass);
  border-radius: var(--radius-m);
}

.record-identity__seal {
  flex: none;
  display: grid;
  place-items: center;
  width: 52px;
  height: 52px;
  background: var(--jade);
  color: var(--paper-warm);
  outline: 1px solid var(--paper-warm);
  outline-offset: -5px;
  border-radius: var(--radius-s);
  font-family: var(--font-serif);
  font-size: 25px;
  font-weight: 600;
  line-height: 1;
}

.record-identity__main {
  flex: 1;
  min-width: 0;
}

.record-identity__name-line {
  display: flex;
  align-items: baseline;
  gap: 10px;
  flex-wrap: wrap;
}

.record-identity__name {
  font-family: var(--font-serif);
  font-size: 21px;
  font-weight: 600;
  letter-spacing: 0.02em;
  color: var(--ink);
}

.record-identity__sno {
  font-size: 12px;
  letter-spacing: 0.06em;
  color: var(--ink-3);
}

.record-identity__meta {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 6px;
  margin-top: 4px;
  font-size: 12.5px;
  color: var(--ink-2);
}

.record-identity__code {
  font-size: 11.5px;
  color: var(--ink-4);
}

.meta-sep {
  color: var(--hairline-strong);
}

.record-identity__status {
  flex: none;
  display: flex;
  align-items: center;
  gap: 10px;
}

.record-seal {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 1px;
  min-width: 72px;
  padding: 5px 9px 6px;
  border: 1px solid currentColor;
  border-radius: var(--radius-s);
  box-shadow: inset 0 0 0 2px var(--paper-warm), inset 0 0 0 3px currentColor;
  color: var(--jade);
  transform: rotate(-1.2deg);
}

.record-seal__label {
  font-size: 8.5px;
  letter-spacing: 0.18em;
  opacity: 0.8;
}

.record-seal__value {
  font-family: var(--font-serif);
  font-size: 15px;
  font-weight: 600;
  letter-spacing: 0.04em;
  line-height: 1.2;
}

.record-seal--ok {
  color: var(--jade);
}

.record-seal--good {
  color: var(--info);
}

.record-seal--warn {
  color: var(--warn);
}

.record-seal--danger {
  color: var(--seal);
}

.record-seal--neutral {
  color: var(--ink-4);
}

.record-section {
  margin-top: 16px;
}

.record-section__head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 12px;
  margin-bottom: 8px;
}

.record-section__headline {
  display: flex;
  align-items: center;
  gap: 9px;
  min-width: 0;
}

.record-section__title {
  font-family: var(--font-serif);
  font-size: 14.5px;
  font-weight: 600;
  letter-spacing: 0.01em;
  color: var(--ink);
}

.record-section__title::before {
  content: "";
  display: inline-block;
  width: 4px;
  height: 4px;
  margin-right: 7px;
  vertical-align: 2px;
  border-radius: 50%;
  background: var(--brass);
}

.record-section__hint {
  font-size: 11.5px;
  color: var(--ink-4);
  text-align: right;
}

.record-stats {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  background: var(--surface);
  border: 1px solid var(--hairline);
  border-radius: var(--radius-m);
  overflow: hidden;
}

.record-stat {
  min-width: 0;
  padding: 11px 14px 10px;
  border-left: 1px solid var(--hairline);
  border-top: 1px solid var(--hairline);
}

.record-stat:nth-child(-n + 3) {
  border-top: 0;
}

.record-stat:nth-child(3n + 1) {
  border-left: 0;
}

.record-stat__label {
  display: block;
  font-size: 11.5px;
  letter-spacing: 0.02em;
  color: var(--ink-3);
}

.record-stat__value {
  display: flex;
  align-items: baseline;
  gap: 4px;
  margin-top: 4px;
  font-family: var(--font-serif);
  font-size: 24px;
  font-weight: 600;
  line-height: 1.1;
  color: var(--ink);
}

.record-stat__value--danger {
  color: var(--danger);
}

.record-stat__unit,
.record-stat__sub {
  font-family: var(--font-sans);
  font-size: 11.5px;
  font-weight: 400;
  letter-spacing: 0;
  color: var(--ink-4);
}

.record-stat__note {
  display: block;
  margin-top: 4px;
  font-size: 11px;
  color: var(--ink-4);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.record-stat__bar {
  margin-top: 8px;
}

.band-list {
  display: flex;
  flex-direction: column;
  gap: 7px;
  padding: 12px 14px;
  background: var(--surface);
  border: 1px solid var(--hairline);
  border-radius: var(--radius-m);
}

.band-row {
  display: grid;
  grid-template-columns: 62px minmax(0, 1fr) 56px 44px;
  align-items: center;
  gap: 10px;
}

.band-row__name {
  font-size: 11.5px;
  color: var(--ink-3);
}

.band-row__bar {
  height: 7px;
  background: var(--paper-deep);
  border-radius: 4px;
  overflow: hidden;
}

.band-row__fill {
  display: block;
  height: 100%;
  border-radius: 4px;
  background: var(--jade);
  transition: width 0.6s var(--ease-out);
}

.band-row__fill--mid {
  background: var(--jade);
  opacity: 0.72;
}

.band-row__fill--warn {
  background: var(--brass);
}

.band-row__fill--danger {
  background: var(--seal);
}

.band-row__value {
  font-size: 12.5px;
  font-weight: 600;
  color: var(--ink-2);
  text-align: right;
}

.band-row__unit {
  margin-left: 2px;
  font-size: 10.5px;
  font-weight: 400;
  color: var(--ink-4);
}

.band-row__pct {
  font-size: 11.5px;
  color: var(--ink-4);
  text-align: right;
}

.record-table {
  border: 1px solid var(--hairline);
  border-radius: var(--radius-m);
  overflow: hidden;
}

.record-table :deep(th.el-table__cell) {
  background: var(--paper-warm);
}

.record-course {
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
}

.record-course__name {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  color: var(--ink);
}

.record-course__code {
  flex: none;
  font-size: 11px;
  color: var(--ink-4);
}

.plan-tag {
  flex: none;
  padding: 0 5px;
  font-size: 10px;
  line-height: 16px;
  letter-spacing: 0.02em;
  color: var(--brass);
  border: 1px solid var(--brass);
  border-radius: 2px;
}

.plan-tag--soft {
  color: var(--ink-4);
  border-color: var(--hairline-strong);
}

.record-mark {
  font-family: var(--font-serif);
  font-size: 15px;
  font-weight: 600;
  color: var(--ink);
}

.record-mark--warn {
  color: var(--warn);
}

.record-mark--danger {
  color: var(--danger);
}

.record-footnote {
  margin-top: 8px;
  font-size: 11px;
  line-height: 1.65;
  color: var(--ink-4);
}

.record-inline-empty {
  margin: 0;
  padding: 18px 14px;
  text-align: center;
  font-size: 12.5px;
  line-height: 1.7;
  color: var(--ink-3);
  border: 1px dashed var(--hairline);
  border-radius: var(--radius-m);
}

.record-inline-empty--tall {
  margin-top: 16px;
  padding: 30px 16px;
}

.record-footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}

.record-footer__hint {
  font-size: 11.5px;
  color: var(--ink-4);
}

@media (max-width: 760px) {
  .record-identity {
    flex-wrap: wrap;
  }

  .record-identity__status {
    width: 100%;
    justify-content: flex-start;
  }

  .record-stats {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .record-stat {
    border-top: 1px solid var(--hairline);
    border-left: 1px solid var(--hairline);
  }

  .record-stat:nth-child(-n + 2) {
    border-top: 0;
  }

  .record-stat:nth-child(odd) {
    border-left: 0;
  }

  .record-stat:nth-child(even) {
    border-left: 1px solid var(--hairline);
  }

  .record-section__head {
    flex-wrap: wrap;
  }

  .band-row {
    grid-template-columns: 58px minmax(0, 1fr) 52px 40px;
    gap: 8px;
  }

  .record-section__hint {
    text-align: left;
  }
}
</style>

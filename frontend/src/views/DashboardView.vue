<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref } from 'vue'
import type { Component, Ref } from 'vue'
import { useRouter } from 'vue-router'
import {
  AlarmClock,
  ArrowRight,
  Calendar,
  CreditCard,
  DataAnalysis,
  Document,
  EditPen,
  Medal,
  Notebook,
  Refresh,
  School,
  Tickets,
  Trophy,
  UserFilled,
} from '@element-plus/icons-vue'
import * as echarts from 'echarts/core'
import { LineChart, PieChart } from 'echarts/charts'
import { GridComponent, LegendComponent, TitleComponent, TooltipComponent } from 'echarts/components'
import { CanvasRenderer } from 'echarts/renderers'
import type { EChartsType } from 'echarts/core'
import {
  AURORA,
  AURORA_SERIES,
  MOTION,
  axisStyle,
  chartEnter,
  glowLineStyle,
  lineMotion,
  pieMotion,
  tooltipStyle,
} from '../utils/auroraChart'
import { useCountUp } from '../composables/useCountUp'
import { dashboardApi, studentApi } from '../api'
import { useUserStore } from '../stores/user'
import type {
  DashboardCharts,
  DashboardInsights,
  DashboardOverview,
  StudentProfile,
} from '../types'

const router = useRouter()
const userStore = useUserStore()

const loading = ref(false)
const error = ref('')
const updatedAt = ref('')
const progressReady = ref(false)

const overview = ref<DashboardOverview | null>(null)
const charts = ref<DashboardCharts | null>(null)
const insights = ref<DashboardInsights | null>(null)
const profile = ref<StudentProfile | null>(null)

const majorWrapEl = ref<HTMLDivElement>()
const distributionWrapEl = ref<HTMLDivElement>()

echarts.use([
  LineChart,
  PieChart,
  GridComponent,
  LegendComponent,
  TitleComponent,
  TooltipComponent,
  CanvasRenderer,
])

let majorChart: EChartsType | null = null
let distributionChart: EChartsType | null = null
let resizeObserver: ResizeObserver | null = null

const isStudent = computed(() => userStore.isStudent)
const isTeacher = computed(() => userStore.isTeacher)
const isAdmin = computed(() => userStore.isAdmin)
const showInsights = computed(() => !isStudent.value)

/** 教师视角：本人教学班的选课人数（课程名 → 选课人数） */
const myClassRows = computed(() =>
  [...(charts.value?.selectionsByCourse ?? [])].sort((a, b) => b.value - a.value),
)
const myClassMax = computed(() => myClassRows.value.reduce((max, row) => Math.max(max, row.value), 0))

const pageDesc = computed(() => {
  if (isStudent.value) return '学分、绩点、排名与每一门课的去向，都在这一页如实记录。'
  if (isTeacher.value) return '仅统计本人任课的教学班：出分进度、成绩结构与需要关注的学生，一屏掌握。'
  return '全校学籍与成绩的当前快照，按专业、课程与学生三个层面汇总。'
})

const eyebrow = computed(() => {
  if (isStudent.value) return 'STUDENT DESK'
  if (isTeacher.value) return 'FACULTY DESK'
  return 'ACADEMIC REGISTRY'
})

const greeting = computed(() => {
  const hour = new Date().getHours()
  if (hour < 6) return '夜深了'
  if (hour < 12) return '上午好'
  if (hour < 14) return '中午好'
  if (hour < 18) return '下午好'
  return '晚上好'
})

const today = computed(() =>
  new Date().toLocaleDateString('zh-CN', {
    year: 'numeric',
    month: 'long',
    day: 'numeric',
    weekday: 'long',
  }),
)

/* ------------------------------ KPI 指标卡 ------------------------------ */

type MetricTone = 'is-violet' | 'is-pink' | 'is-cyan' | 'is-mint' | 'is-amber'

interface MetricDelta {
  tone: 'up' | 'down' | 'flat'
  text: string
}

interface MetricItem {
  label: string
  display: Ref<string>
  unit: string
  note: string
  icon: string
  tone: MetricTone
  delta?: MetricDelta
}

const iconMap: Record<string, Component> = {
  students: UserFilled,
  courses: Notebook,
  selections: Tickets,
  average: DataAnalysis,
  pending: AlarmClock,
  gpa: Medal,
  credit: CreditCard,
  rank: Trophy,
}

const pendingTotal = computed(() =>
  (insights.value?.ungradedCourses ?? []).reduce((sum, item) => sum + item.ungradedCount, 0),
)

/* ------------------------------ KPI 数字滚动计数 ------------------------------ */

const studentScoreRaw = useCountUp(
  () => profile.value?.academic.averageScore ?? null,
  { decimals: 1, delay: 140 },
)
const studentGpaRaw = useCountUp(
  () => profile.value?.academic.averageGradePoint ?? null,
  { decimals: 2, delay: 200 },
)
const studentCreditRaw = useCountUp(
  () => profile.value?.academic.earnedCredit ?? null,
  { decimals: 0, delay: 260 },
)
const studentRankRaw = useCountUp(
  () => {
    const academic = profile.value?.academic
    return academic && academic.majorRank > 0 ? academic.majorRank : null
  },
  { decimals: 0, delay: 320, placeholder: '—' },
)

const studentCountRaw = useCountUp(
  () => overview.value?.studentCount ?? null,
  { separator: true, delay: 140 },
)
const courseCountRaw = useCountUp(
  () => overview.value?.courseCount ?? null,
  { separator: true, delay: 200 },
)
const selectionCountRaw = useCountUp(
  () => overview.value?.selectionCount ?? null,
  { separator: true, delay: 260 },
)
const overallScoreRaw = useCountUp(
  () => overview.value?.averageScore ?? null,
  { decimals: 1, delay: 320 },
)
const pendingRaw = useCountUp(() => pendingTotal.value, { separator: true, delay: 380 })

function stripNumber(raw: Ref<string>): number {
  const n = Number(raw.value.replace(/,/g, ''))
  return Number.isFinite(n) ? n : NaN
}

function scoreText(raw: Ref<string>): Ref<string> {
  return computed(() => {
    const n = stripNumber(raw)
    return Number.isFinite(n) ? fmtScore(n) : '—'
  })
}

function pointText(raw: Ref<string>): Ref<string> {
  return computed(() => {
    const n = stripNumber(raw)
    return Number.isFinite(n) ? fmtPoint(n) : '—'
  })
}

function numberText(raw: Ref<string>): Ref<string> {
  return computed(() => {
    const n = stripNumber(raw)
    return Number.isFinite(n) ? fmtNumber(n) : '—'
  })
}

function countText(raw: Ref<string>): Ref<string> {
  return computed(() => {
    const n = stripNumber(raw)
    return Number.isFinite(n) ? fmtInt(n) : '—'
  })
}

const metrics = computed<MetricItem[]>(() => {
  if (isStudent.value) {
    const academic = profile.value?.academic
    if (!academic) return []
    const scoreUp = academic.averageScore >= 60
    const gpaUp = academic.averageGradePoint >= 3
    const rankTop =
      academic.majorRank > 0 && academic.majorSize > 0 && academic.majorRank / academic.majorSize <= 0.3
    return [
      {
        label: '平均分',
        display: scoreText(studentScoreRaw),
        unit: '分',
        note: `已出分 ${academic.gradedCount} 门`,
        icon: 'average',
        tone: 'is-violet',
        delta: scoreUp
          ? { tone: 'up', text: '达标' }
          : { tone: 'down', text: '待提升' },
      },
      {
        label: '平均绩点',
        display: pointText(studentGpaRaw),
        unit: '',
        note: '五分制 · 按学分加权',
        icon: 'gpa',
        tone: 'is-cyan',
        delta: gpaUp
          ? { tone: 'up', text: '优良' }
          : { tone: 'flat', text: '积累中' },
      },
      {
        label: '已获学分',
        display: numberText(studentCreditRaw),
        unit: '分',
        note: `计划 ${fmtNumber(academic.totalCredit)} 分`,
        icon: 'credit',
        tone: 'is-mint',
        delta: { tone: 'flat', text: `进度 ${progressRatio(academic.earnedCredit, academic.totalCredit)}%` },
      },
      {
        label: '专业排名',
        display: studentRankRaw,
        unit: academic.majorRank > 0 ? `/ ${academic.majorSize}` : '',
        note: academic.majorRank > 0 ? profile.value?.student.majorName ?? '' : '暂无可排名成绩',
        icon: 'rank',
        tone: 'is-amber',
        delta:
          academic.majorRank > 0
            ? rankTop
              ? { tone: 'up', text: '前列' }
              : { tone: 'flat', text: '追赶中' }
            : undefined,
      },
    ]
  }

  const data = overview.value
  if (!data) return []
  const avgUp = data.averageScore >= 60
  return [
    {
      label: isTeacher.value ? '修读学生' : '在册学生',
      display: countText(studentCountRaw),
      unit: '人',
      note: isTeacher.value ? `来自 ${data.majorCount} 个专业` : `覆盖 ${data.majorCount} 个专业`,
      icon: 'students',
      tone: 'is-cyan',
    },
    {
      label: isTeacher.value ? '我的课程' : '开设课程',
      display: countText(courseCountRaw),
      unit: '门',
      note: isTeacher.value ? '本人任课的教学班' : `授课教师 ${data.teacherCount} 位`,
      icon: 'courses',
      tone: 'is-violet',
    },
    {
      label: '选课记录',
      display: countText(selectionCountRaw),
      unit: '条',
      note: `已出分 ${fmtInt(data.gradedCount)} 条`,
      icon: 'selections',
      tone: 'is-pink',
    },
    {
      label: isTeacher.value ? '教学班平均分' : '全校平均分',
      display: scoreText(overallScoreRaw),
      unit: '分',
      note: isTeacher.value ? '按本人课程已出分成绩计算' : '按已出分成绩计算',
      icon: 'average',
      tone: 'is-mint',
      delta: avgUp
        ? { tone: 'up', text: '达标' }
        : { tone: 'down', text: '待提升' },
    },
    {
      label: '待录成绩',
      display: countText(pendingRaw),
      unit: '人次',
      note: pendingTotal.value > 0 ? '存在未出分课程' : '本学期已全部出分',
      icon: 'pending',
      tone: 'is-amber',
      delta: pendingTotal.value > 0
        ? { tone: 'down', text: '待录' }
        : { tone: 'flat', text: '已清' },
    },
  ]
})

function deltaClass(tone: 'up' | 'down' | 'flat'): string {
  if (tone === 'down') return 'metric__delta is-down'
  if (tone === 'flat') return 'metric__delta is-flat'
  return 'metric__delta'
}

const majorRows = computed(() => insights.value?.majorStats ?? [])

const standingTones: Record<string, string> = {
  Excellent: 'pill--success',
  Good: 'pill--info',
  Attention: 'pill--warn',
  HighRisk: 'pill--danger',
}

const standingColors: Record<string, string> = {
  优秀: 'var(--ok)',
  良好: 'var(--jade)',
  关注: 'var(--warn)',
  高风险: 'var(--seal)',
}

const standingTotal = computed(() =>
  (insights.value?.standingSummary ?? []).reduce((sum, item) => sum + item.value, 0),
)

const pendingCourses = computed(() => (profile.value?.courses ?? []).filter((c) => !c.hasMark))

function standingClass(standing?: string): string {
  return standingTones[standing ?? ''] ?? 'pill--neutral'
}

function standingColor(name: string): string {
  return standingColors[name] ?? 'var(--ink-3)'
}

/* ------------------------------ 环形图图例 ------------------------------ */

const bandPalette: Record<string, string> = {
  优秀: AURORA.emerald,
  良好: AURORA.violet,
  中等: AURORA.blue,
  及格: AURORA.amber,
  不及格: AURORA.red,
}

function bandColor(name: string, index: number): string {
  return bandPalette[name] ?? AURORA_SERIES[index % AURORA_SERIES.length]
}

const donutLegend = computed(() => {
  const bands = charts.value?.scoreDistribution ?? []
  const total = bands.reduce((sum, band) => sum + band.value, 0)
  return bands.map((band, index) => ({
    name: band.name,
    value: band.value,
    pct: total ? Math.round((band.value / total) * 100) : 0,
    color: bandColor(band.name, index),
  }))
})

/* ------------------------------ 格式化工具 ------------------------------ */

function fmtInt(value: number | null | undefined): string {
  return Number(value ?? 0).toLocaleString('zh-CN')
}

function fmtNumber(value: number | null | undefined): string {
  const num = Number(value ?? 0)
  return Number.isInteger(num) ? String(num) : num.toFixed(1)
}

function fmtScore(value: number | null | undefined): string {
  const num = Number(value ?? 0)
  return Number.isInteger(num) ? String(num) : num.toFixed(1)
}

function fmtPoint(value: number | null | undefined): string {
  return Number(value ?? 0).toFixed(2)
}

function bandRatio(value: number, total: number): number {
  if (!total) return 0
  return Math.max(2, Math.round((value / total) * 100))
}

function progressRatio(graded: number, total: number): number {
  if (!total) return 0
  return Math.min(100, Math.round((graded / total) * 100))
}

/* ------------------------------ 数据加载 ------------------------------ */

async function load(): Promise<void> {
  loading.value = true
  error.value = ''
  try {
    if (isStudent.value) {
      profile.value = await studentApi.myProfile()
    } else {
      const [overviewResult, chartsResult, insightsResult] = await Promise.allSettled([
        dashboardApi.overview(),
        dashboardApi.charts(),
        dashboardApi.insights(),
      ])

      if (overviewResult.status === 'fulfilled') {
        overview.value = overviewResult.value
      } else {
        throw overviewResult.reason
      }
      charts.value = chartsResult.status === 'fulfilled' ? chartsResult.value : null
      insights.value = insightsResult.status === 'fulfilled' ? insightsResult.value : null
    }
    updatedAt.value = new Date().toLocaleTimeString('zh-CN', {
      hour: '2-digit',
      minute: '2-digit',
    })
  } catch (err) {
    error.value = err instanceof Error ? err.message : '数据加载失败，请稍后重试。'
  } finally {
    loading.value = false
    await nextTick()
    renderCharts()
    requestAnimationFrame(() => {
      progressReady.value = true
    })
  }
}

function renderCharts(): void {
  if (isStudent.value) return

  // 专业学业概览为全校口径，仅管理员渲染；教师改为查看本人教学班选课分布
  if (isAdmin.value && majorWrapEl.value && majorRows.value.length > 0) {
    if (!majorChart) {
      majorChart = echarts.init(majorWrapEl.value)
      resizeObserver?.observe(majorWrapEl.value)
    }
    majorChart.setOption(
      {
        ...chartEnter(MOTION.enter, 120),
        grid: { left: 6, right: 14, top: 40, bottom: 4, containLabel: true },
        tooltip: { trigger: 'axis', ...tooltipStyle },
        legend: {
          top: 0,
          right: 0,
          itemWidth: 12,
          itemHeight: 8,
          itemGap: 16,
          textStyle: { color: AURORA.inkSoft, fontSize: 11.5 },
        },
        xAxis: {
          type: 'category',
          data: majorRows.value.map((row) => row.majorName),
          ...axisStyle,
          axisLine: { show: false },
        },
        yAxis: {
          type: 'value',
          max: 100,
          ...axisStyle,
        },
        series: [
          {
            name: '平均分',
            type: 'line',
            data: majorRows.value.map((row) => Number(Number(row.averageScore).toFixed(1))),
            ...lineMotion(AURORA.violet, 0, { areaAlpha: 0.42 }),
            lineStyle: glowLineStyle(AURORA.violet, 3),
            label: {
              show: true,
              position: 'top',
              color: AURORA.inkSoft,
              fontSize: 11,
            },
          },
          {
            name: '及格率 %',
            type: 'line',
            data: majorRows.value.map((row) => Number(row.passRate)),
            ...lineMotion(AURORA.cyan, 1, { areaAlpha: 0.16 }),
            lineStyle: glowLineStyle(AURORA.cyan, 2.5),
          },
        ],
      },
      true,
    )
  }

  const bands = charts.value?.scoreDistribution ?? []
  if (distributionWrapEl.value && bands.length > 0) {
    if (!distributionChart) {
      distributionChart = echarts.init(distributionWrapEl.value)
      resizeObserver?.observe(distributionWrapEl.value)
    }
    distributionChart.setOption(
      {
        ...chartEnter(MOTION.enter, 160),
        tooltip: { trigger: 'item', ...tooltipStyle },
        title: {
          text: fmtScore(overview.value?.averageScore),
          subtext: isTeacher.value ? '教学班平均分' : '全校平均分',
          left: 'center',
          top: '35%',
          textStyle: {
            fontFamily: 'inherit',
            fontSize: 30,
            fontWeight: 800,
            color: AURORA.ink,
          },
          subtextStyle: { color: AURORA.inkSoft, fontSize: 11 },
        },
        series: [
          {
            type: 'pie',
            radius: ['56%', '74%'],
            center: ['50%', '50%'],
            avoidLabelOverlap: true,
            padAngle: 2,
            itemStyle: { borderColor: '#ffffff', borderWidth: 3, borderRadius: 6 },
            label: { show: false },
            emphasis: { scaleSize: 5 },
            ...pieMotion(MOTION.enter, 160),
            data: bands.map((band, index) => ({
              name: band.name,
              value: band.value,
              itemStyle: { color: bandColor(band.name, index) },
            })),
          },
        ],
      },
      true,
    )
  }
}

function go(path: string): void {
  router.push(path)
}

function handleResize(): void {
  majorChart?.resize()
  distributionChart?.resize()
}

onMounted(() => {
  load()
  resizeObserver = new ResizeObserver(handleResize)
  if (majorWrapEl.value) resizeObserver.observe(majorWrapEl.value)
  if (distributionWrapEl.value) resizeObserver.observe(distributionWrapEl.value)
})

onBeforeUnmount(() => {
  resizeObserver?.disconnect()
  majorChart?.dispose()
  distributionChart?.dispose()
  majorChart = null
  distributionChart = null
})
</script>

<template>
  <div class="app-page dash-page">
    <!-- 问候区 -->
    <section class="dash-hero rise-in">
      <div class="dash-hero__main">
        <p class="dash-hero__eyebrow">{{ eyebrow }}</p>
        <h1 class="dash-hero__title">
          {{ greeting }}，<span class="grad-text">{{ userStore.displayName }}</span>
        </h1>
        <p class="dash-hero__desc">
          <span class="dash-hero__date-chip">
            <el-icon><Calendar /></el-icon>
            {{ today }}
          </span>
          <span class="dash-hero__sep">｜</span>
          {{ pageDesc }}
        </p>

        <div class="dash-hero__actions">
          <template v-if="isStudent">
            <el-button type="primary" @click="go('/score/transcript')">
              <el-icon><Document /></el-icon>
              我的成绩单
            </el-button>
            <el-button @click="go('/training/selection')">选课中心</el-button>
          </template>
          <template v-else>
            <el-button type="primary" @click="go('/score/entry')">
              <el-icon><EditPen /></el-icon>
              录入成绩
            </el-button>
            <el-button v-if="!isTeacher" @click="go('/basic/student')">
              <el-icon><School /></el-icon>
              学生档案
            </el-button>
          </template>
        </div>
      </div>

      <div class="dash-hero__date">
        <p class="dash-hero__date-day">{{ today }}</p>
        <p class="dash-hero__date-meta">
          <span class="num">{{ updatedAt || '—' }}</span>
          <span class="dash-hero__dot" />
          数据更新
        </p>
        <button class="dash-hero__refresh" type="button" :disabled="loading" @click="load">
          <el-icon :class="{ 'is-spinning': loading }"><Refresh /></el-icon>
          重新载入
        </button>
      </div>
    </section>

    <div v-if="error" class="panel dash-error">
      <div class="empty-block">
        <p class="empty-block__title">数据未能载入</p>
        <p class="empty-block__desc">{{ error }}</p>
        <el-button :loading="loading" @click="load">重试</el-button>
      </div>
    </div>

    <template v-else>
      <!-- KPI 四/五卡 -->
      <section v-if="metrics.length" class="metric-strip stagger" :style="{ '--cols': String(metrics.length) }">
        <div v-for="item in metrics" :key="item.label" class="metric metric--rich hover-lift">
          <span class="metric__icon" :class="item.tone">
            <el-icon><component :is="iconMap[item.icon]" /></el-icon>
          </span>
          <div class="metric__body">
            <div class="metric__top">
              <span class="metric__label">{{ item.label }}</span>
              <span v-if="item.delta" :class="deltaClass(item.delta.tone)">
                {{ item.delta.text }}
              </span>
            </div>
            <p class="metric__value">{{ item.display.value }}<span class="metric__unit">{{ item.unit }}</span></p>
            <p class="metric__note">{{ item.note }}</p>
          </div>
        </div>
      </section>

      <!-- 学生视角：课程成绩 + 学业档案 -->
      <div v-if="isStudent" class="dash-grid">
        <article class="panel dash-col-7 rise-in hover-lift" style="--rise-delay: 120ms">
          <header class="panel__head">
            <div class="panel__titles">
              <h2 class="panel__title">课程成绩</h2>
              <p class="panel__sub">
                共 {{ profile?.courses.length ?? 0 }} 门 ·
                待出分 {{ pendingCourses.length }} 门
              </p>
            </div>
            <div class="panel__actions">
              <el-button link type="primary" @click="go('/training/selection')">选课记录</el-button>
            </div>
          </header>
          <div class="panel__body panel__body--flush">
            <el-table
              v-if="profile && profile.courses.length"
              :data="profile.courses"
              max-height="420"
              class="dash-table"
            >
              <el-table-column prop="courseName" label="课程" min-width="180">
                <template #default="{ row }">
                  <div class="course-cell">
                    <span class="course-cell__name">{{ row.courseName }}</span>
                    <span v-if="row.inPlan" class="course-cell__plan">培养计划</span>
                  </div>
                </template>
              </el-table-column>
              <el-table-column label="学分" width="80" align="right">
                <template #default="{ row }">
                  <span class="num">{{ fmtNumber(row.credit) }}</span>
                </template>
              </el-table-column>
              <el-table-column label="成绩" width="92" align="right">
                <template #default="{ row }">
                  <span v-if="row.hasMark" class="num score-cell" :class="{ 'score-cell--fail': !row.passed }">
                    {{ row.mark }}
                  </span>
                  <span v-else class="text-soft">—</span>
                </template>
              </el-table-column>
              <el-table-column label="绩点" width="80" align="right">
                <template #default="{ row }">
                  <span v-if="row.gradePoint != null" class="num">{{ Number(row.gradePoint).toFixed(2) }}</span>
                  <span v-else class="text-soft">—</span>
                </template>
              </el-table-column>
              <el-table-column label="状态" width="96" align="right">
                <template #default="{ row }">
                  <span v-if="!row.hasMark" class="pill pill--neutral">未出分</span>
                  <span v-else-if="row.passed" class="pill pill--success">通过</span>
                  <span v-else class="pill pill--danger">不及格</span>
                </template>
              </el-table-column>
            </el-table>
            <div v-else-if="!loading" class="empty-block">
              <p class="empty-block__title">还没有课程记录</p>
              <p class="empty-block__desc">前往选课中心选择本学期课程，成绩发布后会在这里出现。</p>
              <el-button @click="go('/training/selection')">去选课</el-button>
            </div>
          </div>
        </article>

        <aside class="panel dash-col-5 rise-in hover-lift" style="--rise-delay: 200ms">
          <header class="panel__head">
            <div class="panel__titles">
              <h2 class="panel__title">学业档案</h2>
              <p class="panel__sub">按已出分成绩实时计算</p>
            </div>
            <span
              v-if="profile"
              class="pill"
              :class="standingClass(profile.academic.standing)"
            >
              {{ profile.academic.standingLabel }}
            </span>
          </header>
          <div class="panel__body">
            <template v-if="profile">
              <div class="profile-facts">
                <div class="profile-fact profile-fact--major">
                  <span class="profile-fact__label">专业</span>
                  <span class="profile-fact__value">{{ profile.student.majorName ?? '—' }}</span>
                </div>
                <div class="profile-fact">
                  <span class="profile-fact__label">专业排名</span>
                  <span class="profile-fact__value num">
                    {{ profile.academic.majorRank > 0 ? `${profile.academic.majorRank} / ${profile.academic.majorSize}` : '—' }}
                  </span>
                </div>
                <div class="profile-fact">
                  <span class="profile-fact__label">挂科门数</span>
                  <span class="profile-fact__value num" :class="{ 'text-danger': profile.academic.failedCount > 0 }">
                    {{ profile.academic.failedCount }}
                  </span>
                </div>
              </div>

              <div class="profile-progress">
                <div class="profile-progress__head">
                  <span>学分进度</span>
                  <span class="num">
                    {{ fmtNumber(profile.academic.earnedCredit) }} / {{ fmtNumber(profile.academic.totalCredit) }}
                  </span>
                </div>
                <div class="profile-progress__track">
                  <div
                    class="profile-progress__fill"
                    :style="{
                      width: progressReady
                        ? `${progressRatio(profile.academic.earnedCredit, profile.academic.totalCredit)}%`
                        : '0%',
                    }"
                  />
                </div>
                <p class="profile-progress__note">
                  已出分 {{ profile.academic.gradedCount }} 门 ·
                  计划 {{ profile.academic.plannedCount }} 门
                </p>
              </div>

              <div class="band-list">
                <p class="band-list__title">成绩分布</p>
                <div v-for="band in profile.bands" :key="band.name" class="band-row">
                  <span class="band-row__name">{{ band.name }}</span>
                  <div class="band-row__track">
                    <div
                      class="band-row__fill"
                      :style="{
                        width: progressReady
                          ? `${bandRatio(band.value, profile.academic.gradedCount)}%`
                          : '0%',
                      }"
                    />
                  </div>
                  <span class="band-row__value num">{{ band.value }}</span>
                </div>
              </div>
            </template>
            <div v-else-if="!loading" class="empty-block">
              <p class="empty-block__title">档案尚未生成</p>
              <p class="empty-block__desc">完成选课并录入成绩后，这里会生成你的学业画像。</p>
            </div>
          </div>
        </aside>
      </div>

      <!-- 教师/管理员视角：图表 + 学业洞察 -->
      <template v-else>
        <div class="dash-grid">
          <article v-if="isAdmin" class="panel dash-col-7 rise-in hover-lift" style="--rise-delay: 120ms">
            <header class="panel__head">
              <div class="panel__titles">
                <h2 class="panel__title">专业学业概览</h2>
                <p class="panel__sub">平均分与及格率 · 数据来自已出分成绩</p>
              </div>
              <div class="panel__actions">
                <span class="dash-legend-note">单位：分 / %</span>
              </div>
            </header>
            <div class="panel__body">
              <div v-if="majorRows.length" ref="majorWrapEl" class="chart-box" />
              <div v-else class="empty-block">
                <p class="empty-block__title">暂无专业成绩数据</p>
                <p class="empty-block__desc">录入成绩后，这里会按专业汇总均分与及格率。</p>
              </div>
            </div>
          </article>

          <article v-else class="panel dash-col-7 rise-in hover-lift my-class-panel" style="--rise-delay: 120ms">
            <header class="panel__head">
              <div class="panel__titles">
                <h2 class="panel__title">我的教学班</h2>
                <p class="panel__sub">
                  仅统计本人任课课程 · 共 {{ myClassRows.length }} 个教学班 ·
                  修读 {{ overview?.studentCount ?? 0 }} 人
                </p>
              </div>
              <div class="panel__actions">
                <el-button link type="primary" @click="go('/score/entry')">成绩录入</el-button>
              </div>
            </header>
            <div class="panel__body">
              <ul v-if="myClassRows.length" class="my-class-list">
                <li v-for="row in myClassRows" :key="row.name" class="my-class-row">
                  <span class="my-class-row__name">{{ row.name }}</span>
                  <span class="my-class-row__track">
                    <span
                      class="my-class-row__fill"
                      :style="{
                        width: progressReady && myClassMax ? `${Math.max(6, Math.round((row.value / myClassMax) * 100))}%` : '0%',
                      }"
                    />
                  </span>
                  <span class="my-class-row__count num">{{ row.value }} 人</span>
                </li>
              </ul>
              <div v-else class="empty-block">
                <p class="empty-block__title">您暂未任教任何课程</p>
                <p class="empty-block__desc">如需分配教学班，请联系教务管理员在课程管理中设置任课教师。</p>
              </div>
            </div>
          </article>

          <article class="panel dash-col-5 rise-in hover-lift" style="--rise-delay: 200ms">
            <header class="panel__head">
              <div class="panel__titles">
                <h2 class="panel__title">成绩分布</h2>
                <p class="panel__sub">
                  {{ isTeacher ? '本人教学班按分数段统计已出分成绩' : '按分数段统计已出分成绩' }}
                </p>
              </div>
            </header>
            <div class="panel__body">
              <div v-if="donutLegend.length" class="donut-layout">
                <div ref="distributionWrapEl" class="donut-canvas" />
                <ul class="donut-legend">
                  <li v-for="item in donutLegend" :key="item.name" class="donut-legend__row">
                    <span class="donut-legend__dot" :style="{ background: item.color }" />
                    <span class="donut-legend__name">{{ item.name }}</span>
                    <span class="donut-legend__value num">{{ item.value }}</span>
                    <span class="donut-legend__pct num">{{ item.pct }}%</span>
                  </li>
                </ul>
              </div>
              <div v-else class="empty-block">
                <p class="empty-block__title">暂无成绩分布</p>
                <p class="empty-block__desc">教师录入成绩后，这里会呈现分数段结构。</p>
              </div>
            </div>
          </article>
        </div>

        <section v-if="showInsights && insights" class="insight-grid stagger">
          <article class="panel hover-lift">
            <header class="panel__head">
              <div class="panel__titles">
                <h2 class="panel__title">优秀学生榜</h2>
                <p class="panel__sub">
                  {{ isTeacher ? '本人教学班已出分 ≥ 1 门 · 按平均分' : '已出分不少于 3 门 · 按平均分' }}
                </p>
              </div>
              <span class="dash-count num">{{ insights.topStudents.length }}</span>
            </header>
            <div class="panel__body">
              <ol v-if="insights.topStudents.length" class="rank-list">
                <li
                  v-for="(student, index) in insights.topStudents.slice(0, 6)"
                  :key="student.sno"
                  class="rank-row"
                >
                  <span class="rank-row__no num">{{ String(index + 1).padStart(2, '0') }}</span>
                  <div class="rank-row__main">
                    <span class="rank-row__name">{{ student.name }}</span>
                    <span class="rank-row__meta">{{ student.majorName ?? '—' }} · {{ student.sno }}</span>
                  </div>
                  <div class="rank-row__value">
                    <span class="num">{{ fmtScore(student.averageScore) }}</span>
                    <span class="rank-row__unit">分</span>
                  </div>
                </li>
              </ol>
              <div v-else class="insight-empty">暂无满足条件的学生</div>
            </div>
          </article>

          <article class="panel hover-lift">
            <header class="panel__head">
              <div class="panel__titles">
                <h2 class="panel__title">学业预警</h2>
                <p class="panel__sub">
                  {{ isTeacher ? '本人教学班范围内：挂科 1 门及以上，或均分低于 60' : '挂科 1 门及以上，或均分低于 60' }}
                </p>
              </div>
              <span class="dash-count dash-count--danger num">{{ insights.atRiskStudents.length }}</span>
            </header>
            <div class="panel__body">
              <ul v-if="insights.atRiskStudents.length" class="risk-list">
                <li
                  v-for="student in insights.atRiskStudents.slice(0, 5)"
                  :key="student.sno"
                  class="risk-row"
                >
                  <div class="risk-row__main">
                    <span class="risk-row__name">{{ student.name }}</span>
                    <span class="risk-row__meta">
                      {{ student.majorName ?? '—' }} ·
                      <span :class="{ 'text-danger': student.failedCount > 0 }">
                        {{ student.failedCount }} 门挂科
                      </span>
                    </span>
                  </div>
                  <div class="risk-row__side">
                    <span class="num risk-row__avg">{{ fmtScore(student.averageScore) }}</span>
                    <span class="pill" :class="standingClass(student.standing)">
                      {{ student.standingLabel }}
                    </span>
                  </div>
                </li>
              </ul>
              <div v-else class="insight-empty">当前没有需要预警的学生</div>
              <button
                v-if="isAdmin && insights.atRiskStudents.length"
                class="insight-more"
                type="button"
                @click="go('/basic/student')"
              >
                查看学生档案
                <el-icon><ArrowRight /></el-icon>
              </button>
            </div>
          </article>

          <article class="panel hover-lift">
            <header class="panel__head">
              <div class="panel__titles">
                <h2 class="panel__title">待录成绩</h2>
                <p class="panel__sub">按未出分人次排序</p>
              </div>
              <span class="dash-count num">{{ pendingTotal }}</span>
            </header>
            <div class="panel__body">
              <ul v-if="insights.ungradedCourses.length" class="pending-list">
                <li
                  v-for="course in insights.ungradedCourses.slice(0, 5)"
                  :key="course.courseId"
                  class="pending-row"
                >
                  <span class="pending-row__icon">
                    <el-icon><EditPen /></el-icon>
                  </span>
                  <div class="pending-row__main">
                    <div class="pending-row__head">
                      <span class="pending-row__name">{{ course.courseName }}</span>
                      <span class="num pending-row__count">{{ course.ungradedCount }} 人未出分</span>
                    </div>
                    <div class="pending-row__track">
                      <div
                        class="pending-row__fill"
                        :style="{
                          width: progressReady
                            ? `${progressRatio(course.gradedCount, course.totalCount)}%`
                            : '0%',
                        }"
                      />
                    </div>
                    <p class="pending-row__meta num">
                      {{ course.gradedCount }} / {{ course.totalCount }} 已出分
                    </p>
                  </div>
                </li>
              </ul>
              <div v-else class="insight-empty">所有课程均已完成成绩录入</div>
              <button
                v-if="insights.ungradedCourses.length"
                class="insight-more"
                type="button"
                @click="go('/score/entry')"
              >
                去录入成绩
                <el-icon><ArrowRight /></el-icon>
              </button>
            </div>
          </article>

          <article v-if="isAdmin" class="panel hover-lift">
            <header class="panel__head">
              <div class="panel__titles">
                <h2 class="panel__title">学业结构</h2>
                <p class="panel__sub">按学业状态划分 · 共 {{ standingTotal }} 人</p>
              </div>
            </header>
            <div class="panel__body">
              <template v-if="insights.standingSummary.length">
                <div class="standing-bar">
                  <div
                    v-for="item in insights.standingSummary"
                    :key="item.name"
                    class="standing-bar__seg"
                    :style="{
                      width: progressReady ? `${bandRatio(item.value, standingTotal)}%` : '0%',
                      background: standingColor(item.name),
                    }"
                  />
                </div>
                <ul class="standing-legend">
                  <li v-for="item in insights.standingSummary" :key="item.name" class="standing-legend__row">
                    <span class="standing-legend__dot" :style="{ background: standingColor(item.name) }" />
                    <span class="standing-legend__name">{{ item.name }}</span>
                    <span class="num standing-legend__value">{{ item.value }} 人</span>
                    <span class="num standing-legend__pct">
                      {{ standingTotal ? Math.round((item.value / standingTotal) * 100) : 0 }}%
                    </span>
                  </li>
                </ul>
              </template>
              <div v-else class="insight-empty">暂无学业状态数据</div>
            </div>
          </article>
        </section>

        <div v-if="!insights && !loading" class="panel dash-note">
          洞察数据暂时不可用，上方总览与图表仍可查看。
        </div>
      </template>
    </template>
  </div>
</template>

<style scoped>
.my-class-list {
  display: grid;
  gap: 14px;
  margin: 0;
  padding: 4px 0;
  list-style: none;
}

.my-class-row {
  display: grid;
  grid-template-columns: minmax(110px, 160px) minmax(0, 1fr) 64px;
  align-items: center;
  gap: 12px;
  font-size: 13px;
}

.my-class-row__name {
  overflow: hidden;
  color: var(--ink);
  font-weight: 600;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.my-class-row__track {
  height: 8px;
  overflow: hidden;
  background: var(--paper-deep);
  border-radius: 6px;
}

.my-class-row__fill {
  display: block;
  height: 100%;
  border-radius: 6px;
  background: var(--grad-primary);
  transition: width 0.6s var(--ease-out);
}

.my-class-row__count {
  color: var(--ink-2);
  text-align: right;
}

/* ---------- 页首封面（极光玻璃问候卡） ---------- */
.dash-hero {
  position: relative;
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 32px;
  padding: 34px 38px 30px;
  border-radius: var(--radius-l);
  background:
    radial-gradient(90% 130% at 92% 0%, rgba(139, 124, 255, 0.18), transparent 55%),
    radial-gradient(70% 110% at 8% 100%, rgba(34, 184, 207, 0.12), transparent 55%),
    radial-gradient(50% 90% at 60% 110%, rgba(255, 128, 181, 0.1), transparent 60%),
    var(--glass-bg);
  -webkit-backdrop-filter: var(--glass-blur);
  backdrop-filter: var(--glass-blur);
  border: 1px solid var(--glass-border);
  color: var(--ink);
  box-shadow: var(--shadow-2), inset 0 1px 0 rgba(255, 255, 255, 0.9);
  overflow: hidden;
}

.dash-hero::after {
  content: '';
  position: absolute;
  inset: 0;
  background-image: repeating-linear-gradient(
    90deg,
    rgba(91, 91, 240, 0.035) 0 1px,
    transparent 1px 88px
  );
  pointer-events: none;
}

.dash-hero__main {
  position: relative;
  z-index: 1;
  min-width: 0;
}

.dash-hero__eyebrow {
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 0.26em;
  background: var(--grad-primary);
  -webkit-background-clip: text;
  background-clip: text;
  color: transparent;
}

.dash-hero__title {
  margin-top: 10px;
  font-family: var(--font-serif);
  font-size: 34px;
  font-weight: 800;
  line-height: 1.18;
  letter-spacing: -0.015em;
  color: var(--ink);
}

.dash-hero__desc {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px;
  margin-top: 10px;
  max-width: 62ch;
  font-size: 13px;
  line-height: 1.75;
  color: var(--ink-3);
}

.dash-hero__date-chip {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 3px 11px;
  border: 1px solid var(--hairline);
  border-radius: 999px;
  background: rgba(255, 255, 255, 0.72);
  color: var(--ink-2);
  font-size: 12px;
  white-space: nowrap;
}

.dash-hero__date-chip .el-icon {
  color: var(--jade);
}

.dash-hero__sep {
  color: var(--hairline-strong);
}

.dash-hero__actions {
  display: flex;
  flex-wrap: wrap;
  gap: 10px;
  margin-top: 20px;
}

.dash-hero :deep(.el-button) {
  height: 38px;
  padding: 0 18px;
  border-radius: var(--radius-m);
}

.dash-hero :deep(.el-button--default) {
  background: rgba(255, 255, 255, 0.85);
  border-color: var(--hairline-strong);
  color: var(--ink-2);
}

.dash-hero :deep(.el-button--default:hover) {
  background: var(--jade-soft);
  border-color: var(--jade);
  color: var(--jade-strong);
}

.dash-hero__date {
  position: relative;
  z-index: 1;
  flex-shrink: 0;
  min-width: 190px;
  padding-left: 28px;
  border-left: 1px solid rgba(99, 108, 180, 0.18);
  text-align: right;
}

.dash-hero__date-day {
  font-family: var(--font-serif);
  font-size: 15px;
  font-weight: 600;
  letter-spacing: 0.02em;
  color: var(--ink-2);
}

.dash-hero__date-meta {
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 8px;
  margin-top: 8px;
  font-size: 11.5px;
  color: var(--ink-4);
}

.dash-hero__dot {
  width: 3px;
  height: 3px;
  border-radius: 50%;
  background: currentColor;
}

.dash-hero__refresh {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  margin-top: 14px;
  padding: 5px 12px;
  border: 1px solid var(--hairline-strong);
  border-radius: 999px;
  background: rgba(255, 255, 255, 0.7);
  color: var(--ink-3);
  font-size: 11.5px;
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out), color 0.2s var(--ease-out);
}

.dash-hero__refresh:hover {
  border-color: var(--jade);
  color: var(--jade-strong);
}

.dash-hero__refresh:disabled {
  opacity: 0.5;
  cursor: default;
}

.is-spinning {
  animation: dash-spin 0.9s linear infinite;
}

@keyframes dash-spin {
  to {
    transform: rotate(360deg);
  }
}

/* ---------- 布局 ---------- */
.dash-page > .metric-strip {
  margin-top: 18px;
}

.dash-grid {
  display: grid;
  grid-template-columns: repeat(12, minmax(0, 1fr));
  gap: 18px;
  margin-top: 18px;
}

.dash-col-7 {
  grid-column: span 7;
}

.dash-col-5 {
  grid-column: span 5;
}

.dash-grid .panel + .panel {
  margin-top: 0;
}

.dash-error {
  margin-top: 18px;
}

.dash-note {
  margin-top: 18px;
  padding: 14px 18px;
  font-size: 12.5px;
  color: var(--ink-3);
}

.chart-box {
  height: 296px;
  width: 100%;
  padding: 6px 4px 2px;
  background: transparent;
  border: 0;
  box-shadow: none;
}

.dash-legend-note {
  font-size: 11.5px;
  color: var(--ink-4);
}

/* ---------- KPI 卡片（窄列内收紧） ---------- */
.metric--rich {
  padding: 14px 16px;
  gap: 10px;
}

.metric--rich .metric__icon {
  width: 42px;
  height: 42px;
  border-radius: 13px;
  font-size: 19px;
  transition: transform 0.2s var(--ease-out);
}

@media (hover: hover) {
  .metric--rich .metric__icon:hover {
    transform: scale(1.08);
  }
}

.metric--rich .metric__value {
  font-size: 27px;
}

.metric--rich .metric__delta {
  padding: 2px 7px;
  font-size: 11px;
}

/* ---------- KPI 标签防竖排 ---------- */
.metric__top {
  min-width: 0;
}

.metric__label {
  min-width: 0;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.metric__delta {
  flex-shrink: 0;
}

/* ---------- 环形分布图：左图右图例 ---------- */
.donut-layout {
  display: flex;
  align-items: center;
  gap: 18px;
  height: 296px;
}

.donut-canvas {
  width: 52%;
  height: 100%;
  flex-shrink: 0;
}

.donut-legend {
  flex: 1;
  min-width: 0;
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 13px;
}

.donut-legend__row {
  display: grid;
  grid-template-columns: 10px minmax(0, 1fr) auto auto;
  align-items: center;
  gap: 10px;
  font-size: 12.5px;
}

.donut-legend__dot {
  width: 9px;
  height: 9px;
  border-radius: 50%;
  box-shadow: 0 0 0 3px rgba(255, 255, 255, 0.6);
}

.donut-legend__name {
  color: var(--ink-2);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.donut-legend__value {
  color: var(--ink);
  font-weight: 600;
}

.donut-legend__pct {
  width: 46px;
  text-align: right;
  color: var(--ink-3);
}

/* ---------- 学生：课程表 ---------- */
.panel__body--flush {
  padding: 0;
}

.course-cell {
  display: flex;
  align-items: center;
  gap: 8px;
}

.course-cell__name {
  color: var(--ink);
}

.course-cell__plan {
  padding: 1px 6px;
  border: 1px solid var(--hairline);
  border-radius: var(--radius-s);
  font-size: 10.5px;
  color: var(--ink-3);
  background: var(--paper-warm);
}

.score-cell {
  font-weight: 600;
  color: var(--jade-strong);
}

.score-cell--fail {
  color: var(--danger);
}

/* ---------- 学生：学业档案 ---------- */
.profile-facts {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 1px;
  background: var(--hairline);
  border: 1px solid var(--hairline);
  border-radius: var(--radius-m);
  overflow: hidden;
}

.profile-fact {
  display: flex;
  flex-direction: column;
  gap: 6px;
  padding: 12px 14px;
  background: var(--surface);
}

.profile-fact--major {
  grid-column: span 2;
}

.profile-fact__label {
  font-size: 11px;
  color: var(--ink-3);
  letter-spacing: 0.04em;
}

.profile-fact__value {
  font-size: 13.5px;
  color: var(--ink);
  line-height: 1.4;
  overflow-wrap: anywhere;
}

.profile-progress {
  margin-top: 20px;
}

.profile-progress__head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  font-size: 12px;
  color: var(--ink-2);
}

.profile-progress__track {
  height: 6px;
  margin-top: 8px;
  border-radius: 4px;
  background: var(--paper-deep);
  overflow: hidden;
}

.profile-progress__fill {
  height: 100%;
  border-radius: 4px;
  background: var(--grad-primary);
  transition: width 0.6s var(--ease-out);
}

.profile-progress__note {
  margin-top: 7px;
  font-size: 11.5px;
  color: var(--ink-4);
}

.band-list {
  margin-top: 22px;
}

.band-list__title {
  font-size: 12px;
  color: var(--ink-3);
  letter-spacing: 0.04em;
}

.band-row {
  display: grid;
  grid-template-columns: 62px minmax(0, 1fr) 28px;
  align-items: center;
  gap: 10px;
  margin-top: 9px;
}

.band-row__name {
  font-size: 12px;
  color: var(--ink-2);
}

.band-row__track {
  height: 8px;
  border-radius: 4px;
  background: var(--paper-deep);
  overflow: hidden;
}

.band-row__fill {
  height: 100%;
  background: var(--jade);
  opacity: 0.86;
  border-radius: 4px;
  transition: width 0.6s var(--ease-out);
}

.band-row:nth-of-type(2) .band-row__fill {
  transition-delay: 70ms;
}

.band-row:nth-of-type(3) .band-row__fill {
  transition-delay: 140ms;
}

.band-row:nth-of-type(4) .band-row__fill {
  transition-delay: 210ms;
}

.band-row:nth-of-type(5) .band-row__fill {
  transition-delay: 280ms;
}

.band-row:nth-of-type(4) .band-row__fill,
.band-row:nth-of-type(5) .band-row__fill {
  background: var(--brass);
}

.band-row:last-of-type .band-row__fill {
  background: var(--seal);
}

.band-row__value {
  text-align: right;
  font-size: 12px;
  color: var(--ink-2);
}

/* ---------- 洞察 ---------- */
.insight-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 18px;
  margin-top: 18px;
}

.insight-grid .panel + .panel {
  margin-top: 0;
}

.insight-grid .panel__body {
  padding-top: 14px;
  padding-bottom: 16px;
}

.dash-count {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-width: 28px;
  height: 22px;
  padding: 0 8px;
  border: 1px solid var(--hairline);
  border-radius: var(--radius-s);
  font-size: 12px;
  color: var(--ink-2);
  background: var(--paper-warm);
}

.dash-count--danger {
  color: var(--danger);
  border-color: #ecd0cb;
  background: var(--seal-soft);
}

.rank-list,
.risk-list,
.pending-list,
.standing-legend {
  list-style: none;
  margin: 0;
  padding: 0;
}

.rank-row {
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 9px 2px;
  border-bottom: 1px solid var(--hairline);
}

.rank-row:last-child {
  border-bottom: 0;
}

.rank-row__no {
  width: 22px;
  font-family: var(--font-serif);
  font-size: 13px;
  color: var(--ink-4);
}

.rank-row:first-child .rank-row__no {
  background: var(--grad-primary);
  -webkit-background-clip: text;
  background-clip: text;
  color: transparent;
  font-weight: 700;
}

.rank-row__main {
  display: flex;
  flex-direction: column;
  gap: 2px;
  min-width: 0;
  flex: 1;
}

.rank-row__name {
  font-size: 13.5px;
  color: var(--ink);
}

.rank-row__meta {
  font-size: 11.5px;
  color: var(--ink-4);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.rank-row__value {
  flex-shrink: 0;
  font-family: var(--font-serif);
  font-size: 20px;
  color: var(--ink);
}

.rank-row__unit {
  margin-left: 3px;
  font-family: var(--font-sans);
  font-size: 11px;
  color: var(--ink-4);
}

.risk-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 14px;
  padding: 9px 2px;
  border-bottom: 1px solid var(--hairline);
}

.risk-row:last-child {
  border-bottom: 0;
}

.risk-row__main {
  display: flex;
  flex-direction: column;
  gap: 2px;
  min-width: 0;
}

.risk-row__name {
  font-size: 13.5px;
  color: var(--ink);
}

.risk-row__meta {
  font-size: 11.5px;
  color: var(--ink-4);
}

.risk-row__side {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-shrink: 0;
}

.risk-row__avg {
  font-size: 13px;
  color: var(--ink-2);
}

/* 待录成绩：图标块 + 主信息 + 进度 */
.pending-row {
  display: flex;
  gap: 12px;
  padding: 8px 2px 10px;
  border-bottom: 1px solid var(--hairline);
}

.pending-row:last-child {
  border-bottom: 0;
}

.pending-row__icon {
  display: grid;
  place-items: center;
  width: 38px;
  height: 38px;
  flex-shrink: 0;
  border-radius: 13px;
  color: #ffffff;
  font-size: 16px;
  background: var(--grad-violet);
  box-shadow: 0 10px 18px -10px rgba(139, 92, 246, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.3);
}

.pending-row__main {
  flex: 1;
  min-width: 0;
}

.pending-row__head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 12px;
}

.pending-row__name {
  font-size: 13px;
  color: var(--ink);
}

.pending-row__count {
  font-size: 11.5px;
  color: var(--danger);
}

.pending-row__track {
  height: 5px;
  margin-top: 7px;
  border-radius: 3px;
  background: var(--paper-deep);
  overflow: hidden;
}

.pending-row__fill {
  height: 100%;
  background: var(--grad-primary);
  border-radius: 3px;
  transition: width 0.6s var(--ease-out);
}

.pending-row:nth-of-type(2) .pending-row__fill {
  transition-delay: 70ms;
}

.pending-row:nth-of-type(3) .pending-row__fill {
  transition-delay: 140ms;
}

.pending-row:nth-of-type(4) .pending-row__fill {
  transition-delay: 210ms;
}

.pending-row:nth-of-type(5) .pending-row__fill {
  transition-delay: 280ms;
}

.pending-row__meta {
  margin-top: 5px;
  font-size: 11px;
  color: var(--ink-4);
}

.insight-empty {
  padding: 22px 4px;
  font-size: 12.5px;
  color: var(--ink-4);
  text-align: center;
}

.insight-more {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  margin-top: 12px;
  padding: 0;
  border: 0;
  background: transparent;
  color: var(--jade);
  font-size: 12px;
  cursor: pointer;
}

.insight-more:hover {
  color: var(--jade-strong);
  text-decoration: underline;
  text-underline-offset: 3px;
}

.standing-bar {
  display: flex;
  gap: 2px;
  height: 10px;
  margin-top: 4px;
  border-radius: 3px;
  overflow: hidden;
  background: var(--paper-deep);
}

.standing-bar__seg {
  height: 100%;
  transition: width 0.5s var(--ease-out);
}

.standing-legend {
  margin-top: 16px;
}

.standing-legend__row {
  display: grid;
  grid-template-columns: 8px minmax(0, 1fr) 46px 40px;
  align-items: center;
  gap: 10px;
  padding: 6px 0;
  font-size: 12.5px;
  color: var(--ink-2);
}

.standing-legend__dot {
  width: 7px;
  height: 7px;
  border-radius: 50%;
}

.standing-legend__name {
  color: var(--ink);
}

.standing-legend__value,
.standing-legend__pct {
  text-align: right;
  font-size: 12px;
  color: var(--ink-3);
}

/* ---------- 响应式 ---------- */
@media (max-width: 1180px) {
  .dash-hero {
    flex-direction: column;
    align-items: flex-start;
    gap: 22px;
  }

  .dash-hero__date {
    width: 100%;
    padding-left: 0;
    padding-top: 16px;
    border-left: 0;
    border-top: 1px solid rgba(99, 108, 180, 0.18);
    text-align: left;
  }

  .dash-hero__date-meta {
    justify-content: flex-start;
  }

  .dash-col-7,
  .dash-col-5 {
    grid-column: span 12;
  }

  .insight-grid {
    grid-template-columns: 1fr;
  }
}

@media (max-width: 720px) {
  .dash-hero {
    padding: 26px 22px 24px;
  }

  .dash-hero__title {
    font-size: 27px;
  }

  .donut-layout {
    flex-direction: column;
    height: auto;
    gap: 14px;
  }

  .donut-canvas {
    width: 100%;
    height: 240px;
  }

  .metric-strip {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}
</style>

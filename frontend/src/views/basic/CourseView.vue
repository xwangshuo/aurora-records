<script setup lang="ts">
// 课程管理：课程库查询、学分与学时统计、新增、编辑、删除
import { computed, nextTick, onMounted, reactive, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { ElMessage, ElMessageBox, type FormInstance, type FormRules } from 'element-plus'
import {
  AlarmClock,
  Calendar,
  ChatDotRound,
  Collection,
  DataAnalysis,
  Delete,
  Edit,
  Grid,
  Medal,
  Notebook,
  Plus,
  Refresh,
  Search,
  Setting,
  Tickets,
} from '@element-plus/icons-vue'
import { courseApi, scheduleApi, userApi } from '@/api'
import { useCountUp } from '@/composables/useCountUp'
import type { Course, ScheduleSlotInput, UserItem } from '@/types'

const loading = ref(false)
const firstLoading = ref(true)
const list = ref<Course[]>([])
const total = ref(0)

/** 课程库全量数据，用于学分/学时指标与学分条 */
const allCourses = ref<Course[]>([])
const statsReady = ref(false)

const query = reactive({
  page: 1,
  pageSize: 10,
  keyword: '',
})

const dialogVisible = ref(false)
const dialogMode = ref<'create' | 'edit'>('create')
const formRef = ref<FormInstance>()
const submitting = ref(false)

/** 排课弹窗：整门课程按时间段列表整体覆盖保存 */
const scheduleVisible = ref(false)
const scheduleLoading = ref(false)
const scheduleSaving = ref(false)
const scheduleCourse = ref<Course | null>(null)
const scheduleSlots = ref<ScheduleSlotInput[]>([])

const weekdayOptions = [
  { value: 1, label: '周一' },
  { value: 2, label: '周二' },
  { value: 3, label: '周三' },
  { value: 4, label: '周四' },
  { value: 5, label: '周五' },
  { value: 6, label: '周六' },
  { value: 7, label: '周日' },
]

const form = reactive({
  courseId: '',
  courseName: '',
  hours: 32 as number,
  credit: 2 as number,
  /** 课程容量；未限制时为 undefined，提交时转 null */
  capacity: undefined as number | undefined,
  /** 任课教师用户编号（管理员指定；教师只能管理本人任课课程） */
  teacherIds: [] as number[],
})

/** 可分配的教师账号（管理员维护任课关系） */
const teachers = ref<UserItem[]>([])

async function loadTeachers(): Promise<void> {
  try {
    teachers.value = await userApi.teachers()
  } catch {
    teachers.value = []
  }
}

function teacherNames(row: Course): string {
  const list = row.teachers ?? []
  return list.length ? list.map((t) => t.name || t.loginName).join('、') : '未分配'
}

function gradeStatusLabel(status?: string): string {
  if (status === 'Locked') return '已锁定'
  if (status === 'Submitted') return '待审核'
  return '草稿'
}

/** 是否限制课程容量；关闭开关表示不限容量 */
const capacityLimited = ref(false)

/** 全局搜索深链：最近一次由 query.courseId 打开编辑弹窗的课程，避免重复触发 */
const route = useRoute()
const lastOpenedCourseId = ref('')

const rules: FormRules = {
  courseId: [
    { required: true, whitespace: true, message: '请填写课程编号', trigger: 'blur' },
    {
      pattern: /^[A-Za-z0-9-]{2,20}$/,
      message: '课程编号为 2–20 位字母、数字或短横线',
      trigger: 'blur',
    },
  ],
  courseName: [
    { required: true, whitespace: true, message: '请填写课程名称', trigger: 'blur' },
    { max: 50, message: '课程名称最多 50 个字符', trigger: 'blur' },
  ],
  hours: [
    {
      validator: (_rule, value: number, callback) => {
        if (typeof value !== 'number' || Number.isNaN(value)) {
          callback(new Error('请填写学时'))
          return
        }
        if (!Number.isInteger(value) || value < 1 || value > 300) {
          callback(new Error('学时为 1–300 的整数'))
          return
        }
        callback()
      },
      trigger: 'change',
    },
  ],
  credit: [
    {
      validator: (_rule, value: number, callback) => {
        if (typeof value !== 'number' || Number.isNaN(value)) {
          callback(new Error('请填写学分'))
          return
        }
        if (value < 0.5 || value > 20) {
          callback(new Error('学分为 0.5–20，可保留一位小数'))
          return
        }
        callback()
      },
      trigger: 'change',
    },
  ],
}

const totalCredit = computed(() =>
  allCourses.value.reduce((sum, item) => sum + Number(item.credit || 0), 0),
)

const totalHours = computed(() =>
  allCourses.value.reduce((sum, item) => sum + Number(item.hours || 0), 0),
)

const maxCredit = computed(() =>
  allCourses.value.reduce((max, item) => Math.max(max, Number(item.credit || 0)), 0),
)

/* 极光动效 · KPI 数字滚动：数据就绪前显示占位符，到达后从 0 缓动到目标值 */
const totalCourseText = useCountUp(() => (statsReady.value ? allCourses.value.length : null))
const totalCreditText = useCountUp(() => (statsReady.value ? totalCredit.value : null), { decimals: 1, trimZeros: true })
const totalHoursText = useCountUp(() => (statsReady.value ? totalHours.value : null))
const maxCreditText = useCountUp(() => (statsReady.value ? maxCredit.value : null), { decimals: 1, trimZeros: true })

const hasFilter = computed(() => Boolean(query.keyword))

const rangeText = computed(() => {
  if (total.value === 0) return '0'
  const start = (query.page - 1) * query.pageSize + 1
  const end = Math.min(query.page * query.pageSize, total.value)
  return `${start}–${end}`
})

/** 学分展示：整数不带小数点，允许一位小数 */
function formatCredit(value?: number | null): string {
  if (value === null || value === undefined) return '—'
  const num = Number(value)
  return Number.isFinite(num) ? String(Number(num.toFixed(1))) : '—'
}

function formatHours(value?: number | null): string {
  if (value === null || value === undefined) return '—'
  const num = Number(value)
  return Number.isFinite(num) ? String(num) : '—'
}

/** 容量展示：未配置容量显示「不限」，否则展示人数上限 */
function formatCapacity(value?: number | null): string {
  if (value === null || value === undefined) return '不限'
  return `${Number(value)} 人`
}

/** 安全读取路由 query：兼容 string | string[] | 空值 */
function extractQuery(source: unknown): string {
  if (Array.isArray(source)) return typeof source[0] === 'string' ? source[0] : ''
  return typeof source === 'string' ? source : ''
}

/** 学分条按课程库最高学分归一化，只表达相对学分高低 */
function creditBarWidth(value?: number | null): string {
  const num = Number(value || 0)
  if (!Number.isFinite(num) || maxCredit.value <= 0) return '0%'
  return `${Math.min(100, Math.max(0, (num / maxCredit.value) * 100))}%`
}

/** 卡片图标与渐变色轮换：紫 / 青 / 粉 / 薄荷 / 琥珀 */
const cardIcons = [Notebook, DataAnalysis, ChatDotRound, Grid, Setting, Collection]
const cardGradients = ['is-violet', 'is-cyan', 'is-pink', 'is-mint', 'is-amber']

function cardIcon(index: number) {
  return cardIcons[index % cardIcons.length]
}

function cardGradient(index: number) {
  return cardGradients[index % cardGradients.length]
}

async function loadData(): Promise<void> {
  loading.value = true
  try {
    const res = await courseApi.list({
      page: query.page,
      pageSize: query.pageSize,
      keyword: query.keyword.trim() || undefined,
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

async function loadStats(): Promise<void> {
  try {
    allCourses.value = await courseApi.all()
    statsReady.value = true
  } catch {
    allCourses.value = []
    statsReady.value = false
  }
}

async function refreshAll(): Promise<void> {
  await Promise.all([loadData(), loadStats()])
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
  form.courseId = ''
  form.courseName = ''
  form.hours = 32
  form.credit = 2
  capacityLimited.value = false
  form.capacity = undefined
  form.teacherIds = []
  dialogVisible.value = true
  nextTick(() => formRef.value?.clearValidate())
}

function openEdit(row: Course): void {
  dialogMode.value = 'edit'
  form.courseId = row.courseId
  form.courseName = row.courseName
  form.hours = Number(row.hours)
  form.credit = Number(row.credit)
  capacityLimited.value = row.capacity !== null && row.capacity !== undefined
  form.capacity = row.capacity ?? undefined
  form.teacherIds = (row.teachers ?? []).map((t) => t.userId)
  dialogVisible.value = true
  nextTick(() => formRef.value?.clearValidate())
}

/** 按课程编号在全量课程库与当前列表中查找，命中则打开编辑弹窗 */
function findCourse(courseId: string): Course | undefined {
  return (
    allCourses.value.find((course) => course.courseId === courseId) ??
    list.value.find((course) => course.courseId === courseId)
  )
}

/** 全局搜索深链：定位课程并打开编辑弹窗；重复触发同一课程时做标记去重 */
function openCourseByLink(courseId: string): void {
  if (!courseId || courseId === lastOpenedCourseId.value) return
  const course = findCourse(courseId)
  if (!course) return
  lastOpenedCourseId.value = courseId
  openEdit(course)
}

function applyCourseLink(): void {
  openCourseByLink(extractQuery(route.query.courseId))
}

watch(() => route.query.courseId, (value) => openCourseByLink(extractQuery(value)))

watch(dialogVisible, (visible) => {
  if (!visible) lastOpenedCourseId.value = ''
})

async function handleSubmit(): Promise<void> {
  if (!formRef.value) return
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) return

  submitting.value = true
  try {
    const payload = {
      courseName: form.courseName.trim(),
      hours: Number(form.hours),
      credit: Number(form.credit),
      capacity:
        capacityLimited.value && form.capacity !== null && form.capacity !== undefined
          ? Number(form.capacity)
          : null,
      teacherIds: [...form.teacherIds],
    }
    if (dialogMode.value === 'create') {
      await courseApi.create({
        courseId: form.courseId.trim(),
        ...payload,
      })
      ElMessage.success('课程已创建')
    } else {
      await courseApi.update(form.courseId, payload)
      ElMessage.success('课程信息已更新')
    }
    dialogVisible.value = false
    await refreshAll()
  } catch {
    // 请求层已提示，弹窗保持打开
  } finally {
    submitting.value = false
  }
}

async function handleDelete(row: Course): Promise<void> {
  const confirmed = await ElMessageBox.confirm(
    `删除课程「${row.courseName}（${row.courseId}）」后，培养计划中的排课与已产生的选课、成绩记录可能一并失效，且不可恢复。`,
    '删除课程',
    {
      type: 'warning',
      confirmButtonText: '确认删除',
      cancelButtonText: '取消',
      distinguishCancelAndClose: true,
    },
  ).catch(() => false)
  if (!confirmed) return

  try {
    await courseApi.remove(row.courseId)
    ElMessage.success('课程已删除')
    if (list.value.length === 1 && query.page > 1) query.page -= 1
    await refreshAll()
  } catch {
    // 请求层已提示；若课程已被培养计划引用，后端会拒绝
  }
}

async function openSchedule(row: Course): Promise<void> {
  scheduleCourse.value = row
  scheduleSlots.value = []
  scheduleVisible.value = true
  scheduleLoading.value = true
  try {
    const data = await scheduleApi.course(row.courseId)
    scheduleSlots.value = data.slots.map((slot) => ({
      weekday: slot.weekday,
      startSection: slot.startSection,
      endSection: slot.endSection,
      classroom: slot.classroom,
      weekRange: slot.weekRange,
    }))
  } catch {
    scheduleVisible.value = false
  } finally {
    scheduleLoading.value = false
  }
}

function addScheduleSlot(): void {
  if (scheduleSlots.value.length >= 12) {
    ElMessage.warning('一门课程最多安排 12 个时间段')
    return
  }
  scheduleSlots.value.push({
    weekday: 1,
    startSection: 1,
    endSection: 2,
    classroom: '',
    weekRange: '1-16周',
  })
}

function removeScheduleSlot(index: number): void {
  scheduleSlots.value.splice(index, 1)
}

async function handleSaveSchedule(): Promise<void> {
  const course = scheduleCourse.value
  if (!course) return

  for (const [index, slot] of scheduleSlots.value.entries()) {
    if (slot.endSection < slot.startSection) {
      ElMessage.warning(`第 ${index + 1} 行结束节次不能早于开始节次`)
      return
    }
    if (!slot.classroom.trim()) {
      ElMessage.warning(`第 ${index + 1} 行请填写上课教室`)
      return
    }
    if (!slot.weekRange.trim()) {
      ElMessage.warning(`第 ${index + 1} 行请填写上课周次`)
      return
    }
  }

  scheduleSaving.value = true
  try {
    const slots = [...scheduleSlots.value]
      .map((slot) => ({
        weekday: Number(slot.weekday),
        startSection: Number(slot.startSection),
        endSection: Number(slot.endSection),
        classroom: slot.classroom.trim(),
        weekRange: slot.weekRange.trim(),
      }))
      .sort((a, b) => a.weekday - b.weekday || a.startSection - b.startSection)

    await scheduleApi.saveCourse(course.courseId, slots)
    ElMessage.success(slots.length ? '排课已保存' : '已清空该课程排课')
    scheduleVisible.value = false
  } finally {
    scheduleSaving.value = false
  }
}

onMounted(async () => {
  await Promise.all([loadData(), loadStats(), loadTeachers()])
  applyCourseLink()
})
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in">
      <div class="page-head__main">
        <span class="eyebrow-line">学籍档案 · 课程管理</span>
        <h1 class="page-head__title">课程管理</h1>
        <p class="page-head__desc">
          维护课程编号、名称、学时、学分与任课教师，并为每门课程安排每周上课时间段；教师仅能管理本人任课课程的成绩、课表与看板。
        </p>
      </div>
      <div class="page-head__actions">
        <el-button type="primary" :icon="Plus" @click="openCreate">新建课程</el-button>
      </div>
    </header>

    <section class="metric-strip reveal" style="--cols: 4">
      <div class="metric metric--rich">
        <span class="metric__icon is-violet"><el-icon><Notebook /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">课程总数</span></div>
          <div class="metric__value num">
            {{ totalCourseText
            }}<span v-if="statsReady" class="metric__unit">门</span>
          </div>
          <div class="metric__note">课程库全量清单</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-pink"><el-icon><Tickets /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">总学分</span></div>
          <div class="metric__value num">
            {{ totalCreditText
            }}<span v-if="statsReady" class="metric__unit">分</span>
          </div>
          <div class="metric__note">全部课程学分之和</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-cyan"><el-icon><AlarmClock /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">总学时</span></div>
          <div class="metric__value num">
            {{ totalHoursText
            }}<span v-if="statsReady" class="metric__unit">学时</span>
          </div>
          <div class="metric__note">全部课程计划学时之和</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-mint"><el-icon><Medal /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">最高学分</span></div>
          <div class="metric__value num">
            {{ maxCreditText
            }}<span v-if="statsReady" class="metric__unit">分 / 门</span>
          </div>
          <div class="metric__note">单门课程的最高学分数</div>
        </div>
      </div>
    </section>

    <div class="filter-bar reveal reveal-1">
      <el-input
        v-model="query.keyword"
        placeholder="搜索课程编号或名称"
        clearable
        :prefix-icon="Search"
        @keyup.enter="handleSearch"
        @clear="handleSearch"
      />
      <el-button type="primary" :icon="Search" @click="handleSearch">查询</el-button>
      <el-button :icon="Refresh" @click="handleReset">重置</el-button>
      <span class="filter-spacer" />
      <span class="text-soft num filter-count">共 {{ total }} 条</span>
    </div>

    <div v-if="firstLoading" class="skeleton-wrap">
      <el-skeleton :rows="4" animated />
    </div>

    <div v-else-if="list.length === 0" class="empty-block reveal reveal-2">
      <span class="empty-block__icon">
        <el-icon><Notebook /></el-icon>
      </span>
      <p class="empty-block__title">
        {{ hasFilter ? '没有匹配的课程' : '课程库还是空的' }}
      </p>
      <p class="empty-block__desc">
        {{
          hasFilter
            ? '换个课程编号或名称再试，或清空当前搜索条件。'
            : '新建第一门课程后，这里会记录学时、学分与排课情况。'
        }}
      </p>
      <el-button v-if="hasFilter" link type="primary" @click="handleReset">
        清空搜索条件
      </el-button>
      <el-button v-else link type="primary" :icon="Plus" @click="openCreate">
        新建课程
      </el-button>
    </div>

    <template v-else>
      <div v-loading="loading" class="course-grid stagger">
        <article
          v-for="(row, index) in list"
          :key="row.courseId"
          class="course-card sheen"
          :style="{ '--card-delay': `${Math.min(index, 8) * 55}ms` }"
        >
          <div class="course-card__head">
            <span class="course-card__icon" :class="cardGradient(index)">
              <el-icon :size="26"><component :is="cardIcon(index)" /></el-icon>
            </span>
            <div class="course-card__titles">
              <div class="course-card__name">{{ row.courseName }}</div>
              <div class="course-card__code num">{{ row.courseId }}</div>
              <span class="pill pill--neutral course-card__type">课程</span>
            </div>
            <div class="course-card__ops">
              <el-button link type="primary" :icon="Calendar" title="排课" @click="openSchedule(row)" />
              <el-button link type="primary" :icon="Edit" title="编辑" @click="openEdit(row)" />
              <el-button link type="danger" :icon="Delete" title="删除" @click="handleDelete(row)" />
            </div>
          </div>

          <div class="course-card__meta">
            <div class="meta-item">
              <span class="meta-item__label">学分</span>
              <span class="meta-item__value num">{{ formatCredit(row.credit) }}</span>
            </div>
            <div class="meta-item">
              <span class="meta-item__label">学时</span>
              <span class="meta-item__value num">{{ formatHours(row.hours) }}</span>
            </div>
            <div class="meta-item">
              <span class="meta-item__label">容量</span>
              <span class="meta-item__value num">{{ formatCapacity(row.capacity) }}</span>
            </div>
            <div class="meta-item">
              <span class="meta-item__label">课程编号</span>
              <span class="meta-item__value num">{{ row.courseId }}</span>
            </div>
          </div>
          <div class="course-card__teachers">
            <span class="meta-item__label">任课教师</span>
            <span class="course-card__teacher-names" :class="{ 'is-empty': !(row.teachers ?? []).length }">
              {{ teacherNames(row) }}
            </span>
            <span class="pill" :class="row.gradeStatus === 'Locked' ? 'pill--success' : row.gradeStatus === 'Submitted' ? 'pill--warn' : 'pill--neutral'">
              <span class="pill__dot" />{{ gradeStatusLabel(row.gradeStatus) }}
            </span>
          </div>

          <div class="course-card__credit">
            <div class="course-card__credit-top">
              <span class="score-bar">
                <span
                  class="score-bar__fill bar-fill"
                  :style="{ width: creditBarWidth(row.credit) }"
                />
              </span>
              <span class="course-card__credit-pct num">
                {{ formatCredit(row.credit) }} 分
              </span>
            </div>
          </div>

          <button type="button" class="course-card__cta" @click="openSchedule(row)">
            进入管理
          </button>
        </article>
      </div>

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

    <el-dialog
      v-model="dialogVisible"
      :title="dialogMode === 'create' ? '新建课程' : '编辑课程'"
      width="480px"
      destroy-on-close
      :close-on-click-modal="false"
    >
      <p class="dialog-lead">
        {{
          dialogMode === 'create'
            ? '课程编号用于培养计划与成绩归属，创建后不可修改；学时、学分与容量请按教学大纲填写。'
            : '课程编号与历史排课、成绩绑定，本次可修改名称、学时、学分与容量。'
        }}
      </p>
      <el-form
        ref="formRef"
        :model="form"
        :rules="rules"
        label-position="top"
        @submit.prevent="handleSubmit"
      >
        <el-form-item label="课程编号" prop="courseId">
          <el-input
            v-model="form.courseId"
            class="num"
            :disabled="dialogMode === 'edit'"
            placeholder="如 CS101"
            maxlength="20"
          />
          <span class="form-hint">与培养计划、选课记录关联，创建后不可修改。</span>
        </el-form-item>
        <el-form-item label="课程名称" prop="courseName">
          <el-input
            v-model="form.courseName"
            placeholder="如 数据结构"
            maxlength="50"
          />
        </el-form-item>
        <el-row :gutter="14">
          <el-col :span="12">
            <el-form-item label="学时" prop="hours">
              <el-input-number
                v-model="form.hours"
                :min="1"
                :max="300"
                :step="1"
                step-strictly
                controls-position="right"
                style="width: 100%"
              />
            </el-form-item>
          </el-col>
          <el-col :span="12">
            <el-form-item label="学分" prop="credit">
              <el-input-number
                v-model="form.credit"
                :min="0.5"
                :max="20"
                :step="0.5"
                :precision="1"
                controls-position="right"
                style="width: 100%"
              />
            </el-form-item>
          </el-col>
        </el-row>
        <el-form-item label="课程容量">
          <div class="capacity-line">
            <el-switch
              v-model="capacityLimited"
              active-text="限制容量"
              inactive-text="不限容量"
            />
            <el-input-number
              v-if="capacityLimited"
              v-model="form.capacity"
              :min="1"
              :max="1000"
              :step="1"
              step-strictly
              :value-on-clear="undefined"
              controls-position="right"
              style="width: 160px"
            />
          </div>
          <span class="form-hint">关闭开关表示不限容量；限制范围为 1–1000 人。</span>
        </el-form-item>
        <el-form-item label="任课教师">
          <el-select
            v-model="form.teacherIds"
            multiple
            filterable
            collapse-tags
            collapse-tags-tooltip
            placeholder="选择任课教师（可多选，可留空）"
            style="width: 100%"
          >
            <el-option
              v-for="teacher in teachers"
              :key="teacher.userId"
              :label="`${teacher.name}（${teacher.loginName}）`"
              :value="teacher.userId"
            />
          </el-select>
          <span class="form-hint">
            教师仅可在成绩录入、课表与看板中查看本人任课课程；不选表示暂由管理员统一管理。
          </span>
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible = false">取消</el-button>
        <el-button type="primary" :loading="submitting" @click="handleSubmit">
          {{ dialogMode === 'create' ? '创建课程' : '保存修改' }}
        </el-button>
      </template>
    </el-dialog>

    <el-dialog
      v-model="scheduleVisible"
      width="min(840px, 94vw)"
      top="7vh"
      destroy-on-close
      :close-on-click-modal="false"
    >
      <template #header>
        <div class="schedule-head">
          <span class="schedule-head__title">
            排课 · {{ scheduleCourse?.courseName || '课程' }}
          </span>
          <span class="schedule-head__sub num">
            {{ scheduleCourse?.courseId }} · {{ scheduleSlots.length }} 个时间段
          </span>
        </div>
      </template>

      <div v-loading="scheduleLoading" class="schedule-body">
        <p class="dialog-lead">
          每行是一个上课时间段；保存后按当前列表整体覆盖该课程排课，课程表页会同步更新。
        </p>

        <div class="slot-grid slot-grid--head">
          <span>星期</span>
          <span>开始节</span>
          <span>结束节</span>
          <span>上课教室</span>
          <span>周次</span>
          <span />
        </div>

        <div v-for="(slot, index) in scheduleSlots" :key="index" class="slot-grid">
          <el-select v-model="slot.weekday" size="small">
            <el-option
              v-for="day in weekdayOptions"
              :key="day.value"
              :label="day.label"
              :value="day.value"
            />
          </el-select>
          <el-input-number
            v-model="slot.startSection"
            :min="1"
            :max="12"
            :step="1"
            step-strictly
            size="small"
            controls-position="right"
          />
          <el-input-number
            v-model="slot.endSection"
            :min="1"
            :max="12"
            :step="1"
            step-strictly
            size="small"
            controls-position="right"
          />
          <el-input
            v-model="slot.classroom"
            size="small"
            maxlength="20"
            placeholder="如 教A-201"
          />
          <el-input
            v-model="slot.weekRange"
            size="small"
            maxlength="20"
            placeholder="如 1-16周"
          />
          <el-button
            link
            type="danger"
            class="slot-remove"
            title="删除该时间段"
            @click="removeScheduleSlot(index)"
          >
            删
          </el-button>
        </div>

        <div v-if="!scheduleSlots.length" class="slot-empty">
          还没有排课时间段，点击下方「添加时间段」开始安排。
        </div>

        <div class="slot-toolbar">
          <el-button :icon="Plus" @click="addScheduleSlot">添加时间段</el-button>
          <el-button
            link
            type="danger"
            :disabled="!scheduleSlots.length"
            @click="scheduleSlots = []"
          >
            清空全部
          </el-button>
        </div>
      </div>

      <template #footer>
        <el-button @click="scheduleVisible = false">取消</el-button>
        <el-button
          type="primary"
          :loading="scheduleSaving"
          :disabled="scheduleLoading"
          @click="handleSaveSchedule"
        >
          保存排课
        </el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.filter-count {
  font-size: 12px;
}

.course-card__teachers {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
  padding: 8px 10px;
  font-size: 12px;
  background: rgba(255, 255, 255, 0.55);
  border: 1px solid var(--hairline);
  border-radius: var(--radius-m);
}

.course-card__teacher-names {
  flex: 1;
  min-width: 0;
  overflow: hidden;
  color: var(--ink-2);
  text-overflow: ellipsis;
  white-space: nowrap;
}

.course-card__teacher-names.is-empty {
  color: var(--ink-4);
}

.skeleton-wrap {
  padding: 22px;
}

/* 课程卡片网格：3 列，卡片等高，无横向溢出 */
.course-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 18px;
  align-items: stretch;
}

.course-card {
  position: relative;
  overflow: hidden;
  display: flex;
  flex-direction: column;
  gap: 14px;
  padding: 20px 20px 18px;
  background: var(--glass-bg);
  -webkit-backdrop-filter: var(--glass-blur);
  backdrop-filter: var(--glass-blur);
  border: 1px solid var(--glass-border);
  border-radius: var(--radius-l);
  box-shadow: var(--shadow-1), inset 0 1px 0 rgba(255, 255, 255, 0.9);
  transition: box-shadow 0.18s ease, transform 0.18s var(--ease-out);
}

.course-card:hover {
  box-shadow: var(--shadow-2), inset 0 1px 0 rgba(255, 255, 255, 0.9);
  transform: translateY(-2px);
}

/* 图标块反馈：卡片悬浮时轻微放大并旋转小角度 */
.course-card__icon {
  transition: transform 200ms var(--ease-out);
}

.course-card:hover .course-card__icon {
  transform: scale(1.08) rotate(-3deg);
}

/* 学分渐变条入场：从 0 生长到目标宽度 */
@keyframes bar-grow-x {
  from {
    transform: scaleX(0);
  }
  to {
    transform: scaleX(1);
  }
}

.bar-fill {
  transform-origin: left center;
  animation: bar-grow-x 0.7s var(--ease-out) both;
  animation-delay: calc(var(--card-delay, 0ms) + 130ms);
}

.course-card__head {
  display: flex;
  align-items: flex-start;
  gap: 10px;
}

.course-card__icon {
  display: grid;
  place-items: center;
  width: 52px;
  height: 52px;
  border-radius: 16px;
  flex-shrink: 0;
  color: #ffffff;
  background: var(--grad-violet);
  box-shadow: 0 12px 22px -10px rgba(139, 92, 246, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.course-card__titles {
  min-width: 0;
  flex: 1;
}

.course-card__name {
  font-family: var(--font-serif);
  font-size: 16.5px;
  font-weight: 800;
  line-height: 1.3;
  color: var(--ink);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.course-card__icon.is-violet {
  background: var(--grad-violet);
}

.course-card__icon.is-cyan {
  background: var(--grad-cyan);
  box-shadow: 0 12px 22px -10px rgba(59, 130, 246, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.course-card__icon.is-pink {
  background: var(--grad-pink);
  box-shadow: 0 12px 22px -10px rgba(244, 114, 182, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.course-card__icon.is-mint {
  background: var(--grad-mint);
  box-shadow: 0 12px 22px -10px rgba(16, 185, 129, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.course-card__icon.is-amber {
  background: var(--grad-amber);
  box-shadow: 0 12px 22px -10px rgba(251, 146, 60, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.course-card__code {
  margin-top: 3px;
  font-size: 12px;
  letter-spacing: 0.04em;
  color: var(--ink-4);
}

.course-card__type {
  margin-top: 8px;
  height: 20px;
  padding: 0 10px;
  font-size: 11px;
  color: var(--jade-strong);
  background: var(--brass-soft);
  border-color: #ddd4ff;
}

.course-card__ops {
  display: flex;
  flex-direction: row;
  flex-wrap: nowrap;
  align-items: flex-start;
  justify-content: flex-end;
  gap: 2px;
  flex-shrink: 0;
}

.course-card__ops .el-button {
  height: 26px;
  width: 26px;
  padding: 0;
  font-size: 14px;
}

.course-card__meta {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 10px;
  padding-top: 14px;
  border-top: 1px solid var(--hairline);
}

.meta-item {
  display: flex;
  flex-direction: column;
  gap: 3px;
  min-width: 0;
}

.meta-item__label {
  font-size: 11.5px;
  color: var(--ink-4);
}

.meta-item__value {
  font-family: var(--font-serif);
  font-size: 15px;
  font-weight: 700;
  color: var(--ink);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.course-card__credit-top {
  display: flex;
  align-items: center;
  gap: 12px;
}

.course-card__credit-top .score-bar {
  flex: 1;
}

.course-card__credit-pct {
  flex-shrink: 0;
  font-size: 13px;
  font-weight: 600;
  color: var(--ink-2);
}

.course-card__cta {
  margin-top: auto;
  width: 100%;
  padding: 11px 16px;
  border: none;
  border-radius: var(--radius-m);
  font-family: var(--font-serif);
  font-size: 14px;
  font-weight: 700;
  letter-spacing: 0.02em;
  color: #ffffff;
  cursor: pointer;
  background: linear-gradient(120deg, #7c5cf6 0%, #5b6cf5 46%, #22b8cf 100%);
  box-shadow: var(--glow-primary), inset 0 1px 0 rgba(255, 255, 255, 0.25);
  transition: filter 0.18s ease, transform 0.12s ease;
}

.course-card__cta:hover {
  filter: brightness(1.06);
}

.course-card__cta:active {
  transform: translateY(1px);
}

.dialog-lead {
  margin-bottom: 14px;
  font-size: 12.5px;
  line-height: 1.7;
  color: var(--ink-3);
}

.schedule-head {
  display: flex;
  flex-direction: column;
  gap: 3px;
}

.schedule-head__title {
  font-family: var(--font-serif);
  font-size: 18px;
  font-weight: 600;
  color: var(--ink);
}

.schedule-head__sub {
  font-size: 12px;
  color: var(--ink-3);
}

.schedule-body {
  min-height: 160px;
}

.slot-grid {
  display: grid;
  grid-template-columns: 92px 86px 86px minmax(120px, 1fr) minmax(110px, 1fr) 34px;
  gap: 8px;
  align-items: center;
  padding: 6px 0;
  border-bottom: 1px dashed var(--hairline);
}

.slot-grid--head {
  padding-bottom: 4px;
  font-size: 11.5px;
  letter-spacing: 0.08em;
  color: var(--ink-3);
  border-bottom: 1px solid var(--hairline);
}

.slot-remove {
  display: inline-flex;
  align-items: center;
  justify-content: center;
}

.slot-empty {
  padding: 26px 12px;
  font-size: 12.5px;
  color: var(--ink-3);
  text-align: center;
  background: var(--paper);
  border-radius: 10px;
}

.slot-toolbar {
  display: flex;
  align-items: center;
  gap: 12px;
  margin-top: 12px;
}

.capacity-line {
  display: flex;
  align-items: center;
  gap: 14px;
}

.form-hint {
  display: block;
  margin-top: 6px;
  font-size: 11.5px;
  line-height: 1.6;
  color: var(--ink-4);
}

.pagination-hint {
  margin-right: auto;
  font-size: 12px;
}

@media (max-width: 1180px) {
  .course-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}

@media (max-width: 760px) {
  .course-grid {
    grid-template-columns: 1fr;
  }

  .course-card__ops {
    flex-direction: row;
    flex-wrap: wrap;
  }
}
</style>

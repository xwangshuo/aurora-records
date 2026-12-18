<script setup lang="ts">
// 录入成绩（教师/管理员）：
// 选择课程后载入选课学生名单，逐行录入 0-100 整数成绩，批量保存。
// 切换课程或离开页面前，若存在未保存修改会先确认。
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { onBeforeRouteLeave, useRoute } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import {
  Check,
  CircleCheck,
  Clock,
  Download,
  EditPen,
  Files,
  Lock,
  Medal,
  RefreshLeft,
  Upload,
  User,
} from '@element-plus/icons-vue'
import { markApi } from '@/api'
import { useCountUp } from '@/composables/useCountUp'
import { useUserStore } from '@/stores/user'
import { downloadBlob } from '@/utils/download'
import type { CourseStats, MarkCourse, MarkEntry, RosterImportResult } from '@/types'

/** 页面内编辑行：originalMark 用于脏检查，input 保留用户输入原文以便校验标红 */
interface EditableMarkRow {
  sno: string
  name: string
  gender?: string | null
  majorName: string
  originalMark: number | null
  input: string
  error: string
}

type MarkFilter = 'all' | 'ungraded' | 'graded' | 'failed'

const courseLoading = ref(false)
const coursesError = ref(false)
const courses = ref<MarkCourse[]>([])
const currentCourseId = ref('')
const loadedCourseId = ref('')

/** 全局搜索深链：路由 query.courseId 定位课程并加载花名册 */
const route = useRoute()

/** 安全读取路由 query：兼容 string | string[] | 空值 */
function extractQuery(source: unknown): string {
  if (Array.isArray(source)) return typeof source[0] === 'string' ? source[0] : ''
  return typeof source === 'string' ? source : ''
}

const studentsLoading = ref(false)
const studentsError = ref(false)
const rows = ref<EditableMarkRow[]>([])
const saving = ref(false)
const filter = ref<MarkFilter>('all')

/** 课程统计（服务端按已保存成绩计算，录入未保存时不变化） */
const statsLoading = ref(false)
const statsError = ref(false)
const stats = ref<CourseStats | null>(null)

/** 花名册导出/导入状态 */
const rosterExporting = ref(false)
const rosterImporting = ref(false)
const rosterFileInput = ref<HTMLInputElement | null>(null)
const importDialogVisible = ref(false)
const importResult = ref<RosterImportResult | null>(null)
const importCourseName = ref('')
/** 导入所属课程，用于对话框关闭后只刷新该课程 */
let importedCourseId = ''

/** 名单请求序号：快速切换课程时丢弃过期响应，避免旧课程覆盖新课程 */
let studentsRequestSeq = 0
/** 统计请求序号：与名单同理，快速切换课程时丢弃过期统计 */
let statsRequestSeq = 0

const userStore = useUserStore()
const isAdmin = computed(() => userStore.isAdmin)

const currentCourse = computed(
  () => courses.value.find((course) => course.courseId === currentCourseId.value) ?? null
)

/** 成绩状态：Draft 草稿（可录入）/ Submitted 待审核（仅管理员可改）/ Locked 已锁定（任何人不可直接改） */
const gradeStatus = computed(() => currentCourse.value?.gradeStatus ?? 'Draft')
const gradeStatusLabel = computed(
  () => currentCourse.value?.gradeStatusLabel ?? ({ Draft: '草稿', Submitted: '待审核', Locked: '已锁定' }[gradeStatus.value] ?? '草稿')
)
/** 可编辑性：草稿所有人可改；待审核仅管理员可改；已锁定一律不可直接改（需管理员退回重审）。 */
const canEdit = computed(() => {
  if (!currentCourse.value) return false
  if (gradeStatus.value === 'Draft') return true
  if (gradeStatus.value === 'Submitted') return isAdmin.value
  return false
})
/** 提交审核：草稿状态且已保存至少一名学生成绩 */
const canSubmit = computed(
  () => !!currentCourse.value && gradeStatus.value === 'Draft' && (currentCourse.value.gradedCount ?? 0) > 0
)
const canApprove = computed(() => isAdmin.value && !!currentCourse.value && gradeStatus.value === 'Submitted')
const canReject = computed(
  () => isAdmin.value && !!currentCourse.value && (gradeStatus.value === 'Submitted' || gradeStatus.value === 'Locked')
)
/** 当前角色在锁定状态下的提示文案 */
const lockHint = computed(() => {
  if (gradeStatus.value === 'Locked') {
    return isAdmin.value
      ? '成绩已锁定，学生端已可查询该课程成绩；如需调整请先「退回重审」解锁后再修改。'
      : '成绩已锁定，学生端已可查询该课程成绩；如需调整请联系教务处退回重审。'
  }
  if (gradeStatus.value === 'Submitted') {
    return isAdmin.value
      ? '成绩已提交审核：管理员可直接修改，或点击「审核通过」发布成绩 /「退回重审」退回教师修改。'
      : '成绩已提交审核，等待教务审核期间不能修改，请联系教务处。'
  }
  return ''
})

const workflowBusy = ref(false)

const statsBands = computed(() => stats.value?.bands ?? [])
const statsHasData = computed(() => (stats.value?.gradedCount ?? 0) > 0)

/** 统计数字格式化：均分/最高最低保留一位小数 */
function formatStatScore(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—'
  return String(Math.round(value * 10) / 10)
}

/** 百分比格式化（后端返回 0–100，保留一位小数） */
function formatStatPercent(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—'
  return `${(Math.round(value * 10) / 10).toFixed(1)}%`
}

/** 分数段占比：以已出分人数为分母，避免未出分学生稀释分布 */
function bandPercent(count: number): number {
  const gradedCount = stats.value?.gradedCount ?? 0
  if (gradedCount <= 0) return 0
  return Math.round((count / gradedCount) * 1000) / 10
}

/** 分数段配色：高分段松绿、临界段黄铜、不及格朱砂 */
function bandFillClass(name: string): string {
  if (name === '90-100') return 'band-row__fill--top'
  if (name === '80-89' || name === '70-79') return ''
  if (name === '60-69') return 'band-row__fill--warn'
  return 'band-row__fill--danger'
}

function markToInput(mark: number | null | undefined): string {
  return mark === null || mark === undefined ? '' : String(mark)
}

function toEditableRow(item: MarkEntry): EditableMarkRow {
  return {
    sno: item.sno,
    name: item.name,
    gender: item.gender,
    majorName: item.majorName,
    originalMark: item.mark ?? null,
    input: markToInput(item.mark),
    error: '',
  }
}

/** 解析输入：空值表示未出分；非法值返回 null 并由 error 标记 */
function parseMark(input: string): number | null {
  const text = input.trim()
  if (!text) return null
  if (!/^\d{1,3}$/.test(text)) return null
  const value = Number(text)
  return value >= 0 && value <= 100 ? value : null
}

function validateRow(row: EditableMarkRow): void {
  const text = row.input.trim()
  if (!text) {
    row.error = ''
    return
  }
  row.error = /^\d{1,3}$/.test(text) && Number(text) <= 100 ? '' : '范围 0–100'
}

function onMarkInput(row: EditableMarkRow): void {
  validateRow(row)
}

/** 失焦时把 085 之类的输入收敛为 85；非法内容保留，方便继续修改 */
function normalizeRow(row: EditableMarkRow): void {
  const value = parseMark(row.input)
  if (value !== null) {
    row.input = String(value)
  } else {
    row.input = row.input.trim()
  }
  validateRow(row)
}

const totalCount = computed(() => rows.value.length)

const gradedRows = computed(() =>
  rows.value.filter((row) => parseMark(row.input) !== null)
)

const gradedCount = computed(() => gradedRows.value.length)
const pendingCount = computed(() => totalCount.value - gradedCount.value)
const invalidCount = computed(() => rows.value.filter((row) => row.error !== '').length)

const progressPercent = computed(() => {
  if (totalCount.value === 0) return 0
  return Math.round((gradedCount.value / totalCount.value) * 100)
})

const averageScore = computed<number | null>(() => {
  const values = gradedRows.value.map((row) => parseMark(row.input) as number)
  if (values.length === 0) return null
  const total = values.reduce((sum, value) => sum + value, 0)
  return Math.round((total / values.length) * 10) / 10
})

/* 极光动效 · KPI 数字滚动：无成绩时显示占位符 */
const totalCountText = useCountUp(() => totalCount.value)
const gradedCountText = useCountUp(() => gradedCount.value)
const pendingCountText = useCountUp(() => pendingCount.value)
const averageTextUp = useCountUp(() => averageScore.value, { decimals: 1 })

const isDirty = computed(() =>
  rows.value.some((row) => {
    const value = parseMark(row.input)
    return value !== row.originalMark || row.error !== ''
  })
)

const dirtyCount = computed(
  () =>
    rows.value.filter((row) => {
      const value = parseMark(row.input)
      return value !== row.originalMark || row.error !== ''
    }).length
)

const filterCounts = computed(() => {
  let ungraded = 0
  let graded = 0
  let failed = 0
  for (const row of rows.value) {
    if (row.error) continue
    const value = parseMark(row.input)
    if (value === null) {
      ungraded += 1
    } else {
      graded += 1
      if (value < 60) failed += 1
    }
  }
  return { all: rows.value.length, ungraded, graded, failed }
})

const filteredRows = computed(() => {
  if (filter.value === 'ungraded') {
    return rows.value.filter((row) => !row.error && parseMark(row.input) === null)
  }
  if (filter.value === 'graded') {
    return rows.value.filter((row) => parseMark(row.input) !== null)
  }
  if (filter.value === 'failed') {
    return rows.value.filter((row) => {
      const value = parseMark(row.input)
      return value !== null && value < 60
    })
  }
  return rows.value
})

const saveDisabled = computed(
  () => saving.value || !currentCourseId.value || rows.value.length === 0 || !canEdit.value
)

function rowStatus(row: EditableMarkRow): { label: string; className: string } {
  if (row.error) return { label: '待修正', className: 'pill--danger' }
  const value = parseMark(row.input)
  if (value === null) return { label: '未出分', className: 'pill--neutral' }
  if (value < 60) return { label: '不及格', className: 'pill--danger' }
  return { label: '已出分', className: 'pill--success' }
}

function rowClassName({ row }: { row: EditableMarkRow }): string {
  if (row.error) return 'row--error'
  if (row.input.trim() === '') return 'row--ungraded'
  return ''
}

/** 头像渐变按姓名散列取色，保证同一人颜色稳定 */
const AVATAR_TONES = ['avatar--violet', 'avatar--cyan', 'avatar--mint', 'avatar--pink', 'avatar--amber']

function avatarTone(name: string): string {
  let hash = 0
  for (const ch of name) hash = (hash * 31 + ch.charCodeAt(0)) >>> 0
  return AVATAR_TONES[hash % AVATAR_TONES.length]
}

/** 等级胶囊：优秀/良好/中等/及格/不及格 */
function levelOf(row: EditableMarkRow): { label: string; className: string } | null {
  const value = parseMark(row.input)
  if (value === null) return null
  if (value >= 90) return { label: '优秀', className: 'pill--success' }
  if (value >= 80) return { label: '良好', className: 'pill--info' }
  if (value >= 70) return { label: '中等', className: 'pill--mid' }
  if (value >= 60) return { label: '及格', className: 'pill--warn' }
  return { label: '不及格', className: 'pill--danger' }
}

/** 加载课程列表（课程接口自带已出分/总人数进度） */
async function loadCourses(): Promise<void> {
  courseLoading.value = true
  coursesError.value = false
  try {
    courses.value = await markApi.courses()
    const targetCourseId = extractQuery(route.query.courseId)
    if (targetCourseId && courses.value.some((course) => course.courseId === targetCourseId)) {
      // 深链指定课程：自动选中并在后续逻辑中加载其花名册
      currentCourseId.value = targetCourseId
    } else if (!courses.value.some((course) => course.courseId === currentCourseId.value)) {
      currentCourseId.value = courses.value[0]?.courseId ?? ''
      loadedCourseId.value = ''
    }
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
    coursesError.value = true
  } finally {
    courseLoading.value = false
  }
}

/** 加载某课程学生名单；切换课程时清空旧名单，刷新同一课程时保留旧数据作为过渡 */
async function loadStudents(courseId = currentCourseId.value): Promise<void> {
  const requestSeq = ++studentsRequestSeq

  if (!courseId) {
    rows.value = []
    loadedCourseId.value = ''
    studentsLoading.value = false
    return
  }

  const sameCourse = courseId === loadedCourseId.value
  loadedCourseId.value = courseId
  if (!sameCourse) {
    rows.value = []
  }

  studentsLoading.value = true
  studentsError.value = false
  try {
    const list = await markApi.students(courseId)
    if (requestSeq !== studentsRequestSeq) return
    rows.value = list.map(toEditableRow)
  } catch {
    if (requestSeq !== studentsRequestSeq) return
    // http 拦截器已用 ElMessage 展示后端 message
    studentsError.value = true
    if (!sameCourse) {
      rows.value = []
    }
  } finally {
    if (requestSeq === studentsRequestSeq) {
      studentsLoading.value = false
    }
  }
}

/** 加载单门课程统计；快速切换课程时丢弃过期响应 */
async function loadCourseStats(courseId = currentCourseId.value): Promise<void> {
  const requestSeq = ++statsRequestSeq

  if (!courseId) {
    stats.value = null
    statsError.value = false
    statsLoading.value = false
    return
  }

  statsLoading.value = true
  statsError.value = false
  try {
    const result = await markApi.courseStats(courseId)
    if (requestSeq !== statsRequestSeq || courseId !== currentCourseId.value) return
    stats.value = result
  } catch {
    if (requestSeq !== statsRequestSeq || courseId !== currentCourseId.value) return
    // http 拦截器已用 ElMessage 展示后端 message
    stats.value = null
    statsError.value = true
  } finally {
    if (requestSeq === statsRequestSeq) {
      statsLoading.value = false
    }
  }
}

/** 切换课程：有未保存修改时先确认，取消则回退到当前已加载课程 */
async function handleCourseChange(nextId: string): Promise<void> {
  if (!nextId) {
    currentCourseId.value = loadedCourseId.value
    return
  }
  if (nextId === loadedCourseId.value) return

  if (isDirty.value) {
    try {
      await ElMessageBox.confirm(
        `当前课程有 ${dirtyCount.value} 名学生的成绩尚未保存，切换课程后这些修改会丢失。`,
        '切换课程',
        {
          confirmButtonText: '放弃修改并切换',
          cancelButtonText: '继续录入',
          type: 'warning',
        }
      )
    } catch {
      currentCourseId.value = loadedCourseId.value
      return
    }
  }

  currentCourseId.value = nextId
  filter.value = 'all'

  // 切换课程时立即清空旧统计与导入结果，避免旧课程数据短暂串台
  stats.value = null
  statsError.value = false
  importResult.value = null
  importCourseName.value = ''
  importedCourseId = ''
  importDialogVisible.value = false

  await Promise.all([loadStudents(nextId), loadCourseStats(nextId)])
}

/** 深链变化：课程列表就绪后自动选中目标课程并加载花名册；同一课程不重复加载 */
watch(() => route.query.courseId, (value) => {
  const target = extractQuery(value)
  if (!target) return
  const exists = courses.value.some((course) => course.courseId === target)
  if (exists && target !== currentCourseId.value) {
    void handleCourseChange(target)
  }
})

/** 恢复为上次保存的成绩 */
async function handleReset(): Promise<void> {
  if (!isDirty.value) {
    ElMessage.info('当前没有未保存的修改')
    return
  }
  try {
    await ElMessageBox.confirm(
      `确定放弃 ${dirtyCount.value} 名学生的未保存修改吗？恢复后无法撤销。`,
      '重置修改',
      {
        confirmButtonText: '放弃并恢复',
        cancelButtonText: '继续编辑',
        type: 'warning',
      }
    )
  } catch {
    return
  }

  rows.value = rows.value.map((row) => ({
    ...row,
    input: markToInput(row.originalMark),
    error: '',
  }))
  ElMessage.success('已恢复到上次保存的成绩')
}

/** 批量保存：只提交有分数的学生 */
async function handleSave(): Promise<void> {
  if (!currentCourseId.value) {
    ElMessage.warning('请先选择课程')
    return
  }
  if (!canEdit.value) {
    ElMessage.warning(lockHint.value || '当前成绩状态不可修改')
    return
  }
  if (rows.value.length === 0) {
    ElMessage.warning('该课程暂无可录入的学生')
    return
  }
  if (invalidCount.value > 0) {
    filter.value = 'all'
    ElMessage.error(`有 ${invalidCount.value} 条成绩格式不正确，请先修正标红的输入`)
    return
  }

  // 有分数 → 写入；原已有分数、本次清空 → 提交 null 删除该条成绩。
  const items = rows.value
    .map((row) => ({
      sno: row.sno,
      mark: parseMark(row.input),
      cleared: row.originalMark !== null && row.input.trim() === '',
    }))
    .filter((item) => item.mark !== null || item.cleared)
    .map((item) => ({ sno: item.sno, mark: item.mark }))

  const graded = items.filter((item) => item.mark !== null).length
  const cleared = items.length - graded

  if (items.length === 0) {
    ElMessage.warning('还没有录入任何分数，未提交')
    return
  }

  try {
    await ElMessageBox.confirm(
      `共 ${rows.value.length} 人：提交 ${graded} 条分数${
        cleared > 0 ? `，清除 ${cleared} 条已出成绩` : ''
      }。确认保存吗？`,
      `保存「${currentCourse.value?.courseName ?? '当前课程'}」成绩`,
      {
        confirmButtonText: '保存成绩',
        cancelButtonText: '继续检查',
        type: 'info',
      }
    )
  } catch {
    return
  }

  saving.value = true
  try {
    const count = await markApi.save(
      currentCourseId.value,
      items.map((item) => ({ sno: item.sno, mark: item.mark }))
    )
    ElMessage.success(`成绩已保存为草稿，共更新 ${count} 条记录`)
    await loadCourses()
    await loadStudents(currentCourseId.value)
    await loadCourseStats(currentCourseId.value)
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
  } finally {
    saving.value = false
  }
}

/** 状态流转后刷新课程（状态/进度）、名单与统计 */
async function refreshAfterWorkflow(): Promise<void> {
  const courseId = currentCourseId.value
  await loadCourses()
  if (!courseId || !courses.value.some((c) => c.courseId === courseId)) return
  await Promise.all([loadStudents(courseId), loadCourseStats(courseId)])
}

/** 提交审核：草稿 → 待审核（提交后教师不可再改，等待教务审核锁定） */
async function handleSubmit(): Promise<void> {
  if (!currentCourseId.value || !canSubmit.value) return
  const courseName = currentCourse.value?.courseName ?? '当前课程'
  if (isDirty.value) {
    ElMessage.warning('有未保存的修改，请先保存为草稿再提交审核')
    return
  }
  try {
    await ElMessageBox.confirm(
      `提交「${courseName}」成绩后将进入教务审核，审核期间教师不能修改。确认提交审核吗？`,
      '提交审核',
      { confirmButtonText: '提交审核', cancelButtonText: '继续检查', type: 'warning' }
    )
  } catch {
    return
  }
  workflowBusy.value = true
  try {
    const result = await markApi.submit(currentCourseId.value)
    ElMessage.success(`「${courseName}」${result.gradeStatusLabel === '待审核' ? '成绩已提交审核，等待教务审核通过' : '状态已更新'}`)
    await refreshAfterWorkflow()
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
  } finally {
    workflowBusy.value = false
  }
}

/** 审核通过（仅管理员）：待审核 → 已锁定，并发布成绩通知 */
async function handleApprove(): Promise<void> {
  if (!currentCourseId.value || !canApprove.value) return
  const courseName = currentCourse.value?.courseName ?? '当前课程'
  try {
    await ElMessageBox.confirm(
      `审核通过后「${courseName}」成绩将被锁定并发布到学生端（学生可查询并收到出分通知），锁定后不能直接修改。确认审核通过吗？`,
      '审核通过',
      { confirmButtonText: '审核通过', cancelButtonText: '取消', type: 'warning' }
    )
  } catch {
    return
  }
  workflowBusy.value = true
  try {
    const result = await markApi.approve(currentCourseId.value)
    ElMessage.success(`「${courseName}」${result.gradeStatusLabel === '已锁定' ? '审核通过，成绩已锁定并发布' : '状态已更新'}`)
    await refreshAfterWorkflow()
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
  } finally {
    workflowBusy.value = false
  }
}

/** 退回重审（仅管理员）：待审核/已锁定 → 草稿 */
async function handleReject(): Promise<void> {
  if (!currentCourseId.value || !canReject.value) return
  const courseName = currentCourse.value?.courseName ?? '当前课程'
  const wasLocked = gradeStatus.value === 'Locked'
  try {
    await ElMessageBox.confirm(
      wasLocked
        ? `确认将已锁定的「${courseName}」成绩退回重审（解锁为草稿）吗？解锁后学生端将暂时看不到该课程成绩，修改完成后需重新提交审核。`
        : `确认将「${courseName}」成绩退回教师修改（草稿）吗？`,
      '退回重审',
      { confirmButtonText: '退回重审', cancelButtonText: '取消', type: 'warning' }
    )
  } catch {
    return
  }
  workflowBusy.value = true
  try {
    await markApi.reject(currentCourseId.value)
    ElMessage.success(`「${courseName}」已退回重审（草稿），可重新修改并提交审核`)
    await refreshAfterWorkflow()
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
  } finally {
    workflowBusy.value = false
  }
}

/** 导出当前课程花名册，文件名优先使用后端 Content-Disposition */
async function handleExportRoster(): Promise<void> {
  if (!currentCourseId.value) {
    ElMessage.warning('请先选择课程')
    return
  }
  if (rosterExporting.value) return

  rosterExporting.value = true
  try {
    const { blob, filename } = await markApi.exportRoster(currentCourseId.value)
    downloadBlob(blob, filename)
    ElMessage.success(`花名册已导出：${filename}`)
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
  } finally {
    rosterExporting.value = false
  }
}

/** 打开系统文件选择器，不自动上传 */
function triggerRosterImport(): void {
  if (!currentCourseId.value) {
    ElMessage.warning('请先选择课程')
    return
  }
  if (!canEdit.value) {
    ElMessage.warning(lockHint.value || '当前成绩状态不可导入覆盖')
    return
  }
  if (rosterImporting.value) return
  rosterFileInput.value?.click()
}

/** 选择文件后先确认再上传；取消确认不会发起任何请求 */
async function handleRosterFileChange(event: Event): Promise<void> {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  // 清空 input，保证连续选择同一文件也能再次触发 change
  input.value = ''
  if (!file) return
  if (!currentCourseId.value) return

  if (!/\.xlsx$/i.test(file.name)) {
    ElMessage.error('仅支持 .xlsx 格式的花名册文件')
    return
  }
  if (file.size === 0) {
    ElMessage.error('文件为空，请选择已填写成绩的花名册')
    return
  }

  const courseId = currentCourseId.value
  const courseName = currentCourse.value?.courseName ?? '当前课程'

  try {
    await ElMessageBox.confirm(
      `文件「${file.name}」将按【学号】【成绩】两列覆盖写入，未填成绩的行跳过；学号不存在或成绩不合法的行会记入错误明细。确认导入「${courseName}」吗？`,
      '导入成绩',
      {
        confirmButtonText: '确认导入',
        cancelButtonText: '取消',
        type: 'warning',
      }
    )
  } catch {
    return
  }

  rosterImporting.value = true
  try {
    const result = await markApi.importRoster(courseId, file)
    // 极端情况下课程在请求期间被切换：不弹旧课程结果，但仍如实提示写入条数
    if (currentCourseId.value !== courseId) {
      ElMessage.success(
        `「${courseName}」花名册已导入：写入 ${result.updated} 条，跳过 ${result.skipped} 条`
      )
      return
    }
    importResult.value = result
    importCourseName.value = courseName
    importedCourseId = courseId
    importDialogVisible.value = true
    ElMessage.success(`导入完成：写入 ${result.updated} 条，跳过 ${result.skipped} 条`)
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
  } finally {
    rosterImporting.value = false
  }
}

/** 结果对话框关闭后再刷新，避免刷新请求打断阅读导入明细 */
async function handleImportDialogClosed(): Promise<void> {
  const courseId = importedCourseId
  importedCourseId = ''
  importResult.value = null
  importCourseName.value = ''

  if (!courseId || courseId !== currentCourseId.value) return
  await loadCourses()
  // 刷新课程列表可能剔除已删除课程；只有仍是当前课程时才刷新名单与统计
  if (courseId !== currentCourseId.value) return
  await Promise.all([loadStudents(courseId), loadCourseStats(courseId)])
}

function handleBeforeUnload(event: BeforeUnloadEvent): void {
  if (!isDirty.value) return
  event.preventDefault()
  event.returnValue = ''
}

onBeforeRouteLeave(async () => {
  if (!isDirty.value || saving.value) return true
  try {
    await ElMessageBox.confirm(
      `「${currentCourse.value?.courseName ?? '当前课程'}」有 ${dirtyCount.value} 名学生的成绩尚未保存，离开后这些修改会丢失。`,
      '离开页面',
      {
        confirmButtonText: '放弃并离开',
        cancelButtonText: '留在本页',
        type: 'warning',
      }
    )
    return true
  } catch {
    return false
  }
})

onMounted(async () => {
  window.addEventListener('beforeunload', handleBeforeUnload)
  await loadCourses()
  if (currentCourseId.value) {
    await Promise.all([
      loadStudents(currentCourseId.value),
      loadCourseStats(currentCourseId.value),
    ])
  }
})

onBeforeUnmount(() => {
  window.removeEventListener('beforeunload', handleBeforeUnload)
})
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in">
      <div class="page-head__main">
        <span class="eyebrow-line">学籍档案 · 成绩管理</span>
        <h1 class="page-head__title">录入成绩</h1>
        <p class="page-head__desc">
          任课教师管理本人教学班：按课程登记百分制成绩，保存为草稿；提交审核并经教务审核锁定后，学生端才可查询该课程成绩。
        </p>
      </div>
      <div class="page-head__actions mark-workflow-actions">
        <el-tag
          v-if="currentCourse"
          class="mark-status-tag"
          :type="gradeStatus === 'Locked' ? 'success' : gradeStatus === 'Submitted' ? 'warning' : 'info'"
          effect="light"
          round
        >
          {{ gradeStatusLabel }}
        </el-tag>
        <el-button
          v-if="!isAdmin && currentCourse"
          type="primary"
          :icon="Check"
          :loading="saving"
          :disabled="saveDisabled"
          @click="handleSave"
        >
          保存成绩
        </el-button>
        <el-button
          v-if="currentCourse && (isAdmin || gradeStatus === 'Draft')"
          type="success"
          :icon="Upload"
          :loading="workflowBusy"
          :disabled="!canSubmit || saving || isDirty || studentsLoading"
          @click="handleSubmit"
        >
          提交审核
        </el-button>
        <el-button
          v-if="canApprove"
          type="success"
          :icon="CircleCheck"
          :loading="workflowBusy"
          :disabled="saving"
          @click="handleApprove"
        >
          审核通过
        </el-button>
        <el-button
          v-if="canReject"
          type="warning"
          :icon="RefreshLeft"
          :loading="workflowBusy"
          :disabled="saving"
          @click="handleReject"
        >
          退回重审
        </el-button>
      </div>
    </header>

    <div v-if="currentCourse && lockHint" class="mark-lock-banner reveal" :class="{ 'mark-lock-banner--locked': gradeStatus === 'Locked' }">
      <el-icon><Lock /></el-icon>
      <span>{{ lockHint }}</span>
    </div>

    <section class="metric-strip reveal" style="--cols: 4">
      <div class="metric metric--rich">
        <span class="metric__icon is-violet"><el-icon><User /></el-icon></span>
        <div class="metric__body">
          <div class="metric__label">应录人数</div>
          <div class="metric__value num">
            {{ totalCountText }}<span class="metric__unit">人</span>
          </div>
          <div class="metric__note">当前课程选课名单</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-pink"><el-icon><Check /></el-icon></span>
        <div class="metric__body">
          <div class="metric__label">已出分</div>
          <div class="metric__value num">
            {{ gradedCountText }}<span class="metric__unit">人</span>
          </div>
          <div class="metric__note">占名单 {{ progressPercent }}%</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-cyan"><el-icon><Clock /></el-icon></span>
        <div class="metric__body">
          <div class="metric__label">未出分</div>
          <div class="metric__value num">
            {{ pendingCountText }}<span class="metric__unit">人</span>
          </div>
          <div class="metric__note">留空将不计入本次提交</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-mint"><el-icon><Medal /></el-icon></span>
        <div class="metric__body">
          <div class="metric__label">平均分</div>
          <div class="metric__value num">
            {{ averageTextUp }}<span v-if="averageScore !== null" class="metric__unit">分</span>
          </div>
          <div class="metric__note">按当前已填成绩即时计算</div>
        </div>
      </div>
    </section>

    <div class="filter-bar reveal reveal-1">
      <div class="filter-field">
        <span class="filter-field__label">课程</span>
        <el-select
          v-model="currentCourseId"
          class="mark-course-select"
          placeholder="选择要录入成绩的课程"
          :loading="courseLoading"
          :disabled="saving || courses.length === 0"
          @change="handleCourseChange"
        >
          <el-option
            v-for="item in courses"
            :key="item.courseId"
            :label="item.courseName"
            :value="item.courseId"
          >
            <div class="course-option">
              <span class="course-option__name">{{ item.courseName }}</span>
              <span class="course-option__meta num">
                {{ item.gradeStatusLabel || '草稿' }} · 已出分 {{ item.gradedCount }} / {{ item.totalCount }}
              </span>
            </div>
          </el-option>
        </el-select>
      </div>

      <el-radio-group v-model="filter" class="mark-filter" size="small">
        <el-radio-button value="all">全部 {{ filterCounts.all }}</el-radio-button>
        <el-radio-button value="ungraded">未出分 {{ filterCounts.ungraded }}</el-radio-button>
        <el-radio-button value="graded">已出分 {{ filterCounts.graded }}</el-radio-button>
        <el-radio-button value="failed">不及格 {{ filterCounts.failed }}</el-radio-button>
      </el-radio-group>

      <span class="filter-spacer" />
      <span class="text-soft mark-hint">成绩范围 0–100，留空表示未出分</span>
      <div class="mark-roster-actions">
        <el-button
          size="small"
          :icon="Download"
          :loading="rosterExporting"
          :disabled="!currentCourseId || saving || rosterImporting || rosterExporting"
          @click="handleExportRoster"
        >
          导出花名册
        </el-button>
        <el-button
          size="small"
          :icon="Upload"
          :loading="rosterImporting"
          :disabled="!currentCourseId || !canEdit || saving || rosterImporting || rosterExporting"
          :title="!canEdit ? lockHint : '仅草稿状态（或管理员在待审核状态）可导入覆盖'"
          @click="triggerRosterImport"
        >
          导入成绩
        </el-button>
        <input
          ref="rosterFileInput"
          class="visually-hidden"
          type="file"
          accept=".xlsx"
          tabindex="-1"
          aria-hidden="true"
          @change="handleRosterFileChange"
        />
      </div>
    </div>

    <section v-if="currentCourseId" class="panel stats-panel reveal reveal-2">
      <div class="panel__head">
        <div class="panel__titles">
          <h2 class="panel__title">课程统计</h2>
          <p class="panel__sub">按已保存成绩计算；分数段占比以已出分人数为分母</p>
        </div>
        <div class="panel__actions">
          <span v-if="statsLoading" class="text-soft stats-status">统计加载中…</span>
          <span v-else-if="statsError && stats" class="text-soft stats-status stats-status--error">
            刷新失败，展示上次统计
          </span>
          <span v-else-if="stats?.gradedCount" class="pill pill--neutral">
            <span class="pill__dot" />已出分 {{ stats.gradedCount }} / {{ stats.totalCount }}
          </span>
        </div>
      </div>

      <div class="panel__body stats-body">
        <div v-if="statsLoading && !stats" class="stats-skeleton">
          <el-skeleton :rows="4" animated />
        </div>

        <div v-else-if="statsError && !stats" class="empty-block empty-block--compact">
          <div class="empty-block__icon"><el-icon><Files /></el-icon></div>
          <div class="empty-block__title">课程统计加载失败</div>
          <p class="empty-block__desc">请稍后重试；若持续失败，请确认课程是否仍然存在。</p>
          <el-button text type="primary" @click="loadCourseStats(currentCourseId)">
            重新加载
          </el-button>
        </div>

        <div v-else-if="!statsHasData" class="empty-block empty-block--compact">
          <div class="empty-block__icon"><el-icon><EditPen /></el-icon></div>
          <div class="empty-block__title">该课程还没有已保存成绩</div>
          <p class="empty-block__desc">
            录入并保存成绩后，这里会生成平均分、及格率、最高/最低分与分数段分布。
          </p>
        </div>

        <div v-else class="stats-layout">
          <div class="stats-overview stagger">
            <div class="stat-figure">
              <span class="stat-figure__label">平均分</span>
              <span class="stat-figure__value num">
                {{ formatStatScore(stats?.averageScore) }}<span class="stat-figure__unit">分</span>
              </span>
              <span class="stat-figure__note">按已出分成绩算术平均</span>
            </div>
            <div class="stat-figure">
              <span class="stat-figure__label">及格率</span>
              <span class="stat-figure__value num">
                {{ formatStatPercent(stats?.passRate) }}
              </span>
              <span class="stat-figure__note">成绩 ≥ 60 分</span>
            </div>
            <div class="stat-figure">
              <span class="stat-figure__label">最高分</span>
              <span class="stat-figure__value num">
                {{ formatStatScore(stats?.maxScore) }}<span class="stat-figure__unit">分</span>
              </span>
              <span class="stat-figure__note">已出分中的最高成绩</span>
            </div>
            <div class="stat-figure">
              <span class="stat-figure__label">最低分</span>
              <span class="stat-figure__value num">
                {{ formatStatScore(stats?.minScore) }}<span class="stat-figure__unit">分</span>
              </span>
              <span class="stat-figure__note">已出分中的最低成绩</span>
            </div>
            <div class="stat-figure">
              <span class="stat-figure__label">已出分</span>
              <span class="stat-figure__value num">
                {{ stats?.gradedCount ?? 0 }}<span class="stat-figure__unit">人</span>
              </span>
              <span class="stat-figure__note">应录 {{ stats?.totalCount ?? 0 }} 人</span>
            </div>
            <div class="stat-figure">
              <span class="stat-figure__label">未出分</span>
              <span class="stat-figure__value num">
                {{ stats?.ungradedCount ?? 0 }}<span class="stat-figure__unit">人</span>
              </span>
              <span class="stat-figure__note">留空或尚未录入</span>
            </div>
          </div>

          <div class="stats-bands">
            <div class="stats-bands__head">
              <span>分数段</span>
              <span class="text-soft">占已出分人数</span>
            </div>
            <div v-for="(band, index) in statsBands" :key="band.name" class="band-row">
              <span class="band-row__name">{{ band.name }}</span>
              <div
                class="band-row__track"
                role="img"
                :aria-label="`${band.name}：${band.value} 人，占 ${bandPercent(band.value).toFixed(1)}%`"
              >
                <span
                  class="band-row__fill bar-grow"
                  :class="bandFillClass(band.name)"
                  :style="{ width: `${bandPercent(band.value)}%`, '--grow-delay': `${index * 70}ms` }"
                />
              </div>
              <span class="band-row__count num">
                {{ band.value }}<span class="band-row__unit">人</span>
              </span>
              <span class="band-row__percent num">
                {{ bandPercent(band.value).toFixed(1) }}%
              </span>
            </div>
          </div>
        </div>
      </div>
    </section>

    <section class="panel panel--flush reveal reveal-2">
      <div v-if="currentCourse" class="panel__head">
        <div class="panel__titles">
          <h2 class="panel__title">{{ currentCourse.courseName }}</h2>
          <p class="panel__sub">
            已出分 <span class="num">{{ gradedCount }}</span> /
            <span class="num">{{ totalCount }}</span> 人
            <span v-if="invalidCount" class="text-danger"> · {{ invalidCount }} 条待修正</span>
          </p>
        </div>
        <div class="panel__actions">
          <span v-if="isDirty" class="pill pill--warn">
            <span class="pill__dot" />未保存 {{ dirtyCount }}
          </span>
          <div v-if="totalCount > 0" class="progress-wrap">
            <el-progress
              :percentage="progressPercent"
              :stroke-width="6"
              :show-text="false"
              class="grade-progress"
            />
            <span class="progress-percent num">{{ progressPercent }}%</span>
          </div>
        </div>
      </div>

      <div class="panel__body" v-loading="studentsLoading && rows.length > 0">
        <div v-if="courseLoading && courses.length === 0" class="panel-skeleton">
          <el-skeleton :rows="4" animated />
        </div>

        <div v-else-if="coursesError && courses.length === 0" class="empty-block">
          <div class="empty-block__icon"><el-icon><Files /></el-icon></div>
          <div class="empty-block__title">课程列表加载失败</div>
          <p class="empty-block__desc">请检查网络后重试，或联系教务管理员确认课程数据。</p>
          <el-button text type="primary" @click="loadCourses">重新加载</el-button>
        </div>

        <div v-else-if="courses.length === 0" class="empty-block">
          <div class="empty-block__icon"><el-icon><Files /></el-icon></div>
          <div class="empty-block__title">暂无可录入的课程</div>
          <p class="empty-block__desc">课程库中还没有课程，或当前账号没有可维护的课程。</p>
        </div>

        <div v-else-if="!currentCourseId" class="empty-block">
          <div class="empty-block__icon"><el-icon><EditPen /></el-icon></div>
          <div class="empty-block__title">先选择一门课程</div>
          <p class="empty-block__desc">在上方课程选择器中选择课程后，这里会列出选课学生名单。</p>
        </div>

        <div v-else-if="studentsLoading && rows.length === 0" class="panel-skeleton">
          <el-skeleton :rows="5" animated />
        </div>

        <div v-else-if="studentsError && rows.length === 0" class="empty-block">
          <div class="empty-block__icon"><el-icon><EditPen /></el-icon></div>
          <div class="empty-block__title">学生名单加载失败</div>
          <p class="empty-block__desc">请稍后重试；若持续失败，请确认课程是否仍然存在。</p>
          <el-button text type="primary" @click="loadStudents(currentCourseId)">
            重新加载
          </el-button>
        </div>

        <div v-else-if="rows.length === 0" class="empty-block">
          <div class="empty-block__icon"><el-icon><EditPen /></el-icon></div>
          <div class="empty-block__title">该课程还没有学生选课</div>
          <p class="empty-block__desc">学生完成选课后，名单会自动出现在这里。</p>
        </div>

        <div v-else-if="filteredRows.length === 0" class="empty-block">
          <div class="empty-block__icon"><el-icon><EditPen /></el-icon></div>
          <div class="empty-block__title">当前筛选下没有学生</div>
          <p class="empty-block__desc">换一个筛选条件，或查看全部名单。</p>
          <el-button text type="primary" @click="filter = 'all'">查看全部</el-button>
        </div>

        <template v-else>
          <el-table
            :data="filteredRows"
            row-key="sno"
            :row-class-name="rowClassName"
            class="mark-table"
            max-height="520"
            style="width: 100%"
          >
            <el-table-column type="index" label="序号" width="64" align="center" />
            <el-table-column prop="sno" label="学号" width="128">
              <template #default="{ row }">
                <span class="num">{{ row.sno }}</span>
              </template>
            </el-table-column>
            <el-table-column label="学生" min-width="220">
              <template #default="{ row }">
                <div class="student-cell">
                  <span class="avatar" :class="avatarTone(row.name)" aria-hidden="true">
                    {{ row.name.slice(0, 1) }}
                  </span>
                  <div class="student-cell__text">
                    <span class="student-cell__name">{{ row.name }}</span>
                    <span class="student-cell__major">{{ row.majorName || '—' }}</span>
                  </div>
                </div>
              </template>
            </el-table-column>
            <el-table-column prop="gender" label="性别" width="72" align="center">
              <template #default="{ row }">{{ row.gender || '—' }}</template>
            </el-table-column>
            <el-table-column label="成绩" width="176" align="center">
              <template #default="{ row }">
                <div class="mark-cell">
                  <el-input
                    v-model="row.input"
                    class="mark-input"
                    :class="{ 'is-invalid': row.error }"
                    placeholder="未录入"
                    inputmode="numeric"
                    :disabled="!canEdit"
                    :aria-invalid="!!row.error"
                    :aria-label="`${row.name}的成绩，0 到 100`"
                    @input="onMarkInput(row)"
                    @blur="normalizeRow(row)"
                  />
                  <span v-if="row.error" class="mark-cell__error">{{ row.error }}</span>
                </div>
              </template>
            </el-table-column>
            <el-table-column label="等级" width="100" align="center">
              <template #default="{ row }">
                <span v-if="levelOf(row)" class="pill" :class="levelOf(row)!.className">
                  {{ levelOf(row)!.label }}
                </span>
                <span v-else class="text-soft">—</span>
              </template>
            </el-table-column>
            <el-table-column label="状态" width="104" align="center">
              <template #default="{ row }">
                <span class="pill" :class="rowStatus(row).className">
                  <span class="pill__dot" />{{ rowStatus(row).label }}
                </span>
              </template>
            </el-table-column>
          </el-table>

          <div class="grade-foot">
            <div class="grade-foot__meta">
              <span class="text-soft">
                留空表示未出分；保存时只提交已填写的成绩。保存为草稿不影响学生端，审核锁定后学生才可查询。
              </span>
              <span class="text-soft">
                当前显示 <span class="num">{{ filteredRows.length }}</span> 人
              </span>
            </div>
            <div class="grade-foot__actions">
              <span v-if="isDirty" class="pill pill--warn">
                <span class="pill__dot" />未保存 {{ dirtyCount }}
              </span>
              <el-button
                :icon="RefreshLeft"
                :disabled="!isDirty || saving || !canEdit"
                @click="handleReset"
              >
                重置修改
              </el-button>
              <el-button
                type="primary"
                :icon="Check"
                :loading="saving"
                :disabled="saveDisabled"
                @click="handleSave"
              >
                保存草稿
              </el-button>
            </div>
          </div>
        </template>
      </div>
    </section>

    <el-dialog
      v-model="importDialogVisible"
      title="导入结果"
      width="540px"
      class="import-dialog"
      @closed="handleImportDialogClosed"
    >
      <div v-if="importResult" class="import-result">
        <div class="import-result__course">
          <span class="text-soft">课程</span>
          <span>{{ importCourseName }}</span>
        </div>

        <div class="import-summary">
          <div class="import-summary__cell">
            <span class="import-summary__label">总行数</span>
            <span class="import-summary__value num">{{ importResult.totalRows }}</span>
          </div>
          <div class="import-summary__cell">
            <span class="import-summary__label">成功写入</span>
            <span class="import-summary__value num">{{ importResult.updated }}</span>
          </div>
          <div class="import-summary__cell">
            <span class="import-summary__label">跳过</span>
            <span class="import-summary__value num">{{ importResult.skipped }}</span>
          </div>
        </div>

        <div v-if="importResult.errors.length > 0" class="import-errors">
          <div class="import-errors__head">
            <span class="pill pill--warn">
              <span class="pill__dot" />{{ importResult.errors.length }} 条未写入
            </span>
            <span v-if="importResult.errors.length > 6" class="text-soft">
              列表可滚动查看全部
            </span>
            <span v-else class="text-soft">其余行已覆盖写入</span>
          </div>
          <ol class="import-errors__list">
            <li v-for="(error, index) in importResult.errors" :key="`${index}-${error}`">
              <span class="import-errors__index num">{{ index + 1 }}</span>
              <span>{{ error }}</span>
            </li>
          </ol>
        </div>

        <div v-else class="import-ok">
          <span class="pill pill--success"><span class="pill__dot" />全部写入成功</span>
          <span class="text-soft">关闭后会自动刷新名单、课程进度与本课程统计。</span>
        </div>
      </div>

      <template #footer>
        <el-button type="primary" @click="importDialogVisible = false">
          关闭并刷新
        </el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.mark-workflow-actions {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
}

.mark-status-tag {
  margin-right: 4px;
  font-weight: 600;
}

.mark-lock-banner {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 14px;
  padding: 10px 14px;
  font-size: 12.5px;
  line-height: 1.5;
  color: #8a5a00;
  background: #fff7e6;
  border: 1px solid #ffe0a3;
  border-radius: var(--radius-m);
}

.mark-lock-banner--locked {
  color: #1f6f4a;
  background: #ecf9f1;
  border-color: #b7e4c7;
}

.metric-strip {
  margin-bottom: 16px;
}

.filter-field {
  display: flex;
  flex-direction: column;
  gap: 5px;
}

.filter-field__label {
  font-size: 11px;
  letter-spacing: 0.04em;
  color: var(--ink-3);
}

.filter-bar .mark-course-select {
  width: 320px;
}

.course-option {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 18px;
}

.course-option__name {
  color: var(--ink);
}

.course-option__meta {
  font-size: 12px;
  color: var(--ink-3);
}

.mark-filter {
  flex-wrap: wrap;
}

.mark-filter :deep(.el-radio-button__inner) {
  font-size: 12px;
}

.mark-hint {
  font-size: 12px;
}

.panel-skeleton {
  padding: 20px 22px;
}

.mark-roster-actions {
  display: flex;
  align-items: center;
  gap: 8px;
  flex-shrink: 0;
  margin-left: auto;
}

.visually-hidden {
  position: absolute;
  width: 1px;
  height: 1px;
  padding: 0;
  margin: -1px;
  overflow: hidden;
  clip: rect(0 0 0 0);
  white-space: nowrap;
  border: 0;
}

.stats-status {
  font-size: 11.5px;
}

.stats-status--error {
  color: var(--warn);
}

.stats-body {
  padding: 18px 20px;
}

.stats-skeleton {
  padding: 2px 2px 6px;
}

.empty-block--compact {
  padding: 24px 16px;
  gap: 6px;
}

.stats-layout {
  display: grid;
  grid-template-columns: minmax(0, 1.35fr) minmax(300px, 1fr);
  align-items: start;
  gap: 24px;
}

.stats-overview {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 12px;
}

.stat-figure {
  position: relative;
  display: flex;
  flex-direction: column;
  gap: 3px;
  min-width: 0;
  padding: 14px 16px 13px;
  overflow: hidden;
  background: rgba(255, 255, 255, 0.66);
  border: 1px solid var(--hairline);
  border-radius: var(--radius-m);
}

.stat-figure::before {
  content: "";
  position: absolute;
  top: 0;
  left: 16px;
  right: 16px;
  height: 3px;
  border-radius: 0 0 3px 3px;
  background: var(--grad-primary);
}

.stat-figure__label {
  font-size: 11px;
  letter-spacing: 0.04em;
  color: var(--ink-3);
}

.stat-figure__value {
  font-family: var(--font-serif);
  font-size: 24px;
  line-height: 1.1;
  color: var(--ink);
}

.stat-figure__unit {
  margin-left: 3px;
  font-family: var(--font-sans);
  font-size: 11.5px;
  color: var(--ink-3);
}

.stat-figure__note {
  overflow: hidden;
  font-size: 10.5px;
  color: var(--ink-4);
  text-overflow: ellipsis;
  white-space: nowrap;
}

.stats-bands {
  min-width: 0;
  padding-top: 2px;
}

.stats-bands__head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 10px;
  margin-bottom: 7px;
  font-size: 10.5px;
  letter-spacing: 0.06em;
  color: var(--ink-4);
}

.band-row {
  display: grid;
  grid-template-columns: 58px minmax(0, 1fr) 46px 50px;
  align-items: center;
  gap: 8px;
  padding: 4px 0;
}

.band-row__name {
  font-size: 11.5px;
  color: var(--ink-2);
  font-variant-numeric: tabular-nums;
}

.band-row__track {
  height: 5px;
  overflow: hidden;
  background: var(--paper-deep);
  border-radius: 4px;
}

.band-row__fill {
  display: block;
  height: 100%;
  border-radius: 4px;
  background: var(--grad-primary);
  transition: width 0.5s var(--ease-out);
}

/* 分数段条形从 0 生长到目标宽度 */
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

/* 名单表格行轻入场：前 10 行错峰，步长 30ms */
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

.mark-table :deep(.el-table__row) {
  animation: aurora-row-enter 0.4s var(--ease-out) both;
}

.mark-table :deep(.el-table__row:nth-child(1)) {
  animation-delay: 0ms;
}

.mark-table :deep(.el-table__row:nth-child(2)) {
  animation-delay: 30ms;
}

.mark-table :deep(.el-table__row:nth-child(3)) {
  animation-delay: 60ms;
}

.mark-table :deep(.el-table__row:nth-child(4)) {
  animation-delay: 90ms;
}

.mark-table :deep(.el-table__row:nth-child(5)) {
  animation-delay: 120ms;
}

.mark-table :deep(.el-table__row:nth-child(6)) {
  animation-delay: 150ms;
}

.mark-table :deep(.el-table__row:nth-child(7)) {
  animation-delay: 180ms;
}

.mark-table :deep(.el-table__row:nth-child(8)) {
  animation-delay: 210ms;
}

.mark-table :deep(.el-table__row:nth-child(9)) {
  animation-delay: 240ms;
}

.mark-table :deep(.el-table__row:nth-child(10)) {
  animation-delay: 270ms;
}

/* 分数输入框 focus 光晕过渡 */
.mark-input :deep(.el-input__wrapper) {
  transition: box-shadow 0.2s ease, background 0.2s ease;
}

.band-row__fill--top {
  background: linear-gradient(90deg, #34d399, #10b9a3);
}

.band-row__fill--warn {
  background: linear-gradient(90deg, #fbbf24, #fb923c);
}

.band-row__fill--danger {
  background: linear-gradient(90deg, #e5484d, #f0797d);
}

.band-row__count {
  font-size: 11.5px;
  color: var(--ink);
  text-align: right;
}

.band-row__unit {
  margin-left: 2px;
  font-size: 10px;
  color: var(--ink-4);
}

.band-row__percent {
  font-size: 10.5px;
  color: var(--ink-3);
  text-align: right;
}

.import-result {
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.import-result__course {
  display: flex;
  align-items: baseline;
  gap: 8px;
  font-family: var(--font-serif);
  font-size: 15px;
  color: var(--ink);
}

.import-summary {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 1px;
  background: var(--hairline);
  border: 1px solid var(--hairline);
  border-radius: var(--radius-m);
  overflow: hidden;
}

.import-summary__cell {
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: 12px 14px;
  background: var(--surface);
}

.import-summary__label {
  font-size: 11px;
  color: var(--ink-3);
}

.import-summary__value {
  font-family: var(--font-serif);
  font-size: 24px;
  line-height: 1.1;
  color: var(--ink);
}

.import-errors {
  overflow: hidden;
  border: 1px solid var(--hairline);
  border-radius: var(--radius-m);
}

.import-errors__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  padding: 9px 12px;
  background: var(--paper-warm);
  border-bottom: 1px solid var(--hairline);
  font-size: 11.5px;
}

.import-errors__list {
  max-height: 190px;
  margin: 0;
  padding: 4px 12px;
  overflow-y: auto;
  overscroll-behavior: contain;
  list-style: none;
}

.import-errors__list li {
  display: flex;
  gap: 8px;
  padding: 5px 0;
  border-bottom: 1px dashed var(--hairline);
  font-size: 12px;
  line-height: 1.5;
  color: var(--ink-2);
}

.import-errors__list li:last-child {
  border-bottom: 0;
}

.import-errors__index {
  flex-shrink: 0;
  width: 18px;
  font-size: 11px;
  color: var(--ink-4);
}

.import-ok {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 10px;
  font-size: 12px;
}

.progress-wrap {
  display: flex;
  align-items: center;
  gap: 8px;
}

.grade-progress {
  width: 132px;
}

.progress-percent {
  min-width: 34px;
  text-align: right;
  font-size: 11.5px;
  color: var(--ink-3);
}

.student-cell {
  display: flex;
  align-items: center;
  gap: 12px;
  min-width: 0;
}

.avatar {
  display: grid;
  place-items: center;
  width: 38px;
  height: 38px;
  flex-shrink: 0;
  border-radius: 50%;
  color: #fff;
  font-family: var(--font-serif);
  font-size: 16px;
  font-weight: 700;
  box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.35), 0 6px 12px -6px rgba(60, 60, 140, 0.5);
}

.avatar--violet {
  background: var(--grad-violet);
}

.avatar--cyan {
  background: var(--grad-cyan);
}

.avatar--mint {
  background: var(--grad-mint);
}

.avatar--pink {
  background: var(--grad-pink);
}

.avatar--amber {
  background: var(--grad-amber);
}

.student-cell__text {
  display: flex;
  flex-direction: column;
  min-width: 0;
}

.student-cell__name {
  color: var(--ink);
  font-weight: 600;
  line-height: 1.35;
}

.student-cell__major {
  max-width: 220px;
  overflow: hidden;
  font-size: 11px;
  color: var(--ink-4);
  text-overflow: ellipsis;
  white-space: nowrap;
}

.pill--mid {
  color: #2682a5;
  background: #e7f4fa;
  border-color: #c8e5f1;
}

.mark-cell {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 3px;
}

.mark-input {
  width: 112px;
}

.mark-input :deep(.el-input__inner) {
  text-align: center;
  font-variant-numeric: tabular-nums;
}

.mark-input.is-invalid :deep(.el-input__wrapper) {
  box-shadow: 0 0 0 1px var(--seal) inset;
  background: var(--seal-soft);
}

.mark-cell__error {
  font-size: 10.5px;
  line-height: 1.2;
  color: var(--seal);
}

/* 吸底保存条一次性从下方轻浮现，结束后不保留位移 */
@keyframes foot-rise {
  from {
    opacity: 0;
    transform: translateY(12px);
  }
  to {
    opacity: 1;
    transform: translateY(0);
  }
}

.grade-foot {
  position: sticky;
  bottom: 0;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 12px 20px;
  background: rgba(255, 255, 255, 0.78);
  border-top: 1px solid var(--hairline);
  backdrop-filter: blur(12px);
  font-size: 12px;
  animation: foot-rise 0.45s var(--ease-out) backwards;
  animation-delay: 200ms;
}

.grade-foot__meta {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 14px;
}

.grade-foot__actions {
  display: flex;
  align-items: center;
  gap: 10px;
}

:deep(.el-table__row.row--ungraded td.el-table__cell) {
  background: rgba(221, 138, 18, 0.06);
}

:deep(.el-table__row.row--error td.el-table__cell) {
  background: rgba(229, 72, 77, 0.06);
}

@media (max-width: 1180px) {
  .filter-bar .mark-course-select {
    width: 280px;
  }

  .stats-layout {
    grid-template-columns: minmax(0, 1fr);
    gap: 18px;
  }

  .stats-overview {
    grid-template-columns: repeat(3, minmax(0, 1fr));
  }
}

@media (max-width: 760px) {
  .filter-bar .mark-course-select {
    width: 100%;
  }

  .mark-hint {
    display: none;
  }

  .filter-bar {
    flex-wrap: wrap;
  }

  .mark-roster-actions {
    width: 100%;
  }

  .mark-roster-actions :deep(.el-button) {
    flex: 1;
  }

  .stats-body {
    padding: 14px 12px;
  }

  .stats-overview {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .stat-figure {
    padding: 10px 12px;
  }

  .band-row {
    grid-template-columns: 52px minmax(0, 1fr) 42px 46px;
    gap: 6px;
  }

  .grade-foot {
    flex-direction: column;
    align-items: flex-start;
    gap: 4px;
  }
}
</style>
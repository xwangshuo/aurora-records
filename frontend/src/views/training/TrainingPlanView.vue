<script setup lang="ts">
// 教学计划：按专业维护培养计划课程、批量排课、查看已选学生与成绩
import { computed, onMounted, ref, watch } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import {
  ChatDotRound,
  Collection,
  DataAnalysis,
  Grid,
  Notebook,
  Plus,
  Refresh,
  School,
  Search,
  Setting,
  UserFilled,
} from '@element-plus/icons-vue'
import { courseApi, majorApi, studentApi, trainingPlanApi } from '@/api'
import { useCountUp } from '@/composables/useCountUp'
import type { Course, Major, StudentItem, TrainingPlanCourse, TrainingPlanStudent } from '@/types'

const majorOptions = ref<Major[]>([])
const currentMajorId = ref('')
const loading = ref(false)
const firstLoading = ref(true)
const list = ref<TrainingPlanCourse[]>([])

const keywordInput = ref('')
const keyword = ref('')
const onlySelected = ref(false)
const page = ref(1)
const pageSize = ref(10)

const currentMajor = computed(
  () => majorOptions.value.find((m) => m.majorId === currentMajorId.value) ?? null,
)

const currentMajorLabel = computed(() =>
  currentMajor.value
    ? `${currentMajor.value.majorName}（${currentMajor.value.majorId}）`
    : '尚未选择专业',
)

const filteredRows = computed(() => {
  const key = keyword.value.trim().toLowerCase()
  return list.value.filter((row) => {
    if (onlySelected.value && row.studentCount === 0) return false
    if (!key) return true
    return (
      row.courseName.toLowerCase().includes(key) ||
      row.courseId.toLowerCase().includes(key)
    )
  })
})

const total = computed(() => filteredRows.value.length)

const pagedRows = computed(() => {
  const start = (page.value - 1) * pageSize.value
  return filteredRows.value.slice(start, start + pageSize.value)
})

const rangeText = computed(() => {
  if (total.value === 0) return '0'
  const start = (page.value - 1) * pageSize.value + 1
  const end = Math.min(page.value * pageSize.value, total.value)
  return `${start}–${end}`
})

const plannedCredits = computed(() =>
  list.value.reduce((sum, row) => sum + Number(row.credit || 0), 0),
)
const plannedHours = computed(() =>
  list.value.reduce((sum, row) => sum + Number(row.hours || 0), 0),
)
const plannedSelections = computed(() =>
  list.value.reduce((sum, row) => sum + (row.studentCount || 0), 0),
)
const unselectedCourses = computed(
  () => list.value.filter((row) => row.studentCount === 0).length,
)

/* 极光动效 · KPI 数字滚动：选择专业后从 0 缓动到目标值 */
const plannedCourseText = useCountUp(() => (currentMajorId.value ? list.value.length : null))
const plannedCreditText = useCountUp(
  () => (currentMajorId.value ? plannedCredits.value : null),
  { decimals: 1, trimZeros: true },
)
const plannedHoursText = useCountUp(() => (currentMajorId.value ? plannedHours.value : null))
const plannedSelectionText = useCountUp(
  () => (currentMajorId.value ? plannedSelections.value : null),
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

const addVisible = ref(false)
const allCourses = ref<Course[]>([])
const courseLoading = ref(false)
const selectedCourseIds = ref<string[]>([])
const adding = ref(false)

const existingMap = computed(
  () => new Map(list.value.map((item) => [item.courseId, item])),
)
const availableCount = computed(
  () => allCourses.value.filter((course) => !existingMap.value.has(course.courseId)).length,
)

const studentsVisible = ref(false)
const studentsLoading = ref(false)
const studentRows = ref<TrainingPlanStudent[]>([])
const currentCourse = ref<TrainingPlanCourse | null>(null)
const gradedCount = computed(
  () =>
    studentRows.value.filter(
      (row) => row.mark !== null && row.mark !== undefined,
    ).length,
)

const detailVisible = ref(false)
const detailLoading = ref(false)
const detail = ref<StudentItem | null>(null)

function formatCredit(value?: number | null): string {
  if (value === null || value === undefined) return '—'
  const num = Number(value)
  return Number.isFinite(num) ? String(Number(num.toFixed(1))) : '—'
}

function formatDate(value?: string | null): string {
  if (!value || value.startsWith('0001')) return '—'
  return value.slice(0, 10)
}

function existingLabel(courseId: string): string {
  const item = existingMap.value.get(courseId)
  return item ? `已排课 · ${item.studentCount} 人` : '可添加'
}

function canSelectCourse(course: Course): boolean {
  return !existingMap.value.has(course.courseId)
}

function handleAddSelectionChange(rows: Course[]): void {
  selectedCourseIds.value = rows.map((row) => row.courseId)
}

function markWidth(mark: number): string {
  return `${Math.min(100, Math.max(0, mark))}%`
}

function markFillClass(mark: number): string {
  if (mark < 60) return 'score-bar__fill--danger'
  if (mark < 75) return 'score-bar__fill--warn'
  return ''
}

async function loadMajors(): Promise<void> {
  try {
    majorOptions.value = await majorApi.all()
    if (!currentMajorId.value && majorOptions.value.length > 0) {
      currentMajorId.value = majorOptions.value[0].majorId
    }
  } catch {
    majorOptions.value = []
  }
}

/** 培养计划课程为全量接口，筛选与分页在前端完成 */
async function loadPlan(): Promise<void> {
  if (!currentMajorId.value) {
    list.value = []
    firstLoading.value = false
    return
  }
  loading.value = true
  try {
    list.value = await trainingPlanApi.courses(currentMajorId.value)
    const pageCount = Math.max(1, Math.ceil(filteredRows.value.length / pageSize.value))
    if (page.value > pageCount) page.value = pageCount
  } catch {
    list.value = []
  } finally {
    loading.value = false
    firstLoading.value = false
  }
}

function handleMajorChange(): void {
  page.value = 1
  firstLoading.value = true
  loadPlan()
}

function handleSearch(): void {
  keyword.value = keywordInput.value.trim()
  page.value = 1
}

function handleReset(): void {
  keywordInput.value = ''
  keyword.value = ''
  onlySelected.value = false
  page.value = 1
}

function handleSizeChange(): void {
  page.value = 1
}

async function openAdd(): Promise<void> {
  if (!currentMajorId.value) {
    ElMessage.warning('请先选择专业')
    return
  }
  selectedCourseIds.value = []
  allCourses.value = []
  addVisible.value = true
  courseLoading.value = true
  try {
    allCourses.value = await courseApi.all()
  } catch {
    allCourses.value = []
  } finally {
    courseLoading.value = false
  }
}

async function handleAddCourses(): Promise<void> {
  if (!currentMajorId.value) return
  if (selectedCourseIds.value.length === 0) {
    ElMessage.warning('请至少选择一门课程')
    return
  }
  adding.value = true
  try {
    const count = await trainingPlanApi.addCourse(
      currentMajorId.value,
      selectedCourseIds.value,
    )
    ElMessage.success(
      count > 0
        ? `已加入培养计划，新增选课记录 ${count} 条`
        : '课程已在计划中，未产生新的选课记录',
    )
    addVisible.value = false
    await loadPlan()
  } catch {
    // 请求层已提示，保留弹窗与勾选
  } finally {
    adding.value = false
  }
}

async function openStudents(row: TrainingPlanCourse): Promise<void> {
  if (!currentMajorId.value || row.studentCount === 0) return
  currentCourse.value = row
  studentRows.value = []
  studentsVisible.value = true
  studentsLoading.value = true
  try {
    studentRows.value = await trainingPlanApi.students(
      currentMajorId.value,
      row.courseId,
    )
  } catch {
    studentRows.value = []
  } finally {
    studentsLoading.value = false
  }
}

async function viewStudent(row: TrainingPlanStudent): Promise<void> {
  detailVisible.value = true
  detailLoading.value = true
  detail.value = null
  try {
    detail.value = await studentApi.detail(row.sno)
  } catch {
    detailVisible.value = false
  } finally {
    detailLoading.value = false
  }
}

async function handleRemoveCourse(row: TrainingPlanCourse): Promise<void> {
  const consequence =
    row.studentCount > 0
      ? `该课程已有 ${row.studentCount} 名学生选课，移除后对应选课记录一并删除；若已录入成绩，后端会拒绝本次操作。`
      : '该课程目前没有学生选课，移除后仅影响培养计划本身。'
  const confirmed = await ElMessageBox.confirm(
    `从「${currentMajorLabel.value}」的培养计划中移除「${row.courseName}」。${consequence}`,
    '移除课程',
    {
      type: 'warning',
      confirmButtonText: '确认移除',
      cancelButtonText: '取消',
      distinguishCancelAndClose: true,
    },
  ).catch(() => false)
  if (!confirmed) return

  try {
    const count = await trainingPlanApi.removeCourse(
      currentMajorId.value,
      row.courseId,
    )
    ElMessage.success(
      count > 0 ? `已移除课程，删除选课记录 ${count} 条` : '课程已从培养计划移除',
    )
    await loadPlan()
  } catch {
    // 请求层已提示
  }
}

watch(onlySelected, () => {
  page.value = 1
})

onMounted(async () => {
  await loadMajors()
  await loadPlan()
})
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in">
      <div class="page-head__main">
        <span class="eyebrow-line">学籍档案 · 教学计划</span>
        <h1 class="page-head__title">培养计划</h1>
        <p class="page-head__desc">
          按专业配置培养计划课程，并从课程库批量排课；可随时查看每门课的已选学生与成绩录入情况。
        </p>
      </div>
      <div class="page-head__actions">
        <el-button
          type="primary"
          :icon="Plus"
          :disabled="!currentMajorId"
          @click="openAdd"
        >
          添加课程
        </el-button>
      </div>
    </header>

    <section class="metric-strip reveal" style="--cols: 4">
      <div class="metric metric--rich">
        <span class="metric__icon is-violet"><el-icon><Notebook /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">计划课程</span></div>
          <div class="metric__value num">
            {{ plannedCourseText
            }}<span v-if="currentMajorId" class="metric__unit">门</span>
          </div>
          <div class="metric__note">当前专业培养计划的课程数</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-pink"><el-icon><Tickets /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">计划学分</span></div>
          <div class="metric__value num">
            {{ plannedCreditText
            }}<span v-if="currentMajorId" class="metric__unit">分</span>
          </div>
          <div class="metric__note">计划内课程学分合计</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-cyan"><el-icon><AlarmClock /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">计划学时</span></div>
          <div class="metric__value num">
            {{ plannedHoursText
            }}<span v-if="currentMajorId" class="metric__unit">学时</span>
          </div>
          <div class="metric__note">计划内课程学时合计</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-mint"><el-icon><UserFilled /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">选课人次</span></div>
          <div class="metric__value num">
            {{ plannedSelectionText
            }}<span v-if="currentMajorId" class="metric__unit">人次</span>
          </div>
          <div class="metric__note">
            {{ currentMajorId ? `${unselectedCourses} 门课程暂无学生` : '选择专业后统计' }}
          </div>
        </div>
      </div>
    </section>

    <div class="filter-bar reveal reveal-1">
      <el-select
        v-model="currentMajorId"
        placeholder="选择专业"
        class="major-select"
        @change="handleMajorChange"
      >
        <el-option
          v-for="m in majorOptions"
          :key="m.majorId"
          :label="`${m.majorName}（${m.majorId}）`"
          :value="m.majorId"
        />
      </el-select>
      <el-input
        v-model="keywordInput"
        placeholder="搜索课程编号或名称"
        clearable
        :prefix-icon="Search"
        @keyup.enter="handleSearch"
        @clear="handleSearch"
      />
      <el-checkbox v-model="onlySelected">仅看已有学生选课</el-checkbox>
      <el-button type="primary" :icon="Search" @click="handleSearch">查询</el-button>
      <el-button :icon="Refresh" @click="handleReset">重置</el-button>
      <span class="filter-spacer" />
      <span class="text-soft num filter-count">共 {{ total }} 门</span>
    </div>

    <section class="panel panel--flush reveal reveal-2">
      <div class="panel__head">
        <div class="panel__titles">
          <h2 class="panel__title">培养计划课程</h2>
          <p class="panel__sub">
            {{ currentMajorLabel }} · 选课人数为 0 表示尚未排课
          </p>
        </div>
        <div class="panel__actions">
          <span class="text-soft panel-note">移除课程会一并删除对应选课记录</span>
        </div>
      </div>

      <div v-if="firstLoading" class="skeleton-wrap">
        <el-skeleton :rows="4" animated />
      </div>

      <div v-else-if="!currentMajorId" class="empty-block">
        <span class="empty-block__icon">
          <el-icon><School /></el-icon>
        </span>
        <p class="empty-block__title">先选择一个专业</p>
        <p class="empty-block__desc">
          专业决定培养计划的课程范围。在上方筛选栏选择专业后，即可查看并维护课程清单。
        </p>
      </div>

      <div v-else-if="list.length === 0" class="empty-block">
        <span class="empty-block__icon">
          <el-icon><Collection /></el-icon>
        </span>
        <p class="empty-block__title">该专业暂无培养计划课程</p>
        <p class="empty-block__desc">
          从课程库挑选课程加入计划，系统会为该专业全部学生批量建立选课记录。
        </p>
        <el-button link type="primary" :icon="Plus" @click="openAdd">添加课程</el-button>
      </div>

      <div v-else-if="total === 0" class="empty-block">
        <span class="empty-block__icon">
          <el-icon><Search /></el-icon>
        </span>
        <p class="empty-block__title">没有符合条件的课程</p>
        <p class="empty-block__desc">
          调整课程编号、名称关键词，或取消「仅看已有学生选课」后再试。
        </p>
        <el-button link type="primary" @click="handleReset">清空筛选条件</el-button>
      </div>

      <template v-else>
        <div v-loading="loading" class="plan-grid stagger">
          <article
            v-for="(row, index) in pagedRows"
            :key="row.courseId"
            class="plan-card sheen"
            :style="{ '--card-delay': `${Math.min(index, 8) * 55}ms` }"
          >
            <div class="plan-card__head">
              <span class="plan-card__icon" :class="cardGradient(index)">
                <el-icon :size="26"><component :is="cardIcon(index)" /></el-icon>
              </span>
              <div class="plan-card__titles">
                <div class="plan-card__name">{{ row.courseName }}</div>
                <div class="plan-card__code num">{{ row.courseId }}</div>
                <span
                  class="pill"
                  :class="row.studentCount > 0 ? 'pill--success' : 'pill--neutral'"
                >
                  <span class="pill__dot" />{{ row.studentCount > 0 ? '已有学生' : '未排课' }}
                </span>
              </div>
            </div>

            <div class="plan-card__meta">
              <div class="meta-item">
                <span class="meta-item__label">学分</span>
                <span class="meta-item__value num">{{ formatCredit(row.credit) }}</span>
              </div>
              <div class="meta-item">
                <span class="meta-item__label">学时</span>
                <span class="meta-item__value num">{{ row.hours }}</span>
              </div>
              <div class="meta-item">
                <span class="meta-item__label">选课人数</span>
                <span class="meta-item__value num">
                  {{ row.studentCount > 0 ? row.studentCount : '0' }}
                </span>
              </div>
            </div>

            <div class="plan-card__ops">
              <el-button
                v-if="row.studentCount > 0"
                link
                type="primary"
                @click="openStudents(row)"
              >
                查看名单
              </el-button>
              <el-button link type="danger" @click="handleRemoveCourse(row)">
                移除课程
              </el-button>
            </div>
          </article>
        </div>

        <div class="pagination-bar">
          <span class="text-soft num pagination-hint">
            显示第 {{ rangeText }} 条，共 {{ total }} 条
          </span>
          <el-pagination
            v-model:current-page="page"
            v-model:page-size="pageSize"
            background
            :total="total"
            :page-sizes="[10, 20, 50]"
            :pager-count="5"
            layout="prev, pager, next, sizes"
            @size-change="handleSizeChange"
          />
        </div>
      </template>
    </section>

    <el-dialog
      v-model="addVisible"
      title="添加课程到培养计划"
      width="560px"
      destroy-on-close
      :close-on-click-modal="false"
    >
      <div class="dialog-lead">
        <span class="dialog-lead__eyebrow">{{ currentMajorLabel }}</span>
        <p>
          勾选课程后将为该专业全部学生批量建立选课记录；已在计划中的课程不可重复勾选。
        </p>
      </div>
      <div class="add-summary">
        <span>可选 <b class="num text-jade">{{ availableCount }}</b> 门</span>
        <span class="text-soft">已选 <b class="num text-jade">{{ selectedCourseIds.length }}</b> 门</span>
        <span class="filter-spacer" />
        <span class="text-soft num">课程库共 {{ allCourses.length }} 门</span>
      </div>
      <el-table
        v-loading="courseLoading"
        :data="allCourses"
        row-key="courseId"
        height="320"
        @selection-change="handleAddSelectionChange"
      >
        <el-table-column type="selection" width="46" :selectable="canSelectCourse" />
        <el-table-column label="课程编号" width="120">
          <template #default="{ row }">
            <span class="num cell-code">{{ row.courseId }}</span>
          </template>
        </el-table-column>
        <el-table-column label="课程名称" min-width="180">
          <template #default="{ row }">
            <span class="cell-name">{{ row.courseName }}</span>
          </template>
        </el-table-column>
        <el-table-column label="学分 / 学时" width="130" align="right">
          <template #default="{ row }">
            <span class="num">{{ formatCredit(row.credit) }}</span>
            <span class="cell-unit">分</span>
            <span class="text-soft"> · </span>
            <span class="num">{{ row.hours }}</span>
            <span class="cell-unit">学时</span>
          </template>
        </el-table-column>
        <el-table-column label="状态" width="136">
          <template #default="{ row }">
            <span
              class="pill"
              :class="existingMap.has(row.courseId) ? 'pill--info' : 'pill--neutral'"
            >
              <span class="pill__dot" />{{ existingLabel(row.courseId) }}
            </span>
          </template>
        </el-table-column>
        <template #empty>
          <div class="empty-block empty-block--compact">
            <p class="empty-block__title">课程库为空</p>
            <p class="empty-block__desc">请先在课程库中新建课程，再回到这里排课。</p>
          </div>
        </template>
      </el-table>
      <template #footer>
        <el-button @click="addVisible = false">取消</el-button>
        <el-button
          type="primary"
          :loading="adding"
          :disabled="selectedCourseIds.length === 0"
          @click="handleAddCourses"
        >
          加入培养计划（{{ selectedCourseIds.length }}）
        </el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="studentsVisible" title="课程学生名单" width="560px">
      <div class="dialog-lead">
        <span class="dialog-lead__eyebrow">
          {{ currentCourse?.courseName }} · {{ currentCourse?.courseId }}
        </span>
        <p>
          {{ studentRows.length }} 人已选课，{{ gradedCount }} 人已出分；低于 60 分标注为不及格。
        </p>
      </div>
      <el-table v-loading="studentsLoading" :data="studentRows" height="380">
        <el-table-column label="学号" width="110">
          <template #default="{ row }">
            <span class="num cell-code">{{ row.sno }}</span>
          </template>
        </el-table-column>
        <el-table-column label="姓名" width="95">
          <template #default="{ row }">
            <span class="cell-name">{{ row.name }}</span>
          </template>
        </el-table-column>
        <el-table-column label="性别" width="56" align="center">
          <template #default="{ row }">
            <span class="text-soft">{{ row.gender || '—' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="成绩" min-width="150">
          <template #default="{ row }">
            <div v-if="row.mark !== null && row.mark !== undefined" class="mark-cell">
              <div class="mark-cell__top">
                <span
                  class="num mark-cell__value"
                  :class="{ 'mark-cell__value--danger': row.mark < 60 }"
                >
                  {{ row.mark }}
                </span>
                <span v-if="row.mark < 60" class="mark-cell__flag">不及格</span>
              </div>
              <span class="score-bar">
                <span
                  class="score-bar__fill"
                  :class="markFillClass(row.mark)"
                  :style="{ width: markWidth(row.mark) }"
                />
              </span>
            </div>
            <span v-else class="text-soft">— 未录入</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="80" align="right" header-align="right">
          <template #default="{ row }">
            <el-button link type="primary" @click="viewStudent(row)">档案</el-button>
          </template>
        </el-table-column>
        <template #empty>
          <div class="empty-block empty-block--compact">
            <span class="empty-block__icon">
              <el-icon><UserFilled /></el-icon>
            </span>
            <p class="empty-block__title">暂无学生选课</p>
            <p class="empty-block__desc">该课程尚未排课，学生名单为空。</p>
          </div>
        </template>
      </el-table>
      <template #footer>
        <el-button @click="studentsVisible = false">关闭</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="detailVisible" title="学籍档案" width="480px">
      <div v-loading="detailLoading" class="detail-body">
        <template v-if="detail">
          <div class="detail-head">
            <div class="detail-head__main">
              <span class="num detail-head__sno">{{ detail.sno }}</span>
              <span class="detail-head__name">{{ detail.name }}</span>
            </div>
            <span
              class="pill"
              :class="detail.hasAccount ? 'pill--success' : 'pill--neutral'"
            >
              <span class="pill__dot" />{{ detail.hasAccount ? '账号已开通' : '账号未开通' }}
            </span>
          </div>
          <el-descriptions :column="1" border>
            <el-descriptions-item label="性别">
              {{ detail.gender || '—' }}
            </el-descriptions-item>
            <el-descriptions-item label="出生日期">
              <span class="num">{{ formatDate(detail.birthday) }}</span>
            </el-descriptions-item>
            <el-descriptions-item label="所属专业">
              {{ detail.majorName }}
              <span class="num text-soft">（{{ detail.majorId }}）</span>
            </el-descriptions-item>
            <el-descriptions-item label="已录成绩">
              <span class="num">{{ detail.markCount ?? 0 }}</span> 门
            </el-descriptions-item>
          </el-descriptions>
        </template>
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

.major-select {
  width: 240px;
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

/* 培养计划卡片网格 */
.plan-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 18px;
  align-items: stretch;
  padding: 20px 24px;
}

.plan-card {
  position: relative;
  overflow: hidden;
  display: flex;
  flex-direction: column;
  gap: 14px;
  padding: 20px;
  background: var(--glass-bg);
  -webkit-backdrop-filter: var(--glass-blur);
  backdrop-filter: var(--glass-blur);
  border: 1px solid var(--glass-border);
  border-radius: var(--radius-l);
  box-shadow: var(--shadow-1), inset 0 1px 0 rgba(255, 255, 255, 0.9);
  transition: box-shadow 0.18s ease, transform 0.18s var(--ease-out);
}

.plan-card:hover {
  box-shadow: var(--shadow-2), inset 0 1px 0 rgba(255, 255, 255, 0.9);
  transform: translateY(-2px);
}

/* 图标块反馈：卡片悬浮时轻微放大并旋转小角度 */
.plan-card__icon {
  transition: transform 200ms var(--ease-out);
}

.plan-card:hover .plan-card__icon {
  transform: scale(1.08) rotate(-3deg);
}

/* 底部操作链接：颜色与位移过渡 */
.plan-card__ops .el-button {
  transition: color 0.18s var(--ease-out), transform 0.18s var(--ease-out);
}

.plan-card__ops .el-button:hover {
  transform: translateY(-1px);
}

.plan-card__head {
  display: flex;
  align-items: flex-start;
  gap: 14px;
}

.plan-card__icon {
  display: grid;
  place-items: center;
  width: 60px;
  height: 60px;
  flex-shrink: 0;
  border-radius: 18px;
  color: #ffffff;
  background: var(--grad-violet);
  box-shadow: 0 12px 22px -10px rgba(139, 92, 246, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.plan-card__icon.is-violet {
  background: var(--grad-violet);
}

.plan-card__icon.is-cyan {
  background: var(--grad-cyan);
  box-shadow: 0 12px 22px -10px rgba(59, 130, 246, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.plan-card__icon.is-pink {
  background: var(--grad-pink);
  box-shadow: 0 12px 22px -10px rgba(244, 114, 182, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.plan-card__icon.is-mint {
  background: var(--grad-mint);
  box-shadow: 0 12px 22px -10px rgba(16, 185, 129, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.plan-card__icon.is-amber {
  background: var(--grad-amber);
  box-shadow: 0 12px 22px -10px rgba(251, 146, 60, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.plan-card__titles {
  min-width: 0;
  flex: 1;
}

.plan-card__name {
  font-family: var(--font-serif);
  font-size: 18px;
  font-weight: 800;
  line-height: 1.3;
  color: var(--ink);
  overflow: hidden;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  line-clamp: 2;
  -webkit-box-orient: vertical;
}

.plan-card__code {
  margin-top: 3px;
  font-size: 12px;
  letter-spacing: 0.04em;
  color: var(--ink-4);
}

.plan-card__titles .pill {
  margin-top: 8px;
}

.plan-card__meta {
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

.plan-card__ops {
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 10px;
  margin-top: auto;
}

.cell-code {
  letter-spacing: 0.05em;
  color: var(--ink-2);
}

.cell-name {
  font-weight: 600;
  color: var(--ink);
}

.cell-number {
  font-family: var(--font-serif);
  font-size: 15px;
  font-weight: 600;
  color: var(--ink);
}

.cell-unit {
  margin-left: 3px;
  font-size: 11.5px;
  color: var(--ink-4);
}

.dialog-lead {
  margin-bottom: 12px;
}

.dialog-lead__eyebrow {
  display: block;
  margin-bottom: 4px;
  font-size: 11px;
  letter-spacing: 0.12em;
  color: var(--ink-4);
}

.dialog-lead p {
  margin: 0;
  font-size: 12.5px;
  line-height: 1.7;
  color: var(--ink-3);
}

.add-summary {
  display: flex;
  align-items: baseline;
  gap: 16px;
  margin-bottom: 12px;
  padding: 10px 12px;
  font-size: 12.5px;
  background: var(--paper);
  border: 1px solid var(--hairline);
  border-radius: var(--radius-s);
}

.add-summary b {
  font-weight: 600;
}

.empty-block--compact {
  padding: 18px 12px;
}

.mark-cell {
  min-width: 90px;
}

.mark-cell__top {
  display: flex;
  align-items: baseline;
  gap: 6px;
  margin-bottom: 4px;
}

.mark-cell__value {
  font-family: var(--font-serif);
  font-size: 16px;
  font-weight: 600;
  color: var(--ink);
}

.mark-cell__value--danger {
  color: var(--danger);
}

.mark-cell__flag {
  padding: 0 3px;
  font-size: 10.5px;
  line-height: 1.4;
  color: var(--danger);
  border: 1px solid currentColor;
  border-radius: 2px;
}

.detail-body {
  min-height: 180px;
}

.detail-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  margin-bottom: 16px;
}

.detail-head__main {
  display: flex;
  align-items: baseline;
  gap: 10px;
}

.detail-head__sno {
  font-size: 12px;
  letter-spacing: 0.06em;
  color: var(--ink-4);
}

.detail-head__name {
  font-family: var(--font-serif);
  font-size: 19px;
  font-weight: 600;
  color: var(--ink);
}

@media (max-width: 1180px) {
  .plan-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}

@media (max-width: 760px) {
  .plan-grid {
    grid-template-columns: 1fr;
    padding: 16px;
  }
}
</style>
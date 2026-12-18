<script setup lang="ts">
// 选课（学生）：已选课程与可选课程双区展示，计划内课程优先，已出分课程不可退选。
import { computed, onMounted, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { Checked, Notebook, Refresh } from '@element-plus/icons-vue'
import { selectionApi } from '@/api'
import type { AvailableCourse, MySelection } from '@/types'

const myLoading = ref(false)
const myError = ref(false)
const my = ref<MySelection[]>([])

const availableLoading = ref(false)
const availableError = ref(false)
const available = ref<AvailableCourse[]>([])

/** 正在选课/退选的课程 ID，用于行内按钮 loading 与防重复提交 */
const actionCourseId = ref('')

function formatCredit(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—'
  return String(Math.round(value * 100) / 100)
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

/** 操作成功后同时刷新两侧列表 */
async function refreshAll(): Promise<void> {
  await Promise.all([loadMy(), loadAvailable()])
}

/** 选课 */
async function handleSelect(course: AvailableCourse): Promise<void> {
  if (actionCourseId.value) return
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
    <header class="page-head">
      <div class="page-head__main">
        <span class="eyebrow-line">学籍档案 · 选课</span>
        <h1 class="page-head__title">选课</h1>
        <p class="page-head__desc">
          已选课程与可选课程分开列示；教学计划内课程优先展示，已出分课程不可退选。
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

    <section class="metric-strip reveal" style="--cols: 4">
      <div class="metric">
        <div class="metric__label">已选门数</div>
        <div class="metric__value num">
          {{ selectedCount }}<span class="metric__unit">门</span>
        </div>
        <div class="metric__note">计划内 {{ planSelectedCount }} 门</div>
      </div>
      <div class="metric">
        <div class="metric__label">已选学分</div>
        <div class="metric__value num">
          {{ selectedCreditText }}<span class="metric__unit">学分</span>
        </div>
        <div class="metric__note">按已选课程合计</div>
      </div>
      <div class="metric">
        <div class="metric__label">计划内已选</div>
        <div class="metric__value num">
          {{ planSelectedCount }}<span class="metric__unit">门</span>
        </div>
        <div class="metric__note">占已选 {{ planSelectedPercent }}%</div>
      </div>
      <div class="metric">
        <div class="metric__label">已出分门数</div>
        <div class="metric__value num">
          {{ gradedCount }}<span class="metric__unit">门</span>
        </div>
        <div class="metric__note">已出分课程不可退选</div>
      </div>
    </section>

    <div class="selection-grid">
      <section class="panel panel--flush reveal reveal-1">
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
            <el-table :data="sortedMy" row-key="courseId" max-height="420" style="width: 100%">
              <el-table-column label="课程" min-width="170">
                <template #default="{ row }">
                  <div class="course-cell">
                    <span class="course-cell__name">{{ row.courseName }}</span>
                    <span class="course-cell__code num">{{ row.courseId }}</span>
                  </div>
                </template>
              </el-table-column>
              <el-table-column label="学分" width="64" align="center">
                <template #default="{ row }">
                  <span class="num">{{ formatCredit(row.credit) }}</span>
                </template>
              </el-table-column>
              <el-table-column label="学时" width="64" align="center">
                <template #default="{ row }">
                  <span class="num">{{ row.hours }}</span>
                </template>
              </el-table-column>
              <el-table-column label="出分状态" width="104" align="center">
                <template #default="{ row }">
                  <span v-if="row.hasMark" class="pill pill--success">
                    <span class="pill__dot" />已出分
                  </span>
                  <span v-else class="pill pill--warn">
                    <span class="pill__dot" />未出分
                  </span>
                </template>
              </el-table-column>
              <el-table-column label="操作" width="150" align="center">
                <template #default="{ row }">
                  <el-button
                    v-if="!row.hasMark"
                    link
                    type="danger"
                    :loading="actionCourseId === row.courseId"
                    :disabled="!!actionCourseId && actionCourseId !== row.courseId"
                    @click="handleUnselect(row)"
                  >
                    退选
                  </el-button>
                  <div v-else class="row-action">
                    <el-button link disabled>退选</el-button>
                    <span class="row-action__note">已出分，不可退选</span>
                  </div>
                </template>
              </el-table-column>
            </el-table>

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

      <section class="panel panel--flush reveal reveal-1">
        <div class="panel__head">
          <div class="panel__titles">
            <h2 class="panel__title">可选课程</h2>
            <p class="panel__sub">计划内课程优先展示 · 共 {{ available.length }} 门 · 双击行可快速选课</p>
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
            <el-table
              :data="sortedAvailable"
              row-key="courseId"
              max-height="420"
              style="width: 100%"
              @row-dblclick="handleSelect"
            >
              <el-table-column label="课程" min-width="170">
                <template #default="{ row }">
                  <div class="course-cell">
                    <span class="course-cell__name">{{ row.courseName }}</span>
                    <span class="course-cell__code num">{{ row.courseId }}</span>
                  </div>
                </template>
              </el-table-column>
              <el-table-column label="学分" width="64" align="center">
                <template #default="{ row }">
                  <span class="num">{{ formatCredit(row.credit) }}</span>
                </template>
              </el-table-column>
              <el-table-column label="学时" width="64" align="center">
                <template #default="{ row }">
                  <span class="num">{{ row.hours }}</span>
                </template>
              </el-table-column>
              <el-table-column label="类型" width="94" align="center">
                <template #default="{ row }">
                  <span v-if="row.inPlan" class="pill pill--success">
                    <span class="pill__dot" />计划内
                  </span>
                  <span v-else class="pill pill--neutral">
                    <span class="pill__dot" />计划外
                  </span>
                </template>
              </el-table-column>
              <el-table-column label="操作" width="88" align="center">
                <template #default="{ row }">
                  <el-button
                    link
                    type="primary"
                    :loading="actionCourseId === row.courseId"
                    :disabled="!!actionCourseId && actionCourseId !== row.courseId"
                    @click="handleSelect(row)"
                  >
                    选课
                  </el-button>
                </template>
              </el-table-column>
            </el-table>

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

.course-cell {
  display: flex;
  flex-direction: column;
  gap: 2px;
  min-width: 0;
}

.course-cell__name {
  color: var(--ink);
  line-height: 1.4;
}

.course-cell__code {
  font-size: 11px;
  letter-spacing: 0.03em;
  color: var(--ink-4);
}

.row-action {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 2px;
}

.row-action__note {
  font-size: 10.5px;
  line-height: 1.2;
  color: var(--ink-4);
  white-space: nowrap;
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
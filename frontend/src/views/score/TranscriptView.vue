<script setup lang="ts">
// 查看成绩单（学生）：学生身份区、统计指标、成绩明细（分数刻尺）、Word/Excel 导出与打印。
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { Document, Download, Printer } from '@element-plus/icons-vue'
import { markApi, studentApi } from '@/api'
import { useCountUp } from '@/composables/useCountUp'
import type {
  NameValue,
  Standing,
  StudentProfile,
  Transcript,
  TranscriptItem,
} from '@/types'

const route = useRoute()
const router = useRouter()

/** 全局搜索深链：需要定位并高亮的课程编号 */
const hitCourseId = ref('')

/** 安全读取路由 query：兼容 string | string[] | 空值 */
function extractQuery(source: unknown): string {
  if (Array.isArray(source)) return typeof source[0] === 'string' ? source[0] : ''
  return typeof source === 'string' ? source : ''
}

const loading = ref(false)
const loadError = ref(false)
const data = ref<Transcript | null>(null)
/** 学籍概览（专业排名/学分进度/挂科数/分数段），独立加载，失败不影响成绩单本身 */
const profileLoading = ref(false)
const profileError = ref(false)
const profile = ref<StudentProfile | null>(null)
/** 正在导出的格式（docx/xlsx），用于按钮 loading 状态 */
const exporting = ref<'docx' | 'xlsx' | null>(null)

const student = computed(() => data.value?.student ?? null)
const academic = computed(() => profile.value?.academic ?? null)
const standing = computed<Standing | null>(() => {
  const value = academic.value?.standing
  if (value === 'Excellent' || value === 'Good' || value === 'Attention' || value === 'HighRisk') {
    return value
  }
  return null
})
const standingLabel = computed(() => academic.value?.standingLabel || '暂无评定')
const standingClass = computed(() => {
  if (standing.value === 'Excellent') return 'pill--standing-excellent'
  if (standing.value === 'Good') return 'pill--standing-good'
  if (standing.value === 'Attention') return 'pill--standing-attention'
  if (standing.value === 'HighRisk') return 'pill--standing-danger'
  return 'pill--neutral'
})
const majorRankText = computed(() => {
  const rank = academic.value?.majorRank
  if (rank === null || rank === undefined || rank <= 0) return '—'
  return String(rank)
})
const hasMajorRank = computed(() => {
  const rank = academic.value?.majorRank
  return rank !== null && rank !== undefined && rank > 0
})
const majorSizeText = computed(() => {
  const size = academic.value?.majorSize
  if (size === null || size === undefined || size <= 0) return '—'
  return String(size)
})
const academicCreditText = computed(() => formatCredit(academic.value?.earnedCredit ?? 0))
const academicTotalCreditText = computed(() => formatCredit(academic.value?.totalCredit ?? 0))
const creditPercent = computed(() => {
  const total = academic.value?.totalCredit ?? 0
  const earned = academic.value?.earnedCredit ?? 0
  if (!Number.isFinite(total) || total <= 0) return 0
  return Math.max(0, Math.min(100, Math.round((earned / total) * 1000) / 10))
})
const failedCount = computed(() => academic.value?.failedCount ?? 0)
const gradedPlannedText = computed(() => {
  const graded = academic.value?.gradedCount
  const planned = academic.value?.plannedCount
  if (graded === null || graded === undefined) return '—'
  if (planned === null || planned === undefined || planned <= 0) return String(graded)
  return `${graded} / ${planned}`
})
const profileBands = computed<NameValue[]>(() => profile.value?.bands ?? [])
const profileBandsMax = computed(() => {
  const graded = academic.value?.gradedCount ?? 0
  const maxValue = profileBands.value.reduce((max, band) => Math.max(max, band.value), 0)
  return Math.max(graded, maxValue, 1)
})

function bandWidth(value: number): number {
  if (!Number.isFinite(value) || value <= 0) return 0
  return Math.max(2, Math.round((value / profileBandsMax.value) * 1000) / 10)
}

function bandClass(name: string): string {
  if (name === '90-100') return 'profile-band__fill--top'
  if (name === '80-89' || name === '70-79') return ''
  if (name === '60-69') return 'profile-band__fill--warn'
  return 'profile-band__fill--danger'
}
const transcriptItems = computed(() => data.value?.items ?? [])

/** 深链命中课程行：添加高亮 class，便于定位 */
function transcriptRowClassName({ row }: { row: TranscriptItem }): string {
  return row.courseId === hitCourseId.value ? 'transcript-row--hit' : ''
}

/** 定位深链课程：高亮并平滑滚动到该行；课程不在成绩单中则忽略 */
async function applyCourseHit(): Promise<void> {
  const target = extractQuery(route.query.courseId)
  if (!target || !data.value) return
  const index = transcriptItems.value.findIndex((item) => item.courseId === target)
  if (index < 0) return
  hitCourseId.value = target
  await nextTick()
  const rows = document.querySelectorAll('.transcript-table .el-table__row')
  rows[index]?.scrollIntoView({ behavior: 'smooth', block: 'center' })
}
const gradedItems = computed(() =>
  transcriptItems.value.filter((item) => item.mark !== null && item.mark !== undefined)
)
const hasGrades = computed(() => gradedItems.value.length > 0)
const canExport = computed(() => data.value !== null && transcriptItems.value.length > 0)

function formatDate(date = new Date()): string {
  const pad = (value: number): string => String(value).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

const currentDate = formatDate()

function formatCredit(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—'
  return String(Math.round(value * 100) / 100)
}

function formatGpa(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—'
  return value.toFixed(2)
}

/* 极光动效 · KPI 数字滚动计数（单位保留在相邻 span） */
const courseCountText = useCountUp(
  () => (data.value ? transcriptItems.value.length : null),
  { decimals: 0, delay: 180, duration: 1100 },
)
const averageScoreText = useCountUp(
  () =>
    data.value && hasGrades.value && Number.isFinite(data.value.averageScore)
      ? data.value.averageScore
      : null,
  { decimals: 1, delay: 240, duration: 1100 },
)
const averageGpaText = useCountUp(
  () =>
    data.value &&
    hasGrades.value &&
    Number.isFinite(data.value.averageGradePoint)
      ? data.value.averageGradePoint
      : null,
  { decimals: 2, delay: 300, duration: 1100 },
)

const earnedCreditText = computed(() => formatCredit(data.value?.earnedCredit ?? 0))
const totalCreditText = computed(() => formatCredit(data.value?.totalCredit ?? 0))

function clampScore(mark: number): number {
  return Math.max(0, Math.min(100, mark))
}

function scoreFillClass(mark: number | null | undefined): string {
  if (mark === null || mark === undefined) return 'score-bar__fill--muted'
  if (mark < 60) return 'score-bar__fill--danger'
  if (mark < 75) return 'score-bar__fill--warn'
  return ''
}

function scoreTextClass(mark: number | null | undefined): string {
  if (mark === null || mark === undefined) return ''
  if (mark < 60) return 'score-text--danger'
  if (mark < 75) return 'score-text--warn'
  return ''
}

/** 等级胶囊：优秀/良好/中等/及格/不及格 */
function levelOfMark(mark: number | null | undefined): { label: string; className: string } | null {
  if (mark === null || mark === undefined) return null
  if (mark >= 90) return { label: '优秀', className: 'pill--success' }
  if (mark >= 80) return { label: '良好', className: 'pill--info' }
  if (mark >= 70) return { label: '中等', className: 'pill--mid' }
  if (mark >= 60) return { label: '及格', className: 'pill--warn' }
  return { label: '不及格', className: 'pill--danger' }
}

/** 头像渐变按姓名散列取色，保证同一人颜色稳定 */
const AVATAR_TONES = ['avatar--violet', 'avatar--cyan', 'avatar--mint', 'avatar--pink', 'avatar--amber']

function avatarTone(name: string): string {
  let hash = 0
  for (const ch of name) hash = (hash * 31 + ch.charCodeAt(0)) >>> 0
  return AVATAR_TONES[hash % AVATAR_TONES.length]
}

/** 成绩升序把未出分课程排在最后 */
function sortByMark(a: TranscriptItem, b: TranscriptItem): number {
  const left = a.mark ?? Number.POSITIVE_INFINITY
  const right = b.mark ?? Number.POSITIVE_INFINITY
  return left - right
}

/** 导出成绩单：后端用 OpenXML 生成 Word/Excel，这里触发浏览器下载 */
async function handleExport(format: 'docx' | 'xlsx'): Promise<void> {
  if (!data.value) return
  const sno = data.value.student.sno
  exporting.value = format
  try {
    const blob = await markApi.exportTranscript(format)
    const url = URL.createObjectURL(blob)
    const link = document.createElement('a')
    link.href = url
    link.download = `成绩单-${sno}.${format}`
    document.body.appendChild(link)
    link.click()
    link.remove()
    // 等待浏览器接管下载后再释放 Blob URL
    window.setTimeout(() => URL.revokeObjectURL(url), 1000)
    ElMessage.success(`成绩单已导出为 ${format === 'docx' ? 'Word' : 'Excel'} 文件`)
  } catch {
    // http 拦截器已把 Blob 错误响应解析成后端 message 并提示
  } finally {
    exporting.value = null
  }
}

function handlePrint(): void {
  window.print()
}

async function loadTranscript(): Promise<void> {
  loading.value = true
  loadError.value = false
  try {
    data.value = await markApi.myTranscript()
    await applyCourseHit()
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
    loadError.value = true
  } finally {
    loading.value = false
  }
}

async function loadProfile(): Promise<void> {
  profileLoading.value = true
  profileError.value = false
  try {
    profile.value = await studentApi.myProfile()
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message；学籍概览失败不阻断成绩单
    profileError.value = true
  } finally {
    profileLoading.value = false
  }
}

watch(() => route.query.courseId, () => {
  void applyCourseHit()
})

onMounted(() => {
  void Promise.all([loadTranscript(), loadProfile()])
})
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in" style="--rise-delay: 40ms">
      <div class="page-head__main">
        <span class="eyebrow-line">学籍档案 · 学生成绩</span>
        <h1 class="page-head__title">成绩单</h1>
        <p class="page-head__desc">
          汇总已出分课程的成绩、学分与绩点，可导出 Word / Excel 存档，或直接打印纸质成绩单。
        </p>
      </div>
      <div class="page-head__actions">
        <el-button
          :icon="Download"
          :loading="exporting === 'docx'"
          :disabled="exporting !== null || !canExport"
          @click="handleExport('docx')"
        >
          导出 Word
        </el-button>
        <el-button
          :icon="Download"
          :loading="exporting === 'xlsx'"
          :disabled="exporting !== null || !canExport"
          @click="handleExport('xlsx')"
        >
          导出 Excel
        </el-button>
        <el-button :icon="Printer" :disabled="!canExport" @click="handlePrint">
          打印成绩单
        </el-button>
      </div>
    </header>

    <template v-if="data">
      <section v-if="student" class="identity-band rise-in hover-lift" style="--rise-delay: 80ms">
        <div class="identity-band__main">
          <div
            class="identity-band__avatar"
            :class="avatarTone(student.name)"
            aria-hidden="true"
          >
            {{ student.name.slice(0, 1) }}
          </div>
          <div class="identity-band__text">
            <div class="identity-band__name">
              {{ student.name }}
              <span class="identity-band__sno num">学号 {{ student.sno }}</span>
            </div>
            <div class="identity-band__meta">
              <span>{{ student.majorName || '专业未登记' }}</span>
              <span v-if="student.gender">{{ student.gender }}</span>
            </div>
          </div>
        </div>
        <div class="identity-band__note">
          <span class="eyebrow-line">学生成绩单</span>
          <span class="text-soft">制表日期 {{ currentDate }}</span>
        </div>
      </section>

      <section class="academic-band rise-in hover-lift" style="--rise-delay: 130ms">
        <div class="academic-band__head">
          <span class="eyebrow-line">学籍概览 · 专业排名与学分进度</span>
          <span class="text-soft academic-band__hint">排名按平均分测算，仅供参考</span>
        </div>

        <div v-if="profileLoading && !profile" class="academic-band__skeleton">
          <el-skeleton :rows="2" animated />
        </div>

        <div v-else-if="profileError && !profile" class="academic-band__error">
          <span class="text-soft">学籍概览暂时无法加载，成绩单数据不受影响。</span>
          <el-button text type="primary" size="small" @click="loadProfile">重新加载</el-button>
        </div>

        <div v-else-if="academic" class="academic-grid">
          <div class="academic-rank">
            <div class="academic-rank__label">专业排名</div>
            <div class="academic-rank__value">
              <span v-if="hasMajorRank" class="academic-rank__hash">#</span>
              <span class="academic-rank__rank num">{{ majorRankText }}</span>
              <span class="academic-rank__total">/ 共 {{ majorSizeText }} 人</span>
            </div>
            <span class="pill" :class="standingClass">
              <span class="pill__dot" />{{ standingLabel }}
            </span>
            <span class="academic-rank__note">学业状态由教务按已出分成绩评定</span>
          </div>

          <div class="academic-facts">
            <div class="academic-fact">
              <div class="academic-fact__head">
                <span>已获学分</span>
                <span class="num academic-fact__value">
                  {{ academicCreditText }}<span class="academic-fact__unit">/ {{ academicTotalCreditText }}</span>
                </span>
              </div>
              <div
                class="credit-track"
                role="img"
                :aria-label="`学分完成度 ${creditPercent}%`"
              >
                <span
                  class="credit-track__fill bar-grow"
                  style="--grow-delay: 140ms"
                  :style="{ width: `${creditPercent}%` }"
                />
              </div>
              <span class="academic-fact__note">学分完成度 {{ creditPercent }}%</span>
            </div>

            <div class="academic-fact-row">
              <div class="academic-fact academic-fact--plain">
                <span class="academic-fact__label">不及格课程</span>
                <span class="academic-fact__figure num">
                  {{ failedCount }}<span class="academic-fact__unit">门</span>
                </span>
              </div>
              <div class="academic-fact academic-fact--plain">
                <span class="academic-fact__label">已出分 / 计划</span>
                <span class="academic-fact__figure num">
                  {{ gradedPlannedText }}<span class="academic-fact__unit">门</span>
                </span>
              </div>
            </div>
          </div>

          <div class="academic-bands">
            <div class="academic-bands__head">
              <span>分数段分布</span>
              <span class="text-soft">已出分课程门数</span>
            </div>
            <div
              v-for="band in profileBands"
              :key="band.name"
              class="profile-band"
            >
              <span class="profile-band__name">{{ band.name }}</span>
              <div
                class="profile-band__track"
                role="img"
                :aria-label="`${band.name}：${band.value} 门课程`"
              >
                <span
                  class="profile-band__fill bar-grow"
                  :class="bandClass(band.name)"
                  :style="{ width: `${bandWidth(band.value)}%` }"
                />
              </div>
              <span class="profile-band__count num">{{ band.value }}</span>
            </div>
            <span v-if="profileBands.length === 0" class="academic-bands__empty text-soft">
              暂无分数段分布数据
            </span>
          </div>
        </div>
      </section>

      <section class="metric-strip rise-in stagger" style="--cols: 4; --rise-delay: 180ms">
        <div class="metric metric--rich hover-lift">
          <span class="metric__icon is-violet"><el-icon><Notebook /></el-icon></span>
          <div class="metric__body">
            <div class="metric__label">已修课程</div>
            <div class="metric__value num">
              {{ courseCountText }}<span class="metric__unit">门</span>
            </div>
            <div class="metric__note">已出分 {{ gradedItems.length }} 门</div>
          </div>
        </div>
        <div class="metric metric--rich hover-lift">
          <span class="metric__icon is-amber"><el-icon><Wallet /></el-icon></span>
          <div class="metric__body">
            <div class="metric__label">已获学分</div>
            <div class="metric__value num">
              {{ earnedCreditText }}<span class="metric__unit">学分</span>
            </div>
            <div class="metric__note">总学分 {{ totalCreditText }}</div>
          </div>
        </div>
        <div class="metric metric--rich hover-lift">
          <span class="metric__icon is-cyan"><el-icon><DataLine /></el-icon></span>
          <div class="metric__body">
            <div class="metric__label">平均分</div>
            <div class="metric__value num">
              {{ averageScoreText }}
              <span v-if="hasGrades" class="metric__unit">分</span>
            </div>
            <div class="metric__note">
              {{ hasGrades ? '按已出分课程平均' : '暂无已出分课程' }}
            </div>
          </div>
        </div>
        <div class="metric metric--rich hover-lift">
          <span class="metric__icon is-mint"><el-icon><Medal /></el-icon></span>
          <div class="metric__body">
            <div class="metric__label">平均绩点</div>
            <div class="metric__value num">
              {{ averageGpaText }}
              <span v-if="hasGrades" class="metric__unit">绩点</span>
            </div>
            <div class="metric__note">5 分制 · 学分加权</div>
          </div>
        </div>
      </section>

      <section class="panel panel--flush rise-in" style="--rise-delay: 240ms">
        <div class="panel__head">
          <div class="panel__titles">
            <h2 class="panel__title">成绩明细</h2>
            <p class="panel__sub">
              共 {{ transcriptItems.length }} 门 · 已出分 {{ gradedItems.length }} 门；点击「成绩」表头可按分数排序
            </p>
          </div>
          <div class="panel__actions">
            <span class="text-soft panel-hint">空值显示为 —</span>
          </div>
        </div>

        <div v-if="transcriptItems.length === 0" class="panel__body">
          <div class="empty-block">
            <div class="empty-block__icon"><el-icon><Document /></el-icon></div>
            <div class="empty-block__title">还没有成绩记录</div>
            <p class="empty-block__desc">
              选课并出分后，成绩、学分与绩点会在这里汇总。先完成选课，等待教师录入成绩。
            </p>
            <el-button type="primary" @click="router.push('/training/selection')">
              去选课
            </el-button>
          </div>
        </div>

        <template v-else>
          <el-table
            :data="transcriptItems"
            row-key="courseId"
            :row-class-name="transcriptRowClassName"
            class="transcript-table"
            style="width: 100%"
          >
            <el-table-column type="index" label="序号" width="64" align="center" />
            <el-table-column label="课程" min-width="250">
              <template #default="{ row }">
                <div class="course-cell">
                  <span class="course-cell__avatar" :class="avatarTone(row.courseName)" aria-hidden="true">
                    {{ row.courseName.slice(0, 1) }}
                  </span>
                  <div class="course-cell__text">
                    <span class="course-cell__name">{{ row.courseName }}</span>
                    <span class="course-cell__code num">{{ row.courseId }}</span>
                  </div>
                </div>
              </template>
            </el-table-column>
            <el-table-column prop="hours" label="学时" width="90" align="center">
              <template #default="{ row }">
                <span class="num">{{ row.hours }}</span>
              </template>
            </el-table-column>
            <el-table-column prop="credit" label="学分" width="90" align="center">
              <template #default="{ row }">
                <span class="num">{{ formatCredit(row.credit) }}</span>
              </template>
            </el-table-column>
            <el-table-column
              prop="mark"
              label="成绩"
              min-width="230"
              sortable
              :sort-method="sortByMark"
            >
              <template #default="{ row }">
                <div class="score-cell">
                  <div class="score-cell__head">
                    <span class="score-cell__value num" :class="scoreTextClass(row.mark)">
                      {{ row.mark === null || row.mark === undefined ? '—' : row.mark }}
                    </span>
                    <span v-if="levelOfMark(row.mark)" class="pill" :class="levelOfMark(row.mark)!.className">
                      {{ levelOfMark(row.mark)!.label }}
                    </span>
                    <span
                      v-else
                      class="pill pill--neutral"
                    >
                      未出分
                    </span>
                  </div>
                  <div
                    v-if="row.mark !== null && row.mark !== undefined"
                    class="score-bar"
                    :aria-label="`成绩 ${row.mark} 分`"
                  >
                    <div
                      class="score-bar__fill bar-grow"
                      :class="scoreFillClass(row.mark)"
                      :style="{ width: `${clampScore(row.mark)}%` }"
                    />
                  </div>
                </div>
              </template>
            </el-table-column>
            <el-table-column label="绩点" width="100" align="center">
              <template #default="{ row }">
                <span class="num">{{ formatGpa(row.gradePoint) }}</span>
              </template>
            </el-table-column>
          </el-table>

          <div class="transcript-foot">
            <span>已出分 {{ gradedItems.length }} 门 · 共 {{ transcriptItems.length }} 门课程</span>
            <span class="text-soft">平均分按已出分课程算术平均；绩点按 5 分制、学分加权</span>
          </div>
        </template>
      </section>
    </template>

    <section v-else-if="loading" class="panel reveal">
      <div class="panel__body">
        <el-skeleton :rows="5" animated />
      </div>
    </section>

    <section v-else class="panel reveal">
      <div class="panel__body">
        <div class="empty-block">
          <div class="empty-block__icon"><el-icon><Document /></el-icon></div>
          <div class="empty-block__title">
            {{ loadError ? '成绩单加载失败' : '暂无成绩单数据' }}
          </div>
          <p class="empty-block__desc">
            {{ loadError ? '请检查网络后重试；若持续失败，请联系教务管理员。' : '完成选课并出分后，这里会生成你的成绩单。' }}
          </p>
          <el-button type="primary" @click="loadTranscript">重新加载</el-button>
        </div>
      </div>
    </section>
  </div>
</template>

<style scoped>
.identity-band {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 24px;
  padding: 18px 22px;
  margin-bottom: 16px;
  background: var(--glass-bg);
  -webkit-backdrop-filter: var(--glass-blur);
  backdrop-filter: var(--glass-blur);
  border: 1px solid var(--glass-border);
  border-radius: var(--radius-l);
  box-shadow: var(--shadow-1), inset 0 1px 0 rgba(255, 255, 255, 0.9);
}

.identity-band__main {
  display: flex;
  align-items: center;
  gap: 14px;
  min-width: 0;
}

.identity-band__avatar {
  display: grid;
  place-items: center;
  width: 52px;
  height: 52px;
  flex-shrink: 0;
  border-radius: 50%;
  color: #fff;
  font-family: var(--font-serif);
  font-size: 24px;
  font-weight: 700;
  line-height: 1;
  animation: identity-avatar-glow 5.5s ease-in-out infinite;
}

@keyframes identity-avatar-glow {
  0%,
  100% {
    box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.35),
      0 8px 16px -8px rgba(60, 60, 140, 0.55);
  }
  50% {
    box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.35),
      0 8px 22px -6px rgba(124, 92, 246, 0.5);
  }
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

.identity-band__name {
  display: flex;
  align-items: baseline;
  flex-wrap: wrap;
  gap: 12px;
  font-family: var(--font-serif);
  font-size: 22px;
  line-height: 1.2;
  color: var(--ink);
}

.identity-band__sno {
  font-family: var(--font-sans);
  font-size: 12.5px;
  letter-spacing: 0.02em;
  color: var(--ink-3);
}

.identity-band__meta {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
  margin-top: 4px;
  font-size: 12.5px;
  color: var(--ink-3);
}

.identity-band__note {
  display: flex;
  flex-direction: column;
  align-items: flex-end;
  gap: 5px;
  flex-shrink: 0;
  font-size: 11.5px;
}

/* ---------- 极光动效：图标 / 行入场 / 生长条 / 课程徽标 ---------- */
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

.transcript-table :deep(.el-table__row) {
  animation: aurora-row-enter 0.36s var(--ease-out) both;
}

.transcript-table :deep(.el-table__row:nth-child(1)) {
  animation-delay: 0ms;
}

.transcript-table :deep(.el-table__row:nth-child(2)) {
  animation-delay: 30ms;
}

.transcript-table :deep(.el-table__row:nth-child(3)) {
  animation-delay: 60ms;
}

.transcript-table :deep(.el-table__row:nth-child(4)) {
  animation-delay: 90ms;
}

.transcript-table :deep(.el-table__row:nth-child(5)) {
  animation-delay: 120ms;
}

.transcript-table :deep(.el-table__row:nth-child(6)) {
  animation-delay: 150ms;
}

.transcript-table :deep(.el-table__row:nth-child(7)) {
  animation-delay: 180ms;
}

.transcript-table :deep(.el-table__row:nth-child(8)) {
  animation-delay: 210ms;
}

.transcript-table :deep(.el-table__row:nth-child(9)) {
  animation-delay: 240ms;
}

.transcript-table :deep(.el-table__row:nth-child(10)) {
  animation-delay: 270ms;
}

/* 深链命中课程行：紫色背景强调，定位后保持到切换课程 */
.transcript-table :deep(.el-table__row.transcript-row--hit td.el-table__cell) {
  background: rgba(124, 92, 246, 0.1);
  transition: background 0.3s ease;
}

.course-cell__avatar {
  transition: transform 200ms var(--ease-out), box-shadow 200ms var(--ease-out);
}

@media (hover: hover) {
  .course-cell:hover .course-cell__avatar {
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

.profile-band:nth-child(2) .bar-grow {
  animation-delay: 60ms;
}

.profile-band:nth-child(3) .bar-grow {
  animation-delay: 110ms;
}

.profile-band:nth-child(4) .bar-grow {
  animation-delay: 160ms;
}

.profile-band:nth-child(5) .bar-grow {
  animation-delay: 210ms;
}

.profile-band:nth-child(6) .bar-grow {
  animation-delay: 260ms;
}

.academic-band {
  margin-bottom: 16px;
  padding: 16px 20px 18px;
  background: var(--glass-bg);
  -webkit-backdrop-filter: var(--glass-blur);
  backdrop-filter: var(--glass-blur);
  border: 1px solid var(--glass-border);
  border-radius: var(--radius-l);
  box-shadow: var(--shadow-1), inset 0 1px 0 rgba(255, 255, 255, 0.9);
}

.academic-band__head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 16px;
  margin-bottom: 12px;
}

.academic-band__hint {
  font-size: 11px;
}

.academic-band__skeleton {
  padding: 2px 0 4px;
}

.academic-band__error {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 6px 0 2px;
  font-size: 12px;
}

.academic-grid {
  display: grid;
  grid-template-columns: 214px minmax(0, 1fr) minmax(280px, 1.05fr);
  align-items: start;
  gap: 0;
}

.academic-rank {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 5px;
  min-width: 0;
  padding-right: 20px;
  border-right: 1px solid var(--hairline);
}

.academic-rank__label {
  font-size: 11px;
  letter-spacing: 0.06em;
  color: var(--ink-3);
}

.academic-rank__value {
  display: flex;
  align-items: baseline;
  gap: 6px;
}

.academic-rank__rank {
  font-family: var(--font-serif);
  font-size: 38px;
  line-height: 1;
  color: var(--ink);
}

.academic-rank__hash {
  display: inline-block;
  font-family: var(--font-serif);
  font-size: 17px;
  line-height: 1;
  color: var(--brass);
  transform: translateY(-10px);
}

.academic-rank__total {
  font-size: 12px;
  color: var(--ink-3);
  font-variant-numeric: tabular-nums;
}

.academic-rank__note {
  margin-top: 4px;
  font-size: 10.5px;
  line-height: 1.5;
  color: var(--ink-4);
}

.academic-facts {
  display: flex;
  flex-direction: column;
  gap: 12px;
  min-width: 0;
  padding: 0 20px;
  border-right: 1px solid var(--hairline);
}

.academic-fact {
  display: flex;
  flex-direction: column;
  gap: 5px;
  min-width: 0;
}

.academic-fact--plain {
  gap: 3px;
}

.academic-fact__head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 10px;
  font-size: 11.5px;
  color: var(--ink-3);
}

.academic-fact__value {
  font-family: var(--font-serif);
  font-size: 19px;
  line-height: 1.1;
  color: var(--ink);
}

.academic-fact__unit {
  margin-left: 3px;
  font-family: var(--font-sans);
  font-size: 11px;
  color: var(--ink-3);
}

.academic-fact__note {
  font-size: 10.5px;
  color: var(--ink-4);
}

.credit-track {
  height: 6px;
  overflow: hidden;
  background: var(--paper-deep);
  border-radius: 4px;
}

.credit-track__fill {
  display: block;
  height: 100%;
  border-radius: 4px;
  background: linear-gradient(90deg, var(--pine), var(--jade));
  transition: width 0.6s var(--ease-out);
}

.academic-fact-row {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 14px;
}

.academic-fact__label {
  font-size: 11px;
  color: var(--ink-3);
}

.academic-fact__figure {
  font-family: var(--font-serif);
  font-size: 21px;
  line-height: 1.1;
  color: var(--ink);
}

.academic-bands {
  min-width: 0;
  padding-left: 20px;
}

.academic-bands__head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 10px;
  margin-bottom: 7px;
  font-size: 10.5px;
  letter-spacing: 0.06em;
  color: var(--ink-4);
}

.profile-band {
  display: grid;
  grid-template-columns: 50px minmax(0, 1fr) 30px;
  align-items: center;
  gap: 8px;
  padding: 3px 0;
}

.profile-band__name {
  font-size: 11px;
  color: var(--ink-2);
  font-variant-numeric: tabular-nums;
}

.profile-band__track {
  height: 5px;
  overflow: hidden;
  background: var(--paper-deep);
  border-radius: 4px;
}

.profile-band__fill {
  display: block;
  height: 100%;
  border-radius: 4px;
  background: var(--jade);
  transition: width 0.5s var(--ease-out);
}

.profile-band__fill--top {
  background: var(--pine-2);
}

.profile-band__fill--warn {
  background: var(--brass);
}

.profile-band__fill--danger {
  background: var(--seal);
}

.profile-band__count {
  font-size: 11px;
  color: var(--ink-3);
  text-align: right;
}

.academic-bands__empty {
  display: block;
  padding: 6px 0;
  font-size: 11px;
}

.pill--standing-excellent {
  color: var(--jade-strong);
  border-color: var(--jade);
  background: var(--jade-soft);
}

.pill--standing-good {
  color: var(--ok);
  border-color: var(--ok);
  background: var(--jade-soft);
}

.pill--standing-attention {
  color: var(--warn);
  border-color: var(--warn);
  background: var(--brass-soft);
}

.pill--standing-danger {
  color: var(--seal);
  border-color: var(--seal);
  background: var(--seal-soft);
}

.metric-strip {
  margin-bottom: 16px;
}

.course-cell {
  display: flex;
  align-items: center;
  gap: 12px;
  min-width: 0;
}

.course-cell__avatar {
  display: grid;
  place-items: center;
  width: 36px;
  height: 36px;
  flex-shrink: 0;
  border-radius: 12px;
  color: #fff;
  font-family: var(--font-serif);
  font-size: 15px;
  font-weight: 700;
  box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.3), 0 6px 12px -6px rgba(60, 60, 140, 0.5);
}

.course-cell__text {
  display: flex;
  flex-direction: column;
  min-width: 0;
}

.course-cell__name {
  color: var(--ink);
  font-weight: 600;
  line-height: 1.4;
}

.course-cell__code {
  font-size: 11px;
  letter-spacing: 0.03em;
  color: var(--ink-4);
}

.pill--mid {
  color: #2682a5;
  background: #e7f4fa;
  border-color: #c8e5f1;
}

.score-cell {
  max-width: 210px;
}

.score-cell__head {
  display: flex;
  align-items: baseline;
  gap: 8px;
}

.score-cell__value {
  font-family: var(--font-serif);
  font-size: 19px;
  line-height: 1.1;
  color: var(--ink);
}

.score-text--danger {
  color: var(--danger);
}

.score-text--warn {
  color: var(--warn);
}

.score-cell .score-bar {
  margin-top: 6px;
}

.panel-hint {
  font-size: 11.5px;
}

.transcript-foot {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  padding: 12px 20px;
  border-top: 1px solid var(--hairline);
  font-size: 12px;
  color: var(--ink-3);
}

@media (max-width: 1180px) {
  .academic-grid {
    grid-template-columns: 190px minmax(0, 1fr);
    row-gap: 14px;
  }

  .academic-facts {
    padding-right: 0;
    border-right: 0;
  }

  .academic-bands {
    grid-column: 1 / -1;
    padding: 14px 0 0;
    border-top: 1px solid var(--hairline);
  }
}

@media (max-width: 760px) {
  .identity-band {
    flex-direction: column;
    align-items: flex-start;
    gap: 12px;
  }

  .identity-band__note {
    align-items: flex-start;
  }

  .academic-band {
    padding: 14px 14px 16px;
  }

  .academic-band__head {
    flex-direction: column;
    gap: 3px;
  }

  .academic-grid {
    grid-template-columns: minmax(0, 1fr);
  }

  .academic-rank {
    padding: 0 0 12px;
    border-right: 0;
    border-bottom: 1px solid var(--hairline);
  }

  .academic-facts {
    padding: 12px 0;
    border-bottom: 1px solid var(--hairline);
  }

  .academic-bands {
    padding-top: 12px;
    border-top: 0;
  }

  .page-head__actions {
    flex-wrap: wrap;
  }

  .transcript-foot {
    flex-direction: column;
    align-items: flex-start;
    gap: 4px;
  }
}

@media print {
  :global(body) {
    background: #fff;
  }

  :global(.shell__aside),
  :global(.topbar),
  :global(.shell__scrim) {
    display: none !important;
  }

  :global(.shell__main) {
    margin-left: 0 !important;
    overflow: visible !important;
  }

  :global(.shell__content) {
    padding: 0 !important;
  }

  .app-page {
    max-width: none;
    padding: 0;
  }

  .page-head__actions {
    display: none !important;
  }

  .panel,
  .identity-band,
  .academic-band,
  .metric-strip {
    box-shadow: none;
  }

  .identity-band,
  .academic-band {
    background: #fff;
    break-inside: avoid;
  }

  .score-bar__fill,
  .credit-track__fill,
  .profile-band__fill {
    -webkit-print-color-adjust: exact;
    print-color-adjust: exact;
  }

  :deep(.el-table__row) {
    break-inside: avoid;
  }
}
</style>

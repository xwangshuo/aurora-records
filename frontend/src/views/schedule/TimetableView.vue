<script setup lang="ts">
// 周课表：学生看已选课程，教师看本人任课课程，管理员看全校排课；按星期与节次绘制时间网格，重叠时段自动分栏
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { AlarmClock, Medal, Notebook, Refresh } from '@element-plus/icons-vue'
import { useUserStore } from '@/stores/user'
import { scheduleApi } from '@/api'
import { useCountUp } from '@/composables/useCountUp'
import type { TimetableSlot } from '@/types'

const router = useRouter()
const user = useUserStore()

const loading = ref(false)
const slots = ref<TimetableSlot[]>([])

const ROW_HEIGHT = 66
const DAYS = [1, 2, 3, 4, 5, 6, 7]
const DAY_LABELS = ['周一', '周二', '周三', '周四', '周五', '周六', '周日']
const SECTIONS = Array.from({ length: 12 }, (_, i) => i + 1)
/** 各节次起始时间，用于左侧时间刻度 */
const SECTION_TIMES = [
  '08:00',
  '08:55',
  '10:00',
  '10:55',
  '14:00',
  '14:55',
  '16:00',
  '16:55',
  '19:00',
  '19:55',
  '20:50',
  '21:45',
]

/** 今天：周日映射为 7，与 weekday 字段对齐 */
const today = (() => {
  const day = new Date().getDay()
  return day === 0 ? 7 : day
})()

interface PlacedSlot {
  slot: TimetableSlot
  lane: number
  lanes: number
  enterDelay: number
}

/** 按天分栏：同一时间重叠的课程并排显示，互不遮挡；全局序号用于课表块错峰入场 */
const dayLayouts = computed<Record<number, PlacedSlot[]>>(() => {
  const result: Record<number, PlacedSlot[]> = {}
  let globalIndex = 0
  for (const day of DAYS) {
    const list = slots.value
      .filter((slot) => slot.weekday === day)
      .sort((a, b) => a.startSection - b.startSection || a.endSection - b.endSection)

    const active: Array<{ lane: number; end: number }> = []
    const placed: PlacedSlot[] = []
    let laneCount = 1

    for (const slot of list) {
      for (let i = active.length - 1; i >= 0; i -= 1) {
        if (active[i].end < slot.startSection) active.splice(i, 1)
      }
      let lane = 0
      while (active.some((item) => item.lane === lane)) lane += 1
      active.push({ lane, end: slot.endSection })
      laneCount = Math.max(laneCount, lane + 1)
      placed.push({ slot, lane, lanes: 1, enterDelay: 0 })
    }

    result[day] = placed.map((item) => {
      const enterDelay = Math.min(globalIndex * 20, 880)
      globalIndex += 1
      return { ...item, lanes: laneCount, enterDelay }
    })
  }
  return result
})

const courseCount = computed(
  () => new Set(slots.value.map((slot) => slot.courseId)).size,
)

const weeklySections = computed(() =>
  slots.value.reduce((sum, slot) => sum + slot.endSection - slot.startSection + 1, 0),
)

/* 极光动效 · KPI 数字滚动：无排课时显示占位符 */
const courseCountText = useCountUp(() => (slots.value.length ? courseCount.value : null))
const slotCountText = useCountUp(() => (slots.value.length ? slots.value.length : null))
const weeklySectionText = useCountUp(() => (slots.value.length ? weeklySections.value : null))

const roleLabel = computed(() => {
  if (user.isAdmin) return '管理员视角 · 全校排课'
  if (user.isTeacher) return '教师视角 · 我的授课课程'
  return '学生视角 · 我的课程'
})

const description = computed(() => {
  if (user.isAdmin) {
    return '汇总全校课程的每周上课安排；在「课程管理」中为课程添加时间段后，这里会自动生成课表。'
  }
  if (user.isTeacher) {
    return '仅汇总本人任课课程的每周上课安排；排课由管理员在「课程管理」中维护。'
  }
  return '按你已选课程汇总的每周上课安排；加选或退选课程后，课表会随之更新。'
})

function hashCode(value: string): number {
  let hash = 0
  for (let i = 0; i < value.length; i += 1) {
    hash = (hash * 31 + value.charCodeAt(i)) % 360
  }
  return hash
}

/** 每门课程轮换一套柔和极光渐变色：紫 / 蓝 / 粉 / 青 / 薄荷，背景、边线、文字同源 */
const palettes = [
  {
    bg: 'linear-gradient(135deg, #f0ebff 0%, #e6e1ff 100%)',
    left: '#8b7cff',
    text: '#3c3470',
  },
  {
    bg: 'linear-gradient(135deg, #e8efff 0%, #e0ebff 100%)',
    left: '#5b8bf5',
    text: '#2b3f6e',
  },
  {
    bg: 'linear-gradient(135deg, #fdeef6 0%, #fbe7f1 100%)',
    left: '#f472b6',
    text: '#7a2f56',
  },
  {
    bg: 'linear-gradient(135deg, #e7f7fa 0%, #e0f2f8 100%)',
    left: '#22b8cf',
    text: '#1f5f6e',
  },
  {
    bg: 'linear-gradient(135deg, #eaf7f1 0%, #e3f4ee 100%)',
    left: '#10b9a3',
    text: '#1f6154',
  },
]

/** 每门课程一个稳定配色，卡片背景/边线/文字同源 */
function blockStyle(item: PlacedSlot): Record<string, string> {
  const { slot, lane, lanes, enterDelay } = item
  const width = 100 / lanes
  const palette = palettes[hashCode(slot.courseId) % palettes.length]
  return {
    top: `${(slot.startSection - 1) * ROW_HEIGHT + 4}px`,
    height: `${(slot.endSection - slot.startSection + 1) * ROW_HEIGHT - 8}px`,
    left: `calc(${lane * width}% + 4px)`,
    width: `calc(${width}% - 8px)`,
    background: palette.bg,
    borderLeftColor: palette.left,
    color: palette.text,
    animationDelay: `${enterDelay}ms`,
  }
}

function slotTitle(slot: TimetableSlot): string {
  return `${DAY_LABELS[slot.weekday - 1]} 第 ${slot.startSection}–${slot.endSection} 节\n${slot.classroom} · ${slot.weekRange}`
}

async function load(): Promise<void> {
  loading.value = true
  try {
    const data = await scheduleApi.timetable()
    slots.value = data.slots
  } catch {
    // 请求层已提示，保留上一次数据
  } finally {
    loading.value = false
  }
}

function goManage(): void {
  router.push(user.isStudent ? '/training/selection' : '/basic/course')
}

onMounted(load)
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in">
      <div class="page-head__main">
        <span class="eyebrow-line">培养与选课 · 课程表</span>
        <h1 class="page-head__title">每周课表</h1>
        <p class="page-head__desc">{{ description }}</p>
      </div>
      <div class="page-head__actions">
        <span class="pill">{{ roleLabel }}</span>
        <el-button :loading="loading" :icon="Refresh" @click="load">刷新</el-button>
      </div>
    </header>

    <section class="metric-strip reveal" style="--cols: 3">
      <div class="metric metric--rich">
        <span class="metric__icon is-violet"><el-icon><Notebook /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">课程门数</span></div>
          <div class="metric__value num">
            {{ courseCountText
            }}<span v-if="slots.length" class="metric__unit">门</span>
          </div>
          <div class="metric__note">本周课表中出现的不同课程</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-cyan"><el-icon><AlarmClock /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">上课时段</span></div>
          <div class="metric__value num">
            {{ slotCountText
            }}<span v-if="slots.length" class="metric__unit">段</span>
          </div>
          <div class="metric__note">每段包含星期、节次与教室</div>
        </div>
      </div>
      <div class="metric metric--rich">
        <span class="metric__icon is-mint"><el-icon><Medal /></el-icon></span>
        <div class="metric__body">
          <div class="metric__top"><span class="metric__label">周课时</span></div>
          <div class="metric__value num">
            {{ weeklySectionText
            }}<span v-if="slots.length" class="metric__unit">节</span>
          </div>
          <div class="metric__note">按每段跨越的节次数合计</div>
        </div>
      </div>
    </section>

    <section class="panel panel--flush reveal reveal-1">
      <div class="panel__head">
        <div class="panel__titles">
          <div class="panel__title">周一至周日</div>
          <div class="panel__sub num">
            {{ SECTION_TIMES[0] }} – 22:30 · 第 1–12 节
          </div>
        </div>
      </div>

      <div v-loading="loading" class="panel__body">
        <el-empty
          v-if="!loading && !slots.length"
          :description="
            user.isAdmin
              ? '还没有任何排课，去课程管理为课程添加时间段'
              : '当前没有可显示的课程安排'
          "
        >
          <el-button type="primary" @click="goManage">
            {{ user.isStudent ? '去选课中心' : '去课程管理排课' }}
          </el-button>
        </el-empty>

        <div v-else class="tt-scroll">
          <div class="tt-board">
            <div class="tt-head">
              <div class="tt-head__corner">节次</div>
              <div
                v-for="(label, index) in DAY_LABELS"
                :key="label"
                :class="['tt-head__day', { 'is-today breathe-glow': DAYS[index] === today }]"
              >
                {{ label }}
                <span v-if="DAYS[index] === today" class="tt-head__now">今日</span>
              </div>
            </div>

            <div class="tt-body">
              <div class="tt-times">
                <div
                  v-for="section in SECTIONS"
                  :key="section"
                  class="tt-time"
                  :style="{ height: `${ROW_HEIGHT}px` }"
                >
                  <span class="tt-time__index">第 {{ section }} 节</span>
                  <span class="tt-time__clock num">{{ SECTION_TIMES[section - 1] }}</span>
                </div>
              </div>

              <div
                v-for="day in DAYS"
                :key="day"
                :class="['tt-day', { 'is-today': day === today }]"
                :style="{ height: `${ROW_HEIGHT * SECTIONS.length}px` }"
              >
                <el-tooltip
                  v-for="item in dayLayouts[day]"
                  :key="`${item.slot.courseId}-${item.slot.weekday}-${item.slot.startSection}`"
                  :content="slotTitle(item.slot)"
                  placement="top"
                  :show-after="200"
                >
                  <div class="tt-block" :style="blockStyle(item)">
                    <strong class="tt-block__name">{{ item.slot.courseName }}</strong>
                    <span class="tt-block__room">{{ item.slot.classroom }}</span>
                    <span class="tt-block__weeks num">{{ item.slot.weekRange }}</span>
                  </div>
                </el-tooltip>
              </div>
            </div>
          </div>
        </div>

        <p v-if="slots.length" class="tt-hint">
          悬停课程块可查看完整时间与教室；窄屏下可左右滑动查看整周。
        </p>
      </div>
    </section>
  </div>
</template>


<style scoped>
.tt-scroll {
  overflow-x: auto;
  padding: 4px 6px 0;
}

.tt-board {
  min-width: 700px;
}

.tt-head {
  display: grid;
  grid-template-columns: 84px repeat(7, minmax(82px, 1fr));
  gap: 0;
  border-bottom: 1px solid var(--hairline);
}

.tt-head__corner {
  padding: 8px 8px;
  font-size: 11px;
  letter-spacing: 0.12em;
  color: var(--ink-4);
}

.tt-head__day {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  padding: 9px 4px;
  font-size: 12.5px;
  font-weight: 600;
  color: var(--ink-2);
}

.tt-head__day.is-today {
  color: var(--jade);
}

.tt-head__now {
  padding: 1px 5px;
  font-size: 9.5px;
  font-weight: 600;
  letter-spacing: 0.06em;
  color: var(--jade);
  background: var(--jade-wash);
  border-radius: 4px;
}

.tt-body {
  display: grid;
  grid-template-columns: 84px repeat(7, minmax(82px, 1fr));
  background: var(--surface);
}

.tt-times {
  border-right: 1px solid var(--hairline);
}

.tt-time {
  display: flex;
  flex-direction: column;
  justify-content: flex-start;
  gap: 3px;
  padding: 9px 8px 0;
  border-bottom: 1px dashed var(--hairline);
}

.tt-time__index {
  font-size: 11px;
  color: var(--ink-3);
}

.tt-time__clock {
  font-size: 11px;
  letter-spacing: 0.04em;
  color: var(--ink-4);
}

.tt-day {
  position: relative;
  border-right: 1px dashed var(--hairline);
  background-image: repeating-linear-gradient(
    to bottom,
    transparent 0,
    transparent 65px,
    var(--hairline) 65px,
    var(--hairline) 66px
  );
}

.tt-day:last-child {
  border-right: none;
}

.tt-day.is-today {
  background-color: var(--jade-wash);
}

/* 课表块错峰入场：仅首屏一次，结束后交还 hover 位移 */
@keyframes tt-block-in {
  from {
    opacity: 0;
    transform: translateY(6px) scale(0.97);
  }
  to {
    opacity: 1;
    transform: translateY(0) scale(1);
  }
}

.tt-block {
  position: absolute;
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: 7px 9px;
  overflow: hidden;
  border: 1px solid rgba(255, 255, 255, 0.72);
  border-left: 3px solid var(--ink-3);
  border-radius: 10px;
  box-shadow: 0 2px 8px -2px rgb(40 46 110 / 12%), inset 0 1px 0 rgba(255, 255, 255, 0.6);
  cursor: default;
  animation: tt-block-in 0.4s var(--ease-out) backwards;
  transition: box-shadow 160ms ease, transform 160ms ease;
}

.tt-block:hover {
  z-index: 2;
  box-shadow: 0 10px 24px -6px rgb(40 46 110 / 22%);
  transform: translateY(-1px);
}

.tt-block__name {
  font-size: 12.5px;
  font-weight: 600;
  line-height: 1.35;
  overflow: hidden;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  line-clamp: 2;
  -webkit-box-orient: vertical;
}

.tt-block__room,
.tt-block__weeks {
  font-size: 10.5px;
  line-height: 1.35;
  opacity: 0.78;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.tt-hint {
  margin-top: 12px;
  font-size: 11.5px;
  color: var(--ink-4);
}

@media (max-width: 760px) {
  .tt-scroll {
    padding-left: 0;
  }
}
</style>
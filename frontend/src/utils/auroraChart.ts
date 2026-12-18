/**
 * 极光图表主题（ECharts）
 * 与 UI 设计图（02 数据工作台 / 07 成绩分析）同一套渐变语言：
 * 紫蓝主线 + 青粉点缀、发光数据点、下覆渐隐面积。
 */

export const AURORA = {
  violet: '#7c5cf6',
  indigo: '#5b6cf5',
  blue: '#3b8bfb',
  cyan: '#22d3ee',
  teal: '#14b8c4',
  pink: '#f472b6',
  rose: '#fb7185',
  mint: '#34d399',
  emerald: '#10b981',
  amber: '#fbbf24',
  orange: '#fb923c',
  red: '#f87171',
  ink: '#1a2040',
  inkSoft: '#6f7694',
  inkFaint: '#a6acc8',
  grid: 'rgba(120, 130, 200, 0.14)',
} as const

/** 图表系列默认取色顺序（与设计稿一致：紫 → 蓝 → 青 → 粉 → 橙 → 绿） */
export const AURORA_SERIES = [
  AURORA.violet,
  AURORA.blue,
  AURORA.cyan,
  AURORA.pink,
  AURORA.amber,
  AURORA.mint,
]

function hexToRgba(hex: string, alpha: number): string {
  const normalized = hex.replace('#', '')
  const full =
    normalized.length === 3
      ? normalized
          .split('')
          .map((c) => c + c)
          .join('')
      : normalized
  const num = Number.parseInt(full, 16)
  const r = (num >> 16) & 255
  const g = (num >> 8) & 255
  const b = num & 255
  return `rgba(${r}, ${g}, ${b}, ${alpha})`
}

/** 纵向渐隐面积填充（上浓下透） */
export function areaFill(color: string, topAlpha = 0.34, bottomAlpha = 0.02) {
  return {
    type: 'linear' as const,
    x: 0,
    y: 0,
    x2: 0,
    y2: 1,
    colorStops: [
      { offset: 0, color: hexToRgba(color, topAlpha) },
      { offset: 1, color: hexToRgba(color, bottomAlpha) },
    ],
  }
}

/** 水平渐变（用于柱 / 条形：左浅右浓或指定两端） */
export function barGradient(from: string, to: string) {
  return {
    type: 'linear' as const,
    x: 0,
    y: 0,
    x2: 1,
    y2: 0,
    colorStops: [
      { offset: 0, color: from },
      { offset: 1, color: to },
    ],
  }
}

/** 竖向渐变（柱体：上亮下透） */
export function columnGradient(top: string, bottom: string) {
  return {
    type: 'linear' as const,
    x: 0,
    y: 0,
    x2: 0,
    y2: 1,
    colorStops: [
      { offset: 0, color: top },
      { offset: 1, color: bottom },
    ],
  }
}

/** 通用坐标轴样式 */
export const axisStyle = {
  axisLine: { show: false },
  axisTick: { show: false },
  axisLabel: { color: AURORA.inkSoft, fontSize: 11.5 },
  splitLine: { lineStyle: { color: AURORA.grid, type: 'dashed' as const } },
}

/** 通用 tooltip 样式（玻璃卡） */
export const tooltipStyle = {
  backgroundColor: 'rgba(255, 255, 255, 0.96)',
  borderColor: 'rgba(255, 255, 255, 0.9)',
  borderWidth: 1,
  padding: [10, 14] as [number, number],
  textStyle: { color: AURORA.ink, fontSize: 12.5 },
  extraCssText:
    'border-radius: 14px; box-shadow: 0 18px 40px -18px rgba(40, 46, 110, 0.45); backdrop-filter: blur(12px);',
}

/** 折线图发光数据点 */
export function glowLinePoint(color: string) {
  return {
    symbol: 'circle',
    symbolSize: 8,
    itemStyle: {
      color: '#ffffff',
      borderColor: color,
      borderWidth: 2.5,
      shadowBlur: 10,
      shadowColor: hexToRgba(color, 0.65),
    },
  }
}

/** 折线图通用线型 */
export function glowLineStyle(color: string, width = 3) {
  return {
    width,
    color,
    shadowBlur: 12,
    shadowColor: hexToRgba(color, 0.45),
    shadowOffsetY: 4,
  }
}

/* ==========================================================================
   动效（v6 Motion）—— 与 useCountUp 同一套「克制缓动」原则
   - 一律 cubicOut / cubicInOut，无回弹；时长 700–1600ms，一次性播放
   - prefers-reduced-motion 生效时 animation = false（ECharts 直接落到终态）
   ========================================================================== */

export const MOTION = {
  /** 柱 / 环 / 饼等常规入场时长（ms） */
  enter: 780,
  /** 折线绘制时长（ms） */
  lineDraw: 1600,
  /** 柱 / 数据点错峰步长（ms） */
  step: 70,
  easing: 'cubicOut' as const,
  lineEasing: 'cubicInOut' as const,
}

/** 是否允许播放非必要动效（与 CSS 的 prefers-reduced-motion 同源） */
export function motionAllowed(): boolean {
  if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return true
  return !window.matchMedia('(prefers-reduced-motion: reduce)').matches
}

/**
 * 图表基础入场参数（展开到 option 根部）：
 *   ...chartEnter(820)
 */
export function chartEnter(duration: number = MOTION.enter, delay = 0) {
  const on = motionAllowed()
  return {
    animation: on,
    animationDuration: on ? duration : 0,
    animationEasing: MOTION.easing,
    animationDelay: on ? delay : 0,
  }
}

/** 数据项错峰延迟：柱状图 animationDelay: staggerDelay(60)，第 i 根柱依次升起 */
export function staggerDelay(step: number = MOTION.step, base = 60) {
  return (index: number) => (motionAllowed() ? base + index * step : 0)
}

/**
 * 折线系列「绘制感」完整系列配置（可直接展开到 series[i]）：
 *   { type: 'line', name: '平均分', data: [...], ...lineMotion(AURORA.violet, 0, { areaAlpha: 0.42 }) }
 * 也可只用 lineMotion(...).lineStyle / .areaStyle 单独取值。
 */
export function lineMotion(
  color: string,
  index = 0,
  opts: { duration?: number; areaAlpha?: number } = {},
) {
  const on = motionAllowed()
  const point = glowLinePoint(color)
  return {
    smooth: true,
    symbol: point.symbol,
    symbolSize: point.symbolSize,
    itemStyle: point.itemStyle,
    lineStyle: glowLineStyle(color),
    areaStyle: { color: areaFill(color, opts.areaAlpha ?? 0.34) },
    animation: on,
    animationDuration: on ? (opts.duration ?? MOTION.lineDraw) : 0,
    animationEasing: MOTION.lineEasing,
    animationDelay: on ? 140 + index * 180 : 0,
  }
}

/** 环 / 饼图扩散入场（expansion = 从圆心向外扫出，比默认 rotate 更克制） */
export function pieMotion(duration: number = MOTION.enter, delay = 0) {
  const on = motionAllowed()
  return {
    animationType: 'expansion' as const,
    animationDuration: on ? duration : 0,
    animationEasing: MOTION.easing,
    animationDelay: on ? delay : 0,
  }
}
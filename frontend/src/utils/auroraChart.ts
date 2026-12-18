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
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'

/**
 * 极光动效 · KPI 数字滚动计数
 *
 * 用法：
 *   const avgText = useCountUp(() => stats.value?.avgScore, { decimals: 1 })
 *   <span class="num">{{ avgText }}</span>
 *
 * 说明：
 * - 首次挂载后从 0 缓动到目标值（easeOutCubic，默认 1.1s，可配 delay 用于错峰）；
 * - 之后数据变化时，从当前显示值平滑过渡到新值，不闪回 0；
 * - 数值为 null / undefined / NaN 时显示占位符（默认「—」），不做动画；
 * - 尊重 prefers-reduced-motion：直接显示终值，不启动 rAF。
 */

export interface CountUpOptions {
  /** 动画时长（毫秒），默认 1100 */
  duration?: number
  /** 小数位数，默认 0 */
  decimals?: number
  /** 起始延迟（毫秒），默认 0 */
  delay?: number
  /** 前缀 / 后缀，默认空 */
  prefix?: string
  suffix?: string
  /** 千分位分隔，默认 false */
  separator?: boolean
  /** 去掉小数末尾多余的 0（如 28.0 → 28、4.50 → 4.5），默认 false */
  trimZeros?: boolean
  /** 无数据时占位符，默认「—」 */
  placeholder?: string
}

export function prefersReducedMotion(): boolean {
  if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return false
  return window.matchMedia('(prefers-reduced-motion: reduce)').matches
}

function easeOutCubic(t: number): number {
  return 1 - Math.pow(1 - t, 3)
}

function formatValue(
  value: number,
  opts: Required<Pick<CountUpOptions, 'decimals' | 'prefix' | 'suffix' | 'separator' | 'trimZeros'>>,
): string {
  let fixed = value.toFixed(opts.decimals)
  if (opts.trimZeros && fixed.includes('.')) {
    fixed = fixed.replace(/\.?0+$/, '')
  }
  let body = fixed
  if (opts.separator) {
    const [intPart, frac] = fixed.split('.')
    body = intPart.replace(/\B(?=(\d{3})+(?!\d))/g, ',') + (frac ? `.${frac}` : '')
  }
  return `${opts.prefix}${body}${opts.suffix}`
}

export function useCountUp(
  source: () => number | null | undefined,
  options: CountUpOptions = {},
) {
  const duration = options.duration ?? 1100
  const delay = options.delay ?? 0
  const decimals = options.decimals ?? 0
  const prefix = options.prefix ?? ''
  const suffix = options.suffix ?? ''
  const separator = options.separator ?? false
  const placeholder = options.placeholder ?? '—'
  const fmt = { decimals, prefix, suffix, separator, trimZeros: options.trimZeros ?? false }

  const read = (): number | null => {
    const raw = source()
    if (raw === null || raw === undefined) return null
    const num = Number(raw)
    return Number.isFinite(num) ? num : null
  }

  const initial = read()
  const display = ref<string>(initial === null ? placeholder : formatValue(initial, fmt))

  let raf = 0
  let current = initial ?? 0
  let mounted = false

  const stop = () => {
    if (raf) cancelAnimationFrame(raf)
    raf = 0
  }

  const animateTo = (to: number, from: number, wait: number) => {
    stop()
    if (prefersReducedMotion()) {
      current = to
      display.value = formatValue(to, fmt)
      return
    }
    const startAt = performance.now() + Math.max(0, wait)
    const span = Math.max(1, duration)
    const tick = (now: number) => {
      if (now < startAt) {
        raf = requestAnimationFrame(tick)
        return
      }
      const progress = Math.min(1, (now - startAt) / span)
      const value = from + (to - from) * easeOutCubic(progress)
      current = value
      display.value = formatValue(value, fmt)
      if (progress < 1) {
        raf = requestAnimationFrame(tick)
      } else {
        current = to
        display.value = formatValue(to, fmt)
        raf = 0
      }
    }
    raf = requestAnimationFrame(tick)
  }

  onMounted(() => {
    mounted = true
    const to = read()
    if (to === null) {
      display.value = placeholder
      return
    }
    if (prefersReducedMotion()) {
      current = to
      display.value = formatValue(to, fmt)
      return
    }
    // 首次：从 0 滚动到目标值
    current = 0
    display.value = formatValue(0, fmt)
    animateTo(to, 0, delay)
  })

  watch(
    () => source(),
    () => {
      if (!mounted) return
      const to = read()
      if (to === null) {
        stop()
        display.value = placeholder
        return
      }
      if (to === current) return
      animateTo(to, current, 0)
    },
  )

  onBeforeUnmount(stop)

  return display
}

/** 极光动效 · 判断是否允许非必要动效（用于 ECharts 是否开启动画） */
export function motionAllowed(): boolean {
  return !prefersReducedMotion()
}
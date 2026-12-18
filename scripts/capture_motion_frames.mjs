// 动效验收脚本（v6 Motion）：证明动效真实生效、且尊重 prefers-reduced-motion
//
// 运行前提（与 capture_screenshots.mjs 相同）：
//   1. 后端已启动：http://localhost:5000
//   2. 前端已启动：http://localhost:4000
//   3. 本机有 Chrome/Edge，能加载 playwright-core（%TEMP%\pw-shot 或 frontend\node_modules）
//
// 用法：
//   node scripts/capture_motion_frames.mjs [输出目录]    默认 docs/screenshots/v6-motion
//
// 产物（均在输出目录下）：
//   frames/login-*.png        登录页入场多帧（背景漂移 / 卡片入场 / 折线绘制）
//   frames/dashboard-*.png    管理员工作台入场多帧（KPI 计数 / 图表绘制 / 卡片错峰）
//   frames/course-*.png       课程管理卡片错峰入场多帧
//   reduced/*.png             prefers-reduced-motion: reduce 下的静态终态
//   motion-report.json        每帧运行中的动画名、KPI 读数、reduced 校验结果
import { createRequire } from 'node:module'
import path from 'node:path'
import os from 'node:os'
import fs from 'node:fs'
import { fileURLToPath } from 'node:url'

const __dirname = path.dirname(fileURLToPath(import.meta.url))
const ROOT = path.resolve(__dirname, '..')
const OUT = path.resolve(process.argv[2] ?? path.join(ROOT, 'docs', 'screenshots', 'v6-motion'))
const FRAMES = path.join(OUT, 'frames')
const REDUCED = path.join(OUT, 'reduced')
const WEB = process.env.WEB_BASE ?? 'http://localhost:4000'
const API = process.env.API_BASE ?? 'http://localhost:5000'
const VIEWPORT = { width: 1440, height: 900 }
const TOKEN_KEY = 'student-score-token'
const USER_KEY = 'student-score-user'

function loadPlaywright() {
  const candidates = [
    process.env.PW_CORE_DIR,
    path.join(os.tmpdir(), 'pw-shot', 'node_modules', 'playwright-core'),
    path.join(ROOT, 'frontend', 'node_modules', 'playwright-core'),
  ].filter(Boolean)
  for (const dir of candidates) {
    try {
      return createRequire(path.join(dir, 'package.json'))('playwright-core')
    } catch {
      /* try next */
    }
  }
  throw new Error('找不到 playwright-core')
}

function findChrome() {
  const list = [
    process.env.CHROME_PATH,
    'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
    'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
  ].filter(Boolean)
  const hit = list.find((p) => fs.existsSync(p))
  if (!hit) throw new Error('未找到本机 Chrome/Edge')
  return hit
}

async function apiLogin(loginName, password) {
  const res = await fetch(`${API}/api/auth/login`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ loginName, password }),
  })
  const body = await res.json()
  if (body?.code !== 0 || !body?.data?.token) {
    throw new Error(`登录失败（${loginName}）：${body?.message ?? res.status}`)
  }
  return body.data
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms))

/** 读取当前正在运行的 CSS 动画摘要（名称去重计数）与元素数量 */
async function readRunningAnimations(page) {
  return page.evaluate(() => {
    const anims = document.getAnimations().filter((a) => a.playState === 'running')
    const counts = {}
    for (const a of anims) {
      const name = a.animationName || a.transitionProperty || a.id || 'animation'
      counts[name] = (counts[name] || 0) + 1
    }
    return { total: anims.length, running: counts }
  })
}

async function readKpiTexts(page) {
  return page.evaluate(() =>
    Array.from(document.querySelectorAll('.metric__value, .metric__value .num, .metric')).slice(0, 12).map((el) =>
      (el.textContent || '').replace(/\s+/g, ' ').trim().slice(0, 24),
    ),
  )
}

const { chromium } = loadPlaywright()
fs.mkdirSync(FRAMES, { recursive: true })
fs.mkdirSync(REDUCED, { recursive: true })

const report = { generatedAt: new Date().toISOString(), scenes: {}, reduced: {} }
const problems = []
const browser = await chromium.launch({ executablePath: findChrome(), headless: true })

async function contextWithAuth(user) {
  const ctx = await browser.newContext({ viewport: VIEWPORT, locale: 'zh-CN', deviceScaleFactor: 1 })
  await ctx.addInitScript(
    ({ tokenKey, userKey, token, userJson }) => {
      if (!location.origin.startsWith('http')) return
      localStorage.setItem(tokenKey, token)
      localStorage.setItem(userKey, userJson)
    },
    { tokenKey: TOKEN_KEY, userKey: USER_KEY, token: user.token, userJson: JSON.stringify(user) },
  )
  return ctx
}

async function captureFrames(page, sceneName, frames, { selector } = {}) {
  const scene = []
  let elapsed = 0
  for (const frame of frames) {
    await sleep(frame.at - elapsed)
    elapsed = frame.at
    const file = path.join(FRAMES, `${sceneName}-${frame.name}.png`)
    await page.screenshot({ path: file })
    const anim = await readRunningAnimations(page)
    const entry = { frame: frame.name, atMs: frame.at, file: path.relative(OUT, file), runningAnimations: anim }
    if (sceneName === 'dashboard' && selector) {
      entry.kpiTexts = await readKpiTexts(page)
    }
    scene.push(entry)
  }
  report.scenes[sceneName] = scene
}

try {
  // ---------- 场景 1：登录页入场 ----------
  {
    const ctx = await browser.newContext({ viewport: VIEWPORT, locale: 'zh-CN', deviceScaleFactor: 1 })
    const page = await ctx.newPage()
    page.on('pageerror', (err) => problems.push(`[login] pageerror: ${err.message}`))
    await page.goto(`${WEB}/#/login`, { waitUntil: 'domcontentloaded' })
    await page.waitForSelector('.el-input, input', { timeout: 8000 }).catch(() => {})
    await page.waitForLoadState('load').catch(() => {})
    await captureFrames(page, 'login', [
      { name: 'f1-early', at: 60 },
      { name: 'f2-entering', at: 300 },
      { name: 'f3-mid', at: 700 },
      { name: 'f4-settled', at: 1600 },
      { name: 'f5-later', at: 3600 },
    ])
    await ctx.close()
  }

  // ---------- 场景 2：管理员工作台入场（KPI 计数 + 图表绘制 + 错峰） ----------
  const admin = await apiLogin('admin', 'Admin@123')
  {
    const ctx = await contextWithAuth(admin)
    const page = await ctx.newPage()
    page.on('pageerror', (err) => problems.push(`[dashboard] pageerror: ${err.message}`))
    page.on('console', (msg) => {
      if (msg.type() === 'error') problems.push(`[dashboard] console.error: ${msg.text().slice(0, 160)}`)
    })
    await page.goto(`${WEB}/#/dashboard`, { waitUntil: 'domcontentloaded' })
    await page.waitForSelector('.metric', { timeout: 10000 })
    await page.waitForLoadState('load').catch(() => {})
    await captureFrames(
      page,
      'dashboard',
      [
        { name: 'f1-counting', at: 90 },
        { name: 'f2-rising', at: 380 },
        { name: 'f3-drawing', at: 780 },
        { name: 'f4-settled', at: 2200 },
        { name: 'f5-later', at: 4200 },
      ],
      { selector: '.metric' },
    )
    await ctx.close()
  }

  // ---------- 场景 3：课程管理卡片错峰入场 ----------
  {
    const ctx = await contextWithAuth(admin)
    const page = await ctx.newPage()
    page.on('pageerror', (err) => problems.push(`[course] pageerror: ${err.message}`))
    await page.goto(`${WEB}/#/basic/course`, { waitUntil: 'domcontentloaded' })
    await page.waitForSelector('.course-card', { timeout: 10000 })
    await page.waitForLoadState('load').catch(() => {})
    await captureFrames(page, 'course', [
      { name: 'f1-early', at: 90 },
      { name: 'f2-stagger', at: 420 },
      { name: 'f3-settled', at: 1800 },
    ])
    await ctx.close()
  }

  // ---------- 场景 4：prefers-reduced-motion: reduce ----------
  {
    const ctx = await browser.newContext({
      viewport: VIEWPORT,
      locale: 'zh-CN',
      deviceScaleFactor: 1,
      reducedMotion: 'reduce',
    })
    const page = await ctx.newPage()
    page.on('pageerror', (err) => problems.push(`[reduced-login] pageerror: ${err.message}`))
    await page.goto(`${WEB}/#/login`, { waitUntil: 'load' })
    await sleep(600)
    const loginFile = path.join(REDUCED, 'login-reduced.png')
    await page.screenshot({ path: loginFile })
    report.reduced.login = {
      file: path.relative(OUT, loginFile),
      runningAnimations: await readRunningAnimations(page),
    }
    await ctx.close()
  }
  {
    const ctx = await contextWithAuth(admin)
    await ctx.close()
    const rctx = await browser.newContext({
      viewport: VIEWPORT,
      locale: 'zh-CN',
      deviceScaleFactor: 1,
      reducedMotion: 'reduce',
    })
    await rctx.addInitScript(
      ({ tokenKey, userKey, token, userJson }) => {
        if (!location.origin.startsWith('http')) return
        localStorage.setItem(tokenKey, token)
        localStorage.setItem(userKey, userJson)
      },
      { tokenKey: TOKEN_KEY, userKey: USER_KEY, token: admin.token, userJson: JSON.stringify(admin) },
    )
    const page = await rctx.newPage()
    page.on('pageerror', (err) => problems.push(`[reduced-dashboard] pageerror: ${err.message}`))
    await page.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
    await sleep(1500)
    const dashFile = path.join(REDUCED, 'dashboard-reduced.png')
    await page.screenshot({ path: dashFile })
    report.reduced.dashboard = {
      file: path.relative(OUT, dashFile),
      runningAnimations: await readRunningAnimations(page),
      kpiTexts: await readKpiTexts(page),
    }
    await rctx.close()
  }
} finally {
  await browser.close()
}

report.problems = [...new Set(problems)]
fs.writeFileSync(path.join(OUT, 'motion-report.json'), JSON.stringify(report, null, 2))
console.log(`输出目录：${OUT}`)
for (const [name, frames] of Object.entries(report.scenes)) {
  console.log(`场景 ${name}：`)
  for (const f of frames) {
    console.log(`  ${f.frame} @${f.atMs}ms  运行中动画=${f.runningAnimations.total}  ${JSON.stringify(f.runningAnimations.running)}`)
    if (f.kpiTexts) console.log(`     KPI 读数: ${JSON.stringify(f.kpiTexts)}`)
  }
}
console.log('reduced-motion：', JSON.stringify(report.reduced))
if (report.problems.length) {
  console.log('捕获到的问题：', report.problems)
} else {
  console.log('未捕获到页面错误。')
}
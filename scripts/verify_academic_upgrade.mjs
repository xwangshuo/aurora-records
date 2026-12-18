// 端到端验收脚本：校验“单账号入口 / 真全局搜索 / 公告 / 设置 / 操作日志 / 选课规则”真实浏览器行为
//
// 运行前提：
//   1. 后端已启动（http://localhost:5000）
//   2. 前端已启动（http://localhost:4000）
//   3. playwright-core 可用（同 capture_screenshots.mjs：PW_CORE_DIR / %TEMP%\pw-shot / frontend\node_modules）
//
// 用法：node scripts/verify_academic_upgrade.mjs [截图输出目录]
//   默认输出到 docs/screenshots/v8-academic-upgrade
import { createRequire } from 'node:module'
import path from 'node:path'
import os from 'node:os'
import fs from 'node:fs'
import { fileURLToPath } from 'node:url'

const __dirname = path.dirname(fileURLToPath(import.meta.url))
const ROOT = path.resolve(__dirname, '..')
const OUT = path.resolve(process.argv[2] ?? path.join(ROOT, 'docs', 'screenshots', 'v8-academic-upgrade'))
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
      // 尝试下一个候选位置
    }
  }
  throw new Error('找不到 playwright-core：请先 npm i playwright-core，并设置 PW_CORE_DIR')
}

function findChrome() {
  const list = [
    process.env.CHROME_PATH,
    'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
    'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
  ].filter(Boolean)
  const hit = list.find((p) => fs.existsSync(p))
  if (!hit) throw new Error('未找到本机 Chrome/Edge，可用环境变量 CHROME_PATH 指定')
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

async function apiCall(method, url, token, body) {
  const res = await fetch(`${API}${url}`, {
    method,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
    ...(body ? { body: JSON.stringify(body) } : {}),
  })
  const json = await res.json().catch(() => null)
  return { status: res.status, json }
}

const results = []
function check(name, ok, detail = '') {
  results.push({ name, ok: !!ok, detail })
  console.log(`${ok ? '[PASS]' : '[FAIL]'} ${name}${ok || !detail ? '' : ` —— ${detail}`}`)
}

async function settle(page, extra = 600) {
  await page.waitForLoadState('networkidle', { timeout: 8000 }).catch(() => {})
  await page
    .waitForFunction(
      () => {
        const masks = Array.from(document.querySelectorAll('.el-loading-mask'))
        return masks.every((m) => m.style.display === 'none' || !m.isConnected)
      },
      null,
      { timeout: 8000 },
    )
    .catch(() => {})
  await page.waitForTimeout(extra)
}

const { chromium } = loadPlaywright()
fs.mkdirSync(OUT, { recursive: true })
const browser = await chromium.launch({ executablePath: findChrome(), headless: true })
const problems = []

async function openRole(loginName, password, tag) {
  const user = await apiLogin(loginName, password)
  const ctx = await browser.newContext({ viewport: VIEWPORT, locale: 'zh-CN', deviceScaleFactor: 1 })
  await ctx.addInitScript(
    ({ tokenKey, userKey, token, userJson }) => {
      if (!location.origin.startsWith('http')) return
      localStorage.setItem(tokenKey, token)
      localStorage.setItem(userKey, userJson)
    },
    { tokenKey: TOKEN_KEY, userKey: USER_KEY, token: user.token, userJson: JSON.stringify(user) },
  )
  const page = await ctx.newPage()
  page.on('pageerror', (err) => problems.push(`[${tag}] pageerror: ${err.message}`))
  page.on('console', (msg) => {
    if (msg.type() === 'error') problems.push(`[${tag}] console.error: ${msg.text().slice(0, 220)}`)
  })
  page.on('response', (res) => {
    if (res.status() >= 400 && res.url().includes('/api/')) {
      problems.push(`[${tag}] HTTP ${res.status()} ${res.url()}`)
    }
  })
  return { ctx, page, token: user.token }
}

async function shot(page, name) {
  await page.screenshot({ path: path.join(OUT, name) })
}

async function singleAccountCheck(page, tag) {
  const info = await page.evaluate(() => ({
    chips: document.querySelectorAll('.user-chip').length,
    railUsers: document.querySelectorAll('.rail-user').length,
    railUserMenuItems: document.querySelectorAll('.rail-user__avatar, .rail-user__name').length,
  }))
  check(
    `${tag}：账号入口唯一（仅顶栏 user-chip，无侧栏 rail-user 重复入口）`,
    info.chips === 1 && info.railUsers === 0 && info.railUserMenuItems === 0,
    JSON.stringify(info),
  )
}

async function searchAndWait(page, keyword) {
  await page.keyboard.press('Control+K')
  const input = page.locator('.command-dialog input, .global-search input, [role="dialog"] input').first()
  await input.waitFor({ state: 'visible', timeout: 5000 })
  await input.fill(keyword)
  await page.waitForTimeout(900)
  return input
}

try {
  /* ===================== 管理员 ===================== */
  const admin = await openRole('admin', 'Admin@123', 'admin')
  const ap = admin.page

  await ap.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(ap, 900)
  await singleAccountCheck(ap, '管理员端')

  // 1. 真全局搜索：学生档案 → Enter 直达学生详情
  const searchInput = await searchAndWait(ap, '2026001')
  const searchText1 = await ap.locator('.command-dialog').innerText().catch(() => '').then((t) => t || ap.locator('body').innerText())
  await shot(ap, '01-管理员全局搜索-学生.png')
  check(
    '管理员全局搜索 2026001：返回真实「学生档案」分组结果（非页面快捷入口）',
    /学生档案/.test(searchText1) && /2026001/.test(searchText1),
    searchText1.slice(0, 160),
  )
  await ap.keyboard.press('Enter')
  await ap.waitForTimeout(1200)
  await settle(ap, 700)
  const urlAfterSearch = ap.url()
  const detailVisible = await ap.evaluate(() => {
    const overlays = Array.from(document.querySelectorAll('.el-drawer, .el-dialog'))
    return overlays.some((el) => el.offsetParent !== null && /2026001|学籍|学生详情/.test(el.textContent || ''))
  })
  check(
    '搜索结果回车直达学生档案并打开该学生详情',
    urlAfterSearch.includes('/basic/student') && urlAfterSearch.includes('sno=2026001') && detailVisible,
    `url=${urlAfterSearch} detail=${detailVisible}`,
  )
  await shot(ap, '02-搜索直达学生详情.png')
  await ap.keyboard.press('Escape').catch(() => {})
  await ap.waitForTimeout(400)

  // 2. 搜索公告 → 点击直达公告详情
  await ap.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(ap, 600)
  await searchAndWait(ap, '选课')
  const searchDialogText = await ap.locator('.command-dialog').innerText().catch(() => '')
  await shot(ap, '03-管理员全局搜索-公告.png')
  check(
    '管理员全局搜索「选课」：包含教务公告/课程等真实业务分组',
    /教务公告/.test(searchDialogText) && /(课程管理|选课安排)/.test(searchDialogText),
    searchDialogText.slice(0, 180),
  )
  // 点击公告分组里的第一条结果
  const annItem = ap.locator('.command-dialog [role="option"]').filter({ hasText: '选课' }).first()
  if (await annItem.count()) {
    await annItem.click()
  } else {
    await ap.keyboard.press('Enter')
  }
  await ap.waitForTimeout(1200)
  await settle(ap, 700)
  const noticeDetailOpen = await ap.evaluate(() => {
    const dialogs = Array.from(document.querySelectorAll('.el-dialog'))
    return dialogs.some((el) => el.offsetParent !== null && /选课|教务/.test(el.textContent || '') && el.textContent.length > 40)
  })
  check('搜索公告结果 → 公告中心自动打开详情', ap.url().includes('/notice') && noticeDetailOpen, `url=${ap.url()}`)
  await shot(ap, '04-搜索直达公告详情.png')
  await ap.keyboard.press('Escape').catch(() => {})
  await ap.waitForTimeout(400)

  // 3. 公告中心列表
  await ap.goto(`${WEB}/#/notice`, { waitUntil: 'load' })
  await settle(ap, 900)
  const noticeBody = await ap.locator('body').innerText()
  check(
    '公告中心展示已发布示例公告（置顶优先）',
    noticeBody.includes('关于 2026-2027 学年第一学期选课安排的通知') && noticeBody.includes('成绩录入与查询功能说明'),
    noticeBody.slice(0, 120),
  )
  await shot(ap, '05-公告中心.png')

  // 4. 公告管理
  await ap.goto(`${WEB}/#/system/announcement`, { waitUntil: 'load' })
  await settle(ap, 1000)
  const manageBody = await ap.locator('body').innerText()
  check(
    '公告管理页（管理员）渲染列表与操作',
    manageBody.includes('公告管理') && manageBody.includes('新建公告') && manageBody.includes('关于 2026-2027 学年第一学期选课安排的通知'),
    manageBody.slice(0, 120),
  )
  await shot(ap, '06-公告管理.png')

  // 5. 教务设置
  await ap.goto(`${WEB}/#/system/settings`, { waitUntil: 'load' })
  await settle(ap, 900)
  const settingsTerm = await ap.locator('input').first().inputValue().catch(() => '')
  const settingsBody = await ap.locator('body').innerText()
  check(
    '教务设置页加载当前学期与选课规则表单',
    settingsTerm.includes('2026-2027') && settingsBody.includes('选课') && settingsBody.includes('保存'),
    `term=${settingsTerm}`,
  )
  await shot(ap, '07-教务设置.png')

  // 6. 操作日志
  await ap.goto(`${WEB}/#/system/audit`, { waitUntil: 'load' })
  await settle(ap, 1000)
  const auditBody = await ap.locator('body').innerText()
  check(
    '操作日志页展示真实审计记录（登录/发布/设置等）',
    auditBody.includes('操作日志') && (auditBody.includes('用户登录') || auditBody.includes('发布公告') || auditBody.includes('保存教务设置')),
    auditBody.slice(0, 160),
  )
  await shot(ap, '08-操作日志.png')

  // 7. 课程管理容量列
  await ap.goto(`${WEB}/#/basic/course`, { waitUntil: 'load' })
  await settle(ap, 900)
  const courseBody = await ap.locator('body').innerText()
  check('课程管理展示容量（不限/上限）', courseBody.includes('容量') && courseBody.includes('不限'), courseBody.slice(0, 120))
  await shot(ap, '09-课程管理-容量.png')

  /* ===================== 学生 ===================== */
  const student = await openRole('2026001', '2026001@123', 'student')
  const sp = student.page

  await sp.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(sp, 900)
  await singleAccountCheck(sp, '学生端')

  await sp.goto(`${WEB}/#/training/selection`, { waitUntil: 'load' })
  await settle(sp, 1100)
  const selBody = await sp.locator('body').innerText()
  check(
    '选课中心展示选课规则横幅（窗口/学分上限/说明）',
    /选课/.test(selBody) && (selBody.includes('选课学分') || selBody.includes('学分上限') || selBody.includes('已选学分')) && (selBody.includes('未设置选课时间窗口') || selBody.includes('选课进行中') || selBody.includes('选课尚未开始') || selBody.includes('已截止')),
    selBody.slice(0, 200),
  )
  await shot(sp, '10-学生选课中心-规则与容量.png')

  await sp.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(sp, 700)
  await searchAndWait(sp, '数据')
  const stuSearchText = await sp.locator('.command-dialog').innerText().catch(() => '')
  await shot(sp, '11-学生全局搜索.png')
  check(
    '学生全局搜索仅返回自身可见数据（我的课程/公告）',
    (/我的课程/.test(stuSearchText) || /教务公告/.test(stuSearchText)) && !/学生档案/.test(stuSearchText) && !/系统账号/.test(stuSearchText),
    stuSearchText.slice(0, 180),
  )
  await sp.keyboard.press('Escape').catch(() => {})

  /* ===================== 教师 ===================== */
  const teacher = await openRole('1001', '1001@123', 'teacher')
  const tp = teacher.page
  await tp.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(tp, 900)
  await singleAccountCheck(tp, '教师端')
  // v9 权限加固后：教师只能搜索到本人任课课程（1001 任教 10000001 C语言程序设计 / 10000002 数据结构）
  await searchAndWait(tp, '数据结构')
  const teachSearchText = await tp.locator('.command-dialog').innerText().catch(() => '')
  await shot(tp, '12-教师全局搜索.png')
  check(
    '教师全局搜索返回本人课程的「我的课程（成绩录入）」分组',
    /我的课程（成绩录入）/.test(teachSearchText) && /数据结构/.test(teachSearchText),
    teachSearchText.slice(0, 160),
  )
  if (/课程/.test(teachSearchText)) {
    await tp.keyboard.press('Enter')
    await tp.waitForTimeout(1200)
    await settle(tp, 800)
    check('教师搜索本人课程 → 直达成绩录入并选中课程', tp.url().includes('/score/entry') && tp.url().includes('courseId=10000002'), `url=${tp.url()}`)
    await shot(tp, '13-教师搜索直达成绩录入.png')
  }
  // 负向：搜索其他教师的课程（数据库原理 10000003 由 1002 任教）不应命中课程分组
  await tp.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(tp, 600)
  await searchAndWait(tp, '数据库原理')
  const otherSearchText = await tp.locator('.command-dialog').innerText().catch(() => '')
  check(
    '教师 1001 搜索非本人课程「数据库原理」不返回课程分组',
    !/我的课程/.test(otherSearchText) && !/数据库原理/.test(otherSearchText),
    otherSearchText.slice(0, 120),
  )
  await tp.keyboard.press('Escape').catch(() => {})

  /* ===================== 公告实时推送（学生端在线） ===================== */
  await sp.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(sp, 1200)
  // 等待 SignalR WebSocket 完成握手再发布，避免连上之前的“空窗期”导致漏收
  await sp
    .waitForFunction(
      () => performance.getEntriesByType('resource').some((e) => e.name.includes('/hubs/notification/negotiate')),
      null,
      { timeout: 8000 },
    )
    .catch(() => {})
  await sp.waitForTimeout(1800)
  let pushTitle = `实时推送验证公告-${Date.now()}`
  let annId = null
  try {
    const created = await apiCall('POST', '/api/announcement', admin.token, {
      title: pushTitle,
      category: '教务通知',
      targetRole: null,
      content: '用于验证学生端在线时公告发布即时推送。',
      pinned: false,
      publishNow: true,
    })
    annId = created.json?.data ?? null
    let gotPush = false
    try {
      await sp.waitForSelector('.el-notification', { timeout: 8000 })
      const pushText = await sp.locator('.el-notification').first().innerText()
      gotPush = /公告|实时推送验证公告/.test(pushText) && /实时推送验证公告/.test(pushText)
    } catch {
      gotPush = false
    }
    check('管理员发布公告后，在线学生端实时收到公告通知（SignalR）', gotPush && annId != null, `annId=${annId}`)
    await shot(sp, '14-学生端实时公告通知.png')
  } finally {
    if (annId != null) await apiCall('DELETE', `/api/announcement/${annId}`, admin.token)
  }

  await admin.ctx.close()
  await student.ctx.close()
  await teacher.ctx.close()
} finally {
  await browser.close()
}

const failed = results.filter((r) => !r.ok)
console.log('--------------------------------------------------------------------')
console.log(`端到端验收：共 ${results.length} 项，通过 ${results.length - failed.length} 项，失败 ${failed.length} 项`)
if (problems.length) {
  console.log('页面问题（pageerror / console.error / 失败接口）：')
  for (const p of [...new Set(problems)]) console.log('  ! ' + p)
} else {
  console.log('未捕获到页面错误或失败的接口请求。')
}
console.log(`截图输出：${OUT}`)
process.exit(failed.length || problems.length ? 1 : 0)
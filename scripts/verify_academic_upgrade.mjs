// 端到端验收脚本：校验“单账号入口 / 顶栏无全局搜索 / 公告 / 设置 / 操作日志 / 学生本人视角 / 选课规则”真实浏览器行为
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

/** v10：顶栏全局搜索已移除——断言无搜索框、无搜索/命令弹窗、Ctrl+K 不再触发任何弹窗 */
async function checkNoGlobalSearch(page, tag) {
  const before = await page.evaluate(() => ({
    searchPill: document.querySelectorAll('.search-pill').length,
    commandDialog: document.querySelectorAll('.command-dialog, .global-search').length,
    topbarText: (document.querySelector('.topbar')?.textContent || '').replace(/\s+/g, ' ').trim(),
    topbarButtons: Array.from(document.querySelectorAll('.topbar button'))
      .map((b) => (b.textContent || '').replace(/\s+/g, ' ').trim())
      .filter(Boolean),
  }))
  await page.keyboard.press('Control+K')
  await page.waitForTimeout(450)
  const afterShortcut = await page.evaluate(() => ({
    commandDialog: document.querySelectorAll('.command-dialog, .global-search').length,
    visibleDialogs: Array.from(document.querySelectorAll('.el-dialog, .el-overlay')).filter(
      (el) => el.offsetParent !== null || getComputedStyle(el).display !== 'none',
    ).length,
    dialogInputs: document.querySelectorAll('.command-dialog input, .global-search input').length,
  }))
  const hasSearchCue = /搜索学生|搜索课程|Ctrl\s*K/i.test(before.topbarText)
  check(
    `${tag}：顶栏已无全局搜索框，Ctrl+K 不再弹出搜索/命令面板`,
    before.searchPill === 0 &&
      before.commandDialog === 0 &&
      afterShortcut.commandDialog === 0 &&
      afterShortcut.dialogInputs === 0 &&
      !hasSearchCue,
    JSON.stringify({ before, afterShortcut, hasSearchCue }),
  )
}

try {
  /* ===================== 管理员 ===================== */
  const admin = await openRole('admin', 'Admin@123', 'admin')
  const ap = admin.page

  await ap.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(ap, 900)
  await singleAccountCheck(ap, '管理员端')
  await checkNoGlobalSearch(ap, '管理员端')
  await shot(ap, '01-管理员工作台-无顶栏搜索.png')

  // 1. 公告中心列表：口径已同步（不再出现已下线的顶栏全局搜索 / 过时的即时通知承诺）
  await ap.goto(`${WEB}/#/notice`, { waitUntil: 'load' })
  await settle(ap, 900)
  const noticeBody = await ap.locator('body').innerText()
  check(
    '公告中心展示已发布示例公告（置顶优先），升级公告标题已不含全局搜索',
    noticeBody.includes('关于 2026-2027 学年第一学期选课安排的通知') &&
      noticeBody.includes('成绩录入与查询功能说明') &&
      noticeBody.includes('教务系统升级公告：教务设置、操作日志与角色权限上线') &&
      !noticeBody.includes('全局搜索'),
    noticeBody.slice(0, 200),
  )
  const annApi = await apiCall('GET', '/api/announcement/list?page=1&pageSize=20', admin.token)
  const annItems = annApi.json?.data?.items ?? []
  const ann2 = annItems.find((a) => a.title === '成绩录入与查询功能说明')
  const ann3 = annItems.find((a) => a.title === '教务系统升级公告：教务设置、操作日志与角色权限上线')
  check(
    '公告正文口径已更新：成绩通知改为审核发布后、升级公告去掉全局搜索描述',
    !!ann2 &&
      !!ann3 &&
      String(ann2.content || '').includes('经管理员审核通过（成绩发布）后') &&
      !String(ann2.content || '').includes('保存后系统会通过站内消息实时通知对应学生') &&
      String(ann3.content || '').includes('角色权限') &&
      !String(ann3.content || '').includes('全局搜索'),
    JSON.stringify({ ann2: String(ann2?.content ?? '').slice(0, 80), ann3: String(ann3?.content ?? '').slice(0, 80) }),
  )
  await shot(ap, '02-公告中心-口径已更新.png')

  // 2. 公告管理
  await ap.goto(`${WEB}/#/system/announcement`, { waitUntil: 'load' })
  await settle(ap, 1000)
  const manageBody = await ap.locator('body').innerText()
  check(
    '公告管理页（管理员）渲染列表与操作',
    manageBody.includes('公告管理') && manageBody.includes('新建公告') && manageBody.includes('关于 2026-2027 学年第一学期选课安排的通知'),
    manageBody.slice(0, 120),
  )
  await shot(ap, '03-公告管理.png')

  // 3. 教务设置
  await ap.goto(`${WEB}/#/system/settings`, { waitUntil: 'load' })
  await settle(ap, 900)
  const settingsTerm = await ap.locator('input').first().inputValue().catch(() => '')
  const settingsBody = await ap.locator('body').innerText()
  check(
    '教务设置页加载当前学期与选课规则表单',
    settingsTerm.includes('2026-2027') && settingsBody.includes('选课') && settingsBody.includes('保存'),
    `term=${settingsTerm}`,
  )
  await shot(ap, '04-教务设置.png')

  // 4. 操作日志
  await ap.goto(`${WEB}/#/system/audit`, { waitUntil: 'load' })
  await settle(ap, 1000)
  const auditBody = await ap.locator('body').innerText()
  check(
    '操作日志页展示真实审计记录（登录/发布/设置等）',
    auditBody.includes('操作日志') && (auditBody.includes('用户登录') || auditBody.includes('发布公告') || auditBody.includes('保存教务设置')),
    auditBody.slice(0, 160),
  )
  await shot(ap, '05-操作日志.png')

  // 5. 课程管理容量列
  await ap.goto(`${WEB}/#/basic/course`, { waitUntil: 'load' })
  await settle(ap, 900)
  const courseBody = await ap.locator('body').innerText()
  check('课程管理展示容量（不限/上限）', courseBody.includes('容量') && courseBody.includes('不限'), courseBody.slice(0, 120))
  await shot(ap, '06-课程管理-容量.png')

  // 6. 管理员查看学生画像（保留专业排名）
  await ap.goto(`${WEB}/#/basic/student`, { waitUntil: 'load' })
  await settle(ap, 1100)
  const stuRow = ap.locator('.el-table__row').filter({ hasText: '2026001' }).first()
  if (await stuRow.count()) {
    await stuRow.locator('button:has-text("画像"), button:has-text("档案"), a:has-text("画像")').first().click().catch(() => {})
    await ap.waitForTimeout(1200)
    await settle(ap, 500)
  }
  const adminProfileText = await ap.locator('.el-drawer:visible, .el-dialog:visible').first().innerText().catch(() => '')
  check(
    '管理员学生档案抽屉保留专业排名（含专业排名文案与排名数值）',
    /专业排名/.test(adminProfileText) && /(第?\s*\d+\s*名|#\s*\d+|\d+\s*\/\s*\d+)/.test(adminProfileText),
    adminProfileText.slice(0, 220),
  )
  await shot(ap, '07-管理员-学生画像-保留专业排名.png')
  await ap.keyboard.press('Escape').catch(() => {})
  await ap.waitForTimeout(400)

  /* ===================== 学生 ===================== */
  const student = await openRole('2026001', '2026001@123', 'student')
  const sp = student.page

  await sp.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(sp, 1000)
  await singleAccountCheck(sp, '学生端')
  await checkNoGlobalSearch(sp, '学生端')
  const sDash = (await sp.locator('body').innerText()).replace(/\s+/g, ' ')
  check(
    '学生工作台仅展示本人数据：不出现「专业排名」「共 30 人」，展示「已通过课程」与「平均分」',
    !sDash.includes('专业排名') &&
      !/共\s*30\s*人/.test(sDash) &&
      sDash.includes('已通过课程') &&
      sDash.includes('平均分'),
    sDash.slice(0, 260),
  )
  await shot(sp, '08-学生工作台-仅本人数据.png')

  await sp.goto(`${WEB}/#/score/transcript`, { waitUntil: 'load' })
  await settle(sp, 1100)
  const sTranscript = (await sp.locator('body').innerText()).replace(/\s+/g, ' ')
  check(
    '学生成绩单仅展示本人数据：不出现「专业排名」「共 30 人」「#24」，展示学业状态与本人平均分',
    !sTranscript.includes('专业排名') &&
      !/共\s*30\s*人/.test(sTranscript) &&
      !/#\s*24\b/.test(sTranscript) &&
      sTranscript.includes('学业状态') &&
      sTranscript.includes('本人平均分'),
    sTranscript.slice(0, 260),
  )
  await shot(sp, '09-学生成绩单-无排名.png')

  await sp.goto(`${WEB}/#/training/selection`, { waitUntil: 'load' })
  await settle(sp, 1100)
  const selBody = await sp.locator('body').innerText()
  check(
    '选课中心展示选课规则横幅（窗口/学分上限/说明）',
    /选课/.test(selBody) && (selBody.includes('选课学分') || selBody.includes('学分上限') || selBody.includes('已选学分')) && (selBody.includes('未设置选课时间窗口') || selBody.includes('选课进行中') || selBody.includes('选课尚未开始') || selBody.includes('已截止')),
    selBody.slice(0, 200),
  )
  await shot(sp, '10-学生选课中心-规则与容量.png')

  await sp.goto(`${WEB}/#/schedule`, { waitUntil: 'load' })
  await settle(sp, 1000)
  const sTimetable = (await sp.locator('body').innerText()).replace(/\s+/g, ' ')
  check(
    '学生课表正常渲染本人课程（含本人已选课程，不含他人成绩信息）',
    (sTimetable.includes('C语言程序设计') || sTimetable.includes('数据结构') || sTimetable.includes('数据库原理')) &&
      !sTimetable.includes('专业排名') &&
      !sTimetable.includes('成绩录入'),
    sTimetable.slice(0, 220),
  )
  await shot(sp, '11-学生课表.png')

  /* ===================== 教师 ===================== */
  const teacher = await openRole('1001', '1001@123', 'teacher')
  const tp = teacher.page
  await tp.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(tp, 900)
  await singleAccountCheck(tp, '教师端')
  await checkNoGlobalSearch(tp, '教师端')
  const tDash = (await tp.locator('body').innerText()).replace(/\s+/g, ' ')
  check(
    '教师工作台保持「我的教学班」本人视角',
    tDash.includes('我的教学班') && (tDash.includes('我的课程') || tDash.includes('修读学生')),
    tDash.slice(0, 220),
  )
  await shot(tp, '12-教师工作台-无顶栏搜索.png')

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
    await shot(sp, '13-学生端实时公告通知.png')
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
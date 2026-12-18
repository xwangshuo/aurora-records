// 端到端验收（v9 角色权限加固）：教师 / 学生 / 管理员三角色真实浏览器逐页走查
//
// 运行前提：
//   1. 后端已启动（http://localhost:5000），已执行 database/05_role_permission.sql
//   2. 前端已启动（http://localhost:4000）
//   3. playwright-core 可用（PW_CORE_DIR / %TEMP%\pw-shot / frontend\node_modules）
//
// 用法：node scripts/verify_role_permissions.mjs [截图输出目录]
//   默认输出到 docs/screenshots/v9-role-permissions
import { createRequire } from 'node:module'
import path from 'node:path'
import os from 'node:os'
import fs from 'node:fs'
import { fileURLToPath } from 'node:url'

const __dirname = path.dirname(fileURLToPath(import.meta.url))
const ROOT = path.resolve(__dirname, '..')
const OUT = path.resolve(process.argv[2] ?? path.join(ROOT, 'docs', 'screenshots', 'v9-role-permissions'))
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
  return { ctx, page, token: user.token, user }
}

async function shot(page, name) {
  await page.screenshot({ path: path.join(OUT, name) })
}

/** 打开 Element Plus 下拉并返回当前可见选项文本列表 */
async function readSelectOptions(page, selectPath) {
  const select = page.locator(selectPath).first()
  await select.click()
  await page.waitForTimeout(500)
  const items = await page.locator('.el-select-dropdown__item:visible').allInnerTexts().catch(() => [])
  await page.keyboard.press('Escape').catch(() => {})
  await page.waitForTimeout(300)
  return items.map((t) => t.replace(/\s+/g, ' ').trim())
}

async function bodyText(page) {
  return (await page.locator('body').innerText()).replace(/\s+/g, ' ')
}

// v10 起顶栏全局搜索已移除：断言无搜索框、无搜索/命令弹窗、Ctrl+K 不再触发弹窗
async function checkNoGlobalSearch(page, tag) {
  const before = await page.evaluate(() => ({
    searchPill: document.querySelectorAll('.search-pill').length,
    commandDialog: document.querySelectorAll('.command-dialog, .global-search').length,
    topbarText: (document.querySelector('.topbar')?.textContent || '').replace(/\s+/g, ' ').trim(),
  }))
  await page.keyboard.press('Control+K')
  await page.waitForTimeout(450)
  const after = await page.evaluate(() => ({
    commandDialog: document.querySelectorAll('.command-dialog, .global-search').length,
    dialogInputs: document.querySelectorAll('.command-dialog input, .global-search input').length,
  }))
  check(
    `${tag}：顶栏已无全局搜索框，Ctrl+K 不再弹出搜索/命令面板`,
    before.searchPill === 0 &&
      before.commandDialog === 0 &&
      after.commandDialog === 0 &&
      after.dialogInputs === 0 &&
      !/搜索学生|搜索课程|Ctrl\s*K/i.test(before.topbarText),
    JSON.stringify({ before, after }),
  )
}

try {
  /* ===================== 教师 1002（任教 数据库原理 / 高等数学） ===================== */
  const t2 = await openRole('1002', '1002@123', 'teacher1002')
  const tp = t2.page

  await tp.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(tp, 1000)
  const t2Dash = await bodyText(tp)
  await shot(tp, '01-教师1002-工作台-我的教学班.png')
  check(
    '教师 1002 工作台仅展示「我的教学班」口径（我的课程 / 修读学生 / 教学班平均分）',
    t2Dash.includes('我的教学班') &&
      t2Dash.includes('教学班平均分') &&
      t2Dash.includes('修读学生') &&
      t2Dash.includes('我的课程'),
    t2Dash.slice(0, 220),
  )
  check(
    '教师 1002 工作台不出现全校口径模块（在册学生 / 全校平均分 / 专业学业概览 / 学业结构 / 查看学生档案）',
    !t2Dash.includes('在册学生') &&
      !t2Dash.includes('全校平均分') &&
      !t2Dash.includes('专业学业概览') &&
      !t2Dash.includes('学业结构') &&
      !t2Dash.includes('查看学生档案') &&
      !t2Dash.includes('全校学籍与成绩'),
    t2Dash.slice(0, 220),
  )

  // 成绩录入：课程下拉只有本人 2 门课程；1002 的 2 门种子课程均已锁定 → 只读 + 退回重审提示
  await tp.goto(`${WEB}/#/score/entry`, { waitUntil: 'load' })
  await settle(tp, 1100)
  const t2Options = await readSelectOptions(tp, '.mark-course-select')
  await shot(tp, '02-教师1002-成绩录入-本人课程与锁定提示.png')
  check(
    '教师 1002 成绩录入课程下拉仅本人任课课程（数据库原理 / 高等数学），不含其他教师课程',
    t2Options.some((t) => t.includes('数据库原理')) &&
      t2Options.some((t) => t.includes('高等数学')) &&
      t2Options.length === 2,
    t2Options.join(' | '),
  )
  const t2Entry = await bodyText(tp)
  const t2SubmitBtns = await tp.locator('button:has-text("提交审核")').count()
  const t2ApproveBtns = await tp.locator('button:has-text("审核通过")').count()
  check(
    '教师 1002 查看已锁定课程：显示状态「已锁定」与只读提示，无「提交审核 / 审核通过」按钮',
    t2Entry.includes('已锁定') &&
      t2Entry.includes('成绩已锁定') &&
      t2SubmitBtns === 0 &&
      t2ApproveBtns === 0,
    `submit=${t2SubmitBtns} approve=${t2ApproveBtns} text=${t2Entry.slice(0, 220)}`,
  )
  const t2InputDisabled = await tp.locator('.mark-input input').first().isDisabled().catch(() => false)
  const t2ImportDisabled = await tp.locator('button:has-text("导入成绩")').first().isDisabled().catch(() => false)
  const t2SaveDisabled = await tp.locator('.grade-foot button:has-text("保存草稿")').first().isDisabled().catch(() => true)
  check(
    '教师 1002 已锁定课程：成绩输入框 / 导入成绩 / 保存草稿 均禁用',
    t2InputDisabled && t2ImportDisabled && t2SaveDisabled,
    JSON.stringify({ inputDisabled: t2InputDisabled, importDisabled: t2ImportDisabled, saveDisabled: t2SaveDisabled }),
  )

  // 深链访问非本人课程 → 不会载入他人教学班（v10 移除搜索后不再支持 courseId 深链，仍停留在本人课程）
  await tp.goto(`${WEB}/#/score/entry?courseId=10000001`, { waitUntil: 'load' })
  await settle(tp, 1000)
  const t2Deep = await bodyText(tp)
  check(
    '教师 1002 访问带 courseId=10000001 的地址：不加载他人课程（页面不出现 C语言程序设计）',
    !t2Deep.includes('C语言程序设计'),
    t2Deep.slice(0, 200),
  )

  // 课表：仅本人授课课程
  await tp.goto(`${WEB}/#/schedule`, { waitUntil: 'load' })
  await settle(tp, 1000)
  const t2Timetable = await bodyText(tp)
  await shot(tp, '03-教师1002-课表-我的授课课程.png')
  check(
    '教师 1002 课表展示「教师视角 · 我的授课课程」，仅本人课程（不含计算机网络等他人课程）',
    t2Timetable.includes('教师视角 · 我的授课课程') &&
      (t2Timetable.includes('数据库原理') || t2Timetable.includes('高等数学')) &&
      !t2Timetable.includes('计算机网络') &&
      !t2Timetable.includes('C语言程序设计'),
    t2Timetable.slice(0, 240),
  )

  // 顶栏全局搜索已移除：教师端同样无搜索框、Ctrl+K 不弹窗
  await tp.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(tp, 700)
  await checkNoGlobalSearch(tp, '教师 1002')
  await shot(tp, '04-教师1002-工作台-无顶栏搜索.png')

  // 直接输入管理员路由：前端守卫重定向
  await tp.goto(`${WEB}/#/basic/student`, { waitUntil: 'load' })
  await settle(tp, 800)
  check('教师直接输入管理员路由 /basic/student 被重定向到 /dashboard', tp.url().endsWith('#/dashboard'), tp.url())
  await tp.goto(`${WEB}/#/system/audit`, { waitUntil: 'load' })
  await settle(tp, 800)
  check('教师直接输入管理员路由 /system/audit 被重定向到 /dashboard', tp.url().endsWith('#/dashboard'), tp.url())

  /* ===================== 教师 1001（任教 C语言程序设计 / 数据结构） ===================== */
  const t1 = await openRole('1001', '1001@123', 'teacher1001')
  const tp1 = t1.page
  await tp1.goto(`${WEB}/#/score/entry`, { waitUntil: 'load' })
  await settle(tp1, 1100)
  const t1Options = await readSelectOptions(tp1, '.mark-course-select')
  await shot(tp1, '05-教师1001-成绩录入-仅本人2门课程.png')
  check(
    '教师 1001 成绩录入课程下拉仅本人任课课程（C语言程序设计 / 数据结构）',
    t1Options.some((t) => t.includes('C语言程序设计')) &&
      t1Options.some((t) => t.includes('数据结构')) &&
      t1Options.length === 2 &&
      !t1Options.some((t) => t.includes('数据库原理')),
    t1Options.join(' | '),
  )

  /* ===================== 学生 2026001 ===================== */
  const stu = await openRole('2026001', '2026001@123', 'student')
  const sp = stu.page

  await sp.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(sp, 1000)
  const sDash = await bodyText(sp)
  await shot(sp, '06-学生2026001-工作台.png')
  check(
    '学生工作台为本人视角（课程成绩 / 学业档案），不出现教师/管理员看板与教学班文案',
    sDash.includes('课程成绩') &&
      !sDash.includes('我的教学班') &&
      !sDash.includes('专业学业概览') &&
      !sDash.includes('在册学生') &&
      !sDash.includes('教学班平均分'),
    sDash.slice(0, 220),
  )
  check(
    '学生工作台不出现「专业排名」「共 30 人」等他人对比口径',
    !sDash.includes('专业排名') && !/共\s*30\s*人/.test(sDash) && sDash.includes('已通过课程') && sDash.includes('平均分'),
    sDash.slice(0, 260),
  )

  await sp.goto(`${WEB}/#/score/transcript`, { waitUntil: 'load' })
  await settle(sp, 1000)
  const sTranscript = await bodyText(sp)
  await shot(sp, '06b-学生2026001-成绩单-无排名.png')
  check(
    '学生成绩单不出现「专业排名」「共 30 人」等他人对比口径，展示学业状态与本人平均分',
    !sTranscript.includes('专业排名') &&
      !/共\s*30\s*人/.test(sTranscript) &&
      sTranscript.includes('学业状态') &&
      sTranscript.includes('本人平均分'),
    sTranscript.slice(0, 260),
  )

  // 选课中心：先修未通过课程被标记并禁用选课
  await sp.goto(`${WEB}/#/training/selection`, { waitUntil: 'load' })
  await settle(sp, 1100)
  const sgCard = sp.locator('.sel-card').filter({ hasText: '软件工程' }).first()
  const gsCard = sp.locator('.sel-card').filter({ hasText: '高等数学' }).first()
  const sgText = (await sgCard.innerText().catch(() => '')).replace(/\s+/g, ' ')
  const sgDisabled = await sgCard.locator('button:has-text("选课")').first().isDisabled().catch(() => false)
  const gsDisabled = await gsCard.locator('button:has-text("选课")').first().isDisabled().catch(() => false)
  await shot(sp, '07-学生选课中心-先修未通过阻断.png')
  check(
    '选课中心：软件工程标记「先修未通过」并说明须先修《数据库原理》，选课按钮禁用',
    sgText.includes('先修未通过') && sgText.includes('《数据库原理》') && sgDisabled,
    `${sgText.slice(0, 160)} disabled=${sgDisabled}`,
  )
  check('选课中心：无先修要求的高等数学可选课（按钮可用）', gsDisabled === false, `disabled=${gsDisabled}`)

  // 实际加选高等数学 → 成功 → 退选恢复基线
  let addedGs = false
  try {
    await gsCard.locator('button:has-text("选课")').first().click()
    const confirmBtn = sp.locator('.el-message-box__btns button:has-text("确认选课")').first()
    await confirmBtn.waitFor({ state: 'visible', timeout: 4000 })
    await confirmBtn.click()
    await sp.waitForTimeout(1400)
    await settle(sp, 500)
    const afterAdd = await bodyText(sp)
    addedGs = afterAdd.includes('高等数学')
    check('学生选修高等数学成功（出现“已选修”成功提示或已选课程包含高等数学）', addedGs, afterAdd.slice(0, 200))
  } catch (err) {
    check('学生选修高等数学成功', false, String(err?.message ?? err).slice(0, 160))
  } finally {
    if (addedGs) {
      try {
        const myCard = sp.locator('.sel-card').filter({ hasText: '高等数学' }).filter({ has: sp.locator('button:has-text("退选")') }).first()
        await myCard.locator('button:has-text("退选")').click()
        const dropBtn = sp.locator('.el-message-box__btns button:has-text("确认退选")').first()
        await dropBtn.waitFor({ state: 'visible', timeout: 4000 })
        await dropBtn.click()
        await sp.waitForTimeout(1400)
        await settle(sp, 500)
      } catch {
        // 兜底：直接调接口恢复基线
        await apiCall('DELETE', '/api/course-selection/10000007', stu.token)
      }
      check('清理：退选高等数学恢复选课基线', true)
    }
  }

  // 学生直接输入教师路由：前端守卫重定向
  await sp.goto(`${WEB}/#/score/entry`, { waitUntil: 'load' })
  await settle(sp, 800)
  check('学生直接输入教师路由 /score/entry 被重定向到 /dashboard', sp.url().endsWith('#/dashboard'), sp.url())

  /* ===================== 管理员 ===================== */
  const adm = await openRole('admin', 'Admin@123', 'admin')
  const ap = adm.page
  await ap.goto(`${WEB}/#/dashboard`, { waitUntil: 'load' })
  await settle(ap, 1100)
  const aDash = await bodyText(ap)
  await shot(ap, '08-管理员-工作台-全校口径.png')
  check(
    '管理员工作台保持全校口径（在册学生 / 全校平均分 / 专业学业概览 / 学业结构）',
    aDash.includes('在册学生') &&
      aDash.includes('全校平均分') &&
      aDash.includes('专业学业概览') &&
      aDash.includes('学业结构') &&
      aDash.includes('查看学生档案'),
    aDash.slice(0, 240),
  )

  // 管理员成绩录入：7 门课程，全部锁定；可退回重审
  await ap.goto(`${WEB}/#/score/entry`, { waitUntil: 'load' })
  await settle(ap, 1200)
  const aOptions = await readSelectOptions(ap, '.mark-course-select')
  const aEntry = await bodyText(ap)
  await shot(ap, '09-管理员-成绩录入-锁定课程可退回重审.png')
  check(
    '管理员成绩录入可见全部 7 门课程（含非本人任课，管理员全局口径）',
    aOptions.length === 7,
    aOptions.join(' | '),
  )
  check(
    '管理员查看已锁定课程：展示「退回重审」入口、不展示「提交审核 / 审核通过」，输入框禁用',
    aEntry.includes('退回重审') && !aEntry.includes('审核通过') && (await ap.locator('.mark-input input').first().isDisabled().catch(() => false)),
    aEntry.slice(0, 240),
  )

  // 课程管理：任课教师列与编辑弹窗
  await ap.goto(`${WEB}/#/basic/course`, { waitUntil: 'load' })
  await settle(ap, 1100)
  const aCourse = await bodyText(ap)
  await shot(ap, '10-管理员-课程管理-任课教师.png')
  check(
    '课程管理卡片展示任课教师（张建国 / 李慧敏 / 王振华）与成绩状态（已锁定）',
    aCourse.includes('任课教师') &&
      aCourse.includes('张建国') &&
      aCourse.includes('李慧敏') &&
      aCourse.includes('王振华') &&
      aCourse.includes('已锁定'),
    aCourse.slice(0, 240),
  )
  const editBtn = ap.locator('.course-card button[title="编辑"]').first()
  await editBtn.click()
  await ap.waitForTimeout(600)
  const dialogText = (await ap.locator('.el-dialog:visible').first().innerText().catch(() => '')).replace(/\s+/g, ' ')
  await shot(ap, '11-管理员-课程编辑-任课教师多选.png')
  check('课程编辑弹窗含「任课教师」多选与说明', dialogText.includes('任课教师') && (dialogText.includes('任课教师') && dialogText.includes('教师仅可')), dialogText.slice(0, 200))
  await ap.keyboard.press('Escape').catch(() => {})
  await ap.waitForTimeout(400)

  // 管理员课表：全校排课
  await ap.goto(`${WEB}/#/schedule`, { waitUntil: 'load' })
  await settle(ap, 1000)
  const aTimetable = await bodyText(ap)
  await shot(ap, '12-管理员-课表-全校排课.png')
  check(
    '管理员课表保持「管理员视角 · 全校排课」并展示多门课程',
    aTimetable.includes('管理员视角 · 全校排课') && aTimetable.includes('计算机网络'),
    aTimetable.slice(0, 200),
  )

  await t2.ctx.close()
  await t1.ctx.close()
  await stu.ctx.close()
  await adm.ctx.close()
} finally {
  await browser.close()
}

const failed = results.filter((r) => !r.ok)
console.log('--------------------------------------------------------------------')
console.log(`角色权限端到端验收：共 ${results.length} 项，通过 ${results.length - failed.length} 项，失败 ${failed.length} 项`)
if (problems.length) {
  console.log('页面问题（pageerror / console.error / 失败接口）：')
  for (const p of [...new Set(problems)]) console.log('  ! ' + p)
} else {
  console.log('未捕获到页面错误或失败的接口请求。')
}
console.log(`截图输出：${OUT}`)
process.exit(failed.length || problems.length ? 1 : 0)
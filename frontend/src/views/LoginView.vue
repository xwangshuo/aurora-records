<script setup lang="ts">
import { reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ArrowRight, Lock, User } from '@element-plus/icons-vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { useUserStore } from '../stores/user'

const route = useRoute()
const router = useRouter()
const userStore = useUserStore()

const formRef = ref<FormInstance>()
const loading = ref(false)

const form = reactive({
  loginName: '',
  password: '',
})

const rules: FormRules = {
  loginName: [{ required: true, message: '请输入登录账号', trigger: 'blur' }],
  password: [{ required: true, message: '请输入密码', trigger: 'blur' }],
}

const demoAccounts = [
  { role: '系统管理员', loginName: 'admin', password: 'Admin@123' },
  { role: '教师', loginName: '1001', password: '1001@123' },
  { role: '学生', loginName: '2026001', password: '2026001@123' },
]

const specimenRows = [
  { course: '高等数学（上）', credit: '5.0', score: '92', point: '4.2' },
  { course: '数据结构', credit: '4.0', score: '88', point: '3.8' },
  { course: '数据库系统原理', credit: '3.0', score: '94', point: '4.4' },
  { course: '大学英语（二）', credit: '3.0', score: '76', point: '2.6' },
]

function fillDemo(account: (typeof demoAccounts)[number]) {
  form.loginName = account.loginName
  form.password = account.password
  formRef.value?.clearValidate()
}

async function handleSubmit() {
  if (loading.value || !formRef.value) return
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) return

  loading.value = true
  try {
    await userStore.login(form.loginName.trim(), form.password)
    ElMessage.success(`欢迎回来，${userStore.displayName}`)
    const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : '/dashboard'
    await router.replace(redirect)
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <div class="login">
    <section class="login__story">
      <div class="story__grid" aria-hidden="true"></div>
      <div class="story__watermark" aria-hidden="true">学</div>

      <div class="story__top">
        <span class="story__seal">学籍</span>
        <span class="story__org">华北理工大学 · 信息管理与信息系统</span>
      </div>

      <div class="story__content">
        <p class="story__eyebrow">STUDENT RECORDS · 2026</p>
        <h1 class="story__title">让每一分，<br />都有据可查。</h1>
        <p class="story__desc">
          学籍、课程、培养计划、成绩与绩点——同一份档案里，记录一个学生完整的学业轨迹，
          也让每一次录入都有来源、有校验、有回响。
        </p>

        <div class="story__specimen reveal reveal-2">
          <div class="specimen__head">
            <div>
              <p class="specimen__kicker">TRANSCRIPT OF RECORD</p>
              <h2 class="specimen__title">学生成绩单</h2>
            </div>
            <span class="specimen__no">NO. 2026001</span>
          </div>

          <div class="specimen__meta">
            <span>示例档案</span>
            <span>计算机科学与技术</span>
            <span class="specimen__gpa">GPA 3.75</span>
          </div>

          <div class="specimen__table">
            <div class="specimen__tr specimen__tr--head">
              <span>课程</span><span>学分</span><span>成绩</span><span>绩点</span>
            </div>
            <div v-for="row in specimenRows" :key="row.course" class="specimen__tr">
              <span class="specimen__course">{{ row.course }}</span>
              <span class="num">{{ row.credit }}</span>
              <span class="num">{{ row.score }}</span>
              <span class="num">{{ row.point }}</span>
            </div>
          </div>

          <div class="specimen__foot">
            <span>教务系统 · 电子成绩单</span>
            <span class="specimen__stamp">教务处<br />专用章</span>
          </div>
        </div>
      </div>

      <div class="story__foot">
        <span>成绩录入 · 自动换算绩点</span>
        <span class="story__dot"></span>
        <span>角色权限分离</span>
        <span class="story__dot"></span>
        <span>实时通知</span>
      </div>
    </section>

    <section class="login__panel">
      <div class="panel__inner">
        <div class="panel__brand">
          <span class="panel__mark">学</span>
          <span>学生成绩管理系统</span>
        </div>

        <header class="panel__head">
          <p class="eyebrow-line">登录 · SIGN IN</p>
          <h2 class="panel__title">进入你的学籍档案</h2>
          <p class="panel__desc">使用学校下发的账号登录。学生使用学号，教师与管理员使用工号。</p>
        </header>

        <el-form
          ref="formRef"
          :model="form"
          :rules="rules"
          label-position="top"
          size="large"
          class="login-form"
          @submit.prevent="handleSubmit"
        >
          <el-form-item label="登录账号" prop="loginName">
            <el-input
              v-model="form.loginName"
              placeholder="学号 / 工号 / 管理员账号"
              :prefix-icon="User"
              autocomplete="username"
              clearable
            />
          </el-form-item>
          <el-form-item label="密码" prop="password">
            <el-input
              v-model="form.password"
              type="password"
              placeholder="请输入密码"
              :prefix-icon="Lock"
              show-password
              autocomplete="current-password"
            />
          </el-form-item>

          <el-button
            class="login-form__submit"
            type="primary"
            size="large"
            :loading="loading"
            native-type="submit"
          >
            登录系统
            <el-icon class="login-form__arrow"><ArrowRight /></el-icon>
          </el-button>
        </el-form>

        <div class="demo">
          <div class="demo__head">
            <span>演示账号</span>
            <span class="demo__hint">点击填入</span>
          </div>
          <div class="demo__list">
            <button
              v-for="account in demoAccounts"
              :key="account.loginName"
              type="button"
              class="demo__item"
              @click="fillDemo(account)"
            >
              <span class="demo__role">{{ account.role }}</span>
              <span class="demo__account">{{ account.loginName }}</span>
            </button>
          </div>
        </div>

        <footer class="panel__foot">
          <span>© 2026 学籍档案 · 课程设计</span>
          <span class="panel__version">v2.0</span>
        </footer>
      </div>
    </section>
  </div>
</template>

<style scoped>
.login {
  display: grid;
  grid-template-columns: minmax(0, 1.08fr) minmax(430px, 0.92fr);
  min-height: 100vh;
  background: transparent;
}

/* ============ 左侧叙事区（深靛渐变 + 极光光斑） ============ */
.login__story {
  position: relative;
  display: flex;
  flex-direction: column;
  padding: 34px 48px 30px;
  overflow: hidden;
  background:
    radial-gradient(90% 70% at 88% 8%, rgba(139, 124, 255, 0.35), transparent 58%),
    radial-gradient(70% 55% at 8% 96%, rgba(34, 184, 207, 0.22), transparent 60%),
    radial-gradient(45% 40% at 70% 80%, rgba(255, 128, 181, 0.14), transparent 62%),
    linear-gradient(152deg, #262c66 0%, #1b2150 46%, #12172f 100%);
  color: rgba(226, 230, 250, 0.78);
}

.story__grid {
  position: absolute;
  inset: 0;
  background-image: linear-gradient(rgba(226, 230, 250, 0.05) 1px, transparent 1px),
    linear-gradient(90deg, rgba(226, 230, 250, 0.036) 1px, transparent 1px);
  background-size: 100% 56px, 56px 100%;
  mask-image: linear-gradient(180deg, rgba(0, 0, 0, 0.9), transparent 88%);
  pointer-events: none;
}

.story__watermark {
  position: absolute;
  right: -36px;
  bottom: -120px;
  font-family: var(--font-serif);
  font-size: 420px;
  font-weight: 800;
  line-height: 1;
  color: rgba(226, 230, 250, 0.04);
  user-select: none;
  pointer-events: none;
}

.story__top {
  position: relative;
  display: flex;
  align-items: center;
  gap: 12px;
  font-size: 11px;
  letter-spacing: 0.16em;
  color: rgba(226, 230, 250, 0.5);
}

.story__seal {
  display: grid;
  place-items: center;
  width: 34px;
  height: 34px;
  border: 1px solid rgba(168, 157, 255, 0.55);
  border-radius: 10px;
  color: #b9b0ff;
  font-family: var(--font-serif);
  font-size: 12px;
  font-weight: 600;
  letter-spacing: 0.08em;
  background: rgba(139, 124, 255, 0.12);
}

.story__content {
  position: relative;
  flex: 1;
  display: flex;
  flex-direction: column;
  justify-content: center;
  max-width: 560px;
  padding: 44px 0 22px;
}

.story__eyebrow {
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 0.26em;
  color: #a89dff;
}

.story__title {
  margin-top: 16px;
  font-family: var(--font-serif);
  font-size: clamp(38px, 4.4vw, 58px);
  font-weight: 800;
  line-height: 1.16;
  letter-spacing: 0.01em;
  color: #f4f6ff;
}

.story__desc {
  margin-top: 18px;
  max-width: 46ch;
  font-size: 13.5px;
  line-height: 1.9;
  color: rgba(226, 230, 250, 0.64);
}

.story__specimen {
  position: relative;
  width: min(100%, 470px);
  margin-top: 34px;
  padding: 20px 22px 16px;
  background: rgba(255, 255, 255, 0.94);
  -webkit-backdrop-filter: blur(14px);
  backdrop-filter: blur(14px);
  color: var(--ink);
  border: 1px solid rgba(255, 255, 255, 0.7);
  border-radius: 18px;
  box-shadow: 0 34px 74px -40px rgba(10, 14, 34, 0.9), 0 1px 0 rgba(255, 255, 255, 0.6) inset;
  transform: rotate(-1.15deg);
}

.story__specimen::before {
  content: "";
  position: absolute;
  inset: 6px;
  border: 1px solid rgba(91, 91, 240, 0.12);
  border-radius: 13px;
  pointer-events: none;
}

.specimen__head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
  padding-bottom: 12px;
  border-bottom: 1px solid rgba(25, 31, 58, 0.16);
}

.specimen__kicker {
  font-size: 8.5px;
  letter-spacing: 0.2em;
  color: var(--ink-3);
}

.specimen__title {
  margin-top: 3px;
  font-family: var(--font-serif);
  font-size: 19px;
  font-weight: 700;
  letter-spacing: 0.14em;
  color: var(--ink);
}

.specimen__no {
  font-size: 9.5px;
  letter-spacing: 0.1em;
  color: var(--ink-3);
  font-variant-numeric: tabular-nums;
  white-space: nowrap;
}

.specimen__meta {
  display: flex;
  flex-wrap: wrap;
  gap: 6px 16px;
  padding: 10px 0 8px;
  font-size: 11px;
  color: var(--ink-3);
}

.specimen__gpa {
  margin-left: auto;
  color: var(--jade);
  font-weight: 600;
}

.specimen__table {
  border-top: 1px solid rgba(25, 31, 58, 0.1);
}

.specimen__tr {
  display: grid;
  grid-template-columns: minmax(0, 1fr) 52px 52px 48px;
  align-items: center;
  gap: 8px;
  padding: 7px 0;
  border-bottom: 1px solid rgba(25, 31, 58, 0.07);
  font-size: 11px;
  color: var(--ink-2);
  font-variant-numeric: tabular-nums;
}

.specimen__tr--head {
  font-size: 9px;
  letter-spacing: 0.12em;
  color: var(--ink-4);
  padding: 6px 0;
  border-bottom-color: rgba(25, 31, 58, 0.14);
}

.specimen__tr span:not(.specimen__course) {
  text-align: right;
}

.specimen__course {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.specimen__foot {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  padding-top: 12px;
  font-size: 9px;
  letter-spacing: 0.08em;
  color: var(--ink-4);
}

.specimen__stamp {
  display: grid;
  place-items: center;
  width: 62px;
  height: 62px;
  margin-top: -30px;
  border: 2px solid rgba(229, 72, 77, 0.6);
  border-radius: 50%;
  color: rgba(229, 72, 77, 0.75);
  font-family: var(--font-serif);
  font-size: 9px;
  line-height: 1.35;
  text-align: center;
  letter-spacing: 0.1em;
  transform: rotate(-9deg);
  background: rgba(255, 255, 255, 0.65);
}

.story__foot {
  position: relative;
  display: flex;
  align-items: center;
  gap: 12px;
  flex-wrap: wrap;
  font-size: 10.5px;
  letter-spacing: 0.1em;
  color: rgba(226, 230, 250, 0.4);
}

.story__dot {
  width: 3px;
  height: 3px;
  border-radius: 50%;
  background: rgba(226, 230, 250, 0.3);
}

/* ============ 右侧登录 ============ */
.login__panel {
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 40px 48px;
  background: transparent;
}

.panel__inner {
  width: 100%;
  max-width: 392px;
}

.panel__brand {
  display: flex;
  align-items: center;
  gap: 9px;
  font-size: 12px;
  letter-spacing: 0.06em;
  color: var(--ink-3);
}

.panel__mark {
  display: grid;
  place-items: center;
  width: 26px;
  height: 26px;
  border: 0;
  border-radius: 8px;
  font-family: var(--font-serif);
  font-size: 13px;
  font-weight: 700;
  color: #ffffff;
  background: var(--grad-primary);
  box-shadow: 0 5px 12px -5px rgba(91, 91, 240, 0.6);
}

.panel__head {
  display: block;
  margin: 44px 0 30px;
  padding: 0;
  border-bottom: 0;
}

.panel__title {
  margin-top: 10px;
  font-family: var(--font-serif);
  font-size: 31px;
  font-weight: 800;
  line-height: 1.24;
  color: var(--ink);
}

.panel__desc {
  margin-top: 10px;
  font-size: 12.5px;
  line-height: 1.8;
  color: var(--ink-3);
}

.login-form :deep(.el-form-item__label) {
  padding-bottom: 6px;
  font-size: 12px;
  letter-spacing: 0.02em;
  color: var(--ink-2);
}

.login-form :deep(.el-input__wrapper) {
  padding: 3px 12px;
  background: var(--surface);
}

.login-form__submit {
  width: 100%;
  margin-top: 8px;
  height: 44px;
  font-size: 14px;
  letter-spacing: 0.06em;
}

.login-form__arrow {
  margin-left: 6px;
  font-size: 13px;
}

.demo {
  margin-top: 30px;
  padding-top: 18px;
  border-top: 1px dashed var(--hairline);
}

.demo__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  font-size: 11px;
  letter-spacing: 0.08em;
  color: var(--ink-3);
}

.demo__hint {
  color: var(--ink-4);
  letter-spacing: 0;
}

.demo__list {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 8px;
  margin-top: 10px;
}

.demo__item {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 3px;
  padding: 9px 10px;
  border: 1px solid var(--hairline);
  border-radius: 12px;
  background: rgba(255, 255, 255, 0.8);
  text-align: left;
  cursor: pointer;
  transition: border-color 0.18s ease, background-color 0.18s ease, box-shadow 0.18s ease;
}

.demo__item:hover {
  border-color: var(--jade);
  background: var(--jade-soft);
  box-shadow: 0 8px 18px -12px rgba(91, 91, 240, 0.5);
}

.demo__role {
  font-size: 11px;
  color: var(--ink-3);
}

.demo__account {
  font-size: 12px;
  color: var(--ink);
  font-variant-numeric: tabular-nums;
}

.panel__foot {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-top: 38px;
  font-size: 10.5px;
  letter-spacing: 0.06em;
  color: var(--ink-4);
}

.panel__version {
  font-variant-numeric: tabular-nums;
}

@media (max-width: 1080px) {
  .login {
    grid-template-columns: minmax(0, 1fr) minmax(380px, 0.9fr);
  }

  .login__story {
    padding: 28px 32px;
  }

  .story__specimen {
    transform: none;
  }
}

@media (max-width: 860px) {
  .login {
    grid-template-columns: 1fr;
  }

  .login__story {
    display: none;
  }

  .login__panel {
    min-height: 100vh;
    padding: 32px 22px;
  }
}
</style>
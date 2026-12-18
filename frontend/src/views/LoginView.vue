<script setup lang="ts">
import { computed, onMounted, reactive, ref, type Component } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import {
  Avatar,
  DocumentChecked,
  Key,
  Lock,
  Notebook,
  Reading,
  Trophy,
  User,
  UserFilled,
} from '@element-plus/icons-vue'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { useUserStore } from '../stores/user'
import { useCountUp } from '../composables/useCountUp'

/** 记住我凭证在 localStorage 中的键名 */
const REMEMBER_KEY = 'student-score-remember'

type RoleKey = 'admin' | 'teacher' | 'student'

interface RoleOption {
  key: RoleKey
  label: string
  icon: Component
  loginName: string
  password: string
  placeholder: string
}

const roles: RoleOption[] = [
  {
    key: 'admin',
    label: '管理员',
    icon: Avatar,
    loginName: 'admin',
    password: 'Admin@123',
    placeholder: '请输入管理员账号',
  },
  {
    key: 'teacher',
    label: '教师',
    icon: Notebook,
    loginName: '1001',
    password: '1001@123',
    placeholder: '请输入工号',
  },
  {
    key: 'student',
    label: '学生',
    icon: UserFilled,
    loginName: '2026001',
    password: '2026001@123',
    placeholder: '请输入学号',
  },
]

const route = useRoute()
const router = useRouter()
const userStore = useUserStore()

const formRef = ref<FormInstance>()
const loading = ref(false)
const rememberMe = ref(false)
const roleKey = ref<RoleKey>('student')

/** 左侧 KPI 一次性数字滚动（终态即静态设计值，不随交互变化） */
const gpaText = useCountUp(() => 3.82, { decimals: 2, duration: 1100, delay: 340 })
const passText = useCountUp(() => 96.2, { decimals: 1, suffix: '%', duration: 1100, delay: 430 })

/** 左侧星点：位置 / 尺寸 / 闪烁周期与错峰延迟（纯装饰，aria-hidden） */
const stars = [
  { left: '12%', top: '22%', size: '1.5px', duration: '5.2s', delay: '0s' },
  { left: '38%', top: '12%', size: '1.5px', duration: '6.8s', delay: '1.2s' },
  { left: '66%', top: '26%', size: '2px', duration: '4.6s', delay: '0.6s' },
  { left: '84%', top: '48%', size: '1.5px', duration: '7.4s', delay: '2s' },
  { left: '26%', top: '56%', size: '1.5px', duration: '5.8s', delay: '0.9s' },
  { left: '54%', top: '72%', size: '2px', duration: '6.2s', delay: '1.6s' },
]

const form = reactive({
  loginName: '',
  password: '',
})

const rules: FormRules = {
  loginName: [{ required: true, message: '请输入登录账号', trigger: 'blur' }],
  password: [{ required: true, message: '请输入密码', trigger: 'blur' }],
}

const activeRole = computed<RoleOption>(() => roles.find((r) => r.key === roleKey.value) ?? roles[2])

/** 回填指定角色的演示账号 */
function fillDemo(role: RoleOption) {
  form.loginName = role.loginName
  form.password = role.password
  formRef.value?.clearValidate()
}

/** 切换角色：同步回填该角色演示账号，输入框占位语随之更新 */
function selectRole(role: RoleOption) {
  roleKey.value = role.key
  fillDemo(role)
}

function handleForgot() {
  ElMessage.info('演示环境暂未开通自助找回，请联系教务管理员重置密码。')
}

function handleSso() {
  ElMessage.info('统一身份认证为演示占位入口，请使用账号密码登录。')
}

onMounted(() => {
  const saved = localStorage.getItem(REMEMBER_KEY)
  if (!saved) return
  try {
    const parsed = JSON.parse(saved) as { loginName?: string; password?: string }
    if (parsed.loginName && parsed.password) {
      form.loginName = parsed.loginName
      form.password = parsed.password
      rememberMe.value = true
    }
  } catch {
    /* 缓存损坏时忽略 */
  }
})

async function handleSubmit() {
  if (loading.value || !formRef.value) return
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) return

  loading.value = true
  try {
    await userStore.login(form.loginName.trim(), form.password)
    if (rememberMe.value) {
      localStorage.setItem(
        REMEMBER_KEY,
        JSON.stringify({ loginName: form.loginName.trim(), password: form.password }),
      )
    } else {
      localStorage.removeItem(REMEMBER_KEY)
    }
    ElMessage.success(`欢迎回来，${userStore.displayName}`)
    const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : '/dashboard'
    await router.replace(redirect)
  } catch {
    // 错误提示由响应拦截器统一弹出
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <div class="login">
    <!-- ============ 左侧：深靛极光叙事区 ============ -->
    <section class="story">
      <div class="story__aurora" aria-hidden="true">
        <span class="story__blob story__blob--violet"></span>
        <span class="story__blob story__blob--cyan"></span>
      </div>
      <div class="story__stars" aria-hidden="true">
        <span
          v-for="(star, i) in stars"
          :key="i"
          class="story__star"
          :style="{
            left: star.left,
            top: star.top,
            width: star.size,
            height: star.size,
            animationDuration: star.duration,
            animationDelay: star.delay,
          }"
        />
      </div>

      <div class="story__top rise-in" style="--rise-delay: 60ms">
        <span class="story__seal">教</span>
        <span class="story__org">华北理工大学 · 信息管理与信息系统</span>
      </div>

      <div class="story__body">
        <h1 class="story__title">学生成绩管理系统</h1>
        <p class="story__eyebrow">STUDENT GRADE MANAGEMENT SYSTEM</p>
        <p class="story__slogan">数据赋能教育 · 成绩成就未来</p>

        <div class="story__cards">
          <div class="data-card reveal reveal-1">
            <div class="data-card__float data-card__float--1">
              <p class="data-card__label">平均绩点</p>
              <p class="data-card__value num">
                {{ gpaText }} <span class="data-card__trend">↑</span>
              </p>
              <svg class="data-card__spark spark spark--gpa" viewBox="0 0 160 52" fill="none" aria-hidden="true">
                <defs>
                  <linearGradient id="gpaFill" x1="0" y1="0" x2="0" y2="1">
                    <stop offset="0%" stop-color="#a79bff" stop-opacity="0.35" />
                    <stop offset="100%" stop-color="#a79bff" stop-opacity="0.02" />
                  </linearGradient>
                </defs>
                <path
                  class="spark__area"
                  d="M4,38 C24,26 38,40 56,32 C74,24 88,36 106,26 C124,16 138,26 156,12 L156,52 L4,52 Z"
                  fill="url(#gpaFill)"
                />
                <path
                  class="spark__line"
                  d="M4,38 C24,26 38,40 56,32 C74,24 88,36 106,26 C124,16 138,26 156,12"
                  stroke="rgba(255,255,255,0.85)"
                  stroke-width="2"
                  stroke-linecap="round"
                />
              </svg>
            </div>
          </div>

          <div class="data-card reveal reveal-2">
            <div class="data-card__float data-card__float--2">
              <p class="data-card__label">及格率</p>
              <p class="data-card__value num">
                {{ passText }} <span class="data-card__trend">↑</span>
              </p>
              <svg class="data-card__spark spark spark--pass" viewBox="0 0 160 52" fill="none" aria-hidden="true">
                <polyline
                  class="spark__line"
                  points="10,38 38,32 66,34 94,24 122,18 150,8"
                  stroke="#c9bcff"
                  stroke-width="2"
                  stroke-linecap="round"
                  stroke-linejoin="round"
                />
                <g class="spark__points" fill="#ffffff" stroke="#8b7cff" stroke-width="2">
                  <circle cx="10" cy="38" r="3" />
                  <circle cx="38" cy="32" r="3" />
                  <circle cx="66" cy="34" r="3" />
                  <circle cx="94" cy="24" r="3" />
                  <circle cx="122" cy="18" r="3" />
                  <circle cx="150" cy="8" r="3" />
                </g>
              </svg>
            </div>
          </div>

          <div class="data-card data-card--wide reveal reveal-3">
            <div class="data-card__float data-card__float--3">
              <div class="trend__head">
                <p class="data-card__label">成绩趋势</p>
                <p class="trend__range">1月 – 6月</p>
              </div>
              <svg class="trend__chart spark spark--trend" viewBox="0 0 320 126" fill="none" aria-hidden="true">
                <defs>
                  <linearGradient id="trendFill" x1="0" y1="0" x2="0" y2="1">
                    <stop offset="0%" stop-color="#8b7cff" stop-opacity="0.34" />
                    <stop offset="100%" stop-color="#8b7cff" stop-opacity="0.02" />
                  </linearGradient>
                </defs>
                <g stroke="rgba(255,255,255,0.14)" stroke-dasharray="4 5">
                  <line x1="34" y1="14" x2="300" y2="14" />
                  <line x1="34" y1="34" x2="300" y2="34" />
                  <line x1="34" y1="54" x2="300" y2="54" />
                  <line x1="34" y1="94" x2="300" y2="94" />
                </g>
                <g fill="rgba(232,235,255,0.55)" font-size="10">
                  <text x="8" y="18">100</text>
                  <text x="12" y="38">90</text>
                  <text x="12" y="58">80</text>
                  <text x="12" y="98">60</text>
                </g>
                <path
                  class="spark__area"
                  d="M34,74 L87,58 L140,66 L193,42 L246,30 L299,18 L299,94 L34,94 Z"
                  fill="url(#trendFill)"
                />
                <path
                  class="spark__line"
                  d="M34,74 L87,58 L140,66 L193,42 L246,30 L299,18"
                  stroke="#b9adff"
                  stroke-width="2.5"
                  stroke-linecap="round"
                  stroke-linejoin="round"
                />
                <g class="spark__points" fill="#ffffff" stroke="#6a5cf6" stroke-width="2.5">
                  <circle cx="34" cy="74" r="4" />
                  <circle cx="87" cy="58" r="4" />
                  <circle cx="140" cy="66" r="4" />
                  <circle cx="193" cy="42" r="4" />
                  <circle cx="246" cy="30" r="4" />
                  <circle cx="299" cy="18" r="4" />
                </g>
                <g fill="rgba(232,235,255,0.6)" font-size="10" text-anchor="middle">
                  <text x="34" y="116">1月</text>
                  <text x="87" y="116">2月</text>
                  <text x="140" y="116">3月</text>
                  <text x="193" y="116">4月</text>
                  <text x="246" y="116">5月</text>
                  <text x="299" y="116">6月</text>
                </g>
              </svg>
            </div>
          </div>
        </div>
      </div>

      <div class="story__foot rise-in" style="--rise-delay: 260ms">
        <span>EDUCATION · DATA · FUTURE</span>
        <span class="story__foot-slogan">让每一份努力都被看见</span>
      </div>
    </section>

    <!-- ============ 右侧：玻璃登录卡片 ============ -->
    <section class="auth">
      <div class="auth-card rise-in stagger" style="--rise-delay: 120ms">
        <div class="auth__badge">
          <el-icon><Reading /></el-icon>
        </div>
        <h2 class="auth__title">欢迎回来</h2>
        <p class="auth__sub">请使用学号或工号登录</p>

        <div class="role-switch" role="tablist" aria-label="登录角色切换">
          <button
            v-for="role in roles"
            :key="role.key"
            type="button"
            class="role-switch__item"
            :class="{ 'is-active': roleKey === role.key }"
            @click="selectRole(role)"
          >
            <el-icon><component :is="role.icon" /></el-icon>
            <span>{{ role.label }}</span>
          </button>
        </div>

        <el-form
          ref="formRef"
          :model="form"
          :rules="rules"
          label-position="top"
          size="large"
          class="login-form"
          @submit.prevent="handleSubmit"
        >
          <el-form-item prop="loginName">
            <el-input
              v-model="form.loginName"
              :placeholder="activeRole.placeholder"
              :prefix-icon="User"
              autocomplete="username"
              clearable
            />
          </el-form-item>
          <el-form-item prop="password">
            <el-input
              v-model="form.password"
              type="password"
              placeholder="请输入密码"
              :prefix-icon="Lock"
              show-password
              autocomplete="current-password"
            />
          </el-form-item>

          <div class="auth__row">
            <el-checkbox v-model="rememberMe">记住我</el-checkbox>
            <button type="button" class="auth__forgot" @click="handleForgot">忘记密码？</button>
          </div>

          <el-button class="auth__submit" type="primary" size="large" :loading="loading" native-type="submit">
            登 录
          </el-button>
        </el-form>

        <div class="auth__divider"><span>或使用以下方式登录</span></div>

        <el-button class="auth__sso" size="large" :icon="Key" @click="handleSso">
          统一身份认证登录
        </el-button>

        <div class="auth__demo">
          <span class="auth__demo-label">演示账号 · 点击填入</span>
          <div class="auth__demo-grid">
            <button
              v-for="role in roles"
              :key="role.key"
              type="button"
              class="auth__demo-chip"
              @click="selectRole(role)"
            >
              {{ role.label }} · {{ role.loginName }}
            </button>
          </div>
        </div>
      </div>

      <div class="trust">
        <div class="trust__item">
          <span class="trust__icon"><el-icon><Lock /></el-icon></span>
          <div>
            <p>安全稳定</p>
            <p>多重安全防护</p>
          </div>
        </div>
        <div class="trust__item">
          <span class="trust__icon trust__icon--violet"><el-icon><DocumentChecked /></el-icon></span>
          <div>
            <p>数据可靠</p>
            <p>专业数据保障</p>
          </div>
        </div>
        <div class="trust__item">
          <span class="trust__icon trust__icon--cyan"><el-icon><Trophy /></el-icon></span>
          <div>
            <p>高效便捷</p>
            <p>提升管理效率</p>
          </div>
        </div>
      </div>
    </section>
  </div>
</template>

<style scoped>
.login {
  height: 100vh;
  display: grid;
  grid-template-columns: 57fr 43fr;
  overflow: hidden;
  background: transparent;
}

/* ============ 左侧叙事区 ============ */
.story {
  position: relative;
  display: flex;
  flex-direction: column;
  padding: 32px 46px 24px;
  overflow: hidden;
  color: #e8ebff;
  background:
    radial-gradient(50% 40% at 82% 12%, rgba(139, 92, 246, 0.5), transparent 60%),
    radial-gradient(42% 36% at 70% 72%, rgba(88, 86, 214, 0.32), transparent 64%),
    radial-gradient(36% 30% at 10% 88%, rgba(34, 120, 207, 0.35), transparent 60%),
    linear-gradient(158deg, #262c68 0%, #1a2050 48%, #0f1329 100%);
}

.story__aurora {
  position: absolute;
  inset: 0;
  pointer-events: none;
  background:
    radial-gradient(42% 30% at 78% 30%, rgba(167, 139, 250, 0.28), transparent 70%),
    radial-gradient(36% 28% at 18% 78%, rgba(34, 184, 207, 0.22), transparent 70%);
}

/* 柔光团缓慢漂移呼吸：只动 transform / opacity，周期 24–28s */
.story__blob {
  position: absolute;
  border-radius: 50%;
  filter: blur(40px);
  will-change: transform, opacity;
}

.story__blob--violet {
  width: 46%;
  height: 56%;
  top: -8%;
  right: -6%;
  background: radial-gradient(circle, rgba(167, 139, 250, 0.34), transparent 70%);
  animation: blob-drift-violet 24s ease-in-out infinite;
}

.story__blob--cyan {
  width: 42%;
  height: 52%;
  bottom: -10%;
  left: -8%;
  background: radial-gradient(circle, rgba(34, 184, 207, 0.26), transparent 70%);
  animation: blob-drift-cyan 28s ease-in-out infinite;
}

@keyframes blob-drift-violet {
  0%,
  100% {
    transform: translate3d(0, 0, 0) scale(1);
    opacity: 0.9;
  }
  50% {
    transform: translate3d(-4%, 6%, 0) scale(1.08);
    opacity: 1;
  }
}

@keyframes blob-drift-cyan {
  0%,
  100% {
    transform: translate3d(0, 0, 0) scale(1);
    opacity: 0.85;
  }
  50% {
    transform: translate3d(5%, -5%, 0) scale(1.06);
    opacity: 1;
  }
}

.story__stars {
  position: absolute;
  inset: 0;
  pointer-events: none;
}

/* 星点缓慢闪烁：纯 opacity 变化，周期 4.6–7.4s，错峰延迟 */
.story__star {
  position: absolute;
  border-radius: 50%;
  background: #ffffff;
  opacity: 0.5;
  animation: star-twinkle ease-in-out infinite;
  will-change: opacity;
}

@keyframes star-twinkle {
  0%,
  100% {
    opacity: 0.25;
  }
  50% {
    opacity: 0.85;
  }
}

.story__top {
  position: relative;
  display: flex;
  align-items: center;
  gap: 12px;
  font-size: 11.5px;
  letter-spacing: 0.14em;
  color: rgba(232, 235, 255, 0.55);
}

.story__seal {
  display: grid;
  place-items: center;
  width: 34px;
  height: 34px;
  border: 1px solid rgba(168, 157, 255, 0.55);
  border-radius: 10px;
  color: #b9b0ff;
  font-size: 13px;
  font-weight: 600;
  background: rgba(139, 124, 255, 0.12);
}

.story__body {
  position: relative;
  flex: 1;
  display: flex;
  flex-direction: column;
  justify-content: center;
  padding: 22px 0 18px;
}

.story__title {
  margin: 0;
  font-family: var(--font-serif);
  font-size: 46px;
  font-weight: 800;
  line-height: 1.14;
  letter-spacing: 0.01em;
  color: #f6f7ff;
  text-wrap: balance;
}

.story__eyebrow {
  margin-top: 12px;
  font-size: 12px;
  font-weight: 600;
  letter-spacing: 0.28em;
  color: #a89dff;
}

.story__slogan {
  margin-top: 12px;
  font-size: 15px;
  letter-spacing: 0.08em;
  color: rgba(232, 235, 255, 0.72);
}

/* ============ 左侧数据玻璃卡 ============ */
.story__cards {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 18px;
  margin-top: 30px;
}

.data-card {
  position: relative;
  padding: 18px 20px 14px;
  overflow: hidden;
  border-radius: 20px;
  background: linear-gradient(150deg, rgba(255, 255, 255, 0.16), rgba(255, 255, 255, 0.06));
  border: 1px solid rgba(255, 255, 255, 0.22);
  -webkit-backdrop-filter: blur(14px);
  backdrop-filter: blur(14px);
  box-shadow:
    0 24px 48px -28px rgba(8, 10, 30, 0.8),
    inset 0 1px 0 rgba(255, 255, 255, 0.25);
}

.data-card--wide {
  grid-column: span 2;
  padding-bottom: 10px;
}

/* 卡片持续轻柔漂浮：幅度 6px，周期 8s，三张错峰（负延迟错开相位） */
.data-card__float {
  display: block;
  animation: card-float 8s ease-in-out infinite;
  will-change: transform;
}

.data-card__float--1 {
  animation-delay: -1.4s;
}

.data-card__float--2 {
  animation-delay: -3.3s;
}

.data-card__float--3 {
  animation-delay: -5.1s;
}

@keyframes card-float {
  0%,
  100% {
    transform: translate3d(0, 0, 0);
  }
  50% {
    transform: translate3d(0, -6px, 0);
  }
}

/* 迷你折线：面积先淡入，描边一次性绘制，数据点依次浮现 */
.spark__area {
  opacity: 0;
  animation: area-in 0.9s var(--ease-out) 0.35s forwards;
}

@keyframes area-in {
  to {
    opacity: 1;
  }
}

.spark__line {
  stroke-dasharray: 220;
  stroke-dashoffset: 220;
  animation: spark-draw 1.4s var(--ease-out) 0.45s forwards;
}

.spark--pass .spark__line {
  stroke-dasharray: 180;
  stroke-dashoffset: 180;
}

.spark--trend .spark__line {
  stroke-dasharray: 320;
  stroke-dashoffset: 320;
}

@keyframes spark-draw {
  to {
    stroke-dashoffset: 0;
  }
}

.spark__points circle {
  opacity: 0;
  animation: point-in 0.3s var(--ease-out) forwards;
}

.spark__points circle:nth-child(1) {
  animation-delay: 0.72s;
}

.spark__points circle:nth-child(2) {
  animation-delay: 0.8s;
}

.spark__points circle:nth-child(3) {
  animation-delay: 0.88s;
}

.spark__points circle:nth-child(4) {
  animation-delay: 0.96s;
}

.spark__points circle:nth-child(5) {
  animation-delay: 1.04s;
}

.spark__points circle:nth-child(6) {
  animation-delay: 1.12s;
}

@keyframes point-in {
  to {
    opacity: 1;
  }
}

.data-card__label {
  font-size: 12.5px;
  color: rgba(232, 235, 255, 0.7);
  letter-spacing: 0.04em;
}

.data-card__value {
  margin-top: 6px;
  font-family: var(--font-serif);
  font-size: 30px;
  font-weight: 800;
  line-height: 1.1;
  color: #ffffff;
  letter-spacing: -0.01em;
}

.data-card__trend {
  margin-left: 4px;
  font-size: 16px;
  color: #9be8c9;
}

.data-card__spark {
  display: block;
  width: 100%;
  height: 46px;
  margin-top: 6px;
}

.trend__head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
}

.trend__range {
  font-size: 11px;
  color: rgba(232, 235, 255, 0.5);
  letter-spacing: 0.06em;
}

.trend__chart {
  display: block;
  width: 100%;
  height: 108px;
  margin-top: 4px;
}

.story__foot {
  position: relative;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  font-size: 10.5px;
  letter-spacing: 0.18em;
  color: rgba(232, 235, 255, 0.45);
}

.story__foot-slogan {
  letter-spacing: 0.08em;
  color: rgba(232, 235, 255, 0.62);
}

/* ============ 右侧登录区 ============ */
.auth {
  position: relative;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 22px;
  padding: 36px 44px;
  background: rgba(255, 255, 255, 0.3);
  -webkit-backdrop-filter: blur(20px);
  backdrop-filter: blur(20px);
}

.auth-card {
  width: 100%;
  max-width: 400px;
  padding: 28px 30px 22px;
  border-radius: 28px;
  background: rgba(255, 255, 255, 0.94);
  border: 1px solid rgba(255, 255, 255, 0.9);
  box-shadow: var(--shadow-2), inset 0 1px 0 #ffffff;
}

.auth__badge {
  display: grid;
  place-items: center;
  width: 60px;
  height: 60px;
  margin: 0 auto 14px;
  border-radius: 50%;
  color: #ffffff;
  font-size: 28px;
  background: var(--grad-primary);
  box-shadow:
    0 14px 28px -12px rgba(91, 108, 245, 0.7),
    inset 0 1px 0 rgba(255, 255, 255, 0.35);
  animation: badge-breathe 5.5s ease-in-out infinite;
}

@keyframes badge-breathe {
  0%,
  100% {
    box-shadow:
      0 14px 28px -12px rgba(91, 108, 245, 0.7),
      inset 0 1px 0 rgba(255, 255, 255, 0.35);
    filter: brightness(1);
  }
  50% {
    box-shadow:
      0 16px 36px -10px rgba(91, 108, 245, 0.85),
      inset 0 1px 0 rgba(255, 255, 255, 0.35);
    filter: brightness(1.07);
  }
}

.auth__title {
  font-family: var(--font-serif);
  font-size: 23px;
  font-weight: 800;
  text-align: center;
  color: var(--ink);
}

.auth__sub {
  margin-top: 6px;
  font-size: 12.5px;
  text-align: center;
  color: var(--ink-3);
}

/* 角色分段切换 */
.role-switch {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 4px;
  padding: 5px;
  margin: 18px 0 4px;
  border-radius: 16px;
  background: #f1f2fb;
  border: 1px solid var(--hairline);
}

.role-switch__item {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  height: 38px;
  border: 0;
  border-radius: 12px;
  background: transparent;
  color: var(--ink-3);
  font-size: 13px;
  font-weight: 600;
  cursor: pointer;
  transition:
    background var(--dur-mid) var(--ease-soft),
    color var(--dur-mid) var(--ease-soft),
    box-shadow var(--dur-mid) var(--ease-soft),
    transform var(--dur-fast) var(--ease-out);
}

.role-switch__item:hover:not(.is-active) {
  background: rgba(91, 91, 240, 0.08);
}

.role-switch__item .el-icon {
  font-size: 15px;
}

.role-switch__item.is-active {
  background: var(--grad-primary);
  color: #ffffff;
  box-shadow: 0 8px 18px -8px rgba(91, 108, 245, 0.65);
  transform: scale(0.97);
}

/* 表单 */
.login-form :deep(.el-form-item) {
  margin-bottom: 14px;
}

.login-form :deep(.el-input__wrapper) {
  padding: 4px 12px;
  border-radius: 14px;
  background: rgba(247, 248, 253, 0.9);
  transition:
    box-shadow var(--dur-mid) var(--ease-out),
    background-color var(--dur-mid) var(--ease-out);
}

.login-form :deep(.el-input__wrapper.is-focus) {
  box-shadow:
    0 0 0 1px rgba(91, 108, 245, 0.55),
    0 12px 26px -16px rgba(91, 108, 245, 0.6);
}

.auth__row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin: 2px 0 16px;
}

.auth__forgot {
  border: 0;
  padding: 0;
  background: none;
  color: var(--jade);
  font-size: 12.5px;
  cursor: pointer;
}

.auth__forgot:hover {
  color: var(--jade-strong);
}

.auth__submit {
  width: 100%;
  height: 46px;
  font-size: 15px;
  letter-spacing: 0.16em;
  transition:
    transform var(--dur-mid) var(--ease-out),
    box-shadow var(--dur-mid) var(--ease-out);
}

.auth__submit:hover {
  transform: scale(1.02);
}

.auth__submit:active {
  transform: scale(0.98);
}

.auth__divider {
  display: flex;
  align-items: center;
  gap: 12px;
  margin: 18px 0 14px;
  font-size: 12px;
  color: var(--ink-4);
}

.auth__divider::before,
.auth__divider::after {
  content: "";
  flex: 1;
  height: 1px;
  background: var(--hairline);
}

.auth__sso {
  width: 100%;
  height: 44px;
  background: #ffffff;
  border-color: var(--hairline-strong);
  color: var(--ink-2);
}

.auth__sso:hover {
  background: var(--jade-soft);
}

/* 演示账号 */
.auth__demo {
  margin-top: 14px;
}

.auth__demo-label {
  display: block;
  margin-bottom: 8px;
  font-size: 11.5px;
  color: var(--ink-4);
}

.auth__demo-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 8px;
}

.auth__demo-chip {
  padding: 7px 6px;
  border: 1px solid var(--hairline);
  border-radius: 10px;
  background: #f7f8fd;
  font-size: 11px;
  white-space: nowrap;
  text-align: center;
  color: var(--ink-2);
  cursor: pointer;
  transition:
    border-color 0.18s ease,
    background-color 0.18s ease,
    transform var(--dur-fast) var(--ease-out);
}

.auth__demo-chip:hover {
  border-color: var(--jade);
  background: var(--jade-soft);
  color: var(--jade-strong);
  transform: translateY(-2px);
}

/* ============ 信任标识 ============ */
.trust {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 18px;
  width: 100%;
  max-width: 400px;
}

.trust__item {
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
}

.trust__icon {
  display: grid;
  place-items: center;
  width: 38px;
  height: 38px;
  flex-shrink: 0;
  border-radius: 12px;
  background: var(--jade-soft);
  color: var(--jade);
  font-size: 18px;
}

.trust__icon--violet {
  background: var(--brass-soft);
  color: var(--brass);
}

.trust__icon--cyan {
  background: rgba(34, 211, 238, 0.12);
  color: var(--cyan);
}

.trust__item p:first-child {
  font-size: 13px;
  font-weight: 600;
  color: var(--ink);
}

.trust__item p:last-child {
  font-size: 11px;
  color: var(--ink-4);
}

@media (max-width: 1080px) {
  .login {
    grid-template-columns: minmax(0, 1fr) minmax(360px, 0.9fr);
  }

  .story {
    padding: 26px 30px;
  }

  .story__title {
    font-size: 36px;
  }
}

@media (max-width: 860px) {
  .login {
    height: auto;
    min-height: 100vh;
    grid-template-columns: 1fr;
    overflow: visible;
  }

  .story {
    display: none;
  }

  .auth {
    min-height: 100vh;
    padding: 32px 22px;
  }
}
</style>

<script setup lang="ts">
import { useRouter } from 'vue-router'
import { ArrowLeft, Search } from '@element-plus/icons-vue'

const router = useRouter()
</script>

<template>
  <div class="nf">
    <div class="nf__blob nf__blob--violet" aria-hidden="true"></div>
    <div class="nf__blob nf__blob--cyan" aria-hidden="true"></div>

    <div class="nf__sheet rise-in">
      <div class="nf__code-wrap">
        <p class="nf__code num"><span class="grad-text gradient-flow">404</span></p>
        <el-icon class="nf__code-icon"><Search /></el-icon>
      </div>

      <p class="eyebrow-line">档案检索结果</p>
      <h1 class="nf__title">这份档案不存在</h1>
      <p class="nf__desc">
        你访问的页面可能已被移动、归档或从未建立。请检查地址，或回到工作台继续。
      </p>

      <div class="nf__actions">
        <el-button type="primary" :icon="ArrowLeft" @click="router.replace('/dashboard')">
          返回工作台
        </el-button>
        <el-button text @click="router.back()">回到上一页</el-button>
      </div>

      <div class="nf__rule">
        <span>STUDENT RECORDS</span>
        <span class="num">ERR · 404</span>
      </div>
    </div>
  </div>
</template>

<style scoped>
.nf {
  position: relative;
  min-height: 100vh;
  display: grid;
  place-items: center;
  overflow: hidden;
  padding: 40px 24px;
}

.nf__blob {
  position: absolute;
  border-radius: 50%;
  filter: blur(40px);
  pointer-events: none;
  will-change: transform, opacity;
}

.nf__blob--violet {
  width: 380px;
  height: 380px;
  top: -120px;
  right: -80px;
  background: radial-gradient(circle, rgba(139, 124, 255, 0.38), transparent 70%);
  animation: nf-drift-violet 24s ease-in-out infinite;
}

.nf__blob--cyan {
  width: 340px;
  height: 340px;
  bottom: -110px;
  left: -70px;
  background: radial-gradient(circle, rgba(34, 211, 238, 0.3), transparent 70%);
  animation: nf-drift-cyan 28s ease-in-out infinite;
}

@keyframes nf-drift-violet {
  0%,
  100% {
    transform: translate3d(0, 0, 0) scale(1);
    opacity: 0.9;
  }
  50% {
    transform: translate3d(-5%, 7%, 0) scale(1.08);
    opacity: 1;
  }
}

@keyframes nf-drift-cyan {
  0%,
  100% {
    transform: translate3d(0, 0, 0) scale(1);
    opacity: 0.85;
  }
  50% {
    transform: translate3d(6%, -6%, 0) scale(1.06);
    opacity: 1;
  }
}

.nf__sheet {
  position: relative;
  width: min(100%, 580px);
  padding: 44px 46px 24px;
  background: var(--glass-bg);
  -webkit-backdrop-filter: var(--glass-blur);
  backdrop-filter: var(--glass-blur);
  border: 1px solid var(--glass-border);
  border-radius: var(--radius-l);
  box-shadow: var(--shadow-2), inset 0 1px 0 rgba(255, 255, 255, 0.9);
}

.nf__code-wrap {
  display: flex;
  align-items: center;
  gap: 18px;
  margin-bottom: 18px;
}

.nf__code {
  font-family: var(--font-serif);
  font-size: 92px;
  line-height: 0.9;
  letter-spacing: -0.02em;
}

.nf__code-icon {
  font-size: 30px;
  color: var(--ink-4);
}

.nf__title {
  margin-top: 12px;
  font-family: var(--font-serif);
  font-size: 26px;
  font-weight: 700;
  color: var(--ink);
}

.nf__desc {
  margin-top: 10px;
  max-width: 42ch;
  font-size: 13px;
  line-height: 1.8;
  color: var(--ink-3);
}

.nf__actions {
  display: flex;
  align-items: center;
  gap: 10px;
  margin-top: 26px;
}

.nf__actions .el-button {
  transition:
    transform var(--dur-mid) var(--ease-out),
    box-shadow var(--dur-mid) var(--ease-out),
    color var(--dur-fast) ease;
}

.nf__actions .el-button:hover {
  transform: translateY(-1px);
}

.nf__rule {
  display: flex;
  justify-content: space-between;
  margin-top: 32px;
  padding-top: 12px;
  border-top: 1px solid var(--hairline);
  font-size: 9.5px;
  letter-spacing: 0.16em;
  color: var(--ink-4);
}

@media (max-width: 600px) {
  .nf__sheet {
    padding: 32px 24px 20px;
  }

  .nf__code {
    font-size: 64px;
  }
}
</style>

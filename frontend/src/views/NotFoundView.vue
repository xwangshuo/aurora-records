<script setup lang="ts">
import { useRouter } from 'vue-router'
import { ArrowLeft } from '@element-plus/icons-vue'

const router = useRouter()
</script>

<template>
  <div class="not-found">
    <div class="not-found__sheet">
      <p class="not-found__code num">404</p>
      <p class="eyebrow-line">档案检索结果</p>
      <h1 class="not-found__title">这份档案不存在</h1>
      <p class="not-found__desc">
        你访问的页面可能已被移动、归档或从未建立。请检查地址，或回到工作台继续。
      </p>
      <div class="not-found__actions">
        <el-button type="primary" :icon="ArrowLeft" @click="router.replace('/dashboard')">
          返回工作台
        </el-button>
        <el-button text @click="router.back()">回到上一页</el-button>
      </div>
      <div class="not-found__rule">
        <span>STUDENT RECORDS</span>
        <span class="num">ERR · 404</span>
      </div>
    </div>
  </div>
</template>

<style scoped>
.not-found {
  min-height: calc(100vh - 64px);
  display: grid;
  place-items: center;
  padding: 40px 24px;
}

.not-found__sheet {
  width: min(100%, 560px);
  padding: 46px 46px 26px;
  background: var(--surface);
  border: 1px solid var(--hairline);
  border-radius: var(--radius-l);
  box-shadow: var(--shadow-2);
  position: relative;
}

.not-found__sheet::before {
  content: "";
  position: absolute;
  inset: 8px;
  border: 1px solid rgba(91, 91, 240, 0.1);
  border-radius: 14px;
  pointer-events: none;
}

.not-found__code {
  font-family: var(--font-serif);
  font-size: 88px;
  line-height: 0.9;
  color: var(--ink);
  letter-spacing: -0.02em;
  margin-bottom: 22px;
}

.not-found__title {
  margin-top: 10px;
  font-family: var(--font-serif);
  font-size: 26px;
  font-weight: 600;
  color: var(--ink);
}

.not-found__desc {
  margin-top: 10px;
  max-width: 40ch;
  font-size: 13px;
  line-height: 1.8;
  color: var(--ink-3);
}

.not-found__actions {
  display: flex;
  gap: 10px;
  margin-top: 26px;
}

.not-found__rule {
  display: flex;
  justify-content: space-between;
  margin-top: 34px;
  padding-top: 12px;
  border-top: 1px solid var(--hairline);
  font-size: 9.5px;
  letter-spacing: 0.16em;
  color: var(--ink-4);
}

@media (max-width: 600px) {
  .not-found__sheet {
    padding: 32px 24px 20px;
  }

  .not-found__code {
    font-size: 64px;
  }
}
</style>
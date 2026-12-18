<script setup lang="ts">
// 教务设置（管理员）：维护当前学期、选课时间窗口与选课学分上限，保存后即时生效。
import { onMounted, ref } from 'vue'
import { ElMessage } from 'element-plus'
import { Clock, Memo, Refresh, Tickets, Warning } from '@element-plus/icons-vue'
import { settingsApi } from '@/api'
import type { SystemSettings } from '@/types'

const loading = ref(false)
const saveLoading = ref(false)
const loadError = ref(false)

const term = ref('')
const start = ref('')
const end = ref('')
const creditLimited = ref(false)
const maxCredits = ref<number>(30)
const updatedAt = ref<string | null>(null)

/** 归一化时间：容错毫秒后缀 / 空格分隔，统一截取 YYYY-MM-DDTHH:mm:ss */
function normalizeIso(value?: string | null): string | null {
  if (!value) return null
  const normalized = value.trim().replace(' ', 'T')
  const match = normalized.match(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}/)
  return match ? match[0] : null
}

/** 展示用时间：YYYY-MM-DD HH:mm:ss，空值显示 — */
function formatDateTime(value?: string | null): string {
  const iso = normalizeIso(value)
  return iso ? iso.replace('T', ' ') : '—'
}

async function loadSettings(): Promise<void> {
  loading.value = true
  loadError.value = false
  try {
    const data: SystemSettings = await settingsApi.get()
    term.value = data.term ?? ''
    start.value = normalizeIso(data.selectionWindowStart) ?? ''
    end.value = normalizeIso(data.selectionWindowEnd) ?? ''
    creditLimited.value = data.maxCredits !== null && data.maxCredits !== undefined
    maxCredits.value =
      data.maxCredits !== null && data.maxCredits !== undefined ? Number(data.maxCredits) : 30
    updatedAt.value = data.updatedAt ?? null
  } catch {
    // http 拦截器已弹错，这里仅保留错误态供重试
    loadError.value = true
  } finally {
    loading.value = false
  }
}

/** 开启学分限制时补一个默认值；关闭时提交 null，不改动输入框 */
function onCreditToggle(): void {
  if (creditLimited.value && !Number.isFinite(Number(maxCredits.value))) {
    maxCredits.value = 30
  }
}

async function handleSave(): Promise<void> {
  const trimmedTerm = term.value.trim()
  if (!trimmedTerm) {
    ElMessage.warning('请填写当前学期名称。')
    return
  }
  if (trimmedTerm.length > 50) {
    ElMessage.warning('当前学期名称不能超过 50 个字符。')
    return
  }

  const hasStart = Boolean(start.value)
  const hasEnd = Boolean(end.value)
  if (hasStart !== hasEnd) {
    ElMessage.warning('选课开始时间与结束时间需同时填写，或都留空表示不限制。')
    return
  }
  if (hasStart && hasEnd && end.value <= start.value) {
    ElMessage.warning('选课结束时间必须晚于开始时间。')
    return
  }

  if (creditLimited.value) {
    const credits = Number(maxCredits.value)
    if (!Number.isFinite(credits) || credits < 1 || credits > 60) {
      ElMessage.warning('选课学分上限需在 1~60 之间。')
      return
    }
  }

  saveLoading.value = true
  try {
    await settingsApi.update({
      term: trimmedTerm,
      selectionWindowStart: start.value || null,
      selectionWindowEnd: end.value || null,
      maxCredits: creditLimited.value ? Number(maxCredits.value) : null,
    })
    ElMessage.success('教务设置已保存')
    // 重新拉取，同步 updatedAt 与后端规范化后的结果
    await loadSettings()
  } catch {
    // http 拦截器已弹错，表单内容保留
  } finally {
    saveLoading.value = false
  }
}

/** 重置：丢弃未保存修改，重新从服务器加载 */
function handleReset(): void {
  loadSettings()
}

const rules = [
  {
    icon: Clock,
    tone: 'is-violet',
    title: '选课时间窗口',
    desc: '开始与结束时间需同时填写；留空表示不限制。窗口关闭时学生不能选课或退选，服务端会强制校验。',
  },
  {
    icon: Tickets,
    tone: 'is-mint',
    title: '学分上限',
    desc: '开启后，已选学分加上新课学分超过上限将被拒绝；关闭则对选课学分不做限制。',
  },
  {
    icon: Memo,
    tone: 'is-cyan',
    title: '课程容量',
    desc: '在「课程管理」为每门课设置容量，名额选满后其他学生不可再选该课程。',
  },
  {
    icon: Warning,
    tone: 'is-amber',
    title: '上课时间冲突',
    desc: '与已选课程在同一星期、节次重叠且周次相交时，系统会自动拦截本次选课。',
  },
]

onMounted(loadSettings)
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in">
      <div class="page-head__main">
        <span class="eyebrow-line">ACADEMIC SETTINGS</span>
        <h1 class="page-head__title">教务设置</h1>
        <p class="page-head__desc">维护当前学期与选课规则，保存后即时生效；学生端选课与退选均以这里的配置为准。</p>
      </div>
      <div class="page-head__actions">
        <el-button :icon="Refresh" :loading="loading" @click="loadSettings">刷新</el-button>
      </div>
    </header>

    <section class="panel rise-in" style="--rise-delay: 100ms">
      <div class="panel__head">
        <div class="panel__titles">
          <h2 class="panel__title">教务规则</h2>
          <p class="panel__sub">学期名称、选课时间窗口与学分上限；留空的时间项表示不限制</p>
        </div>
        <div class="panel__actions">
          <span class="text-soft updated-at">最后更新：{{ formatDateTime(updatedAt) }}</span>
        </div>
      </div>

      <div class="panel__body" v-loading="loading">
        <div v-if="loadError" class="empty-block">
          <span class="empty-block__icon"><el-icon><Warning /></el-icon></span>
          <p class="empty-block__title">教务设置加载失败</p>
          <p class="empty-block__desc">请检查网络后重试；若持续失败，请联系系统管理员。</p>
          <el-button text type="primary" :icon="Refresh" @click="loadSettings">重新加载</el-button>
        </div>

        <el-form v-else label-position="top" @submit.prevent="handleSave">
          <el-form-item label="当前学期">
            <el-input
              v-model="term"
              maxlength="50"
              show-word-limit
              placeholder="例如：2026-2027 学年第一学期"
            />
          </el-form-item>

          <el-row :gutter="14">
            <el-col :xs="24" :sm="12">
              <el-form-item label="选课开始时间">
                <el-date-picker
                  v-model="start"
                  type="datetime"
                  value-format="YYYY-MM-DDTHH:mm:ss"
                  clearable
                  placeholder="留空表示不限制"
                  class="full-width"
                />
              </el-form-item>
            </el-col>
            <el-col :xs="24" :sm="12">
              <el-form-item label="选课结束时间">
                <el-date-picker
                  v-model="end"
                  type="datetime"
                  value-format="YYYY-MM-DDTHH:mm:ss"
                  clearable
                  placeholder="留空表示不限制"
                  class="full-width"
                />
              </el-form-item>
            </el-col>
          </el-row>

          <el-form-item label="选课学分上限">
            <div class="credit-row">
              <el-switch
                v-model="creditLimited"
                active-text="限制学分上限"
                inactive-text="不限制"
                @change="onCreditToggle"
              />
              <el-input-number
                v-if="creditLimited"
                v-model="maxCredits"
                :min="1"
                :max="60"
                :step="1"
                step-strictly
                controls-position="right"
                class="credit-input"
              />
            </div>
          </el-form-item>

          <div class="form-actions">
            <el-button type="primary" :loading="saveLoading" @click="handleSave">保存设置</el-button>
            <el-button :disabled="loading" @click="handleReset">重置</el-button>
          </div>
        </el-form>
      </div>
    </section>

    <section class="rules-grid rise-in" style="--rise-delay: 160ms">
      <article v-for="rule in rules" :key="rule.title" class="rule-card hover-lift">
        <span class="rule-card__icon" :class="rule.tone">
          <el-icon :size="22"><component :is="rule.icon" /></el-icon>
        </span>
        <div class="rule-card__body">
          <div class="rule-card__title">{{ rule.title }}</div>
          <p class="rule-card__desc">{{ rule.desc }}</p>
        </div>
      </article>
    </section>
  </div>
</template>

<style scoped>
.updated-at {
  font-size: 12px;
}

.full-width {
  width: 100%;
}

.credit-row {
  display: flex;
  align-items: center;
  gap: 16px;
  flex-wrap: wrap;
}

.credit-input {
  width: 180px;
}

.form-actions {
  display: flex;
  align-items: center;
  gap: 12px;
  padding-top: 4px;
}

.rules-grid {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 16px;
  margin-top: 16px;
}

.rule-card {
  display: flex;
  gap: 14px;
  padding: 18px 18px 16px;
  background: var(--glass-bg);
  -webkit-backdrop-filter: var(--glass-blur);
  backdrop-filter: var(--glass-blur);
  border: 1px solid var(--glass-border);
  border-radius: var(--radius-l);
  box-shadow: var(--shadow-1), inset 0 1px 0 rgba(255, 255, 255, 0.9);
}

.rule-card__icon {
  display: grid;
  place-items: center;
  width: 46px;
  height: 46px;
  flex-shrink: 0;
  border-radius: 14px;
  color: #ffffff;
  background: var(--grad-violet);
  box-shadow: 0 10px 18px -8px rgba(139, 92, 246, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.rule-card__icon.is-violet {
  background: var(--grad-violet);
}

.rule-card__icon.is-cyan {
  background: var(--grad-cyan);
  box-shadow: 0 10px 18px -8px rgba(59, 130, 246, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.rule-card__icon.is-mint {
  background: var(--grad-mint);
  box-shadow: 0 10px 18px -8px rgba(16, 185, 129, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.rule-card__icon.is-amber {
  background: var(--grad-amber);
  box-shadow: 0 10px 18px -8px rgba(251, 146, 60, 0.7), inset 0 1px 0 rgba(255, 255, 255, 0.35);
}

.rule-card__body {
  min-width: 0;
}

.rule-card__title {
  font-family: var(--font-serif);
  font-size: 15px;
  font-weight: 700;
  color: var(--ink);
}

.rule-card__desc {
  margin-top: 6px;
  font-size: 12.5px;
  line-height: 1.7;
  color: var(--ink-3);
}

@media (max-width: 1180px) {
  .rules-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}

@media (max-width: 760px) {
  .rules-grid {
    grid-template-columns: 1fr;
  }

  .credit-input {
    width: 100%;
  }
}
</style>

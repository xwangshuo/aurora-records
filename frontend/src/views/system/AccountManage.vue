<script setup lang="ts">
// 账号管理共用面板：管理员 / 教师两种角色，除名词与校验规则外行为一致。
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { ElMessage, ElMessageBox, type FormInstance, type FormRules } from 'element-plus'
import { CircleCheck, Clock, Plus, Refresh, Search, User } from '@element-plus/icons-vue'
import { userApi } from '@/api'
import { useCountUp } from '@/composables/useCountUp'
import type { UserItem } from '@/types'

const props = defineProps<{ role: 'admin' | 'teacher' }>()

const isAdmin = computed(() => props.role === 'admin')
const noun = computed(() => (isAdmin.value ? '管理员' : '教师'))
const eyebrow = computed(() => (isAdmin.value ? '系统设置 · 管理员账号' : '系统设置 · 教师账号'))
const loginLabel = computed(() => (isAdmin.value ? '登录名' : '工号'))
const loginPlaceholder = computed(() => (isAdmin.value ? '请输入登录名' : '请输入 4 位工号'))
const defaultPasswordHint = computed(() =>
  isAdmin.value ? '留空默认使用「登录名@123」' : '留空默认使用「工号@123」',
)
const pageDesc = computed(() =>
  isAdmin.value
    ? '维护可登录后台的管理员账号：新增、停用、重置密码或删除。账号与角色绑定，删除前请确认无在办事项。'
    : '维护授课教师账号：工号为 4 位数字，初始密码默认「工号@123」。教师可录入所授课程成绩。',
)

const loading = ref(false)
const list = ref<UserItem[]>([])
const keyword = ref('')

/** 全局搜索深链：路由 query.keyword 过滤登录名 / 姓名 */
const route = useRoute()

/** 安全读取路由 query：兼容 string | string[] | 空值 */
function extractQuery(source: unknown): string {
  if (Array.isArray(source)) return typeof source[0] === 'string' ? source[0] : ''
  return typeof source === 'string' ? source : ''
}

const dialogVisible = ref(false)
const dialogMode = ref<'create' | 'edit'>('create')
const formRef = ref<FormInstance>()
const submitting = ref(false)

const form = reactive({
  userId: 0,
  loginName: '',
  name: '',
  password: '',
  isAvailable: true,
})

const rules = computed<FormRules>(() => ({
  loginName: isAdmin.value
    ? [{ required: true, message: '请输入登录名', trigger: 'blur' }]
    : [
        { required: true, message: '请输入工号', trigger: 'blur' },
        { pattern: /^\d{4}$/, message: '工号为 4 位数字', trigger: 'blur' },
      ],
  name: [{ required: true, message: '请输入姓名', trigger: 'blur' }],
}))

const filtered = computed(() => {
  const key = keyword.value.trim().toLowerCase()
  if (!key) return list.value
  return list.value.filter(
    (item) =>
      item.loginName.toLowerCase().includes(key) || item.name.toLowerCase().includes(key),
  )
})

const activeCount = computed(() => list.value.filter((item) => item.isAvailable).length)
const disabledCount = computed(() => list.value.filter((item) => !item.isAvailable).length)

/* 极光动效 · KPI 数字滚动计数（单位保留在相邻 span） */
const totalText = useCountUp(() => list.value.length, { decimals: 0, delay: 120, duration: 1100 })
const activeText = useCountUp(() => activeCount.value, { decimals: 0, delay: 180, duration: 1100 })
const disabledText = useCountUp(() => disabledCount.value, { decimals: 0, delay: 240, duration: 1100 })

/** 头像渐变按姓名散列取色，保证同一人颜色稳定 */
const AVATAR_TONES = ['avatar--violet', 'avatar--cyan', 'avatar--mint', 'avatar--pink', 'avatar--amber']

function avatarTone(name: string): string {
  let hash = 0
  for (const ch of name) hash = (hash * 31 + ch.charCodeAt(0)) >>> 0
  return AVATAR_TONES[hash % AVATAR_TONES.length]
}

async function loadData(): Promise<void> {
  loading.value = true
  try {
    list.value = isAdmin.value ? await userApi.admins() : await userApi.teachers()
  } finally {
    loading.value = false
  }
}

function openCreate(): void {
  dialogMode.value = 'create'
  Object.assign(form, { userId: 0, loginName: '', name: '', password: '', isAvailable: true })
  dialogVisible.value = true
}

function openEdit(row: UserItem): void {
  dialogMode.value = 'edit'
  Object.assign(form, {
    userId: row.userId,
    loginName: row.loginName,
    name: row.name,
    password: '',
    isAvailable: row.isAvailable,
  })
  dialogVisible.value = true
}

async function handleSubmit(): Promise<void> {
  if (!formRef.value) return
  const valid = await formRef.value.validate().catch(() => false)
  if (!valid) return

  submitting.value = true
  try {
    if (dialogMode.value === 'create') {
      const payload = {
        loginName: form.loginName,
        name: form.name,
        password: form.password || undefined,
        isAvailable: form.isAvailable,
      }
      if (isAdmin.value) await userApi.createAdmin(payload)
      else await userApi.createTeacher(payload)
      ElMessage.success(`新增${noun.value}成功`)
    } else {
      const payload = {
        userId: form.userId,
        loginName: form.loginName,
        name: form.name,
        isAvailable: form.isAvailable,
      }
      if (isAdmin.value) await userApi.updateAdmin(payload)
      else await userApi.updateTeacher(payload)
      ElMessage.success(`修改${noun.value}成功`)
    }
    dialogVisible.value = false
    await loadData()
  } finally {
    submitting.value = false
  }
}

/** 启用 / 停用账号 */
async function handleToggle(row: UserItem): Promise<void> {
  const action = row.isAvailable ? '停用' : '启用'
  const confirmed = await ElMessageBox.confirm(
    `确定要${action}${noun.value}「${row.name}」的账号吗？`,
    '操作确认',
    { type: 'warning' },
  ).catch(() => false)
  if (!confirmed) return
  await userApi.toggle(row.userId)
  ElMessage.success(`${action}成功`)
  await loadData()
}

/** 删除账号 */
async function handleDelete(row: UserItem): Promise<void> {
  const confirmed = await ElMessageBox.confirm(
    `确定要删除${noun.value}「${row.name}」的账号吗？删除后不可恢复。`,
    '删除确认',
    {
      type: 'warning',
      confirmButtonText: '确定删除',
      cancelButtonText: '取消',
    },
  ).catch(() => false)
  if (!confirmed) return
  await userApi.remove(row.userId)
  ElMessage.success('删除成功')
  await loadData()
}

/** 重置密码 */
async function handleResetPassword(row: UserItem): Promise<void> {
  const result = await ElMessageBox.prompt(
    `为${noun.value}「${row.name}」重置登录密码，留空则重置为「${row.loginName}@123」。`,
    '重置密码',
    {
      confirmButtonText: '确定重置',
      cancelButtonText: '取消',
      inputPlaceholder: '新密码（可留空）',
    },
  ).catch(() => null)
  if (!result) return
  await userApi.resetPassword(row.userId, result.value || undefined)
  ElMessage.success('密码重置成功')
}

watch(() => route.query.keyword, (value) => {
  keyword.value = extractQuery(value)
})

onMounted(() => {
  keyword.value = extractQuery(route.query.keyword)
  loadData()
})
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in" style="--rise-delay: 40ms">
      <div class="page-head__main">
        <span class="eyebrow-line">{{ eyebrow }}</span>
        <h1 class="page-head__title">{{ noun }}账号</h1>
        <p class="page-head__desc">{{ pageDesc }}</p>
      </div>
      <div class="page-head__actions">
        <el-button :icon="Refresh" :loading="loading" @click="loadData">刷新</el-button>
        <el-button type="primary" :icon="Plus" @click="openCreate">新增{{ noun }}</el-button>
      </div>
    </header>

    <section class="metric-strip rise-in stagger" style="--cols: 3">
      <div class="metric metric--rich hover-lift">
        <span class="metric__icon is-violet"><el-icon><User /></el-icon></span>
        <div class="metric__body">
          <div class="metric__label">账号总数</div>
          <div class="metric__value num">{{ totalText }}<span class="metric__unit">个</span></div>
          <div class="metric__note">仅统计{{ noun }}角色</div>
        </div>
      </div>
      <div class="metric metric--rich hover-lift">
        <span class="metric__icon is-mint"><el-icon><CircleCheck /></el-icon></span>
        <div class="metric__body">
          <div class="metric__label">正常账号</div>
          <div class="metric__value num">{{ activeText }}<span class="metric__unit">个</span></div>
          <div class="metric__note">可正常登录</div>
        </div>
      </div>
      <div class="metric metric--rich hover-lift">
        <span class="metric__icon is-amber"><el-icon><Clock /></el-icon></span>
        <div class="metric__body">
          <div class="metric__label">已停用</div>
          <div class="metric__value num">{{ disabledText }}<span class="metric__unit">个</span></div>
          <div class="metric__note">登录时会被拒绝</div>
        </div>
      </div>
    </section>

    <div class="filter-bar rise-in" style="--rise-delay: 110ms">
      <el-input
        v-model="keyword"
        placeholder="搜索姓名 / 登录名"
        clearable
        :prefix-icon="Search"
        style="max-width: 260px"
      />
      <span class="filter-spacer" />
      <span class="text-soft" style="font-size: 12px">
        共 {{ filtered.length }} 个{{ noun }}账号
      </span>
    </div>

    <section class="panel panel--flush rise-in" style="--rise-delay: 160ms">
      <div class="panel__head">
        <div class="panel__titles">
          <h2 class="panel__title">{{ noun }}列表</h2>
          <p class="panel__sub">停用只影响登录，不会删除历史数据</p>
        </div>
      </div>

      <el-table v-loading="loading" :data="filtered" class="account-table">
        <el-table-column type="index" label="序号" width="72" align="center" />
        <el-table-column prop="loginName" :label="loginLabel" width="160">
          <template #default="{ row }">
            <span class="num">{{ row.loginName }}</span>
          </template>
        </el-table-column>
        <el-table-column prop="name" label="姓名" min-width="180">
          <template #default="{ row }">
            <div class="user-cell">
              <span class="avatar" :class="avatarTone(row.name)" aria-hidden="true">
                {{ row.name.slice(0, 1) }}
              </span>
              <span class="user-cell__name">{{ row.name }}</span>
            </div>
          </template>
        </el-table-column>
        <el-table-column label="角色" width="120" align="center">
          <template #default="{ row }">
            <span class="pill" :class="isAdmin ? 'pill--warn' : 'pill--success'">
              {{ row.roleName }}
            </span>
          </template>
        </el-table-column>
        <el-table-column label="账号状态" width="120" align="center">
          <template #default="{ row }">
            <span class="pill" :class="row.isAvailable ? 'pill--success' : 'pill--neutral'">
              {{ row.isAvailable ? '正常' : '已停用' }}
            </span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="260" align="right" header-align="right" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" @click="openEdit(row)">编辑</el-button>
            <el-button link type="primary" @click="handleResetPassword(row)">重置密码</el-button>
            <el-button link :type="row.isAvailable ? 'info' : 'success'" @click="handleToggle(row)">
              {{ row.isAvailable ? '停用' : '启用' }}
            </el-button>
            <el-button link type="danger" @click="handleDelete(row)">删除</el-button>
          </template>
        </el-table-column>
        <template #empty>
          <div class="empty-block">
            <p class="empty-block__title">暂无{{ noun }}账号</p>
            <p class="empty-block__desc">点击右上角「新增{{ noun }}」创建第一个账号。</p>
          </div>
        </template>
      </el-table>
    </section>

    <el-dialog
      v-model="dialogVisible"
      :title="dialogMode === 'create' ? `新增${noun}` : `编辑${noun}`"
      width="480px"
      destroy-on-close
    >
      <p class="dialog-lead">
        {{ dialogMode === 'create' ? '创建后即可使用初始密码登录。' : '登录名创建后可修改，但建议保持稳定。' }}
      </p>
      <el-form ref="formRef" :model="form" :rules="rules" label-position="top">
        <el-form-item :label="loginLabel" prop="loginName">
          <el-input v-model="form.loginName" :placeholder="loginPlaceholder" />
        </el-form-item>
        <el-form-item label="姓名" prop="name">
          <el-input v-model="form.name" placeholder="请输入姓名" />
        </el-form-item>
        <el-form-item v-if="dialogMode === 'create'" label="初始密码">
          <el-input v-model="form.password" :placeholder="defaultPasswordHint" show-password />
        </el-form-item>
        <el-form-item label="账号状态">
          <el-switch v-model="form.isAvailable" active-text="启用" inactive-text="停用" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible = false">取消</el-button>
        <el-button type="primary" :loading="submitting" @click="handleSubmit">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.dialog-lead {
  margin: 0 0 14px;
  font-size: 12.5px;
  line-height: 1.7;
  color: var(--ink-3);
}

/* ---------- 极光动效：图标 / 行入场 ---------- */
.metric--rich .metric__icon {
  transition: transform 200ms var(--ease-out);
}

@media (hover: hover) {
  .metric--rich:hover .metric__icon {
    transform: scale(1.08);
  }
}

@keyframes aurora-row-enter {
  from {
    opacity: 0;
    transform: translateY(8px);
  }
  to {
    opacity: 1;
    transform: translateY(0);
  }
}

.account-table :deep(.el-table__row) {
  animation: aurora-row-enter 0.36s var(--ease-out) both;
}

.account-table :deep(.el-table__row:nth-child(1)) {
  animation-delay: 0ms;
}

.account-table :deep(.el-table__row:nth-child(2)) {
  animation-delay: 30ms;
}

.account-table :deep(.el-table__row:nth-child(3)) {
  animation-delay: 60ms;
}

.account-table :deep(.el-table__row:nth-child(4)) {
  animation-delay: 90ms;
}

.account-table :deep(.el-table__row:nth-child(5)) {
  animation-delay: 120ms;
}

.account-table :deep(.el-table__row:nth-child(6)) {
  animation-delay: 150ms;
}

.account-table :deep(.el-table__row:nth-child(7)) {
  animation-delay: 180ms;
}

.account-table :deep(.el-table__row:nth-child(8)) {
  animation-delay: 210ms;
}

.account-table :deep(.el-table__row:nth-child(9)) {
  animation-delay: 240ms;
}

.account-table :deep(.el-table__row:nth-child(10)) {
  animation-delay: 270ms;
}

.user-cell {
  display: flex;
  align-items: center;
  gap: 12px;
  min-width: 0;
}

.avatar {
  display: grid;
  place-items: center;
  width: 38px;
  height: 38px;
  flex-shrink: 0;
  border-radius: 50%;
  color: #fff;
  font-family: var(--font-serif);
  font-size: 16px;
  font-weight: 700;
  box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.35), 0 6px 12px -6px rgba(60, 60, 140, 0.5);
  transition: transform 200ms var(--ease-out), box-shadow 200ms var(--ease-out);
}

@media (hover: hover) {
  .user-cell:hover .avatar {
    transform: scale(1.06);
  }
}

.avatar--violet {
  background: var(--grad-violet);
}

.avatar--cyan {
  background: var(--grad-cyan);
}

.avatar--mint {
  background: var(--grad-mint);
}

.avatar--pink {
  background: var(--grad-pink);
}

.avatar--amber {
  background: var(--grad-amber);
}

.user-cell__name {
  color: var(--ink);
  font-weight: 600;
  line-height: 1.35;
}

/* 操作链接：紫蓝渐变文字 */
:deep(.el-button.is-link) {
  font-weight: 600;
}
</style>

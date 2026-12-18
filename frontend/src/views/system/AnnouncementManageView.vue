<script setup lang="ts">
// 公告管理（仅管理员）：全部状态公告的筛选、分页、新建 / 编辑、发布、撤回与删除。
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { Delete, Document, Edit, Plus, Refresh, Search } from '@element-plus/icons-vue'
import { announcementApi } from '@/api'
import {
  AnnouncementCategories,
  type AnnouncementInput,
  type AnnouncementItem,
  type AnnouncementStatus,
} from '@/types'

const PAGE_SIZE = 10

const loading = ref(false)
const list = ref<AnnouncementItem[]>([])
const total = ref(0)

const query = reactive({
  page: 1,
  keyword: '',
  category: '',
  status: '',
})

/* ---------- 新建 / 编辑弹窗 ---------- */
const dialogVisible = ref(false)
const dialogMode = ref<'create' | 'edit'>('create')
const submitting = ref(false)
/** 当前编辑公告的原始状态，用于决定是否展示「保存并发布」 */
const editingStatus = ref<AnnouncementStatus | string>('Draft')
/** 正在执行行内操作的公告 ID，用于按钮 loading 与防重复点击 */
const actionId = ref<number>(0)

const form = reactive({
  id: 0,
  title: '',
  category: AnnouncementCategories[0],
  targetRole: null as string | null,
  pinned: false,
  content: '',
})

const STATUS_OPTIONS = [
  { value: '', label: '全部状态' },
  { value: 'Draft', label: '草稿' },
  { value: 'Published', label: '已发布' },
  { value: 'Withdrawn', label: '已撤回' },
]

const TARGET_ROLE_OPTIONS = [
  { value: null, label: '全体' },
  { value: '系统管理员', label: '系统管理员' },
  { value: '教师', label: '教师' },
  { value: '学生', label: '学生' },
]

const STATUS_CLASS: Record<string, string> = {
  Draft: 'pill--neutral',
  Published: 'pill--success',
  Withdrawn: 'pill--warn',
}

const STATUS_LABEL: Record<string, string> = {
  Draft: '草稿',
  Published: '已发布',
  Withdrawn: '已撤回',
}

const canPublishFromEdit = computed(
  () => dialogMode.value === 'edit' && editingStatus.value !== 'Published',
)

function statusClass(status: string): string {
  return STATUS_CLASS[status] ?? 'pill--neutral'
}

function statusLabel(status: string): string {
  return STATUS_LABEL[status] ?? status
}

function targetRoleText(role?: string | null): string {
  return role || '全体'
}

function formatDateTime(value?: string | null): string {
  if (!value) return '—'
  const d = new Date(value)
  if (Number.isNaN(d.getTime())) return '—'
  const pad = (n: number): string => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}`
}

/* ---------- 列表加载 ---------- */
async function loadData(): Promise<void> {
  loading.value = true
  try {
    const res = await announcementApi.manage({
      page: query.page,
      pageSize: PAGE_SIZE,
      keyword: query.keyword.trim() || undefined,
      category: query.category || undefined,
      status: query.status || undefined,
    })
    list.value = res.items
    total.value = res.total
  } catch {
    // http 拦截器已用 ElMessage 展示后端 message
  } finally {
    loading.value = false
  }
}

function handleSearch(): void {
  query.page = 1
  void loadData()
}

function handleReset(): void {
  query.keyword = ''
  query.category = ''
  query.status = ''
  query.page = 1
  void loadData()
}

/* ---------- 新建 / 编辑 ---------- */
function resetForm(): void {
  Object.assign(form, {
    id: 0,
    title: '',
    category: AnnouncementCategories[0],
    targetRole: null,
    pinned: false,
    content: '',
  })
}

function openCreate(): void {
  dialogMode.value = 'create'
  editingStatus.value = 'Draft'
  resetForm()
  dialogVisible.value = true
}

function openEdit(row: AnnouncementItem): void {
  dialogMode.value = 'edit'
  editingStatus.value = row.status
  Object.assign(form, {
    id: row.id,
    title: row.title,
    category: row.category,
    targetRole: row.targetRole ?? null,
    pinned: row.pinned,
    content: row.content,
  })
  dialogVisible.value = true
}

/** 提交前校验：标题 2–100 字、正文非空 */
function validate(): boolean {
  const title = form.title.trim()
  if (title.length < 2 || title.length > 100) {
    ElMessage.warning('标题需为 2–100 字')
    return false
  }
  if (!form.content.trim()) {
    ElMessage.warning('公告正文不能为空')
    return false
  }
  return true
}

function buildPayload(): AnnouncementInput {
  return {
    title: form.title.trim(),
    category: form.category,
    targetRole: form.targetRole,
    content: form.content.trim(),
    pinned: form.pinned,
  }
}

async function submitCreate(publishNow: boolean): Promise<void> {
  if (!validate()) return
  submitting.value = true
  try {
    await announcementApi.create({ ...buildPayload(), publishNow })
    ElMessage.success(publishNow ? '公告已保存并发布' : '草稿已保存')
    dialogVisible.value = false
    query.page = 1
    await loadData()
  } catch {
    // 拦截器已提示，弹窗保持打开
  } finally {
    submitting.value = false
  }
}

async function submitEdit(publishNow: boolean): Promise<void> {
  if (!validate()) return
  submitting.value = true
  try {
    await announcementApi.update(form.id, buildPayload())
    if (publishNow) {
      await announcementApi.publish(form.id)
      ElMessage.success('公告已保存并发布')
    } else {
      ElMessage.success('公告已保存')
    }
    dialogVisible.value = false
    await loadData()
  } catch {
    // 拦截器已提示，弹窗保持打开
  } finally {
    submitting.value = false
  }
}

/* ---------- 行内操作 ---------- */
async function handlePublish(row: AnnouncementItem): Promise<void> {
  if (actionId.value) return
  const confirmed = await ElMessageBox.confirm(
    `确定发布公告「${row.title}」吗？发布后当前角色可见范围将生效。`,
    '发布确认',
    { type: 'info', confirmButtonText: '确认发布', cancelButtonText: '取消' },
  ).catch(() => false)
  if (!confirmed) return

  actionId.value = row.id
  try {
    await announcementApi.publish(row.id)
    ElMessage.success('公告已发布')
    await loadData()
  } catch {
    // 拦截器已提示
  } finally {
    actionId.value = 0
  }
}

async function handleWithdraw(row: AnnouncementItem): Promise<void> {
  if (actionId.value) return
  const confirmed = await ElMessageBox.confirm(
    `确定撤回公告「${row.title}」吗？撤回后普通角色将不再可见。`,
    '撤回确认',
    { type: 'warning', confirmButtonText: '确认撤回', cancelButtonText: '取消' },
  ).catch(() => false)
  if (!confirmed) return

  actionId.value = row.id
  try {
    await announcementApi.withdraw(row.id)
    ElMessage.success('公告已撤回')
    await loadData()
  } catch {
    // 拦截器已提示
  } finally {
    actionId.value = 0
  }
}

async function handleRemove(row: AnnouncementItem): Promise<void> {
  if (actionId.value) return
  const confirmed = await ElMessageBox.confirm(
    `确定删除公告「${row.title}」吗？删除后不可恢复。`,
    '删除确认',
    { type: 'warning', confirmButtonText: '确定删除', cancelButtonText: '取消' },
  ).catch(() => false)
  if (!confirmed) return

  actionId.value = row.id
  try {
    await announcementApi.remove(row.id)
    ElMessage.success('公告已删除')
    if (list.value.length === 1 && query.page > 1) query.page -= 1
    await loadData()
  } catch {
    // 拦截器已提示
  } finally {
    actionId.value = 0
  }
}

onMounted(loadData)
</script>

<template>
  <div class="app-page">
    <header class="page-head rise-in">
      <div class="page-head__main">
        <span class="eyebrow-line">系统设置 · 公告管理</span>
        <h1 class="page-head__title">公告管理</h1>
        <p class="page-head__desc">发布、撤回与置顶教务公告，按角色定向推送</p>
      </div>
      <div class="page-head__actions">
        <el-button type="primary" :icon="Plus" @click="openCreate">新建公告</el-button>
      </div>
    </header>

    <div class="filter-bar rise-in" style="--rise-delay: 80ms">
      <el-input
        v-model="query.keyword"
        placeholder="搜索公告标题或分类"
        clearable
        :prefix-icon="Search"
        @keyup.enter="handleSearch"
        @clear="handleSearch"
      />
      <el-select v-model="query.category" placeholder="全部分类" clearable>
        <el-option v-for="c in AnnouncementCategories" :key="c" :label="c" :value="c" />
      </el-select>
      <el-select v-model="query.status" placeholder="全部状态" clearable>
        <el-option v-for="s in STATUS_OPTIONS" :key="s.value" :label="s.label" :value="s.value" />
      </el-select>
      <el-button type="primary" :icon="Search" @click="handleSearch">查询</el-button>
      <el-button :icon="Refresh" @click="handleReset">重置</el-button>
      <span class="filter-spacer" />
      <span class="text-soft num" style="font-size: 12px">共 {{ total }} 条</span>
    </div>

    <section class="panel panel--flush rise-in" style="--rise-delay: 140ms">
      <div class="panel__head">
        <div class="panel__titles">
          <h2 class="panel__title">公告列表</h2>
          <p class="panel__sub">草稿、已发布、已撤回统一维护，支持按角色定向推送</p>
        </div>
      </div>

      <div v-loading="loading" class="table-wrap">
        <el-table :data="list">
          <el-table-column label="标题" min-width="200">
            <template #default="{ row }">
              <div class="title-cell">
                <span v-if="row.pinned" class="pill pill--warn title-cell__pin">
                  <span class="pill__dot" />置顶
                </span>
                <span class="title-cell__name">{{ row.title }}</span>
              </div>
            </template>
          </el-table-column>
          <el-table-column label="分类" width="110" align="center">
            <template #default="{ row }">
              <span class="pill pill--neutral">{{ row.category }}</span>
            </template>
          </el-table-column>
          <el-table-column label="目标角色" width="96" align="center">
            <template #default="{ row }">
              {{ targetRoleText(row.targetRole) }}
            </template>
          </el-table-column>
          <el-table-column label="状态" width="88" align="center">
            <template #default="{ row }">
              <span class="pill" :class="statusClass(row.status)">{{ statusLabel(row.status) }}</span>
            </template>
          </el-table-column>
          <el-table-column label="发布时间" width="152" align="center">
            <template #default="{ row }">
              <span class="num">{{ formatDateTime(row.publishedAt) }}</span>
            </template>
          </el-table-column>
          <el-table-column label="更新时间" width="152" align="center">
            <template #default="{ row }">
              <span class="num">{{ formatDateTime(row.updatedAt) }}</span>
            </template>
          </el-table-column>
          <el-table-column label="操作" width="202" align="right" header-align="right">
            <template #default="{ row }">
              <el-button link type="primary" :icon="Edit" @click="openEdit(row)">编辑</el-button>
              <el-button
                v-if="row.status === 'Draft' || row.status === 'Withdrawn'"
                link
                type="success"
                :loading="actionId === row.id"
                :disabled="!!actionId && actionId !== row.id"
                @click="handlePublish(row)"
              >
                发布
              </el-button>
              <el-button
                v-if="row.status === 'Published'"
                link
                type="warning"
                :loading="actionId === row.id"
                :disabled="!!actionId && actionId !== row.id"
                @click="handleWithdraw(row)"
              >
                撤回
              </el-button>
              <el-button
                link
                type="danger"
                :icon="Delete"
                :loading="actionId === row.id"
                :disabled="!!actionId && actionId !== row.id"
                @click="handleRemove(row)"
              >
                删除
              </el-button>
            </template>
          </el-table-column>
          <template #empty>
            <div class="empty-block">
              <div class="empty-block__icon"><el-icon><Document /></el-icon></div>
              <p class="empty-block__title">暂无公告</p>
              <p class="empty-block__desc">点击右上角「新建公告」发布第一条教务通知。</p>
            </div>
          </template>
        </el-table>
      </div>

      <div class="pagination-bar">
        <el-pagination
          v-model:current-page="query.page"
          background
          layout="total, prev, pager, next"
          :total="total"
          :page-size="PAGE_SIZE"
          @current-change="loadData"
        />
      </div>
    </section>

    <el-dialog
      v-model="dialogVisible"
      :title="dialogMode === 'create' ? '新建公告' : '编辑公告'"
      width="620px"
      destroy-on-close
      :close-on-click-modal="false"
    >
      <el-form label-position="top" class="announcement-form">
        <el-form-item label="标题" required>
          <el-input
            v-model="form.title"
            placeholder="请输入公告标题（2–100 字）"
            maxlength="100"
            show-word-limit
          />
        </el-form-item>
        <el-form-item label="分类">
          <el-select v-model="form.category" style="width: 100%">
            <el-option v-for="c in AnnouncementCategories" :key="c" :label="c" :value="c" />
          </el-select>
        </el-form-item>
        <el-form-item label="目标角色">
          <el-select v-model="form.targetRole" style="width: 100%">
            <el-option
              v-for="r in TARGET_ROLE_OPTIONS"
              :key="r.label"
              :label="r.label"
              :value="r.value"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="置顶">
          <el-switch v-model="form.pinned" active-text="置顶展示" inactive-text="普通排序" />
        </el-form-item>
        <el-form-item label="正文" required>
          <el-input
            v-model="form.content"
            type="textarea"
            :rows="10"
            maxlength="20000"
            show-word-limit
            placeholder="请输入公告正文，支持换行"
          />
        </el-form-item>
      </el-form>

      <template #footer>
        <el-button @click="dialogVisible = false">取消</el-button>
        <template v-if="dialogMode === 'create'">
          <el-button :loading="submitting" @click="submitCreate(false)">存为草稿</el-button>
          <el-button type="primary" :loading="submitting" @click="submitCreate(true)">
            保存并发布
          </el-button>
        </template>
        <template v-else>
          <el-button type="primary" :loading="submitting" @click="submitEdit(false)">
            保存修改
          </el-button>
          <el-button
            v-if="canPublishFromEdit"
            type="plain"
            :loading="submitting"
            @click="submitEdit(true)"
          >
            保存并发布
          </el-button>
        </template>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.table-wrap {
  overflow-x: auto;
}

.title-cell {
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
}

.title-cell__pin {
  flex-shrink: 0;
}

.title-cell__name {
  color: var(--ink);
  font-weight: 600;
  line-height: 1.4;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.announcement-form :deep(.el-form-item) {
  margin-bottom: 16px;
}
</style>

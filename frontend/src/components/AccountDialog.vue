<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, type FormInstance, type FormRules } from 'element-plus'
import { authApi } from '@/api'
import { useUserStore } from '@/stores/user'

const props = defineProps<{ modelValue: boolean }>()
const emit = defineEmits<{ 'update:modelValue': [boolean] }>()

const router = useRouter()
const userStore = useUserStore()

const visible = computed({
  get: () => props.modelValue,
  set: (v: boolean) => emit('update:modelValue', v),
})

const formRef = ref<FormInstance | null>(null)
const submitting = ref(false)

interface FormState {
  oldPassword: string
  newPassword: string
  confirmPassword: string
}

const form = ref<FormState>({
  oldPassword: '',
  newPassword: '',
  confirmPassword: '',
})

/** 账号状态：登录态下默认为正常；若 profile 后续带回 isAvailable 则据此展示 */
const statusText = computed(() => {
  const avail = (userStore.user as Record<string, unknown> | null)?.isAvailable
  return avail === false ? '已停用' : '正常'
})

const rules: FormRules<FormState> = {
  oldPassword: [{ required: true, message: '请输入原密码', trigger: 'blur' }],
  newPassword: [
    { required: true, message: '请输入新密码', trigger: 'blur' },
    { min: 6, max: 20, message: '密码长度需为 6~20 位', trigger: 'blur' },
    {
      validator: (_rule, value: string, callback) => {
        if (value && value === form.value.oldPassword) {
          callback(new Error('新密码不能与原密码相同'))
        } else {
          callback()
        }
      },
      trigger: 'blur',
    },
  ],
  confirmPassword: [
    { required: true, message: '请再次输入新密码', trigger: 'blur' },
    {
      validator: (_rule, value: string, callback) => {
        if (value !== form.value.newPassword) {
          callback(new Error('两次输入的密码不一致'))
        } else {
          callback()
        }
      },
      trigger: 'blur',
    },
  ],
}

async function submit(): Promise<void> {
  if (!formRef.value) return
  try {
    await formRef.value.validate()
  } catch {
    return
  }
  submitting.value = true
  try {
    await authApi.changePassword(form.value.oldPassword, form.value.newPassword)
    ElMessage.success('密码修改成功，请重新登录')
    visible.value = false
    userStore.logout()
    void router.replace('/login')
  } catch {
    // 请求拦截器已自动弹出错误提示；保留弹窗，不重复弹错
  } finally {
    submitting.value = false
  }
}

function resetForm(): void {
  formRef.value?.resetFields()
  form.value = { oldPassword: '', newPassword: '', confirmPassword: '' }
}

// 弹窗关闭后重置表单，避免下次打开残留输入
watch(
  () => props.modelValue,
  async (open) => {
    if (!open) {
      await nextTick()
      resetForm()
    }
  },
)
</script>

<template>
  <el-dialog
    v-model="visible"
    class="account-dialog"
    width="480px"
    append-to-body
    @closed="resetForm"
  >
    <template #header>
      <div class="account__header">
        <span class="account__header-title">账号与安全</span>
        <span class="account__header-sub">查看当前登录信息，修改登录密码</span>
      </div>
    </template>

    <div class="account">
      <section class="account__info">
        <div class="account__row">
          <span class="account__label">姓名</span>
          <span class="account__value">{{ userStore.displayName || '—' }}</span>
        </div>
        <div class="account__row">
          <span class="account__label">角色</span>
          <span class="account__value">{{ userStore.roleName || '—' }}</span>
        </div>
        <div class="account__row">
          <span class="account__label">登录账号</span>
          <span class="account__value">{{ userStore.user?.loginName || '—' }}</span>
        </div>
        <div v-if="userStore.user?.sno" class="account__row">
          <span class="account__label">学号</span>
          <span class="account__value">{{ userStore.user.sno }}</span>
        </div>
        <div class="account__row">
          <span class="account__label">账号状态</span>
          <span class="account__value">
            <span class="account__badge" :class="statusText === '正常' ? 'is-ok' : 'is-off'">
              {{ statusText }}
            </span>
          </span>
        </div>
      </section>

      <el-form
        ref="formRef"
        :model="form"
        :rules="rules"
        label-position="top"
        class="account__form"
      >
        <el-form-item label="原密码" prop="oldPassword">
          <el-input
            v-model="form.oldPassword"
            type="password"
            show-password
            placeholder="请输入原密码"
            autocomplete="current-password"
          />
        </el-form-item>
        <el-form-item label="新密码（6~20 位）" prop="newPassword">
          <el-input
            v-model="form.newPassword"
            type="password"
            show-password
            placeholder="请输入新密码"
            autocomplete="new-password"
          />
        </el-form-item>
        <el-form-item label="确认新密码" prop="confirmPassword">
          <el-input
            v-model="form.confirmPassword"
            type="password"
            show-password
            placeholder="请再次输入新密码"
            autocomplete="new-password"
          />
        </el-form-item>
      </el-form>
    </div>

    <template #footer>
      <el-button @click="visible = false">取消</el-button>
      <el-button type="primary" :loading="submitting" @click="submit">保存修改</el-button>
    </template>
  </el-dialog>
</template>

<style>
.account-dialog .el-dialog__header {
  padding-bottom: 6px;
}

.account__header {
  display: flex;
  flex-direction: column;
  gap: 3px;
}

.account__header-title {
  font-family: var(--font-serif);
  font-size: 16px;
  font-weight: 700;
  color: var(--ink);
}

.account__header-sub {
  font-size: 12px;
  color: var(--ink-4);
}

.account {
  display: flex;
  flex-direction: column;
  gap: 16px;
  padding-top: 6px;
}

.account__info {
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 14px 16px;
  border: 1px solid var(--hairline);
  border-radius: 16px;
  background: var(--paper-warm);
}

.account__row {
  display: flex;
  align-items: center;
  gap: 14px;
  font-size: 13px;
}

.account__label {
  width: 64px;
  flex-shrink: 0;
  color: var(--ink-4);
}

.account__value {
  min-width: 0;
  color: var(--ink);
  font-weight: 500;
  word-break: break-all;
}

.account__badge {
  display: inline-flex;
  align-items: center;
  padding: 2px 10px;
  border-radius: 999px;
  font-size: 11.5px;
  font-weight: 600;
}

.account__badge.is-ok {
  background: var(--jade-soft);
  color: var(--jade-strong);
}

.account__badge.is-off {
  background: var(--seal-soft);
  color: var(--seal);
}

.account__form {
  margin: 0;
}
</style>

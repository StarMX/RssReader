<template>
  <div class="login-root">
    <n-card class="login-card" title="RSS 阅读器">
      <n-spin :show="loading">
        <n-form
          ref="formRef"
          :model="form"
          :rules="rules"
          label-placement="top"
          @submit.prevent="onSubmit"
        >
          <n-form-item v-if="initialPasswordExists === false" label="初始化密码">
            <n-input
              v-model:value="form.password"
              type="password"
              show-password-on="click"
              placeholder="请输入初始密码（默认 admin）"
              @keydown.enter="onSubmit"
            />
          </n-form-item>
          <n-form-item v-else label="密码">
            <n-input
              v-model:value="form.password"
              type="password"
              show-password-on="click"
              placeholder="请输入密码"
              @keydown.enter="onSubmit"
            />
          </n-form-item>
          <n-button type="primary" block :loading="loading" @click="onSubmit">
            登录
          </n-button>
        </n-form>
        <p v-if="initialPasswordExists === false" class="hint">
          检测到尚未设置密码，初始密码为 <code>admin</code>，登录后请尽快修改。
        </p>
      </n-spin>
    </n-card>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useMessage } from 'naive-ui'
import { useAuthStore } from '../stores/auth'
import { authApi } from '../api'

const router = useRouter()
const route = useRoute()
const auth = useAuthStore()
const message = useMessage()

const loading = ref(false)
const initialPasswordExists = ref<boolean | null>(null)
const formRef = ref()
const form = ref({ password: '' })
const rules = {
  password: { required: true, message: '请输入密码', trigger: 'blur' }
}

onMounted(async () => {
  try {
    const { data } = await authApi.initialPasswordExists()
    initialPasswordExists.value = data.exists
  } catch {
    initialPasswordExists.value = true
  }
})

async function onSubmit() {
  try {
    await formRef.value?.validate()
  } catch {
    return
  }
  loading.value = true
  try {
    const mustChange = await auth.login(form.value.password)
    const redirect = (route.query.redirect as string) || '/'
    if (mustChange) {
      message.warning('请尽快修改初始密码')
    }
    router.replace(redirect)
  } catch (err: any) {
    message.error(err?.response?.data?.message || '登录失败')
  } finally {
    loading.value = false
  }
}
</script>

<style scoped>
.login-root {
  position: fixed;
  inset: 0;
  box-sizing: border-box;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 24px;
  background: linear-gradient(135deg, var(--rss-accent-bg) 0%, var(--rss-bg-elev) 100%);
  overflow-y: auto;
  z-index: 1000;
}
.login-card {
  width: 360px;
  max-width: 100%;
}
.hint {
  margin-top: 12px;
  font-size: 12px;
  color: var(--rss-text-secondary);
}
code {
  background: var(--rss-bg-hover);
  padding: 2px 6px;
  border-radius: 3px;
  color: var(--rss-text);
}
</style>
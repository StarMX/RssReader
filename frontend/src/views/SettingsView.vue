<template>
  <div class="settings-view">
    <h2>设置</h2>

    <n-card title="账户" style="margin-bottom: 16px">
      <n-form :model="passwordForm" label-placement="top" ref="formRef">
        <n-form-item label="当前密码" :required="true">
          <n-input v-model:value="passwordForm.oldPassword" type="password" show-password-on="click" />
        </n-form-item>
        <n-form-item label="新密码" :required="true">
          <n-input v-model:value="passwordForm.newPassword" type="password" show-password-on="click" />
        </n-form-item>
        <n-form-item label="确认新密码" :required="true">
          <n-input v-model:value="passwordForm.confirm" type="password" show-password-on="click" />
        </n-form-item>
      </n-form>
      <n-button type="primary" @click="changePassword" :loading="loading">修改密码</n-button>
    </n-card>

    <n-card title="数据导入/导出">
      <n-space>
        <n-button @click="exportOpml">导出 OPML</n-button>
        <n-button @click="triggerFileInput">导入 OPML</n-button>
      </n-space>
      <input ref="fileInput" type="file" accept=".opml,.xml" style="display:none" @change="onFileChange" />
    </n-card>

    <n-card title="关于" style="margin-top: 16px">
      <p>RSS 阅读器 · 自部署单用户版本</p>
      <p style="color: #999; font-size: 13px">后端：.NET 10 AOT + SQLite</p>
    </n-card>
  </div>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import { useMessage } from 'naive-ui'
import { useAuthStore } from '../stores/auth'
import { useFeedStore } from '../stores/feeds'
import { opmlApi } from '../api'

const auth = useAuthStore()
const feedsStore = useFeedStore()
const message = useMessage()

const passwordForm = ref({ oldPassword: '', newPassword: '', confirm: '' })
const loading = ref(false)
const fileInput = ref<HTMLInputElement | null>(null)

async function changePassword() {
  const { oldPassword, newPassword, confirm } = passwordForm.value
  if (!oldPassword || !newPassword) {
    message.error('请填写完整')
    return
  }
  if (newPassword.length < 6) {
    message.error('新密码至少 6 位')
    return
  }
  if (newPassword !== confirm) {
    message.error('两次输入的新密码不一致')
    return
  }
  loading.value = true
  try {
    await auth.changePassword(oldPassword, newPassword)
    message.success('密码已修改')
    passwordForm.value = { oldPassword: '', newPassword: '', confirm: '' }
  } catch (e: any) {
    message.error(e?.response?.data?.message || '修改失败')
  } finally {
    loading.value = false
  }
}

function triggerFileInput() {
  fileInput.value?.click()
}

async function onFileChange(e: Event) {
  const target = e.target as HTMLInputElement
  const file = target.files?.[0]
  if (!file) return
  try {
    const { data } = await opmlApi.import(file)
    message.success(`导入完成：分类 ${data.categoriesCreated}，订阅源 ${data.feedsCreated}`)
    await feedsStore.load()
  } catch {
    message.error('导入失败')
  } finally {
    target.value = ''
  }
}

function exportOpml() {
  const token = localStorage.getItem('rss_token')
  fetch('/api/opml/export', { headers: { Authorization: `Bearer ${token}` } })
    .then(r => r.blob())
    .then(blob => {
      const a = document.createElement('a')
      a.href = URL.createObjectURL(blob)
      a.download = 'subscriptions.opml'
      a.click()
      URL.revokeObjectURL(a.href)
    })
    .catch(() => message.error('导出失败'))
}
</script>

<style scoped>
.settings-view {
  max-width: 800px;
  margin: 0 auto;
}
.settings-view h2 {
  margin: 8px 16px 16px;
  font-size: 18px;
}
</style>
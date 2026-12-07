<template>
  <div class="feeds-view">
    <div class="toolbar">
      <h2>订阅源管理</h2>
      <n-space>
        <n-button type="primary" @click="showAdd = true">+ 添加订阅</n-button>
        <n-button @click="importOpml">导入 OPML</n-button>
        <n-button @click="exportOpml">导出 OPML</n-button>
        <n-button @click="refreshAll">刷新全部</n-button>
      </n-space>
    </div>

    <n-data-table
      :columns="columns"
      :data="feedsStore.feeds"
      :loading="feedsStore.loading"
      :pagination="false"
      :bordered="false"
      striped
    />

    <n-modal v-model:show="showAdd" preset="dialog" title="添加订阅源" positive-text="添加" negative-text="取消"
      @positive-click="handleAdd">
      <n-form :model="addForm" label-placement="top">
        <n-form-item label="RSS 地址" :required="true">
          <n-input v-model:value="addForm.url" placeholder="https://example.com/feed.xml" />
        </n-form-item>
        <n-form-item label="分类">
          <n-select v-model:value="addForm.categoryId" :options="categoryOptions" clearable placeholder="未分类" />
        </n-form-item>
      </n-form>
    </n-modal>

    <n-modal v-model:show="showEdit" preset="dialog" title="编辑订阅源" positive-text="保存" negative-text="取消"
      @positive-click="handleUpdate">
      <n-form :model="editForm" label-placement="top">
        <n-form-item label="标题">
          <n-input v-model:value="editForm.title" />
        </n-form-item>
        <n-form-item label="分类">
          <n-select v-model:value="editForm.categoryId" :options="categoryOptions" clearable placeholder="未分类" />
        </n-form-item>
        <n-form-item label="轮询间隔（分钟）">
          <n-input-number v-model:value="editForm.pollIntervalMinutes" :min="5" :max="1440" />
        </n-form-item>
        <n-form-item label="启用">
          <n-switch v-model:value="editForm.enabled" />
        </n-form-item>
      </n-form>
    </n-modal>

    <input ref="fileInput" type="file" accept=".opml,.xml" style="display:none" @change="onFileChange" />
  </div>
</template>

<script setup lang="ts">
import { computed, h, ref } from 'vue'
import { NButton, NSpace, NTag, useDialog, useMessage } from 'naive-ui'
import { useFeedStore } from '../stores/feeds'
import { opmlApi, type Feed } from '../api'

const feedsStore = useFeedStore()
const message = useMessage()
const dialog = useDialog()

const showAdd = ref(false)
const showEdit = ref(false)
const fileInput = ref<HTMLInputElement | null>(null)
const addForm = ref({ url: '', categoryId: null as number | null })
const editForm = ref<Partial<Feed>>({})

const categoryOptions = computed(() => [
  { label: '未分类', value: null },
  ...feedsStore.categories.map(c => ({ label: c.name, value: c.id }))
])

const columns = computed(() => [
  {
    title: '标题',
    key: 'title',
    render: (row: Feed) => h('span', null, row.title)
  },
  {
    title: '分类',
    key: 'categoryId',
    width: 100,
    render: (row: Feed) => h('span', null, feedsStore.categoryName(row.categoryId))
  },
  {
    title: '未读',
    key: 'unreadCount',
    width: 70,
    render: (row: Feed) => h(NTag, { type: row.unreadCount > 0 ? 'warning' : 'default', size: 'small' }, () => String(row.unreadCount))
  },
  {
    title: '状态',
    key: 'enabled',
    width: 70,
    render: (row: Feed) => h('span', null, row.enabled ? '启用' : '停用')
  },
  {
    title: '最后抓取',
    key: 'lastFetchedAt',
    width: 160,
    render: (row: Feed) => h('span', null, row.lastFetchedAt ? new Date(row.lastFetchedAt).toLocaleString() : '-')
  },
  {
    title: '操作',
    key: 'actions',
    width: 220,
    render: (row: Feed) => h(NSpace, { size: 'small' }, {
      default: () => [
        h(NButton, { size: 'tiny', onClick: () => handleRefresh(row) }, () => '刷新'),
        h(NButton, { size: 'tiny', onClick: () => openEdit(row) }, () => '编辑'),
        h(NButton, { size: 'tiny', type: 'error', onClick: () => handleDelete(row) }, () => '删除')
      ]
    })
  }
])

async function handleAdd() {
  if (!addForm.value.url.trim()) {
    message.error('请输入 RSS 地址')
    return false
  }
  try {
    await feedsStore.addFeed(addForm.value.url.trim(), addForm.value.categoryId)
    message.success('订阅成功')
    addForm.value = { url: '', categoryId: null }
    return true
  } catch (e: any) {
    const msg = e?.response?.data?.error || e?.response?.data?.message || e?.message || '添加失败'
    message.error(msg)
    return false
  }
}

function openEdit(row: Feed) {
  editForm.value = {
    id: row.id,
    title: row.title,
    categoryId: row.categoryId,
    pollIntervalMinutes: row.pollIntervalMinutes,
    enabled: row.enabled
  } as any
  showEdit.value = true
}

async function handleUpdate() {
  if (!editForm.value.id) return false
  try {
    await feedsStore.updateFeed(editForm.value.id as number, editForm.value)
    message.success('已更新')
    return true
  } catch (e: any) {
    const msg = e?.response?.data?.error || e?.response?.data?.message || '更新失败'
    message.error(msg)
    return false
  }
}

async function handleRefresh(row: Feed) {
  try {
    const { added } = await feedsStore.refreshFeed(row.id)
    message.success(`刷新完成，新增 ${added} 篇`)
  } catch (e: any) {
    const msg = e?.response?.data?.error || e?.response?.data?.message || '刷新失败'
    message.error(msg)
  }
}

function handleDelete(row: Feed) {
  dialog.warning({
    title: '确认删除',
    content: `确定要删除订阅源 "${row.title}" 吗？该订阅源的所有文章也会被删除。`,
    positiveText: '删除',
    negativeText: '取消',
    onPositiveClick: async () => {
      try {
        await feedsStore.deleteFeed(row.id)
        message.success('已删除')
      } catch {
        message.error('删除失败')
      }
    }
  })
}

async function refreshAll() {
  message.info('开始刷新所有订阅源...')
  try {
    await feedsStore.refreshAll()
    message.success('刷新完成')
  } catch {
    message.error('刷新失败')
  }
}

function importOpml() {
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
  const url = opmlApi.exportUrl() + (token ? `?token=${token}` : '')
  // Direct download via fetch then blob for auth header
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
.feeds-view {
  padding: 0;
}
.toolbar {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 8px 16px;
  border-bottom: 1px solid #f0f0f0;
  background: #fafafa;
}
.toolbar h2 {
  margin: 0;
  font-size: 16px;
}
</style>
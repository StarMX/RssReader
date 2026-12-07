<template>
  <div class="categories-view">
    <div class="toolbar">
      <h2>分类管理</h2>
      <n-button type="primary" @click="showAdd = true">+ 新建分类</n-button>
    </div>

    <n-data-table
      :columns="columns"
      :data="feedsStore.categories"
      :loading="feedsStore.loading"
      :pagination="false"
      :bordered="false"
      striped
    />

    <n-modal v-model:show="showAdd" preset="dialog" title="新建分类" positive-text="创建" negative-text="取消"
      @positive-click="handleAdd">
      <n-form :model="addForm" label-placement="top">
        <n-form-item label="名称" :required="true">
          <n-input v-model:value="addForm.name" placeholder="分类名称" />
        </n-form-item>
        <n-form-item label="父分类">
          <n-select v-model:value="addForm.parentId" :options="parentOptions" clearable placeholder="无" />
        </n-form-item>
      </n-form>
    </n-modal>

    <n-modal v-model:show="showEdit" preset="dialog" title="编辑分类" positive-text="保存" negative-text="取消"
      @positive-click="handleUpdate">
      <n-form :model="editForm" label-placement="top">
        <n-form-item label="名称">
          <n-input v-model:value="editForm.name" />
        </n-form-item>
        <n-form-item label="父分类">
          <n-select v-model:value="editForm.parentId" :options="parentOptions" clearable placeholder="无" />
        </n-form-item>
        <n-form-item label="排序">
          <n-input-number v-model:value="editForm.sortOrder" />
        </n-form-item>
      </n-form>
    </n-modal>
  </div>
</template>

<script setup lang="ts">
import { computed, h, ref } from 'vue'
import { NButton, NSpace, useDialog, useMessage } from 'naive-ui'
import { useFeedStore } from '../stores/feeds'
import type { Category } from '../api'

const feedsStore = useFeedStore()
const message = useMessage()
const dialog = useDialog()

const showAdd = ref(false)
const showEdit = ref(false)
const addForm = ref({ name: '', parentId: null as number | null })
const editForm = ref<Partial<Category>>({})

const parentOptions = computed(() => [
  { label: '无', value: null },
  ...feedsStore.categories.map(c => ({ label: c.name, value: c.id }))
])

const columns = computed(() => [
  {
    title: '名称',
    key: 'name',
    render: (row: Category) => h('span', null, row.name)
  },
  {
    title: '订阅数',
    key: 'feedCount',
    width: 100,
    render: (row: Category) => h('span', null, String(feedsStore.feedsByCategory(row.id).length))
  },
  {
    title: '未读',
    key: 'unread',
    width: 80,
    render: (row: Category) => h('span', null, String(feedsStore.feedsByCategory(row.id).reduce((s, f) => s + f.unreadCount, 0)))
  },
  {
    title: '操作',
    key: 'actions',
    width: 160,
    render: (row: Category) => h(NSpace, { size: 'small' }, {
      default: () => [
        h(NButton, { size: 'tiny', onClick: () => openEdit(row) }, () => '编辑'),
        h(NButton, { size: 'tiny', type: 'error', onClick: () => handleDelete(row) }, () => '删除')
      ]
    })
  }
])

async function handleAdd() {
  if (!addForm.value.name.trim()) {
    message.error('请输入名称')
    return false
  }
  try {
    await feedsStore.addCategory(addForm.value.name.trim(), addForm.value.parentId)
    message.success('已创建')
    addForm.value = { name: '', parentId: null }
    return true
  } catch {
    message.error('创建失败')
    return false
  }
}

function openEdit(row: Category) {
  editForm.value = { ...row }
  showEdit.value = true
}

async function handleUpdate() {
  if (!editForm.value.id) return false
  try {
    await feedsStore.updateCategory(
      editForm.value.id,
      editForm.value.name!,
      editForm.value.parentId ?? null,
      editForm.value.sortOrder ?? 0
    )
    message.success('已更新')
    return true
  } catch {
    message.error('更新失败')
    return false
  }
}

function handleDelete(row: Category) {
  dialog.warning({
    title: '确认删除',
    content: `确定删除分类 "${row.name}" 吗？该分类下的订阅源会变为"未分类"。`,
    positiveText: '删除',
    negativeText: '取消',
    onPositiveClick: async () => {
      try {
        await feedsStore.deleteCategory(row.id)
        message.success('已删除')
      } catch {
        message.error('删除失败')
      }
    }
  })
}
</script>

<style scoped>
.categories-view {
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
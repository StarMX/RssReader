<template>
  <div class="article-list-view">
    <div class="toolbar">
      <div class="title">
        {{ title }}
        <span class="count">共 {{ total }} 篇 · 第 {{ page }} / {{ totalPages || 1 }} 页</span>
      </div>
      <n-space>
        <n-checkbox v-model:checked="unreadOnly">仅未读</n-checkbox>
        <n-button size="small" @click="markAllRead">全部标记为已读</n-button>
      </n-space>
    </div>

    <div class="list" ref="listEl" @scroll="onScroll">
      <div v-if="loading && !items.length" class="empty">加载中...</div>
      <div v-else-if="!items.length" class="empty">暂无文章</div>
      <div
        v-for="item in items"
        :key="item.id"
        class="article-item"
        :class="{ unread: !item.isRead }"
        @click="openItem(item)"
      >
        <div class="row1">
          <span class="title-text">{{ item.title }}</span>
          <n-button
            quaternary
            size="tiny"
            @click.stop="toggleStar(item)"
            :title="item.isStarred ? '取消星标' : '星标'"
          >
            {{ item.isStarred ? '★' : '☆' }}
          </n-button>
        </div>
        <div class="meta">
          <span>{{ item.feedTitle }}</span>
          <span v-if="item.publishedAt">· {{ formatDate(item.publishedAt) }}</span>
          <span v-if="item.author">· {{ item.author }}</span>
        </div>
        <div v-if="item.excerpt" class="excerpt">{{ item.excerpt }}</div>
      </div>
    </div>

    <div class="pager">
      <n-space align="center" justify="space-between" style="width: 100%;">
        <n-space align="center" :wrap="false">
          <span class="pager-info">每页</span>
          <n-select
            v-model:value="pageSize"
            :options="pageSizeOptions"
            size="small"
            style="width: 96px;"
            @update:value="onPageSizeChange"
          />
          <span class="pager-info">条 · 共 {{ total }} 条</span>
        </n-space>
        <n-space :wrap="false">
          <n-button
            size="small"
            :disabled="page <= 1 || loading"
            @click="gotoPage(1)"
          >« 首页</n-button>
          <n-button
            size="small"
            :disabled="page <= 1 || loading"
            @click="gotoPage(page - 1)"
          >‹ 上一页</n-button>
          <n-input-number
            v-model:value="pageInput"
            :min="1"
            :max="totalPages || 1"
            :show-button="false"
            size="small"
            style="width: 40px;"
            @keyup.enter="jumpToInput"
          />
          <span class="pager-of">/ {{ totalPages || 1 }}</span>
          <n-button
            size="small"
            :disabled="page >= totalPages || loading"
            @click="gotoPage(page + 1)"
          >下一页 ›</n-button>
          <n-button
            size="small"
            :disabled="page >= totalPages || loading"
            @click="gotoPage(totalPages)"
          >末页 »</n-button>
        </n-space>
      </n-space>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useMessage } from 'naive-ui'
import { articlesApi, type ArticleItem } from '../api'
import { PAGE_SIZE_OPTIONS, getStoredPageSize, setStoredPageSize } from '../utils/pageSize'

const props = defineProps<{ starredOnly?: boolean }>()

const route = useRoute()
const router = useRouter()
const message = useMessage()

const items = ref<ArticleItem[]>([])
const loading = ref(false)
const page = ref(1)
const pageInput = ref(1)
const pageSize = ref(getStoredPageSize())
const total = ref(0)
const unreadOnly = ref(false)
const listEl = ref<HTMLElement | null>(null)

const pageSizeOptions = PAGE_SIZE_OPTIONS.map(v => ({ label: `${v}`, value: v }))

const totalPages = computed(() => Math.max(1, Math.ceil(total.value / pageSize.value)))

const title = computed(() => {
  if (props.starredOnly) return '星标收藏'
  if (route.query.feedId) return '订阅源文章'
  if (route.query.categoryId !== undefined) return '分类文章'
  return '全部文章'
})

function formatDate(iso?: string | null) {
  if (!iso) return ''
  const d = new Date(iso)
  const now = new Date()
  const diff = (now.getTime() - d.getTime()) / 1000
  if (diff < 60) return '刚刚'
  if (diff < 3600) return `${Math.floor(diff / 60)} 分钟前`
  if (diff < 86400) return `${Math.floor(diff / 3600)} 小时前`
  if (diff < 604800) return `${Math.floor(diff / 86400)} 天前`
  return d.toLocaleDateString()
}

async function fetchPage(targetPage: number) {
  const safePage = Math.max(1, Math.min(targetPage, totalPages.value || 1))
  loading.value = true
  try {
    const params: any = { page: safePage, pageSize: pageSize.value }
    if (route.query.feedId) params.feedId = Number(route.query.feedId)
    if (route.query.categoryId !== undefined && route.query.categoryId !== '') {
      params.categoryId = Number(route.query.categoryId)
    }
    if (props.starredOnly) params.starredOnly = true
    if (unreadOnly.value) params.unreadOnly = true
    const result = await articlesApi.list(params)
    items.value = result.items
    total.value = result.total
    page.value = safePage
    pageInput.value = safePage
  } finally {
    loading.value = false
  }
}

function reload() {
  return fetchPage(page.value)
}

function gotoPage(target: number) {
  if (target < 1 || target > totalPages.value) return
  fetchPage(target).then(() => scrollToTop())
}

function jumpToInput() {
  gotoPage(pageInput.value)
}

function scrollToTop() {
  if (listEl.value) listEl.value.scrollTop = 0
}

function onPageSizeChange(v: number) {
  setStoredPageSize(v)
  pageSize.value = v
  fetchPage(1).then(() => scrollToTop())
}

function onScroll(_e: Event) {
  // Reserved for future infinite-scroll if desired; not used in pager mode.
}

async function openItem(item: ArticleItem) {
  if (!item.isRead) {
    item.isRead = true
    try { await articlesApi.markRead(item.id) } catch {}
  }
  router.push({ name: 'article-detail', params: { id: item.id } })
}

async function toggleStar(item: ArticleItem) {
  try {
    if (item.isStarred) {
      await articlesApi.unstar(item.id)
      item.isStarred = false
      if (props.starredOnly) {
        await reload()
      }
    } else {
      await articlesApi.star(item.id)
      item.isStarred = true
    }
  } catch (e: any) {
    message.error('操作失败')
  }
}

async function markAllRead() {
  const params: any = {}
  if (route.query.feedId) params.feedId = Number(route.query.feedId)
  if (route.query.categoryId !== undefined && route.query.categoryId !== '') {
    params.categoryId = Number(route.query.categoryId)
  }
  try {
    const { data } = await articlesApi.markAllRead(params.feedId, params.categoryId)
    message.success(`已标记 ${data.affected} 篇文章为已读`)
    await fetchPage(1)
  } catch {
    message.error('操作失败')
  }
}

watch(() => route.fullPath, () => fetchPage(1))
watch(unreadOnly, () => fetchPage(1))
watch(pageSize, () => fetchPage(1))
onMounted(() => fetchPage(1))
</script>

<style scoped>
.article-list-view {
  display: flex;
  flex-direction: column;
  height: 100%;
}
.toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 8px 16px;
  border-bottom: 1px solid var(--rss-border);
  background: var(--rss-bg-elev);
  color: var(--rss-text);
}
.title {
  font-size: 16px;
  font-weight: 600;
  color: var(--rss-text);
  display: flex;
  align-items: baseline;
  gap: 8px;
}
.title .count {
  font-size: 12px;
  font-weight: 400;
  color: var(--rss-text-meta);
}
.list {
  flex: 1;
  overflow-y: auto;
}
.empty {
  padding: 24px;
  text-align: center;
  color: var(--rss-text-meta);
  font-size: 13px;
}
.article-item {
  padding: 12px 16px;
  border-bottom: 1px solid var(--rss-border);
  cursor: pointer;
  transition: background 0.15s;
  color: var(--rss-text);
}
.article-item:hover {
  background: var(--rss-bg-hover);
}
.article-item.unread .title-text {
  font-weight: 600;
}
.row1 {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 8px;
}
.title-text {
  flex: 1;
  font-size: 14px;
  line-height: 1.5;
}
.meta {
  margin-top: 4px;
  font-size: 12px;
  color: var(--rss-text-meta);
}
.excerpt {
  margin-top: 6px;
  font-size: 13px;
  color: var(--rss-text-secondary);
  line-height: 1.5;
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
}
.pager {
  display: flex;
  align-items: center;
  justify-content: center;
  padding: 8px 16px;
  border-top: 1px solid var(--rss-border);
  background: var(--rss-bg-elev);
  color: var(--rss-text);
  gap: 12px;
}
.pager-info {
  font-size: 12px;
  color: var(--rss-text-meta);
}
.pager-of {
  color: var(--rss-text-secondary);
  font-size: 13px;
}
</style>
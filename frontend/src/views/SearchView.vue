<template>
  <div class="search-view">
    <div class="search-bar">
      <n-input
        v-model:value="query"
        placeholder="搜索文章标题与内容..."
        clearable
        @keydown.enter="doSearch(true)"
      >
        <template #prefix>🔍</template>
      </n-input>
      <n-button type="primary" :disabled="!query.trim()" @click="doSearch(true)">搜索</n-button>
    </div>

    <div class="results" ref="listEl">
      <div v-if="!hasSearched" class="empty">输入关键词开始搜索</div>
      <div v-else-if="loading && !items.length" class="empty">搜索中...</div>
      <div v-else-if="!items.length" class="empty">没有匹配的文章</div>
      <template v-else>
        <div
          v-for="item in items"
          :key="item.id"
          class="result-item"
          @click="openItem(item)"
        >
          <div class="title">{{ item.title }}</div>
          <div class="meta">
            <span>{{ item.feedTitle }}</span>
            <span v-if="item.publishedAt">· {{ formatDate(item.publishedAt) }}</span>
          </div>
          <div v-if="item.excerpt" class="excerpt">{{ item.excerpt }}</div>
        </div>
      </template>
    </div>

    <div v-if="hasSearched && items.length" class="pager">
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
          <n-button size="small" :disabled="page <= 1 || loading" @click="gotoPage(1)">« 首页</n-button>
          <n-button size="small" :disabled="page <= 1 || loading" @click="gotoPage(page - 1)">‹ 上一页</n-button>
          <n-input-number
            v-model:value="pageInput"
            :min="1"
            :max="totalPages || 1"
            size="small"
            style="width: 80px;"
            @keyup.enter="jumpToInput"
          />
          <span class="pager-of">/ {{ totalPages || 1 }}</span>
          <n-button size="small" :disabled="page >= totalPages || loading" @click="gotoPage(page + 1)">下一页 ›</n-button>
          <n-button size="small" :disabled="page >= totalPages || loading" @click="gotoPage(totalPages)">末页 »</n-button>
        </n-space>
      </n-space>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { articlesApi, type ArticleItem } from '../api'
import { PAGE_SIZE_OPTIONS, getStoredPageSize, setStoredPageSize } from '../utils/pageSize'

const route = useRoute()
const router = useRouter()

const query = ref((route.query.q as string) || '')
const items = ref<ArticleItem[]>([])
const loading = ref(false)
const page = ref(1)
const pageInput = ref(1)
const pageSize = ref(getStoredPageSize())
const total = ref(0)
const hasSearched = ref(false)
const listEl = ref<HTMLElement | null>(null)

const pageSizeOptions = PAGE_SIZE_OPTIONS.map(v => ({ label: `${v}`, value: v }))

const totalPages = computed(() => Math.max(1, Math.ceil(total.value / pageSize.value)))

function formatDate(iso?: string | null) {
  if (!iso) return ''
  return new Date(iso).toLocaleString()
}

async function doSearch(reset = true) {
  const q = query.value.trim()
  if (!q) return
  if (reset) {
    page.value = 1
    pageInput.value = 1
  }
  hasSearched.value = true
  loading.value = true
  try {
    const result = await articlesApi.search(q, page.value, pageSize.value)
    items.value = result.items
    total.value = result.total
  } finally {
    loading.value = false
  }
}

function gotoPage(target: number) {
  if (target < 1 || target > totalPages.value) return
  page.value = target
  pageInput.value = target
  doSearch(false).then(() => scrollToTop())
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
  if (hasSearched.value && query.value.trim()) {
    page.value = 1
    pageInput.value = 1
    doSearch(false).then(() => scrollToTop())
  }
}

function openItem(item: ArticleItem) {
  if (!item.isRead) {
    item.isRead = true
    articlesApi.markRead(item.id).catch(() => {})
  }
  router.push({ name: 'article-detail', params: { id: item.id } })
}

watch(query, (q) => {
  if (!q.trim()) {
    hasSearched.value = false
    items.value = []
    total.value = 0
    page.value = 1
    pageInput.value = 1
  }
})

watch(pageSize, () => {
  if (hasSearched.value && query.value.trim()) {
    page.value = 1
    pageInput.value = 1
    doSearch(false)
  }
})

onMounted(() => {
  if (query.value.trim()) doSearch(true)
})
</script>

<style scoped>
.search-view {
  display: flex;
  flex-direction: column;
  height: 100%;
}
.search-bar {
  display: flex;
  gap: 8px;
  padding: 12px 16px;
  border-bottom: 1px solid var(--rss-border);
  background: var(--rss-bg-elev);
}
.results {
  flex: 1;
  overflow-y: auto;
}
.empty {
  padding: 24px;
  text-align: center;
  color: var(--rss-text-meta);
  font-size: 13px;
}
.result-item {
  padding: 12px 16px;
  border-bottom: 1px solid var(--rss-border);
  cursor: pointer;
  color: var(--rss-text);
}
.result-item:hover {
  background: var(--rss-bg-hover);
}
.title {
  font-size: 14px;
  font-weight: 500;
}
.meta {
  font-size: 12px;
  color: var(--rss-text-meta);
  margin-top: 4px;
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
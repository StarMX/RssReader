<template>
  <div class="article-detail-view">
    <div class="header">
      <n-button quaternary size="small" @click="goBack">← 返回</n-button>
      <n-space>
        <n-button size="small" @click="toggleStar">
          {{ article?.isStarred ? '★ 已星标' : '☆ 星标' }}
        </n-button>
        <n-button size="small" @click="toggleRead">
          {{ article?.isRead ? '标为未读' : '标为已读' }}
        </n-button>
        <n-button v-if="article?.link" size="small" tag="a" :href="article.link" target="_blank">
          原文 ↗
        </n-button>
      </n-space>
    </div>

    <div v-if="loading" class="loading">加载中...</div>
    <article v-else-if="article" class="article">
      <h1>{{ article.title }}</h1>
      <div class="meta">
        <span>{{ article.feedTitle }}</span>
        <span v-if="article.author">· {{ article.author }}</span>
        <span v-if="article.publishedAt">· {{ formatDate(article.publishedAt) }}</span>
      </div>
      <div v-if="article.summary" class="summary">{{ article.summary }}</div>
      <div class="content" v-html="article.content || article.summary"></div>
    </article>
    <div v-else class="empty">文章不存在或已删除</div>
  </div>
</template>

<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useMessage } from 'naive-ui'
import { articlesApi, type ArticleDetail } from '../api'

const props = defineProps<{ id: string | number }>()
const route = useRoute()
const router = useRouter()
const message = useMessage()

const article = ref<ArticleDetail | null>(null)
const loading = ref(false)

async function load() {
  const id = Number(route.params.id)
  if (!id) { article.value = null; return }
  loading.value = true
  try {
    article.value = await articlesApi.get(id)
    if (article.value && !article.value.isRead) {
      await articlesApi.markRead(article.value.id)
      article.value.isRead = true
    }
  } catch {
    article.value = null
  } finally {
    loading.value = false
  }
}

function formatDate(iso?: string | null) {
  if (!iso) return ''
  return new Date(iso).toLocaleString()
}

async function toggleStar() {
  if (!article.value) return
  try {
    if (article.value.isStarred) {
      await articlesApi.unstar(article.value.id)
      article.value.isStarred = false
    } else {
      await articlesApi.star(article.value.id)
      article.value.isStarred = true
    }
  } catch {
    message.error('操作失败')
  }
}

async function toggleRead() {
  if (!article.value) return
  try {
    if (article.value.isRead) {
      await articlesApi.markUnread(article.value.id)
      article.value.isRead = false
    } else {
      await articlesApi.markRead(article.value.id)
      article.value.isRead = true
    }
  } catch {
    message.error('操作失败')
  }
}

function goBack() {
  if (window.history.length > 1) router.back()
  else router.push({ name: 'articles' })
}

onMounted(load)
watch(() => route.params.id, load)
</script>

<style scoped>
.article-detail-view {
  height: 100%;
  display: flex;
  flex-direction: column;
  color: var(--rss-text);
}
.header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 8px 16px;
  border-bottom: 1px solid var(--rss-border);
  background: var(--rss-bg-elev);
}
.article {
  max-width: 800px;
  margin: 0 auto;
  padding: 24px 32px;
  width: 100%;
  overflow-y: auto;
}
.article h1 {
  margin-top: 0;
  font-size: 24px;
  line-height: 1.4;
  color: var(--rss-text);
}
.meta {
  color: var(--rss-text-meta);
  font-size: 13px;
  margin-bottom: 16px;
}
.summary {
  background: var(--rss-bg-elev);
  padding: 12px 16px;
  border-left: 3px solid var(--rss-accent);
  border-radius: 4px;
  margin-bottom: 20px;
  color: var(--rss-text-secondary);
  font-size: 14px;
  line-height: 1.6;
}
.content {
  font-size: 15px;
  line-height: 1.8;
  color: var(--rss-text);
}
.content :deep(img) {
  max-width: 100%;
  height: auto;
}
.content :deep(pre) {
  background: var(--rss-bg-hover);
  padding: 12px;
  border-radius: 4px;
  overflow-x: auto;
}
.content :deep(blockquote) {
  border-left: 3px solid var(--rss-border);
  padding-left: 12px;
  color: var(--rss-text-secondary);
  margin: 12px 0;
}
.loading, .empty {
  text-align: center;
  padding: 40px;
  color: var(--rss-text-meta);
}
</style>
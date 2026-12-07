<template>
  <div class="app-root">
    <aside class="sidebar">
      <div class="sidebar-header">
        <span style="font-size: 18px;">📡</span>
        <span class="title">RSS 阅读器</span>
        <n-button quaternary circle size="small" @click="handleRefreshAll" title="刷新全部">
          🔄
        </n-button>
        <n-dropdown :options="themeOptions" trigger="click" @select="onThemeSelect">
          <n-button quaternary circle size="small" :title="themeTitle">
            {{ themeIcon }}
          </n-button>
        </n-dropdown>
      </div>

      <div class="menu-list">
        <div
          class="menu-item"
          :class="{ active: isRoute('articles') && !route.query.feedId && !route.query.categoryId }"
          @click="goArticles()"
        >
          <span class="icon">📰</span>
          <span class="label">全部文章</span>
        </div>
        <div
          class="menu-item"
          :class="{ active: isRoute('starred') }"
          @click="goStarred()"
        >
          <span class="icon">⭐</span>
          <span class="label">星标收藏</span>
        </div>
        <div class="menu-divider"></div>
        <div
          class="menu-item"
          :class="{ active: isRoute('search') }"
          @click="goSearch()"
        >
          <span class="icon">🔍</span>
          <span class="label">搜索</span>
        </div>

        <template v-for="cat in feedsStore.categories" :key="cat.id">
          <div
            class="menu-item category"
            :class="{ active: isRoute('articles') && route.query.categoryId === String(cat.id) }"
            @click="goCategory(cat.id)"
          >
            <span class="icon">📂</span>
            <span class="label">{{ cat.name }}（{{ feedsStore.feedsByCategory(cat.id).length }}）</span>
          </div>
          <div
            v-for="feed in feedsStore.feedsByCategory(cat.id)"
            :key="feed.id"
            class="menu-item feed"
            :class="{ active: isRoute('articles') && Number(route.query.feedId) === feed.id }"
            @click="goFeed(feed.id)"
          >
            <span class="icon">📄</span>
            <span class="label" :title="feed.title">
              {{ feed.title }} <span v-if="feed.unreadCount" class="badge">{{ feed.unreadCount }}</span>
            </span>
          </div>
        </template>

        <template v-if="feedsStore.feedsByCategory(null).length">
          <div
            class="menu-item category"
            :class="{ active: isRoute('articles') && route.query.categoryId === 'null' }"
            @click="goCategory(null)"
          >
            <span class="icon">📂</span>
            <span class="label">未分类</span>
          </div>
          <div
            v-for="feed in feedsStore.feedsByCategory(null)"
            :key="feed.id"
            class="menu-item feed"
            :class="{ active: isRoute('articles') && Number(route.query.feedId) === feed.id }"
            @click="goFeed(feed.id)"
          >
            <span class="icon">📄</span>
            <span class="label" :title="feed.title">
              {{ feed.title }} <span v-if="feed.unreadCount" class="badge">{{ feed.unreadCount }}</span>
            </span>
          </div>
        </template>

        <div class="menu-divider"></div>
        <div
          class="menu-item"
          :class="{ active: isRoute('feeds') }"
          @click="goFeeds()"
        >
          <span class="icon">🗂️</span>
          <span class="label">订阅源管理</span>
        </div>
        <div
          class="menu-item"
          :class="{ active: isRoute('categories') }"
          @click="goCategories()"
        >
          <span class="icon">🗃️</span>
          <span class="label">分类管理</span>
        </div>
      </div>

      <div class="sidebar-footer">
        <div class="menu-item" @click="goSettings()">
          <span class="icon">⚙️</span>
          <span class="label">设置</span>
        </div>
        <div class="menu-item" @click="handleLogout()">
          <span class="icon">🚪</span>
          <span class="label">退出登录</span>
        </div>
      </div>
    </aside>

    <main class="main">
      <div class="content">
        <router-view />
      </div>
    </main>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useMessage } from 'naive-ui'
import { useAuthStore } from '../stores/auth'
import { useFeedStore } from '../stores/feeds'
import { useThemeStore, type ThemeMode } from '../stores/theme'

const route = useRoute()
const router = useRouter()
const message = useMessage()
const auth = useAuthStore()
const feedsStore = useFeedStore()
const themeStore = useThemeStore()

const themeIcon = computed(() => {
  if (themeStore.mode === 'system') return '🖥️'
  return themeStore.effectiveDark ? '🌙' : '☀️'
})
const themeTitle = computed(() => {
  const map = { light: '浅色模式', dark: '深色模式', system: '跟随系统' } as const
  return `主题：${map[themeStore.mode]}`
})

const themeOptions = computed(() => [
  { label: '☀️ 浅色', key: 'light' },
  { label: '🌙 深色', key: 'dark' },
  { label: '🖥️ 跟随系统', key: 'system' }
])

function onThemeSelect(key: string) {
  if (key === 'light' || key === 'dark' || key === 'system') {
    themeStore.setMode(key as ThemeMode)
  }
}

function isRoute(name: string) {
  return route.name === name
}

function goArticles() {
  router.push({ name: 'articles' })
}
function goStarred() {
  router.push({ name: 'starred' })
}
function goSearch() {
  router.push({ name: 'search' })
}
function goFeeds() {
  router.push({ name: 'feeds' })
}
function goCategories() {
  router.push({ name: 'categories' })
}
function goSettings() {
  router.push({ name: 'settings' })
}
function goCategory(id: number | null) {
  router.push({ name: 'articles', query: { categoryId: id === null ? '' : String(id) } })
}
function goFeed(id: number) {
  router.push({ name: 'articles', query: { feedId: String(id) } })
}
function handleLogout() {
  auth.logout()
  router.push({ name: 'login' })
}

async function handleRefreshAll() {
  try {
    message.info('开始刷新所有订阅源...')
    await feedsStore.refreshAll()
    message.success('刷新完成')
  } catch (e: any) {
    message.error(e?.response?.data?.message || '刷新失败')
  }
}

onMounted(() => feedsStore.load())
</script>

<style scoped>
.sidebar-header {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 12px 16px;
  border-bottom: 1px solid var(--rss-border);
  color: var(--rss-text);
}
.sidebar-header .title {
  flex: 1;
  font-weight: 600;
  font-size: 15px;
}
.menu-list {
  flex: 1;
  overflow-y: auto;
  padding: 4px 0;
}
.menu-item {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 8px 16px;
  cursor: pointer;
  font-size: 13px;
  color: var(--rss-text);
  transition: background 0.1s;
}
.menu-item:hover {
  background: var(--rss-accent-hover-bg);
}
.menu-item.active {
  background: var(--rss-accent-bg);
  color: var(--rss-accent);
  font-weight: 500;
}
.menu-item.feed {
  padding-left: 32px;
  font-size: 12.5px;
  color: var(--rss-text-secondary);
}
.menu-item.feed.active {
  color: var(--rss-accent);
}
.menu-item .icon {
  width: 18px;
  display: inline-block;
  text-align: center;
}
.menu-item .label {
  flex: 1;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.menu-item .badge {
  display: inline-block;
  background: #f56c6c;
  color: #fff;
  font-size: 11px;
  padding: 0 6px;
  border-radius: 10px;
  margin-left: 4px;
}
.menu-divider {
  height: 1px;
  background: var(--rss-border);
  margin: 6px 0;
}
.sidebar-footer {
  border-top: 1px solid var(--rss-border);
  padding: 4px 0;
}
</style>
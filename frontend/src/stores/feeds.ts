import { defineStore } from 'pinia'
import { ref } from 'vue'
import { articlesApi, categoriesApi, feedsApi, type Category, type Feed, type PagedResult, type ArticleItem } from '../api'
import { TtlCache } from '../utils/ttlCache'

const FEEDS_TTL_MS = 5 * 60 * 1000
const CATEGORIES_TTL_MS = 5 * 60 * 1000
const ARTICLES_TTL_MS = 60 * 1000

const feedCache = new TtlCache<Feed[]>()
const categoryCache = new TtlCache<Category[]>()

function articleCacheKey(params: Record<string, unknown>): string {
  const sorted = Object.keys(params)
    .filter(k => params[k] !== undefined && params[k] !== null && params[k] !== '')
    .sort()
  return sorted.map(k => `${k}=${String(params[k])}`).join('&')
}

const articleCache = new TtlCache<PagedResult<ArticleItem>>()

function invalidateFeedCaches() {
  feedCache.invalidateMatching(() => true)
  categoryCache.invalidateMatching(() => true)
  articleCache.clear()
}

export const useFeedStore = defineStore('feeds', () => {
  const categories = ref<Category[]>([])
  const feeds = ref<Feed[]>([])
  const loading = ref(false)

  async function load(options: { force?: boolean } = {}) {
    if (loading.value && !options.force) return
    loading.value = true
    try {
      const catsPromise: Promise<Category[]> = categoryCache.fetch('list', () => categoriesApi.list(), CATEGORIES_TTL_MS)
      const feedsPromise: Promise<Feed[]> = feedCache.has('list') && !options.force
        ? Promise.resolve(feedCache.get('list') as Feed[])
        : feedCache.fetch('list', () => feedsApi.list(), FEEDS_TTL_MS)
      const [cats, fs] = await Promise.all([catsPromise, feedsPromise])
      categories.value = cats
      feeds.value = fs
    } finally {
      loading.value = false
    }
  }

  function feedsByCategory(categoryId: number | null) {
    return feeds.value.filter(f => f.categoryId === categoryId)
  }

  function categoryName(id: number | null) {
    if (id === null) return '未分类'
    return categories.value.find(c => c.id === id)?.name ?? '未分类'
  }

  function unreadTotal() {
    return feeds.value.reduce((sum, f) => sum + (f.unreadCount || 0), 0)
  }

  async function fetchArticles(params: Parameters<typeof articlesApi.list>[0]): Promise<PagedResult<ArticleItem>> {
    const key = articleCacheKey(params as Record<string, unknown>)
    return articleCache.fetch(key, () => articlesApi.list(params), ARTICLES_TTL_MS)
  }

  async function refreshFeed(id: number) {
    const added = await feedsApi.refreshOne(id)
    invalidateFeedCaches()
    await load({ force: true })
    return added
  }

  async function refreshAll() {
    await feedsApi.refreshAll()
    invalidateFeedCaches()
    await load({ force: true })
  }

  async function addFeed(url: string, categoryId: number | null) {
    await feedsApi.create(url, categoryId)
    invalidateFeedCaches()
    await load({ force: true })
  }

  async function deleteFeed(id: number) {
    await feedsApi.delete(id)
    invalidateFeedCaches()
    feeds.value = feeds.value.filter(f => f.id !== id)
  }

  async function updateFeed(id: number, body: Partial<Feed>) {
    await feedsApi.update(id, body)
    invalidateFeedCaches()
    await load({ force: true })
  }

  async function addCategory(name: string, parentId: number | null = null) {
    await categoriesApi.create(name, parentId)
    invalidateFeedCaches()
    await load({ force: true })
  }

  async function deleteCategory(id: number) {
    await categoriesApi.delete(id)
    invalidateFeedCaches()
    await load({ force: true })
  }

  async function updateCategory(id: number, name: string, parentId: number | null, sortOrder: number) {
    await categoriesApi.update(id, name, parentId, sortOrder)
    invalidateFeedCaches()
    await load({ force: true })
  }

  return {
    categories,
    feeds,
    loading,
    load,
    feedsByCategory,
    categoryName,
    unreadTotal,
    fetchArticles,
    refreshFeed,
    refreshAll,
    addFeed,
    deleteFeed,
    updateFeed,
    addCategory,
    deleteCategory,
    updateCategory
  }
})

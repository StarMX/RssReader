import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router'
import { useAuthStore } from '../stores/auth'

const routes: RouteRecordRaw[] = [
  {
    path: '/login',
    name: 'login',
    component: () => import('../views/LoginView.vue'),
    meta: { public: true }
  },
  {
    path: '/',
    component: () => import('../layouts/MainLayout.vue'),
    children: [
      {
        path: '',
        name: 'articles',
        component: () => import('../views/ArticleListView.vue')
      },
      {
        path: 'starred',
        name: 'starred',
        component: () => import('../views/ArticleListView.vue'),
        props: { starredOnly: true }
      },
      {
        path: 'feeds',
        name: 'feeds',
        component: () => import('../views/FeedsView.vue')
      },
      {
        path: 'categories',
        name: 'categories',
        component: () => import('../views/CategoriesView.vue')
      },
      {
        path: 'search',
        name: 'search',
        component: () => import('../views/SearchView.vue')
      },
      {
        path: 'settings',
        name: 'settings',
        component: () => import('../views/SettingsView.vue')
      },
      {
        path: 'articles/:id',
        name: 'article-detail',
        component: () => import('../views/ArticleDetailView.vue'),
        props: true
      }
    ]
  },
  { path: '/:pathMatch(.*)*', redirect: '/' }
]

export const router = createRouter({
  history: createWebHistory(),
  routes
})

router.beforeEach(async (to) => {
  const auth = useAuthStore()
  if (!auth.token) await auth.restore()

  if (to.meta.public) {
    if (auth.isAuthenticated && (to.name === 'login')) return { name: 'articles' }
    return true
  }

  if (!auth.isAuthenticated) {
    return { name: 'login', query: { redirect: to.fullPath } }
  }

  if (auth.token && !auth.user) {
    await auth.fetchMe()
  }

  return true
})
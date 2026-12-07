import axios from 'axios'

const api = axios.create({ baseURL: '/api' })

api.interceptors.request.use((config) => {
  const token = localStorage.getItem('rss_token')
  if (token) config.headers.Authorization = `Bearer ${token}`
  return config
})

api.interceptors.response.use(
  (resp) => resp,
  (err) => {
    if (err.response?.status === 401) {
      localStorage.removeItem('rss_token')
      if (!location.pathname.startsWith('/login')) {
        location.href = '/login'
      }
    }
    return Promise.reject(err)
  }
)

export default api

// ----- Types -----
export interface Category { id: number; name: string; parentId: number | null; sortOrder: number }
export interface Feed {
  id: number; categoryId: number | null; url: string; title: string;
  description?: string | null; siteUrl?: string | null; iconUrl?: string | null;
  pollIntervalMinutes: number; lastFetchedAt?: string | null;
  lastError?: string | null; enabled: boolean; unreadCount: number;
}
export interface ArticleItem {
  id: number; feedId: number; feedTitle: string; feedIconUrl?: string | null;
  title: string; link?: string | null; author?: string | null; excerpt?: string | null;
  publishedAt?: string | null; isRead: boolean; isStarred: boolean;
}
export interface ArticleDetail {
  id: number; feedId: number; feedTitle: string; title: string; link?: string | null;
  author?: string | null; summary?: string | null; content?: string | null;
  publishedAt?: string | null; fetchedAt: string; isRead: boolean; isStarred: boolean;
}
export interface PagedResult<T> { items: T[]; total: number; page: number; pageSize: number }

// ----- API methods -----
export const authApi = {
  login: (password: string) => api.post<{ token: string; mustChangePassword: boolean }>('/auth/login', { password }),
  me: () => api.get<{ id: number; username: string; mustChangePassword: boolean }>('/auth/me'),
  changePassword: (oldPassword: string, newPassword: string) =>
    api.post<{ token: string }>('/auth/change-password', { oldPassword, newPassword }),
  initialPasswordExists: () => api.get<{ exists: boolean }>('/initial-password')
}

export const categoriesApi = {
  list: () => api.get<Category[]>('/categories').then(r => r.data),
  create: (name: string, parentId: number | null = null) =>
    api.post<Category>('/categories', { name, parentId }).then(r => r.data),
  update: (id: number, name: string, parentId: number | null, sortOrder: number) =>
    api.put(`/categories/${id}`, { name, parentId, sortOrder }),
  delete: (id: number) => api.delete(`/categories/${id}`)
}

export const feedsApi = {
  list: () => api.get<Feed[]>('/feeds').then(r => r.data),
  create: (url: string, categoryId: number | null) =>
    api.post<{ id: number }>('/feeds', { url, categoryId }).then(r => r.data),
  update: (id: number, body: Partial<Feed>) => api.put(`/feeds/${id}`, body),
  delete: (id: number) => api.delete(`/feeds/${id}`),
  refreshAll: (force = true) => api.post('/feeds/refresh', null, { params: { force } }),
  refreshOne: (id: number, force = true) => api.post<{ added: number }>(`/feeds/${id}/refresh`, null, { params: { force } }).then(r => r.data)
}

export const articlesApi = {
  list: (params: {
    feedId?: number; categoryId?: number;
    unreadOnly?: boolean; starredOnly?: boolean;
    page?: number; pageSize?: number
  }) => api.get<PagedResult<ArticleItem>>('/articles', { params }).then(r => r.data),
  get: (id: number) => api.get<ArticleDetail>(`/articles/${id}`).then(r => r.data),
  markRead: (id: number) => api.post(`/articles/${id}/read`),
  markUnread: (id: number) => api.delete(`/articles/${id}/read`),
  markAllRead: (feedId?: number, categoryId?: number) =>
    api.post<{ affected: number }>('/articles/read-all', null, { params: { feedId, categoryId } }),
  star: (id: number) => api.post(`/articles/${id}/star`),
  unstar: (id: number) => api.delete(`/articles/${id}/star`),
  search: (q: string, page = 1, pageSize = 30) =>
    api.get<PagedResult<ArticleItem>>('/articles/search', { params: { q, page, pageSize } }).then(r => r.data)
}

export const opmlApi = {
  exportUrl: () => '/api/opml/export',
  import: (file: File) => {
    const fd = new FormData()
    fd.append('file', file)
    return api.post<{ categoriesCreated: number; feedsCreated: number }>('/opml/import', fd, {
      headers: { 'Content-Type': 'multipart/form-data' }
    })
  }
}
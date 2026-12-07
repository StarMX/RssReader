import { defineStore } from 'pinia'
import { ref, computed } from 'vue'
import { authApi } from '../api'

export const useAuthStore = defineStore('auth', () => {
  const token = ref<string | null>(localStorage.getItem('rss_token'))
  const user = ref<{ id: number; username: string; mustChangePassword: boolean } | null>(null)

  const isAuthenticated = computed(() => !!token.value)
  const mustChangePassword = computed(() => user.value?.mustChangePassword ?? false)

  function setToken(t: string | null) {
    token.value = t
    if (t) localStorage.setItem('rss_token', t)
    else localStorage.removeItem('rss_token')
  }

  async function login(password: string) {
    const { data } = await authApi.login(password)
    setToken(data.token)
    await fetchMe()
    return data.mustChangePassword
  }

  async function fetchMe() {
    if (!token.value) return
    try {
      const { data } = await authApi.me()
      user.value = data
    } catch {
      setToken(null)
      user.value = null
    }
  }

  async function changePassword(oldPassword: string, newPassword: string) {
    const { data } = await authApi.changePassword(oldPassword, newPassword)
    setToken(data.token)
    if (user.value) user.value = { ...user.value, mustChangePassword: false }
  }

  function logout() {
    setToken(null)
    user.value = null
  }

  async function restore() {
    if (token.value) await fetchMe()
  }

  return {
    token,
    user,
    isAuthenticated,
    mustChangePassword,
    login,
    logout,
    fetchMe,
    changePassword,
    restore
  }
})
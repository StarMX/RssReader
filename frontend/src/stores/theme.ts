import { defineStore } from 'pinia'
import { computed, ref, watch } from 'vue'

export type ThemeMode = 'light' | 'dark' | 'system'

const STORAGE_KEY = 'rss_theme'

function readStored(): ThemeMode {
  try {
    const v = localStorage.getItem(STORAGE_KEY)
    if (v === 'light' || v === 'dark' || v === 'system') return v
  } catch {}
  return 'system'
}

function systemPrefersDark(): boolean {
  return typeof window !== 'undefined'
    && window.matchMedia
    && window.matchMedia('(prefers-color-scheme: dark)').matches
}

export const useThemeStore = defineStore('theme', () => {
  const mode = ref<ThemeMode>(readStored())
  const isDark = ref<boolean>(systemPrefersDark())

  const effectiveDark = computed(() => {
    if (mode.value === 'system') return isDark.value
    return mode.value === 'dark'
  })

  function applyClass(dark: boolean) {
    if (typeof document === 'undefined') return
    document.documentElement.classList.toggle('dark', dark)
    document.documentElement.style.colorScheme = dark ? 'dark' : 'light'
  }

  function setMode(next: ThemeMode) {
    mode.value = next
    try { localStorage.setItem(STORAGE_KEY, next) } catch {}
  }

  function toggle() {
    // From current effective state: toggle to the opposite explicit mode
    setMode(effectiveDark.value ? 'light' : 'dark')
  }

  // Initialize on store creation
  applyClass(effectiveDark.value)

  // React to mode changes
  watch(mode, () => applyClass(effectiveDark.value))
  watch(effectiveDark, (v) => applyClass(v))

  // Listen to system preference changes when in 'system' mode
  if (typeof window !== 'undefined' && window.matchMedia) {
    const mql = window.matchMedia('(prefers-color-scheme: dark)')
    const handler = (e: MediaQueryListEvent) => {
      isDark.value = e.matches
    }
    mql.addEventListener?.('change', handler)
  }

  return { mode, isDark, effectiveDark, setMode, toggle }
})
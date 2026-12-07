<template>
  <n-config-provider :theme="naiveTheme">
    <n-loading-bar-provider>
      <n-dialog-provider>
        <n-notification-provider>
          <n-message-provider>
            <router-view />
          </n-message-provider>
        </n-notification-provider>
      </n-dialog-provider>
    </n-loading-bar-provider>
  </n-config-provider>
</template>

<script setup lang="ts">
import { computed, onMounted } from 'vue'
import { darkTheme, lightTheme } from 'naive-ui'
import { useAuthStore } from './stores/auth'
import { useThemeStore } from './stores/theme'

const auth = useAuthStore()
const themeStore = useThemeStore()

const naiveTheme = computed(() => themeStore.effectiveDark ? darkTheme : lightTheme)

onMounted(() => auth.restore())
</script>
import { createApp } from 'vue'
import 'vue-sonner/style.css'
import './style.css'
import App from './App.vue'
import router from './router'
import { client } from '@/api/client.gen'
import { initTheme } from '@/composables/useTheme'

initTheme()

client.setConfig({ baseUrl: import.meta.env.VITE_API_BASE_URL ?? '' })

createApp(App).use(router).mount('#app')

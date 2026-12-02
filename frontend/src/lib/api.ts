import axios, { AxiosError, type InternalAxiosRequestConfig } from 'axios'
import { tokenStore } from './tokenStore'
import type { AuthResponse, ProblemDetails } from './types'

// Same-origin '/api' (proxied by Vercel) by default. Set VITE_API_URL (e.g. https://your-api.onrender.com/api) to call the API directly,
// which skips Vercel's firewall/proxy limits. The API must then allow this site in its Cors:Origins setting.
const API_URL = (import.meta.env.VITE_API_URL as string | undefined)?.replace(/\/+$/, '') || '/api'

export const api = axios.create({ baseURL: API_URL })

api.interceptors.request.use((config) => {
  const token = tokenStore.get()?.accessToken
  if (token) config.headers.Authorization = `Bearer ${token}`
  return config
})

// Share one in-flight refresh between concurrent 401s.
let refreshing: Promise<string | null> | null = null

async function refreshAccessToken(): Promise<string | null> {
  const refreshToken = tokenStore.get()?.refreshToken
  if (!refreshToken) return null
  try {
    const { data } = await axios.post<AuthResponse>(`${API_URL}/auth/refresh`, { refreshToken })
    tokenStore.set(data)
    return data.accessToken
  } catch {
    tokenStore.clear()
    return null
  }
}

api.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const original = error.config as (InternalAxiosRequestConfig & { _retried?: boolean }) | undefined
    const isAuthCall = original?.url?.startsWith('/auth/')

    if (error.response?.status === 401 && original && !original._retried && !isAuthCall) {
      original._retried = true
      refreshing ??= refreshAccessToken().finally(() => {
        refreshing = null
      })
      const token = await refreshing
      if (token) {
        original.headers.Authorization = `Bearer ${token}`
        return api(original)
      }
    }
    return Promise.reject(error)
  },
)

export function getProblem(error: unknown): ProblemDetails | null {
  if (error instanceof AxiosError && error.response?.data && typeof error.response.data === 'object') {
    return error.response.data as ProblemDetails
  }
  return null
}

export function getErrorMessage(error: unknown): string {
  const problem = getProblem(error)
  if (problem?.title) return problem.title
  if (error instanceof AxiosError && !error.response) return 'Cannot reach the server. Please try again.'
  return 'Something went wrong. Please try again.'
}

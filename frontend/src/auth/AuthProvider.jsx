import { useCallback, useEffect, useState } from 'react'
import { apiRequest } from '../api'
import { AuthContext } from './AuthContext'

const tokenStorageKey = 'taskManagementToken'

function tokenExpiration(token) {
  try {
    const payload = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')
    const { exp } = JSON.parse(atob(payload))
    if (typeof exp !== 'number' || !Number.isFinite(exp)) throw new Error('Invalid expiration')
    return exp * 1000
  } catch {
    throw new Error('Your session is invalid. Please log in again.')
  }
}

function validateProfile(profile) {
  if (!profile?.id || typeof profile.userName !== 'string' || typeof profile.email !== 'string'
    || !Array.isArray(profile.roles) || !profile.roles.every((role) => typeof role === 'string')) {
    throw new Error('The server returned an invalid profile. Please try again.')
  }
  return profile
}

export default function AuthProvider({ children }) {
  const [token, setToken] = useState('')
  const [user, setUser] = useState(null)
  const [loading, setLoading] = useState(true)
  const [notice, setNotice] = useState('')

  const logout = useCallback((message = '') => {
    let storageError = ''
    try {
      sessionStorage.removeItem(tokenStorageKey)
    } catch {
      storageError = 'Browser session storage is unavailable. Close this tab to end the stored session.'
    }
    setToken('')
    setUser(null)
    setNotice(message || storageError)
  }, [])

  useEffect(() => {
    const controller = new AbortController()
    async function restoreSession() {
      try {
        const storedToken = sessionStorage.getItem(tokenStorageKey)
        if (!storedToken) return
        if (tokenExpiration(storedToken) <= Date.now()) {
          logout('Your session has expired. Please log in again.')
          return
        }
        const profile = await apiRequest('/auth/profile', { token: storedToken, signal: controller.signal })
        if (!controller.signal.aborted) {
          setUser(validateProfile(profile))
          setToken(storedToken)
        }
      } catch (error) {
        if (!controller.signal.aborted) {
          logout(error.status === 401 ? 'Your session is no longer valid. Please log in again.' : error.message)
        }
      } finally {
        if (!controller.signal.aborted) setLoading(false)
      }
    }
    restoreSession()
    return () => controller.abort()
  }, [logout])

  useEffect(() => {
    if (!token) return
    const remaining = tokenExpiration(token) - Date.now()
    const timer = setTimeout(() => logout('Your session has expired. Please log in again.'), Math.max(0, remaining))
    return () => clearTimeout(timer)
  }, [token, logout])

  async function login(userName, password) {
    const result = await apiRequest('/auth/login', { method: 'POST', body: { userName, password } })
    if (typeof result?.token !== 'string' || tokenExpiration(result.token) <= Date.now()) {
      throw new Error('The server returned an invalid session. Please try again.')
    }
    const profile = validateProfile(await apiRequest('/auth/profile', { token: result.token }))
    try {
      sessionStorage.setItem(tokenStorageKey, result.token)
    } catch {
      throw new Error('Enable browser session storage to log in.')
    }
    setNotice('')
    setUser(profile)
    setToken(result.token)
  }

  const request = useCallback(async (path, options = {}) => {
    try {
      return await apiRequest(path, { ...options, token })
    } catch (error) {
      if (error.status === 401) logout('Your session is no longer valid. Please log in again.')
      throw error
    }
  }, [token, logout])

  const refreshProfile = useCallback(async (signal) => {
    const profile = validateProfile(await request('/auth/profile', { signal }))
    if (!signal?.aborted) setUser(profile)
  }, [request])

  return (
    <AuthContext.Provider value={{ user, loading, notice, login, logout, refreshProfile, request }}>
      {children}
    </AuthContext.Provider>
  )
}

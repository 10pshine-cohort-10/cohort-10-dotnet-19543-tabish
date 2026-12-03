const apiUrl = (import.meta.env.VITE_API_URL ?? '').trim().replace(/\/+$/, '')

function errorMessage(data, status) {
  if (status >= 500) return 'The server could not complete the request. Please try again.'
  const errors = Array.isArray(data?.errors) ? data.errors : Object.values(data?.errors ?? {}).flat()
  const messages = errors.filter((message) => typeof message === 'string')
  return messages.join(' ') || data?.message || data?.detail || `Request failed (${status}).`
}

export async function apiRequest(path, { method = 'GET', body, token, signal } = {}) {
  if (!/^https?:\/\//i.test(apiUrl)) {
    throw new Error('Set VITE_API_URL in frontend/.env to the backend API URL.')
  }
  let response
  let text
  try {
    response = await fetch(`${apiUrl}${path}`, {
      method,
      headers: {
        ...(body !== undefined && { 'Content-Type': 'application/json' }),
        ...(token && { Authorization: `Bearer ${token}` }),
      },
      body: body === undefined ? undefined : JSON.stringify(body),
      signal,
    })
    text = await response.text()
  } catch (error) {
    if (error.name === 'AbortError') throw error
    throw new Error('Cannot reach the server. Check your connection and try again.')
  }
  let data = null
  try {
    data = text ? JSON.parse(text) : null
  } catch {
    const error = new Error('The server returned an unexpected response. Please try again.')
    error.status = response.status
    throw error
  }
  if (!response.ok) {
    const error = new Error(errorMessage(data, response.status))
    error.status = response.status
    throw error
  }
  return data
}

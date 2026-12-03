import { useState } from 'react'
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'

export default function LoginPage() {
  const { user, login, notice } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [error, setError] = useState('')
  const [submitting, setSubmitting] = useState(false)
  if (user) return <Navigate to="/dashboard" replace />

  async function handleSubmit(event) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const userName = String(form.get('userName') ?? '').trim()
    const password = String(form.get('password') ?? '')
    setError('')
    if (!userName || !password.trim()) {
      setError('Enter your username and password.')
      return
    }
    setSubmitting(true)
    try {
      await login(userName, password)
      navigate('/dashboard', { replace: true })
    } catch (error) {
      setError(error.message)
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <main className="auth-page">
      <section className="auth-card" aria-labelledby="login-title">
        <p className="brand">10Pearls Shine</p>
        <h1 id="login-title">Log in</h1>
        <p className="intro">Welcome to Task Management Tool.</p>
        {location.state?.registered && <p className="success" role="status">Account created. You can now log in.</p>}
        {notice && <p className="message" role="status">{notice}</p>}
        {error && <p className="error" role="alert">{error}</p>}
        <form onSubmit={handleSubmit} aria-busy={submitting}>
          <fieldset disabled={submitting}>
            <label htmlFor="username">Username</label>
            <input id="username" name="userName" autoComplete="username" required maxLength={256} />
            <label htmlFor="password">Password</label>
            <input id="password" name="password" type="password" autoComplete="current-password" required maxLength={128} />
            <button type="submit">{submitting ? 'Logging in…' : 'Log in'}</button>
          </fieldset>
        </form>
        <p className="form-footer">New here? <Link to="/signup">Create an account</Link></p>
      </section>
    </main>
  )
}

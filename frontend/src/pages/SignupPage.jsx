import { useState } from 'react'
import { Link, Navigate, useNavigate } from 'react-router-dom'
import { apiRequest } from '../api'
import { useAuth } from '../auth/AuthContext'

export default function SignupPage() {
  const { user } = useAuth()
  const navigate = useNavigate()
  const [error, setError] = useState('')
  const [submitting, setSubmitting] = useState(false)
  if (user) return <Navigate to="/dashboard" replace />

  async function handleSubmit(event) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const userName = String(form.get('userName') ?? '').trim()
    const email = String(form.get('email') ?? '').trim()
    const password = String(form.get('password') ?? '')
    const confirmation = String(form.get('confirmation') ?? '')
    setError('')
    if (!userName || !email || !password.trim() || !confirmation) {
      setError('Complete all fields.')
      return
    }
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
      setError('Enter a valid email address.')
      return
    }
    if (password.length < 6 || password.length > 128 || !/[A-Z]/.test(password)
      || !/[a-z]/.test(password) || !/[0-9]/.test(password) || !/[^a-zA-Z0-9]/.test(password)) {
      setError('Use 6–128 characters with uppercase, lowercase, a number, and a symbol.')
      return
    }
    if (password !== confirmation) {
      setError('Passwords do not match.')
      return
    }
    setSubmitting(true)
    try {
      await apiRequest('/auth/register', { method: 'POST', body: { userName, email, password } })
      navigate('/login', { replace: true, state: { registered: true } })
    } catch (error) {
      setError(error.message)
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <main className="auth-page">
      <section className="auth-card" aria-labelledby="signup-title">
        <p className="brand">10Pearls Shine</p>
        <h1 id="signup-title">Create an account</h1>
        <p className="intro">Sign up to access your workspace.</p>
        {error && <p className="error" role="alert">{error}</p>}
        <form onSubmit={handleSubmit} aria-busy={submitting}>
          <fieldset disabled={submitting}>
            <label htmlFor="username">Username</label>
            <input id="username" name="userName" autoComplete="username" required maxLength={256} />
            <label htmlFor="email">Email</label>
            <input id="email" name="email" type="email" autoComplete="email" required maxLength={256} />
            <label htmlFor="password">Password</label>
            <input id="password" name="password" type="password" autoComplete="new-password" required maxLength={128} aria-describedby="password-help" />
            <p id="password-help" className="field-help">Use 6–128 characters with uppercase, lowercase, a number, and a symbol.</p>
            <label htmlFor="confirmation">Confirm password</label>
            <input id="confirmation" name="confirmation" type="password" autoComplete="new-password" required maxLength={128} />
            <button type="submit">{submitting ? 'Creating account…' : 'Sign up'}</button>
          </fieldset>
        </form>
        <p className="form-footer">Already registered? <Link to="/login">Log in</Link></p>
      </section>
    </main>
  )
}

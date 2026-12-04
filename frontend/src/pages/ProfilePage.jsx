import { useEffect, useState } from 'react'
import { useAuth } from '../auth/AuthContext'

export default function ProfilePage() {
  const { user, logout, refreshProfile } = useAuth()
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    async function loadProfile() {
      setLoading(true)
      setError('')
      try {
        await refreshProfile(controller.signal)
      } catch (error) {
        if (!controller.signal.aborted) setError(error.message)
      } finally {
        if (!controller.signal.aborted) setLoading(false)
      }
    }
    loadProfile()
    return () => controller.abort()
  }, [attempt, refreshProfile])

  return (
    <section className="content-card" aria-labelledby="profile-title">
      <h1 id="profile-title">Your profile</h1>
      {loading ? <p role="status">Loading profile…</p> : error ? (
        <>
          <p className="error" role="alert">{error}</p>
          <button onClick={() => setAttempt(attempt + 1)}>Try again</button>
        </>
      ) : (
        <dl className="profile-details">
          <dt>Username</dt><dd>{user?.userName}</dd>
          <dt>Email</dt><dd>{user?.email}</dd>
          <dt>Role</dt><dd>{user?.roles.join(', ') || 'No role assigned'}</dd>
        </dl>
      )}
      <button className="secondary" onClick={() => logout()}>Log out</button>
    </section>
  )
}

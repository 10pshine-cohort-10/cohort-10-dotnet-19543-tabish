import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { taskError, taskStatuses, validateTask } from '../tasks'

export default function DashboardPage() {
  const { user, request } = useAuth()
  const [counts, setCounts] = useState(null)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    async function loadCounts() {
      setCounts(null)
      setError('')
      try {
        const tasks = await request('/tasks', { signal: controller.signal })
        if (!Array.isArray(tasks)) throw new Error('The server returned an invalid task list. Please try again.')
        const statusCounts = taskStatuses.map(() => 0)
        for (const task of tasks) {
          validateTask(task)
          statusCounts[task.status] += 1
        }
        if (!controller.signal.aborted) setCounts([tasks.length, ...statusCounts])
      } catch (error) {
        if (!controller.signal.aborted) setError(taskError(error))
      }
    }
    loadCounts()
    return () => controller.abort()
  }, [request, attempt])

  const labels = ['Total Tasks', 'Pending Tasks', 'In Progress Tasks', 'Completed Tasks']

  return (
    <section className="content-card" aria-labelledby="dashboard-title">
      <h1 id="dashboard-title">Dashboard</h1>
      <p className="dashboard-welcome">Welcome, {user.userName}.</p>
      {error ? <div>
        <p className="error" role="alert">{error}</p>
        <button className="secondary" onClick={() => setAttempt(attempt + 1)}>Try again</button>
      </div> : counts === null ? <p role="status">Loading dashboard...</p> : (
        <div className="dashboard-summary">
          {labels.map((label, index) => (
            <section className={`dashboard-card ${index === 0 ? 'dashboard-total' : `status-${index - 1}`}`} key={label} aria-label={label}>
              <h2>{label}</h2>
              <p className="dashboard-count">{counts[index]}</p>
            </section>
          ))}
        </div>
      )}
      <div className="task-actions dashboard-actions">
        <Link to="/tasks">View tasks</Link>
        <Link className="button-link" to="/tasks/new">Create Task</Link>
      </div>
    </section>
  )
}

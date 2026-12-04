import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import DeleteTaskButton from '../components/DeleteTaskButton'
import { assigneeName, canManageTask, formatDueDate, taskError, taskPriorities, taskStatuses, validateTask, validateUsers } from '../tasks'

export default function TasksPage() {
  const { user, request } = useAuth()
  const isAdmin = user.roles.includes('Admin')
  const [tasks, setTasks] = useState([])
  const [users, setUsers] = useState([])
  const [status, setStatus] = useState('')
  const [priority, setPriority] = useState('')
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    async function loadTasks() {
      setLoading(true)
      setError('')
      setTasks([])
      try {
        const filters = new URLSearchParams()
        if (status !== '') filters.set('status', status)
        if (priority !== '') filters.set('priority', priority)
        const [results, activeUsers] = await Promise.all([
          request(`/tasks?${filters}`, { signal: controller.signal }),
          isAdmin ? request('/users', { signal: controller.signal }) : [],
        ])
        if (!Array.isArray(results)) throw new Error('The server returned an invalid task list.')
        const checkedTasks = results.map(validateTask)
        const checkedUsers = validateUsers(activeUsers)
        if (!controller.signal.aborted) {
          setTasks(checkedTasks)
          setUsers(checkedUsers)
        }
      } catch (error) {
        if (!controller.signal.aborted) setError(taskError(error))
      } finally {
        if (!controller.signal.aborted) setLoading(false)
      }
    }
    loadTasks()
    return () => controller.abort()
  }, [status, priority, attempt, request, isAdmin])

  return (
    <section className="content-card" aria-labelledby="tasks-title">
      <div className="page-heading">
        <h1 id="tasks-title">Tasks</h1>
        <Link className="button-link" to="/tasks/new">Create Task</Link>
      </div>
      <div className="task-filters">
        <div>
          <label htmlFor="status-filter">Status</label>
          <select id="status-filter" value={status} onChange={(event) => setStatus(event.target.value)}>
            <option value="">All statuses</option>
            {taskStatuses.map((label, value) => <option key={value} value={value}>{label}</option>)}
          </select>
        </div>
        <div>
          <label htmlFor="priority-filter">Priority</label>
          <select id="priority-filter" value={priority} onChange={(event) => setPriority(event.target.value)}>
            <option value="">All priorities</option>
            {taskPriorities.map((label, value) => <option key={value} value={value}>{label}</option>)}
          </select>
        </div>
        <button className="secondary" onClick={() => { setStatus(''); setPriority('') }}>Clear filters</button>
      </div>
      {error && <div>
        <p className="error" role="alert">{error}</p>
        <button className="secondary" onClick={() => setAttempt(attempt + 1)}>Reload tasks</button>
      </div>}
      {loading ? <p role="status">Loading tasks...</p> : tasks.length === 0 ? (
        !error && <p role="status">{status !== '' || priority !== '' ? 'No tasks match these filters.' : 'No active tasks to display.'}</p>
      ) : (
        <table className="task-table">
          <caption className="visually-hidden">Active tasks</caption>
          <thead><tr>
            {['Title', 'Status', 'Priority', 'Category', 'Due date', 'Assigned user', 'Actions'].map((heading) => (
              <th key={heading} scope="col">{heading}</th>
            ))}
          </tr></thead>
          <tbody>{tasks.map((task) => <tr key={task.id}>
            <td data-label="Title"><Link to={`/tasks/${task.id}`}>{task.title}</Link></td>
            <td data-label="Status"><span className={`task-badge status-${task.status}`}>{taskStatuses[task.status]}</span></td>
            <td data-label="Priority"><span className={`task-badge priority-${task.priority}`}>{taskPriorities[task.priority]}</span></td>
            <td data-label="Category">{task.category || 'Not set'}</td>
            <td data-label="Due date">{formatDueDate(task.dueDate)}</td>
            <td data-label="Assigned user">{assigneeName(task, users, user)}</td>
            <td data-label="Actions">
              <div className="row-actions">
                <Link to={`/tasks/${task.id}`}>View</Link>
                {canManageTask(task, user) && <>
                  <Link to={`/tasks/${task.id}/edit`}>Edit</Link>
                  <DeleteTaskButton
                    task={task}
                    onDeleted={(id) => setTasks((current) => current.filter((item) => item.id !== id))}
                    onError={setError}
                  />
                </>}
              </div>
            </td>
          </tr>)}</tbody>
        </table>
      )}
    </section>
  )
}

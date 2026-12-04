import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import DeleteTaskButton from '../components/DeleteTaskButton'
import { assigneeName, canManageTask, formatDueDate, taskError, taskPriorities, taskStatuses, validateTask, validateUsers, validTaskId } from '../tasks'

export default function TaskDetailsPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const { user, request } = useAuth()
  const isAdmin = user.roles.includes('Admin')
  const [task, setTask] = useState(null)
  const [users, setUsers] = useState([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    async function loadTask() {
      setLoading(true)
      setTask(null)
      setError('')
      try {
        if (!validTaskId(id)) throw new Error('Invalid task ID.')
        const [result, activeUsers] = await Promise.all([
          request(`/tasks/${id}`, { signal: controller.signal }),
          isAdmin ? request('/users', { signal: controller.signal }) : [],
        ])
        const checkedTask = validateTask(result)
        const checkedUsers = validateUsers(activeUsers)
        if (!controller.signal.aborted) {
          setTask(checkedTask)
          setUsers(checkedUsers)
        }
      } catch (error) {
        if (!controller.signal.aborted) setError(taskError(error))
      } finally {
        if (!controller.signal.aborted) setLoading(false)
      }
    }
    loadTask()
    return () => controller.abort()
  }, [id, request, isAdmin, attempt])

  return (
    <section className="content-card" aria-labelledby="task-title">
      <Link to="/tasks">Back to Tasks</Link>
      <h1 id="task-title" className="task-title">{task?.title || 'Task details'}</h1>
      {error && <p className="error" role="alert">{error}</p>}
      {loading ? <p role="status">Loading task...</p> : task ? <>
        <dl className="task-details">
          <dt>Description</dt><dd className="task-description">{task.description || 'Not set'}</dd>
          <dt>Status</dt><dd>{taskStatuses[task.status]}</dd>
          <dt>Priority</dt><dd>{taskPriorities[task.priority]}</dd>
          <dt>Category</dt><dd>{task.category || 'Not set'}</dd>
          <dt>Due date</dt><dd>{formatDueDate(task.dueDate)}</dd>
          <dt>Assigned user</dt><dd>{assigneeName(task, users, user)}</dd>
        </dl>
        {canManageTask(task, user) && <div className="task-actions">
          <Link className="button-link" to={`/tasks/${task.id}/edit`}>Edit task</Link>
          <DeleteTaskButton task={task} onDeleted={() => navigate('/tasks', { replace: true })} onError={setError} />
        </div>}
      </> : <button className="secondary" onClick={() => setAttempt(attempt + 1)}>Try again</button>}
    </section>
  )
}

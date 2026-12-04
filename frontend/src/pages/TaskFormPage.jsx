import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { canManageTask, dateInput, taskError, taskPriorities, taskStatuses, validateTask, validateUsers, validDueDate, validTaskId } from '../tasks'

const emptyForm = { title: '', description: '', status: 0, priority: 0, category: '', dueDate: '', assignedUserId: '' }

function formError(form, isAdmin, users) {
  if (!form.title.trim()) return 'Title is required.'
  if (form.title.length > 200) return 'Title must be 200 characters or fewer.'
  if (form.description.length > 2000) return 'Description must be 2000 characters or fewer.'
  if (form.category.length > 100) return 'Category must be 100 characters or fewer.'
  if (!Number.isInteger(form.status) || !taskStatuses[form.status]) return 'Choose a valid status.'
  if (!Number.isInteger(form.priority) || !taskPriorities[form.priority]) return 'Choose a valid priority.'
  if (form.dueDate && !validDueDate(form.dueDate)) return 'Enter a valid due date and time.'
  if (isAdmin && !users.some((user) => user.id === form.assignedUserId)) return 'Choose an active assigned user.'
  return ''
}

export default function TaskFormPage() {
  const { id } = useParams()
  const editing = id !== undefined
  const { user, request } = useAuth()
  const isAdmin = user.roles.includes('Admin')
  const navigate = useNavigate()
  const [form, setForm] = useState(emptyForm)
  const [originalTask, setOriginalTask] = useState(null)
  const [users, setUsers] = useState([])
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [loadError, setLoadError] = useState('')
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    async function loadForm() {
      setLoading(true)
      setLoadError('')
      setError('')
      try {
        if (editing && !validTaskId(id)) throw new Error('Invalid task ID.')
        const [result, activeUsers] = await Promise.all([
          editing ? request(`/tasks/${id}`, { signal: controller.signal }) : null,
          isAdmin ? request('/users', { signal: controller.signal }) : [],
        ])
        const task = editing ? validateTask(result) : null
        if (task && !canManageTask(task, user)) throw new Error('You do not have permission to edit this task.')
        const checkedUsers = validateUsers(activeUsers)
        if (!controller.signal.aborted) {
          setUsers(checkedUsers)
          setOriginalTask(task)
          setForm(task ? {
            title: task.title, description: task.description ?? '', status: task.status,
            priority: task.priority, category: task.category ?? '', dueDate: dateInput(task.dueDate),
            assignedUserId: task.assignedUserId ?? '',
          } : { ...emptyForm, assignedUserId: isAdmin ? '' : user.id })
        }
      } catch (error) {
        if (!controller.signal.aborted) setLoadError(taskError(error))
      } finally {
        if (!controller.signal.aborted) setLoading(false)
      }
    }
    loadForm()
    return () => controller.abort()
  }, [id, editing, request, isAdmin, user, attempt])

  function handleChange(event) {
    const { name, value } = event.target
    setForm((current) => ({ ...current, [name]: name === 'status' || name === 'priority' ? Number(value) : value }))
  }

  async function handleSubmit(event) {
    event.preventDefault()
    if (saving) return
    const validationError = formError(form, isAdmin, users)
    setError(validationError)
    if (validationError) return
    setSaving(true)
    try {
      let dueDate = null
      if (form.dueDate) {
        dueDate = originalTask && form.dueDate === dateInput(originalTask.dueDate)
          ? originalTask.dueDate : `${form.dueDate}${form.dueDate.length === 16 ? ':00' : ''}`
      }
      const result = await request(editing ? `/tasks/${id}` : '/tasks', {
        method: editing ? 'PUT' : 'POST',
        body: {
          title: form.title.trim(), description: form.description.trim() || null,
          status: form.status, priority: form.priority, category: form.category.trim() || null,
          dueDate, assignedUserId: isAdmin ? form.assignedUserId : user.id,
        },
      })
      navigate(`/tasks/${validateTask(result).id}`, { replace: true })
    } catch (error) {
      setError(taskError(error))
    } finally {
      setSaving(false)
    }
  }

  return (
    <section className="content-card task-form-card" aria-labelledby="task-form-title">
      <h1 id="task-form-title">{editing ? 'Edit task' : 'Create task'}</h1>
      {loading ? <p role="status">Loading task form...</p> : loadError ? <>
        <p className="error" role="alert">{loadError}</p>
        <div className="task-actions"><button className="secondary" onClick={() => setAttempt(attempt + 1)}>Try again</button><Link to="/tasks">Back to Tasks</Link></div>
      </> : <>
        {error && <p className="error" role="alert">{error}</p>}
        <form className="task-form" onSubmit={handleSubmit} aria-busy={saving}>
          <fieldset disabled={saving}>
            <label htmlFor="task-title-input">Title</label>
            <input id="task-title-input" name="title" value={form.title} onChange={handleChange} required maxLength={200} />
            <label htmlFor="task-description">Description</label>
            <textarea id="task-description" name="description" value={form.description} onChange={handleChange} maxLength={2000} rows={4} />
            <div className="form-columns">
              <div>
                <label htmlFor="task-status">Status</label>
                <select id="task-status" name="status" value={form.status} onChange={handleChange}>
                  {taskStatuses.map((label, value) => <option key={value} value={value}>{label}</option>)}
                </select>
              </div>
              <div>
                <label htmlFor="task-priority">Priority</label>
                <select id="task-priority" name="priority" value={form.priority} onChange={handleChange}>
                  {taskPriorities.map((label, value) => <option key={value} value={value}>{label}</option>)}
                </select>
              </div>
            </div>
            <label htmlFor="task-category">Category</label>
            <input id="task-category" name="category" value={form.category} onChange={handleChange} maxLength={100} />
            <label htmlFor="task-due-date">Due date and time</label>
            <input id="task-due-date" name="dueDate" type="datetime-local" min="0001-01-01T00:00" max="9999-12-31T23:59:59" step="1" value={form.dueDate} onChange={handleChange} />
            {isAdmin ? <>
              <label htmlFor="task-assignee">Assigned user</label>
              <select id="task-assignee" name="assignedUserId" value={form.assignedUserId} onChange={handleChange} required>
                <option value="">Choose an active user</option>
                {form.assignedUserId && !users.some((item) => item.id === form.assignedUserId) && (
                  <option value={form.assignedUserId} disabled>Unavailable user - choose an active user</option>
                )}
                {users.map((item) => <option key={item.id} value={item.id}>{item.userName || item.id}</option>)}
              </select>
            </> : <p>Assigned to: <strong>{user.userName}</strong></p>}
            <div className="task-actions">
              <button type="submit">{saving ? 'Saving...' : 'Save task'}</button>
              <button className="secondary" type="button" onClick={() => navigate('/tasks')}>Cancel</button>
            </div>
          </fieldset>
        </form>
      </>}
    </section>
  )
}

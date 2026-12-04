import { useState } from 'react'
import { useAuth } from '../auth/AuthContext'
import { taskError } from '../tasks'

export default function DeleteTaskButton({ task, onDeleted, onError }) {
  const { request } = useAuth()
  const [deleting, setDeleting] = useState(false)

  async function handleDelete() {
    if (deleting || !window.confirm('Delete this task? It will be removed from your active tasks.')) return
    setDeleting(true)
    onError('')
    try {
      await request(`/tasks/${task.id}`, { method: 'DELETE' })
      onDeleted(task.id)
    } catch (error) {
      onError(taskError(error))
    } finally {
      setDeleting(false)
    }
  }

  return (
    <button className="danger" disabled={deleting} onClick={handleDelete} aria-label={`Delete task: ${task.title}`}>
      {deleting ? 'Deleting...' : 'Delete'}
    </button>
  )
}

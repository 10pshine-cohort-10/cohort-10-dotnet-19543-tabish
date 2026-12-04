export const taskStatuses = ['Pending', 'In progress', 'Completed']
export const taskPriorities = ['Low', 'Medium', 'High']
const maximumTaskId = 2147483647

export function validTaskId(id) {
  return /^\d+$/.test(String(id)) && Number.isSafeInteger(Number(id))
    && Number(id) > 0 && Number(id) <= maximumTaskId
}

export function validateTask(task) {
  const optionalText = (value) => value == null || typeof value === 'string'
  if (!task || !validTaskId(task.id) || typeof task.title !== 'string'
    || !Number.isInteger(task.status) || !taskStatuses[task.status]
    || !Number.isInteger(task.priority) || !taskPriorities[task.priority]
    || ![task.description, task.category, task.dueDate, task.assignedUserId, task.createdByUserId].every(optionalText)) {
    throw new Error('The server returned invalid task data. Please try again.')
  }
  return task
}

export function validateUsers(users) {
  if (!Array.isArray(users) || !users.every((user) => typeof user?.id === 'string'
    && user.id && (user.userName == null || typeof user.userName === 'string'))) {
    throw new Error('The server returned an invalid user list. Please try again.')
  }
  return users
}

export function canManageTask(task, user) {
  return user.roles.includes('Admin') || task.assignedUserId === user.id
}

export function assigneeName(task, users, currentUser) {
  if (!task.assignedUserId) return 'Unassigned'
  if (task.assignedUserId === currentUser.id) return currentUser.userName
  return users.find((user) => user.id === task.assignedUserId)?.userName || 'Unavailable user'
}

export function dateInput(value) {
  return typeof value === 'string' ? value.slice(0, 19) : ''
}

export function validDueDate(value) {
  const match = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})(?::(\d{2}))?$/.exec(value)
  if (!match || Number(match[1]) < 1) return false
  const date = new Date(value)
  return Number.isFinite(date.getTime()) && date.getFullYear() === Number(match[1])
    && date.getMonth() + 1 === Number(match[2]) && date.getDate() === Number(match[3])
    && date.getHours() === Number(match[4]) && date.getMinutes() === Number(match[5])
    && date.getSeconds() === Number(match[6] ?? 0)
}

export function formatDueDate(value) {
  if (!value) return 'Not set'
  const input = dateInput(value)
  return validDueDate(input) ? new Date(input).toLocaleString() : 'Invalid date'
}

export function taskError(error) {
  if (error.status === 403) return 'You do not have permission to perform this action.'
  if (error.status === 404) return 'Task not found or you do not have access to it.'
  if (error.status === 409) return 'The task could not be saved because of a conflict. Reload and try again.'
  return error.message || 'The request could not be completed. Please try again.'
}

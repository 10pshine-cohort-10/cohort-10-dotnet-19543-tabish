import { Navigate, NavLink, Outlet, Route, Routes } from 'react-router-dom'
import { useAuth } from './auth/AuthContext'
import LoginPage from './pages/LoginPage'
import SignupPage from './pages/SignupPage'
import ProfilePage from './pages/ProfilePage'
import TasksPage from './pages/TasksPage'
import TaskDetailsPage from './pages/TaskDetailsPage'
import TaskFormPage from './pages/TaskFormPage'
import './App.css'

function ProtectedLayout() {
  const { user, logout } = useAuth()
  if (!user) return <Navigate to="/login" replace />
  return (
    <>
      <header className="site-header">
        <NavLink className="brand" to="/dashboard">10Pearls Shine</NavLink>
        <nav aria-label="Main navigation">
          <NavLink to="/dashboard">Dashboard</NavLink>
          <NavLink to="/tasks">Tasks</NavLink>
          <NavLink to="/profile">Profile</NavLink>
          <button className="secondary" onClick={() => logout()}>Log out</button>
        </nav>
      </header>
      <main className="workspace"><Outlet /></main>
    </>
  )
}

function App() {
  const { loading, user } = useAuth()
  if (loading) return <main className="auth-page"><p role="status">Checking your session…</p></main>
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/signup" element={<SignupPage />} />
      <Route element={<ProtectedLayout />}>
        <Route path="/dashboard" element={<section className="content-card"><h1>Dashboard</h1><p>Welcome, {user?.userName}. Dashboard statistics will be added in a future update.</p></section>} />
        <Route path="/tasks" element={<TasksPage />} />
        <Route path="/tasks/new" element={<TaskFormPage />} />
        <Route path="/tasks/:id" element={<TaskDetailsPage />} />
        <Route path="/tasks/:id/edit" element={<TaskFormPage />} />
        <Route path="/profile" element={<ProfilePage />} />
      </Route>
      <Route path="*" element={<Navigate to={user ? '/dashboard' : '/login'} replace />} />
    </Routes>
  )
}

export default App

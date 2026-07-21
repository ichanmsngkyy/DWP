import './App.css'
import { useEffect, useState } from 'react'
import { AuthProvider } from './auth/AuthProvider'
import { useAuth } from './auth/authContext'
import { DashboardPage } from './pages/DashboardPage'
import { LoginPage } from './pages/LoginPage'
import { RegisterPage } from './pages/RegisterPage'

const protectedPaths = new Set(['/dashboard', '/profile', '/change-password'])

function AppRoutes() {
  const { logout, refresh, state } = useAuth()
  const [path, setPath] = useState(() => getPath())

  useEffect(() => {
    function updatePath() {
      setPath(getPath())
    }

    window.addEventListener('popstate', updatePath)
    return () => window.removeEventListener('popstate', updatePath)
  }, [])

  useEffect(() => {
    if (state.status === 'anonymous'
      && state.reason !== 'initial'
      && path !== '/login'
      && path !== '/register') {
      window.history.replaceState({}, '', '/login')
    }
  }, [path, state])

  function navigate(nextPath: string) {
    window.history.pushState({}, '', nextPath)
    setPath(getPath())
  }

  if (state.status === 'loading') {
    return (
      <main>
        <p role="status">Checking your session...</p>
      </main>
    )
  }

  if (path === '/dashboard' && state.status === 'authenticated') {
    return (
      <DashboardPage
        user={state.user}
        onCheckSession={() => void refresh()}
        onLogout={() => void logout().then(() => navigate('/login'))}
      />
    )
  }

  if (path === '/register' && state.status === 'anonymous') {
    return <RegisterPage onRegistered={() => navigate('/dashboard')} />
  }

  if (state.status === 'authenticated') {
    return (
      <DashboardPage
        user={state.user}
        onCheckSession={() => void refresh()}
        onLogout={() => void logout().then(() => navigate('/login'))}
      />
    )
  }

  if (path === '/' || path === '/login' || protectedPaths.has(path)) {
    const notice = state.reason === 'expired'
      ? 'Your session expired. Sign in again.'
      : state.reason === 'signed-out'
        ? 'You have signed out.'
        : protectedPaths.has(path)
          ? 'Sign in to continue.'
          : undefined
    return <LoginPage notice={notice} onLoggedIn={() => navigate('/dashboard')} />
  }

  return (
    <main>
      <h1>Page not found</h1>
      <a href="/">Return home</a>
    </main>
  )
}

function getPath() {
  return window.location.pathname.replace(/\/$/, '') || '/'
}

function App() {
  return (
    <AuthProvider>
      <AppRoutes />
    </AuthProvider>
  )
}

export default App

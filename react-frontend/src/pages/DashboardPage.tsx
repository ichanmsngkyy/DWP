import type { UserProfile } from '../auth/authTypes'

type DashboardPageProps = {
  user: UserProfile
  onCheckSession?: () => void
  onLogout?: () => void
}

export function DashboardPage({ user, onCheckSession, onLogout }: DashboardPageProps) {
  return (
    <main className="dashboard-page">
      <p className="eyebrow">Game Retrospective</p>
      <h1>Your dashboard</h1>
      <p className="dashboard-welcome">Welcome, {user.displayName}.</p>
      <p className="role-badge">{user.role} account</p>
      {(onCheckSession || onLogout) && (
        <nav className="account-actions" aria-label="Account actions">
          {onCheckSession && <button type="button" onClick={onCheckSession}>Check session</button>}
          {onLogout && <button type="button" onClick={onLogout}>Sign out</button>}
        </nav>
      )}
      <section aria-labelledby="workspace-title">
        <h2 id="workspace-title">Your workspace is ready</h2>
        <p>You are signed in and ready to start shaping better game retrospectives.</p>
      </section>
    </main>
  )
}

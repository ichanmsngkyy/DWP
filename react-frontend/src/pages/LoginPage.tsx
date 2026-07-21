import { useState, type FormEvent } from 'react'
import { useAuth } from '../auth/authContext'
import type { LoginRequest } from '../auth/authTypes'

const publicLoginError = 'We could not sign you in. Check your details and try again.'

type LoginPageProps = {
  notice?: string
  onLoggedIn: () => void
}

export function LoginPage({ notice, onLoggedIn }: LoginPageProps) {
  const { login } = useAuth()
  const [form, setForm] = useState<LoginRequest>({ email: '', password: '' })
  const [error, setError] = useState('')
  const [isSubmitting, setIsSubmitting] = useState(false)

  function updateField(field: keyof LoginRequest, value: string) {
    setForm((current) => ({ ...current, [field]: value }))
    setError('')
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (isSubmitting) return

    setError('')
    setIsSubmitting(true)

    try {
      await login({ email: form.email.trim(), password: form.password })
      onLoggedIn()
    } catch {
      setForm((current) => ({ ...current, password: '' }))
      setError(publicLoginError)
    } finally {
      setIsSubmitting(false)
    }
  }

  return (
    <main className="account-page">
      <section className="account-intro" aria-labelledby="login-title">
        <p className="eyebrow">Return to the review room</p>
        <h1 id="login-title">Sign in to your account</h1>
        <p>Continue turning game feedback into clear next steps.</p>
      </section>

      <form className="account-form" onSubmit={handleSubmit}>
        {notice && <p className="form-notice" role="status">{notice}</p>}

        <div className="field">
          <label htmlFor="login-email">Email address</label>
          <input
            id="login-email"
            name="email"
            type="email"
            autoComplete="email"
            value={form.email}
            onChange={(event) => updateField('email', event.target.value)}
            required
            maxLength={254}
          />
        </div>

        <div className="field">
          <label htmlFor="login-password">Password</label>
          <input
            id="login-password"
            name="password"
            type="password"
            autoComplete="current-password"
            value={form.password}
            onChange={(event) => updateField('password', event.target.value)}
            required
            maxLength={256}
          />
        </div>

        {error && <p className="form-error" role="alert">{error}</p>}
        {isSubmitting && <p className="form-status" role="status">Signing you in...</p>}

        <button type="submit" disabled={isSubmitting}>
          {isSubmitting ? 'Signing in...' : 'Sign in'}
        </button>
      </form>
    </main>
  )
}

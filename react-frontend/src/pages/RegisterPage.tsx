import { useState, type FormEvent } from 'react'
import { ApiError } from '../auth/authClient'
import { useAuth } from '../auth/authContext'
import type { RegisterRequest, ValidationProblemDetails } from '../auth/authTypes'

type FieldName = keyof RegisterRequest
type FieldErrors = Partial<Record<FieldName, string>>

const initialForm: RegisterRequest = {
  displayName: '',
  email: '',
  password: '',
  confirmPassword: '',
}

const passwordRule = /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^\p{L}\p{N}]).{12,256}$/u

function validate(form: RegisterRequest): FieldErrors {
  const errors: FieldErrors = {}
  const displayNameLength = form.displayName.trim().length

  if (displayNameLength < 2 || displayNameLength > 50) {
    errors.displayName = 'Enter a display name between 2 and 50 characters.'
  }

  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email.trim())) {
    errors.email = 'Enter a valid email address.'
  }

  if (!passwordRule.test(form.password)) {
    errors.password = 'Use at least 12 characters with uppercase, lowercase, a number, and a symbol.'
  }

  if (!form.confirmPassword) {
    errors.confirmPassword = 'Confirm your password.'
  } else if (form.confirmPassword !== form.password) {
    errors.confirmPassword = 'Passwords must match.'
  }

  return errors
}

function getServerFieldErrors(problem: ValidationProblemDetails): FieldErrors {
  const errors: FieldErrors = {}
  const fields: FieldName[] = ['displayName', 'email', 'password', 'confirmPassword']

  for (const [serverField, messages] of Object.entries(problem.errors ?? {})) {
    const field = fields.find((candidate) => candidate.toLowerCase() === serverField.toLowerCase())
    if (field && messages[0]) {
      errors[field] = messages[0]
    }
  }

  return errors
}

type RegisterPageProps = {
  onRegistered: () => void
}

export function RegisterPage({ onRegistered }: RegisterPageProps) {
  const { register } = useAuth()
  const [form, setForm] = useState(initialForm)
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({})
  const [submitError, setSubmitError] = useState('')
  const [isSubmitting, setIsSubmitting] = useState(false)

  function updateField(field: FieldName, value: string) {
    setForm((current) => ({ ...current, [field]: value }))
    setFieldErrors((current) => ({ ...current, [field]: undefined }))
    setSubmitError('')
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (isSubmitting) return

    const errors = validate(form)
    setFieldErrors(errors)
    setSubmitError('')
    if (Object.keys(errors).length > 0) return

    setIsSubmitting(true)
    try {
      await register({
        ...form,
        displayName: form.displayName.trim(),
        email: form.email.trim(),
      })
      onRegistered()
    } catch (error) {
      setForm((current) => ({ ...current, password: '', confirmPassword: '' }))

      if (error instanceof ApiError && error.status === 400) {
        const serverErrors = getServerFieldErrors(error.problem as ValidationProblemDetails)
        setFieldErrors(serverErrors)
        if (Object.keys(serverErrors).length === 0) {
          setSubmitError('Check your details and try again.')
        }
      } else if (error instanceof ApiError && error.status === 409) {
        setSubmitError('An account with that email address cannot be created.')
      } else {
        setSubmitError('We could not create your account. Please try again.')
      }
    } finally {
      setIsSubmitting(false)
    }
  }

  return (
    <main className="account-page">
      <section className="account-intro" aria-labelledby="register-title">
        <p className="eyebrow">Join the review room</p>
        <h1 id="register-title">Create your author account</h1>
        <p>Capture what worked, what changed, and what your team should try next.</p>
      </section>

      <form className="account-form" onSubmit={handleSubmit} noValidate>
        <div className="field">
          <label htmlFor="display-name">Display name</label>
          <input
            id="display-name"
            name="displayName"
            autoComplete="name"
            value={form.displayName}
            onChange={(event) => updateField('displayName', event.target.value)}
            aria-invalid={Boolean(fieldErrors.displayName)}
            aria-describedby={fieldErrors.displayName ? 'display-name-error' : undefined}
            required
            minLength={2}
            maxLength={50}
          />
          {fieldErrors.displayName && <p className="field-error" id="display-name-error">{fieldErrors.displayName}</p>}
        </div>

        <div className="field">
          <label htmlFor="email">Email address</label>
          <input
            id="email"
            name="email"
            type="email"
            autoComplete="email"
            value={form.email}
            onChange={(event) => updateField('email', event.target.value)}
            aria-invalid={Boolean(fieldErrors.email)}
            aria-describedby={fieldErrors.email ? 'email-error' : undefined}
            required
            maxLength={254}
          />
          {fieldErrors.email && <p className="field-error" id="email-error">{fieldErrors.email}</p>}
        </div>

        <div className="field">
          <label htmlFor="password">Password</label>
          <input
            id="password"
            name="password"
            type="password"
            autoComplete="new-password"
            value={form.password}
            onChange={(event) => updateField('password', event.target.value)}
            aria-invalid={Boolean(fieldErrors.password)}
            aria-describedby={fieldErrors.password ? 'password-error' : 'password-hint'}
            required
            minLength={12}
            maxLength={256}
          />
          <p className="field-hint" id="password-hint">12+ characters with uppercase, lowercase, a number, and a symbol.</p>
          {fieldErrors.password && <p className="field-error" id="password-error">{fieldErrors.password}</p>}
        </div>

        <div className="field">
          <label htmlFor="confirm-password">Confirm password</label>
          <input
            id="confirm-password"
            name="confirmPassword"
            type="password"
            autoComplete="new-password"
            value={form.confirmPassword}
            onChange={(event) => updateField('confirmPassword', event.target.value)}
            aria-invalid={Boolean(fieldErrors.confirmPassword)}
            aria-describedby={fieldErrors.confirmPassword ? 'confirm-password-error' : undefined}
            required
            maxLength={256}
          />
          {fieldErrors.confirmPassword && <p className="field-error" id="confirm-password-error">{fieldErrors.confirmPassword}</p>}
        </div>

        {submitError && <p className="form-error" role="alert">{submitError}</p>}
        {isSubmitting && <p className="form-status" role="status">Creating your account...</p>}

        <button type="submit" disabled={isSubmitting}>
          {isSubmitting ? 'Creating account...' : 'Create account'}
        </button>
      </form>
    </main>
  )
}

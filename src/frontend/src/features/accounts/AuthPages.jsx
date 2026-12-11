// Anonymous account flows: register, verify email, sign in, forgot/reset password, confirm email change.
import { useState } from 'react'
import { ApiError } from '../../api/httpClient.js'
import { useAuth } from '../../auth/useAuth.js'
import { Field, FormMessage, SubmitButton } from '../../components/forms.jsx'
import { formValues, useSubmit } from '../../components/formState.js'
import { navigate } from '../../navigation.js'
import { accountsApi } from './accountsApi.js'

const MIN_PASSWORD_LENGTH = 8

function required(values, fields) {
  const errors = {}
  for (const [name, label] of Object.entries(fields)) {
    if (!values[name]) {
      errors[name] = `${label} is required.`
    }
  }
  return errors
}

export function RegisterPage() {
  const [clientErrors, setClientErrors] = useState({})
  const { submit, pending, message, fieldErrors } = useSubmit(async (values) => {
    await accountsApi.register({ ...values, phone: values.phone || null })
    navigate('/verify-email', { email: values.email, registered: '1' })
  })

  const onSubmit = (event) => {
    event.preventDefault()
    const values = formValues(event.currentTarget)
    const errors = required(values, { firstName: 'First name', lastName: 'Last name', email: 'Email', password: 'Password' })
    if (values.password && values.password.length < MIN_PASSWORD_LENGTH) {
      errors.password = `Password must be at least ${MIN_PASSWORD_LENGTH} characters.`
    }
    setClientErrors(errors)
    if (Object.keys(errors).length === 0) {
      submit(values)
    }
  }

  const errorFor = (name) => clientErrors[name] ?? fieldErrors[name]

  return (
    <section aria-labelledby="register-title" className="card narrow">
      <h1 id="register-title">Create an account</h1>
      <form onSubmit={onSubmit} noValidate>
        <Field label="First name" name="firstName" autoComplete="given-name" error={errorFor('firstName')} />
        <Field label="Last name" name="lastName" autoComplete="family-name" error={errorFor('lastName')} />
        <Field label="Email" name="email" type="email" autoComplete="email" error={errorFor('email')} />
        <Field
          label="Password"
          name="password"
          type="password"
          autoComplete="new-password"
          hint={`At least ${MIN_PASSWORD_LENGTH} characters.`}
          error={errorFor('password')}
        />
        <Field
          label="Phone (optional)"
          name="phone"
          type="tel"
          autoComplete="tel"
          hint="International format, e.g. +14155552671. Used only as contact information."
          error={errorFor('phone')}
        />
        <FormMessage error={message} />
        <SubmitButton pending={pending}>Create account</SubmitButton>
      </form>
      <p>
        Already have an account? <a href="#/login">Sign in</a>
      </p>
    </section>
  )
}

export function VerifyEmailPage({ params }) {
  const [success, setSuccess] = useState(null)
  const verify = useSubmit(async ({ email, code }) => {
    await accountsApi.verifyEmail(email, code)
    navigate('/login', { verified: '1' })
  })
  const resend = useSubmit(async (email) => {
    await accountsApi.resendVerification(email)
    setSuccess('If the account is waiting for verification, a new code is on its way.')
  })

  const onSubmit = (event) => {
    event.preventDefault()
    setSuccess(null)
    verify.submit(formValues(event.currentTarget))
  }

  const onResend = (event) => {
    const email = new FormData(event.currentTarget.form).get('email')?.toString().trim()
    setSuccess(null)
    if (email) {
      resend.submit(email)
    }
  }

  return (
    <section aria-labelledby="verify-title" className="card narrow">
      <h1 id="verify-title">Verify your email</h1>
      {params.registered && <p>We sent a 6-digit code to your email address. Enter it below to activate your account.</p>}
      <form onSubmit={onSubmit} noValidate>
        <Field label="Email" name="email" type="email" autoComplete="email" defaultValue={params.email ?? ''} error={verify.fieldErrors.email} />
        <Field label="Verification code" name="code" inputMode="numeric" autoComplete="one-time-code" maxLength={6} error={verify.fieldErrors.code} />
        <FormMessage error={verify.message ?? resend.message} success={success} />
        <div className="actions">
          <SubmitButton pending={verify.pending}>Verify email</SubmitButton>
          <button type="button" className="secondary" onClick={onResend} disabled={resend.pending}>
            Send a new code
          </button>
        </div>
      </form>
    </section>
  )
}

export function LoginPage({ params }) {
  const { signIn } = useAuth()
  const [clientErrors, setClientErrors] = useState({})
  const [email, setEmail] = useState('')
  const { submit, pending, message, error } = useSubmit(async (values) => {
    await signIn(values.email, values.password)
    navigate('/account')
  })

  const onSubmit = (event) => {
    event.preventDefault()
    const values = formValues(event.currentTarget)
    const errors = required(values, { email: 'Email', password: 'Password' })
    setClientErrors(errors)
    setEmail(values.email)
    if (Object.keys(errors).length === 0) {
      submit(values)
    }
  }

  const notVerified = error instanceof ApiError && error.code === 'email_not_verified'

  return (
    <section aria-labelledby="login-title" className="card narrow">
      <h1 id="login-title">Sign in</h1>
      {params.verified && <FormMessage success="Your email is verified. You can sign in now." />}
      {params.reset && <FormMessage success="Your password was changed. Sign in with the new password." />}
      {params.signedOut && <FormMessage success="You have been signed out. Sign in again to continue." />}
      <form onSubmit={onSubmit} noValidate>
        <Field label="Email" name="email" type="email" autoComplete="email" error={clientErrors.email} />
        <Field label="Password" name="password" type="password" autoComplete="current-password" error={clientErrors.password} />
        <FormMessage error={message} />
        {notVerified && (
          <p>
            <a href={`#/verify-email?${new URLSearchParams({ email })}`}>Verify your email address</a>
          </p>
        )}
        <SubmitButton pending={pending} pendingText="Signing in…">
          Sign in
        </SubmitButton>
      </form>
      <p>
        <a href="#/forgot-password">Forgot your password?</a> · <a href="#/register">Create an account</a>
      </p>
    </section>
  )
}

export function ForgotPasswordPage() {
  const [sent, setSent] = useState(false)
  const { submit, pending, message } = useSubmit(async ({ email }) => {
    await accountsApi.forgotPassword(email)
    setSent(true)
  })

  const onSubmit = (event) => {
    event.preventDefault()
    const values = formValues(event.currentTarget)
    if (values.email) {
      submit(values)
    }
  }

  return (
    <section aria-labelledby="forgot-title" className="card narrow">
      <h1 id="forgot-title">Reset your password</h1>
      <form onSubmit={onSubmit} noValidate>
        <Field label="Email" name="email" type="email" autoComplete="email" required />
        <FormMessage
          error={message}
          success={sent ? 'If an active account uses that address, we sent a link to reset the password.' : null}
        />
        <SubmitButton pending={pending}>Send reset link</SubmitButton>
      </form>
    </section>
  )
}

export function ResetPasswordPage({ params }) {
  const [clientError, setClientError] = useState(null)
  const { submit, pending, message, fieldErrors } = useSubmit(async ({ newPassword }) => {
    await accountsApi.resetPassword(params.email, params.token, newPassword)
    navigate('/login', { reset: '1' })
  })

  if (!params.email || !params.token) {
    return (
      <section aria-labelledby="reset-title" className="card narrow">
        <h1 id="reset-title">Reset your password</h1>
        <FormMessage error="This reset link is incomplete. Request a new one." />
        <a href="#/forgot-password">Request a new link</a>
      </section>
    )
  }

  const onSubmit = (event) => {
    event.preventDefault()
    const { newPassword, confirmPassword } = formValues(event.currentTarget)
    const error =
      !newPassword || newPassword.length < MIN_PASSWORD_LENGTH
        ? `Password must be at least ${MIN_PASSWORD_LENGTH} characters.`
        : newPassword !== confirmPassword
          ? 'Passwords do not match.'
          : null
    setClientError(error)
    if (!error) {
      submit({ newPassword })
    }
  }

  return (
    <section aria-labelledby="reset-title" className="card narrow">
      <h1 id="reset-title">Choose a new password</h1>
      <form onSubmit={onSubmit} noValidate>
        <Field label="New password" name="newPassword" type="password" autoComplete="new-password" error={clientError ?? fieldErrors.newPassword} />
        <Field label="Confirm new password" name="confirmPassword" type="password" autoComplete="new-password" />
        <FormMessage error={message} />
        <SubmitButton pending={pending}>Set new password</SubmitButton>
      </form>
    </section>
  )
}

export function ConfirmEmailChangePage({ params }) {
  const { submit, pending, message, fieldErrors } = useSubmit(async ({ currentEmail, code }) => {
    await accountsApi.confirmEmailChange(currentEmail, code)
    navigate('/login', { verified: '1' })
  })

  const onSubmit = (event) => {
    event.preventDefault()
    submit(formValues(event.currentTarget))
  }

  return (
    <section aria-labelledby="confirm-title" className="card narrow">
      <h1 id="confirm-title">Confirm your new email</h1>
      <p>Enter your current email address and the code we sent to your new address. You can sign in with the new address afterwards.</p>
      <form onSubmit={onSubmit} noValidate>
        <Field label="Current email" name="currentEmail" type="email" autoComplete="email" defaultValue={params.email ?? ''} />
        <Field label="Code" name="code" inputMode="numeric" autoComplete="one-time-code" maxLength={6} error={fieldErrors.code} />
        <FormMessage error={message} />
        <SubmitButton pending={pending}>Confirm email</SubmitButton>
      </form>
    </section>
  )
}

// Signed-in account management: profile, phone, addresses, device sessions, security and deletion.
import { useCallback, useEffect, useState } from 'react'
import { describeError } from '../../api/httpClient.js'
import { useAuth } from '../../auth/useAuth.js'
import { Field, FormMessage, SubmitButton } from '../../components/forms.jsx'
import { formValues, useSubmit } from '../../components/formState.js'
import { navigate } from '../../navigation.js'
import { accountsApi } from './accountsApi.js'

export function AccountPage() {
  const { status, profile } = useAuth()

  if (status === 'loading') {
    return <p role="status">Loading your account…</p>
  }

  if (status !== 'signed-in' || !profile) {
    return (
      <section className="card narrow">
        <h1>Your account</h1>
        <p>
          <a href="#/login">Sign in</a> to manage your account.
        </p>
      </section>
    )
  }

  return (
    <div className="account">
      <h1>Your account</h1>
      <ProfileSection profile={profile} />
      <PhoneSection profile={profile} />
      <AddressesSection />
      <SessionsSection />
      <SecuritySection profile={profile} />
      <DeleteAccountSection />
    </div>
  )
}

function ProfileSection({ profile }) {
  const { setProfile } = useAuth()
  const [saved, setSaved] = useState(false)
  const { submit, pending, message, fieldErrors } = useSubmit(async ({ firstName, lastName }) => {
    setProfile(await accountsApi.updateProfile(firstName, lastName))
    setSaved(true)
  })

  return (
    <section aria-labelledby="profile-title" className="card">
      <h2 id="profile-title">Profile</h2>
      <p>
        Email: <strong>{profile.email}</strong>
      </p>
      <form
        onSubmit={(event) => {
          event.preventDefault()
          setSaved(false)
          submit(formValues(event.currentTarget))
        }}
        noValidate
      >
        <Field label="First name" name="firstName" defaultValue={profile.firstName} autoComplete="given-name" error={fieldErrors.firstName} />
        <Field label="Last name" name="lastName" defaultValue={profile.lastName} autoComplete="family-name" error={fieldErrors.lastName} />
        <FormMessage error={message} success={saved ? 'Profile saved.' : null} />
        <SubmitButton pending={pending}>Save profile</SubmitButton>
      </form>
    </section>
  )
}

function PhoneSection({ profile }) {
  const { setProfile } = useAuth()
  const save = useSubmit(async ({ phone }) => setProfile(await accountsApi.setPhone(phone)))
  const remove = useSubmit(async () => setProfile(await accountsApi.removePhone()))

  return (
    <section aria-labelledby="phone-title" className="card">
      <h2 id="phone-title">Phone</h2>
      <p>Optional contact information only. It is never used to sign in or to recover your account.</p>
      <form
        onSubmit={(event) => {
          event.preventDefault()
          save.submit(formValues(event.currentTarget))
        }}
        noValidate
      >
        <Field
          key={profile.phone ?? 'none'}
          label="Phone number"
          name="phone"
          type="tel"
          autoComplete="tel"
          defaultValue={profile.phone ?? ''}
          hint="International format, e.g. +14155552671. Can be changed once every 24 hours."
          error={save.fieldErrors.phone}
        />
        <FormMessage error={save.message ?? remove.message} />
        <div className="actions">
          <SubmitButton pending={save.pending}>Save phone</SubmitButton>
          {profile.phone && (
            <button type="button" className="secondary" onClick={() => remove.submit()} disabled={remove.pending}>
              Remove phone
            </button>
          )}
        </div>
      </form>
    </section>
  )
}

const EMPTY_ADDRESS = {
  label: '',
  recipientName: '',
  contactPhone: '',
  addressLine1: '',
  addressLine2: '',
  city: '',
  region: '',
  postalCode: '',
  countryCode: '',
  isDefault: false,
}

function AddressesSection() {
  const [state, setState] = useState({ status: 'loading', items: [], error: null })
  const [editing, setEditing] = useState(null) // null | 'new' | address

  const load = useCallback(
    (signal) =>
      accountsApi.listAddresses(signal).then(
        (page) => setState({ status: 'ready', items: page.items, error: null }),
        (error) => {
          if (error?.name !== 'AbortError') {
            setState({ status: 'error', items: [], error: describeError(error) })
          }
        },
      ),
    [],
  )

  useEffect(() => {
    const controller = new AbortController()
    accountsApi.listAddresses(controller.signal).then(
      (page) => setState({ status: 'ready', items: page.items, error: null }),
      (error) => {
        if (error?.name !== 'AbortError') {
          setState({ status: 'error', items: [], error: describeError(error) })
        }
      },
    )
    return () => controller.abort()
  }, [])

  const action = useSubmit(async (run) => {
    await run()
    await load()
  })

  return (
    <section aria-labelledby="addresses-title" className="card">
      <h2 id="addresses-title">Addresses</h2>
      {state.status === 'loading' && <p role="status">Loading addresses…</p>}
      {state.status === 'error' && <FormMessage error={state.error} />}
      {state.status === 'ready' && state.items.length === 0 && <p>You have no saved addresses yet.</p>}
      {state.items.length > 0 && (
        <ul className="list">
          {state.items.map((address) => (
            <li key={address.addressId} className="list-item">
              <div>
                <strong>{address.label ?? address.recipientName}</strong> {address.isDefault && <span className="badge">Default</span>}
                <div>
                  {address.recipientName}, {address.addressLine1}
                  {address.addressLine2 ? `, ${address.addressLine2}` : ''}, {address.city}
                  {address.region ? `, ${address.region}` : ''} {address.postalCode ?? ''} {address.countryCode}
                </div>
              </div>
              <div className="actions">
                <button type="button" className="secondary" onClick={() => setEditing(address)}>
                  Edit
                </button>
                {!address.isDefault && (
                  <button type="button" className="secondary" disabled={action.pending} onClick={() => action.submit(() => accountsApi.setDefaultAddress(address.addressId))}>
                    Make default
                  </button>
                )}
                <button type="button" className="danger" disabled={action.pending} onClick={() => action.submit(() => accountsApi.deleteAddress(address.addressId))}>
                  Delete
                </button>
              </div>
            </li>
          ))}
        </ul>
      )}
      <FormMessage error={action.message} />
      {editing ? (
        <AddressForm
          key={editing === 'new' ? 'new' : editing.addressId}
          address={editing === 'new' ? EMPTY_ADDRESS : editing}
          onCancel={() => setEditing(null)}
          onSave={async (values) => {
            if (editing === 'new') {
              await accountsApi.createAddress(values)
            } else {
              await accountsApi.updateAddress(editing.addressId, values)
            }
            setEditing(null)
            await load()
          }}
        />
      ) : (
        <button type="button" onClick={() => setEditing('new')}>
          Add address
        </button>
      )}
    </section>
  )
}

function AddressForm({ address, onSave, onCancel }) {
  const { submit, pending, message, fieldErrors } = useSubmit(onSave)

  return (
    <form
      className="subform"
      aria-label={address.addressId ? 'Edit address' : 'New address'}
      onSubmit={(event) => {
        event.preventDefault()
        const values = formValues(event.currentTarget)
        submit({ ...values, isDefault: values.isDefault === 'on' })
      }}
      noValidate
    >
      <Field label="Label (optional)" name="label" defaultValue={address.label ?? ''} error={fieldErrors.label} />
      <Field label="Recipient name" name="recipientName" defaultValue={address.recipientName} autoComplete="name" error={fieldErrors.recipientName} />
      <Field label="Contact phone (optional)" name="contactPhone" type="tel" defaultValue={address.contactPhone ?? ''} error={fieldErrors.contactPhone} />
      <Field label="Address line 1" name="addressLine1" defaultValue={address.addressLine1} autoComplete="address-line1" error={fieldErrors.addressLine1} />
      <Field label="Address line 2 (optional)" name="addressLine2" defaultValue={address.addressLine2 ?? ''} autoComplete="address-line2" error={fieldErrors.addressLine2} />
      <Field label="City" name="city" defaultValue={address.city} autoComplete="address-level2" error={fieldErrors.city} />
      <Field label="Region (optional)" name="region" defaultValue={address.region ?? ''} autoComplete="address-level1" error={fieldErrors.region} />
      <Field label="Postal code (optional)" name="postalCode" defaultValue={address.postalCode ?? ''} autoComplete="postal-code" error={fieldErrors.postalCode} />
      <Field
        label="Country code"
        name="countryCode"
        defaultValue={address.countryCode}
        maxLength={2}
        hint="Two letters, e.g. US, GB, JO."
        autoComplete="country"
        error={fieldErrors.countryCode}
      />
      <div className="field field-inline">
        <input id="address-default" type="checkbox" name="isDefault" defaultChecked={address.isDefault} />
        <label htmlFor="address-default">Use as default address</label>
      </div>
      <FormMessage error={message} />
      <div className="actions">
        <SubmitButton pending={pending}>Save address</SubmitButton>
        <button type="button" className="secondary" onClick={onCancel}>
          Cancel
        </button>
      </div>
    </form>
  )
}

export function SessionsSection() {
  const { signOutEverywhere, markSignedOut } = useAuth()
  const [state, setState] = useState({ status: 'loading', items: [], error: null })

  const load = useCallback(
    (signal) =>
      accountsApi.listSessions(signal).then(
        (page) => setState({ status: 'ready', items: page.items, error: null }),
        (error) => {
          if (error?.name !== 'AbortError') {
            setState({ status: 'error', items: [], error: describeError(error) })
          }
        },
      ),
    [],
  )

  useEffect(() => {
    const controller = new AbortController()
    accountsApi.listSessions(controller.signal).then(
      (page) => setState({ status: 'ready', items: page.items, error: null }),
      (error) => {
        if (error?.name !== 'AbortError') {
          setState({ status: 'error', items: [], error: describeError(error) })
        }
      },
    )
    return () => controller.abort()
  }, [])

  const revoke = useSubmit(async (session) => {
    await accountsApi.revokeSession(session.sessionId)
    if (session.isCurrent) {
      markSignedOut()
      navigate('/login', { signedOut: '1' })
      return
    }
    await load()
  })
  const all = useSubmit(async () => {
    await signOutEverywhere()
    navigate('/login', { signedOut: '1' })
  })

  return (
    <section aria-labelledby="sessions-title" className="card">
      <h2 id="sessions-title">Signed-in devices</h2>
      {state.status === 'loading' && <p role="status">Loading devices…</p>}
      {state.status === 'error' && <FormMessage error={state.error} />}
      <ul className="list">
        {state.items.map((session) => (
          <li key={session.sessionId} className="list-item">
            <div>
              <strong>{session.deviceName ?? 'Unknown device'}</strong> {session.isCurrent && <span className="badge">This device</span>}
              <div>Signed in {new Date(session.createdAt).toLocaleString()}</div>
            </div>
            <button type="button" className="secondary" disabled={revoke.pending} onClick={() => revoke.submit(session)}>
              {session.isCurrent ? 'Sign out' : 'Sign out device'}
            </button>
          </li>
        ))}
      </ul>
      <FormMessage error={revoke.message ?? all.message} />
      <button type="button" className="danger" disabled={all.pending} onClick={() => all.submit()}>
        Sign out of all devices
      </button>
    </section>
  )
}

function SecuritySection({ profile }) {
  const { markSignedOut } = useAuth()
  const password = useSubmit(async ({ currentPassword, newPassword }) => {
    await accountsApi.changePassword(currentPassword, newPassword)
    markSignedOut()
    navigate('/login', { reset: '1' })
  })
  const email = useSubmit(async ({ newEmail, currentPassword }) => {
    await accountsApi.requestEmailChange(newEmail, currentPassword)
    markSignedOut()
    navigate('/confirm-email', { email: profile.email })
  })

  return (
    <section aria-labelledby="security-title" className="card">
      <h2 id="security-title">Security</h2>
      <form
        aria-label="Change password"
        onSubmit={(event) => {
          event.preventDefault()
          password.submit(formValues(event.currentTarget))
        }}
        noValidate
      >
        <h3>Change password</h3>
        <p>You will be signed out of every device.</p>
        <Field label="Current password" name="currentPassword" type="password" autoComplete="current-password" error={password.fieldErrors.currentPassword} />
        <Field label="New password" name="newPassword" type="password" autoComplete="new-password" error={password.fieldErrors.newPassword} />
        <FormMessage error={password.message} />
        <SubmitButton pending={password.pending}>Change password</SubmitButton>
      </form>
      <form
        aria-label="Change email"
        onSubmit={(event) => {
          event.preventDefault()
          email.submit(formValues(event.currentTarget))
        }}
        noValidate
      >
        <h3>Change email</h3>
        <p>We will send a code to the new address. Until you confirm it you cannot sign in, and every device is signed out.</p>
        <Field label="New email" name="newEmail" type="email" autoComplete="email" error={email.fieldErrors.newEmail} />
        <Field label="Current password" name="currentPassword" type="password" autoComplete="current-password" error={email.fieldErrors.currentPassword} />
        <FormMessage error={email.message} />
        <SubmitButton pending={email.pending}>Change email</SubmitButton>
      </form>
    </section>
  )
}

function DeleteAccountSection() {
  const { markSignedOut } = useAuth()
  const [confirming, setConfirming] = useState(false)
  const { submit, pending, message, fieldErrors } = useSubmit(async ({ currentPassword }) => {
    await accountsApi.deleteAccount(currentPassword)
    markSignedOut()
    navigate('/')
  })

  return (
    <section aria-labelledby="delete-title" className="card">
      <h2 id="delete-title">Delete account</h2>
      <p>Your personal data is removed and every device is signed out. Order and invoice history is kept as required.</p>
      {confirming ? (
        <form
          onSubmit={(event) => {
            event.preventDefault()
            submit(formValues(event.currentTarget))
          }}
          noValidate
        >
          <Field label="Current password" name="currentPassword" type="password" autoComplete="current-password" error={fieldErrors.currentPassword} />
          <FormMessage error={message} />
          <div className="actions">
            <SubmitButton pending={pending} className="danger">
              Permanently delete my account
            </SubmitButton>
            <button type="button" className="secondary" onClick={() => setConfirming(false)}>
              Cancel
            </button>
          </div>
        </form>
      ) : (
        <button type="button" className="danger" onClick={() => setConfirming(true)}>
          Delete account…
        </button>
      )}
    </section>
  )
}

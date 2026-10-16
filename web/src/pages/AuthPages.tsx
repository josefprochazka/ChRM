import { zodResolver } from '@hookform/resolvers/zod'
import { useState, type ReactNode } from 'react'
import { useForm } from 'react-hook-form'
import { Link, Navigate, useLocation, useNavigate, useSearchParams } from 'react-router'
import { z } from 'zod'
import { api } from '../api/client'
import { useAuth } from '../auth/authContext'
import { Button, ErrorMessage, Field, Input } from '../components/ui'

function AuthShell({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="flex min-h-screen items-center justify-center bg-slate-50 px-4">
      <div className="w-full max-w-sm space-y-6 rounded-2xl border border-slate-200 bg-white p-8 shadow-sm">
        <div className="text-center">
          <p className="text-2xl font-bold text-indigo-700">ChRM</p>
          <h1 className="mt-1 text-sm text-slate-500">{title}</h1>
        </div>
        {children}
      </div>
    </div>
  )
}

const loginSchema = z.object({
  email: z.email('Zadejte platný e-mail'),
  password: z.string().min(1, 'Zadejte heslo'),
})

export function LoginPage() {
  const { me, login } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [params] = useSearchParams()
  const [error, setError] = useState<unknown>(null)
  const form = useForm({ resolver: zodResolver(loginSchema), defaultValues: { email: '', password: '' } })

  if (me) return <Navigate to="/" replace />

  const from = (location.state as { from?: string } | null)?.from ?? '/'
  const onSubmit = form.handleSubmit(async ({ email, password }) => {
    setError(null)
    try {
      await login(email, password)
      navigate(from, { replace: true })
    } catch (e) {
      setError(e)
    }
  })

  return (
    <AuthShell title="Interní systém společenství">
      {params.get('error') === 'access-denied' && (
        <p className="rounded-lg bg-amber-50 p-3 text-sm text-amber-900">
          Tento účet nemá do aplikace přístup. Pokud by měl, ozvěte se správci.
        </p>
      )}

      {/* Plné přesměrování – OAuth flow řeší server. */}
      <a
        href="/api/auth/google"
        className="flex w-full items-center justify-center gap-2 rounded-lg border border-slate-300 px-3 py-2 text-sm font-medium text-slate-800 hover:bg-slate-50"
      >
        <span className="font-bold text-indigo-600">G</span> Přihlásit přes Google
      </a>

      <div className="flex items-center gap-3 text-xs text-slate-400">
        <span className="h-px flex-1 bg-slate-200" /> nebo e-mailem <span className="h-px flex-1 bg-slate-200" />
      </div>

      <form onSubmit={onSubmit} className="space-y-4" noValidate>
        <Field label="E-mail" error={form.formState.errors.email?.message}>
          <Input type="email" autoComplete="username" {...form.register('email')} />
        </Field>
        <Field label="Heslo" error={form.formState.errors.password?.message}>
          <Input type="password" autoComplete="current-password" {...form.register('password')} />
        </Field>
        <ErrorMessage error={error} />
        <Button type="submit" className="w-full" disabled={form.formState.isSubmitting}>
          Přihlásit
        </Button>
      </form>
      <p className="text-center text-sm">
        <Link to="/forgot-password" className="text-indigo-700 hover:underline">
          Zapomenuté heslo
        </Link>
      </p>
    </AuthShell>
  )
}

export function ForgotPasswordPage() {
  const [sent, setSent] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const form = useForm({ resolver: zodResolver(loginSchema.pick({ email: true })), defaultValues: { email: '' } })

  const onSubmit = form.handleSubmit(async ({ email }) => {
    setError(null)
    try {
      await api.post('/api/auth/forgot-password', { email })
      setSent(true)
    } catch (e) {
      setError(e)
    }
  })

  return (
    <AuthShell title="Obnovení hesla">
      {sent ? (
        <p className="text-sm text-slate-700">Pokud e-mail v systému je, poslali jsme na něj odkaz pro nastavení nového hesla.</p>
      ) : (
        <form onSubmit={onSubmit} className="space-y-4" noValidate>
          <Field label="E-mail" error={form.formState.errors.email?.message}>
            <Input type="email" {...form.register('email')} />
          </Field>
          <ErrorMessage error={error} />
          <Button type="submit" className="w-full" disabled={form.formState.isSubmitting}>
            Poslat odkaz
          </Button>
        </form>
      )}
      <p className="text-center text-sm">
        <Link to="/login" className="text-indigo-700 hover:underline">
          Zpět na přihlášení
        </Link>
      </p>
    </AuthShell>
  )
}

// Stejná pravidla jako politika hesel v ASP.NET Core Identity (server je stejně ověří znovu).
const passwordSchema = z
  .object({
    password: z
      .string()
      .min(12, 'Alespoň 12 znaků')
      .regex(/[0-9]/, 'Alespoň jedna číslice')
      .regex(/[a-z]/, 'Alespoň jedno malé písmeno')
      .regex(/[A-Z]/, 'Alespoň jedno velké písmeno'),
    confirm: z.string(),
  })
  .refine((v) => v.password === v.confirm, { message: 'Hesla se neshodují', path: ['confirm'] })

function SetPasswordPage({ title, endpoint, intro }: { title: string; endpoint: string; intro: string }) {
  const [params] = useSearchParams()
  const [done, setDone] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const form = useForm({ resolver: zodResolver(passwordSchema), defaultValues: { password: '', confirm: '' } })
  const userId = params.get('userId')
  const token = params.get('token')

  const onSubmit = form.handleSubmit(async ({ password }) => {
    setError(null)
    try {
      await api.post(endpoint, { userId, token, password })
      setDone(true)
    } catch (e) {
      setError(e)
    }
  })

  return (
    <AuthShell title={title}>
      {!userId || !token ? (
        <p className="text-sm text-rose-700">Odkaz je neúplný. Otevřete ho prosím znovu z e-mailu.</p>
      ) : done ? (
        <div className="space-y-4 text-center">
          <p className="text-sm text-slate-700">Heslo je nastavené.</p>
          <Link to="/login" className="text-indigo-700 hover:underline">
            Přihlásit se
          </Link>
        </div>
      ) : (
        <form onSubmit={onSubmit} className="space-y-4" noValidate>
          <p className="text-sm text-slate-600">{intro}</p>
          <Field label="Nové heslo" error={form.formState.errors.password?.message}>
            <Input type="password" autoComplete="new-password" {...form.register('password')} />
          </Field>
          <Field label="Heslo znovu" error={form.formState.errors.confirm?.message}>
            <Input type="password" autoComplete="new-password" {...form.register('confirm')} />
          </Field>
          <ErrorMessage error={error} />
          <Button type="submit" className="w-full" disabled={form.formState.isSubmitting}>
            Nastavit heslo
          </Button>
        </form>
      )}
    </AuthShell>
  )
}

export const AcceptInvitationPage = () => (
  <SetPasswordPage
    title="Vítejte v ChRM"
    endpoint="/api/auth/accept-invitation"
    intro="Nastavte si heslo. Místo hesla se můžete přihlašovat také účtem Google se stejným e-mailem."
  />
)

export const ResetPasswordPage = () => (
  <SetPasswordPage title="Nové heslo" endpoint="/api/auth/reset-password" intro="Zvolte si nové heslo." />
)

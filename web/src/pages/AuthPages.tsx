import { zodResolver } from '@hookform/resolvers/zod'
import { useQuery } from '@tanstack/react-query'
import { CalendarCheck2, CalendarDays, MailCheck, Smartphone, Users } from 'lucide-react'
import { useEffect, useRef, useState, type ReactNode } from 'react'
import { useForm } from 'react-hook-form'
import { useTranslation } from 'react-i18next'
import { Link, Navigate, useLocation, useNavigate, useSearchParams } from 'react-router'
import { z } from 'zod'
import { ApiError, api } from '../api/client'
import { useAuth } from '../auth/authContext'
import { LanguageSwitch } from '../components/Layout'
import { InstallAppCard } from '../components/InstallApp'
import { Button, ErrorMessage, Field, Input, PasswordInput, Spinner } from '../components/ui'
import { currentLanguage, t as tr } from '../i18n'

/** Úvodní obrazovka – vlevo (na počítači) proč se to vyplatí, vpravo formulář. */
function AuthShell({ title, subtitle, children }: { title: string; subtitle?: ReactNode; children: ReactNode }) {
  const { t } = useTranslation()
  const perks = [
    { icon: CalendarDays, text: t('auth.perkSchedule') },
    { icon: CalendarCheck2, text: t('auth.perkMine') },
    { icon: Smartphone, text: t('auth.perkPhone') },
    { icon: Users, text: t('auth.perkChurch') },
  ]
  return (
    <div className="flex min-h-screen bg-slate-50">
      <div className="relative hidden w-[46%] flex-col justify-between overflow-hidden bg-gradient-to-br from-indigo-600 via-violet-600 to-fuchsia-600 p-12 text-white lg:flex">
        <div className="text-2xl font-bold">ChRM</div>
        <div className="space-y-6">
          <h2 className="max-w-md text-4xl leading-tight font-bold">{t('auth.heroTitle')}</h2>
          <ul className="space-y-3">
            {perks.map(({ icon: Icon, text }) => (
              <li key={text} className="flex items-center gap-3 text-white/90">
                <span className="flex h-9 w-9 items-center justify-center rounded-xl bg-white/15">
                  <Icon size={19} />
                </span>
                {text}
              </li>
            ))}
          </ul>
        </div>
        <p className="text-sm text-white/70">{t('auth.heroFooter')}</p>
        <div className="pointer-events-none absolute -right-24 -bottom-24 h-80 w-80 rounded-full bg-white/10" />
      </div>
      <div className="flex flex-1 flex-col">
        <div className="flex justify-end p-3 max-lg:absolute max-lg:right-0 max-lg:z-10 max-lg:[&_button]:text-white">
          <LanguageSwitch />
        </div>
        <div className="flex flex-1 items-start justify-center px-4 pb-10 sm:items-center">
          <div className="w-full max-w-sm space-y-6">
            <div>
              <div className="-mx-4 -mt-2 mb-6 rounded-b-3xl bg-gradient-to-br from-indigo-600 via-violet-600 to-fuchsia-600 px-5 pt-4 pb-5 text-white sm:mx-0 sm:rounded-3xl lg:hidden">
                <p className="text-lg font-bold">ChRM</p>
                <p className="mt-2 text-xl leading-snug font-bold">{t('auth.heroTitle')}</p>
                <ul className="mt-3 space-y-1.5 text-sm text-white/90">
                  {perks.slice(1).map(({ icon: Icon, text }) => (
                    <li key={text} className="flex items-center gap-2">
                      <Icon size={16} className="shrink-0" />
                      {text}
                    </li>
                  ))}
                </ul>
              </div>
              <h1 className="text-2xl font-bold tracking-tight text-slate-900">{title}</h1>
              {subtitle && <p className="mt-1 text-sm text-slate-500">{subtitle}</p>}
            </div>
            {children}
            {/* Na mobilu jde appku nainstalovat i bez přihlášení (Android tlačítko, iPhone návod). */}
            <div className="lg:hidden">
              <InstallAppCard compact />
            </div>
          </div>
        </div>
      </div>
    </div>
  )
}

const useAuthOptions = () =>
  useQuery({ queryKey: ['auth-options'], queryFn: () => api.get<{ googleEnabled: boolean }>('/api/auth/options'), staleTime: Infinity })

function GoogleButton({ returnUrl }: { returnUrl: string }) {
  const { t } = useTranslation()
  const options = useAuthOptions()
  if (!options.data?.googleEnabled) return null
  return (
    <>
      {/* Plné přesměrování – OAuth flow řeší server. */}
      <a
        href={`/api/auth/google?returnUrl=${encodeURIComponent(returnUrl)}`}
        className="flex w-full items-center justify-center gap-2 rounded-lg border border-slate-300 bg-white px-3 py-2.5 text-sm font-medium text-slate-800 shadow-sm hover:bg-slate-50"
      >
        <svg width="18" height="18" viewBox="0 0 48 48" aria-hidden="true">
          <path fill="#FFC107" d="M43.6 20.5H42V20H24v8h11.3C33.7 32.7 29.2 36 24 36c-6.6 0-12-5.4-12-12s5.4-12 12-12c3.1 0 5.8 1.2 7.9 3.1l5.7-5.7C34 6.1 29.3 4 24 4 12.9 4 4 12.9 4 24s8.9 20 20 20 20-8.9 20-20c0-1.3-.1-2.4-.4-3.5z" />
          <path fill="#FF3D00" d="m6.3 14.7 6.6 4.8C14.7 15.1 19 12 24 12c3.1 0 5.8 1.2 7.9 3.1l5.7-5.7C34 6.1 29.3 4 24 4 16.3 4 9.7 8.3 6.3 14.7z" />
          <path fill="#4CAF50" d="M24 44c5.2 0 9.9-2 13.4-5.2l-6.2-5.2C29.2 35.1 26.7 36 24 36c-5.2 0-9.6-3.3-11.3-8l-6.5 5C9.5 39.6 16.2 44 24 44z" />
          <path fill="#1976D2" d="M43.6 20.5H42V20H24v8h11.3c-.8 2.2-2.2 4.2-4.1 5.6l6.2 5.2C37 39.2 44 34 44 24c0-1.3-.1-2.4-.4-3.5z" />
        </svg>
        {t('auth.google')}
      </a>
      <div className="flex items-center gap-3 text-xs text-slate-400">
        <span className="h-px flex-1 bg-slate-200" />
        {t('auth.or')}
        <span className="h-px flex-1 bg-slate-200" />
      </div>
    </>
  )
}

const loginSchema = () =>
  z.object({
    email: z.email(tr('validation.email')),
    password: z.string().min(1, tr('validation.password')),
  })

export function LoginPage() {
  const { t } = useTranslation()
  const { me, login } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [params] = useSearchParams()
  const [error, setError] = useState<unknown>(null)
  const [unconfirmed, setUnconfirmed] = useState(false)
  const form = useForm({ resolver: zodResolver(loginSchema()), defaultValues: { email: params.get('email') ?? '', password: '' } })

  const from = (location.state as { from?: string } | null)?.from ?? params.get('returnUrl') ?? '/'
  if (me) return <Navigate to={from} replace />

  const onSubmit = form.handleSubmit(async ({ email, password }) => {
    setError(null)
    setUnconfirmed(false)
    try {
      await login(email, password)
      navigate(from, { replace: true })
    } catch (e) {
      if (e instanceof ApiError && e.problem.type === 'email-not-confirmed') setUnconfirmed(true)
      else setError(e)
    }
  })

  return (
    <AuthShell title={t('auth.loginTitle')} subtitle={t('auth.loginSubtitle')}>
      {params.get('error') === 'google' && <p className="rounded-lg bg-amber-50 p-3 text-sm text-amber-900">{t('auth.googleFailed')}</p>}
      {unconfirmed && (
        <p className="flex gap-2 rounded-lg bg-indigo-50 p-3 text-sm text-indigo-900">
          <MailCheck size={18} className="shrink-0" /> {t('auth.confirmFirst')}
        </p>
      )}

      <GoogleButton returnUrl={from} />

      <form onSubmit={onSubmit} className="space-y-4" noValidate>
        <Field label={t('fields.email')} error={form.formState.errors.email?.message}>
          <Input type="email" autoComplete="email" {...form.register('email')} />
        </Field>
        <Field label={t('fields.password')} error={form.formState.errors.password?.message}>
          <PasswordInput autoComplete="current-password" {...form.register('password')} />
        </Field>
        <ErrorMessage error={error} />
        <Button type="submit" className="w-full py-2.5" disabled={form.formState.isSubmitting}>
          {t('auth.login')}
        </Button>
      </form>
      <div className="flex justify-between text-sm">
        <Link to="/forgot-password" className="text-indigo-700 hover:underline">
          {t('auth.forgot')}
        </Link>
        <Link to={`/register${location.search}`} state={location.state} className="font-medium text-indigo-700 hover:underline">
          {t('auth.noAccount')}
        </Link>
      </div>
    </AuthShell>
  )
}

const registerSchema = () =>
  z.object({
    firstName: z.string().trim().min(1, tr('validation.required')).max(100),
    lastName: z.string().trim().max(100),
    email: z.email(tr('validation.email')),
    password: z.string().min(10, tr('validation.passwordLength')),
  })

export function RegisterPage() {
  const { t } = useTranslation()
  const { me } = useAuth()
  const [params] = useSearchParams()
  const location = useLocation()
  const [sentTo, setSentTo] = useState<string | null>(null)
  const [error, setError] = useState<unknown>(null)
  const form = useForm({
    resolver: zodResolver(registerSchema()),
    defaultValues: { firstName: '', lastName: '', email: params.get('email') ?? '', password: '' },
  })

  const from = (location.state as { from?: string } | null)?.from ?? '/'
  if (me) return <Navigate to={from} replace />
  if (sentTo) return <CheckEmail email={sentTo} />

  const onSubmit = form.handleSubmit(async (values) => {
    setError(null)
    try {
      await api.post('/api/auth/register', { ...values, language: currentLanguage() })
      // Po potvrzení e-mailu se má vrátit tam, odkud přišel (např. pozvánka do kostela).
      if (from !== '/') sessionStorage.setItem('chrm.returnUrl', from)
      setSentTo(values.email)
    } catch (e) {
      setError(e)
    }
  })

  return (
    <AuthShell title={t('auth.registerTitle')} subtitle={t('auth.registerSubtitle')}>
      <GoogleButton returnUrl={from} />
      <form onSubmit={onSubmit} className="space-y-4" noValidate>
        <div className="grid grid-cols-2 gap-3">
          <Field label={t('fields.firstName')} error={form.formState.errors.firstName?.message}>
            <Input autoComplete="given-name" {...form.register('firstName')} />
          </Field>
          <Field label={t('fields.lastName')} error={form.formState.errors.lastName?.message}>
            <Input autoComplete="family-name" {...form.register('lastName')} />
          </Field>
        </div>
        <Field label={t('fields.email')} error={form.formState.errors.email?.message}>
          <Input type="email" autoComplete="email" {...form.register('email')} />
        </Field>
        <Field label={t('fields.password')} error={form.formState.errors.password?.message}>
          <PasswordInput autoComplete="new-password" placeholder={t('auth.passwordHint')} {...form.register('password')} />
        </Field>
        <ErrorMessage error={error} />
        <Button type="submit" className="w-full py-2.5" disabled={form.formState.isSubmitting}>
          {t('auth.register')}
        </Button>
      </form>
      <p className="text-center text-sm text-slate-600">
        {t('auth.haveAccount')}{' '}
        <Link to={`/login${location.search}`} state={location.state} className="font-medium text-indigo-700 hover:underline">
          {t('auth.login')}
        </Link>
      </p>
    </AuthShell>
  )
}

function CheckEmail({ email }: { email: string }) {
  const { t } = useTranslation()
  const [resent, setResent] = useState(false)
  return (
    <AuthShell title={t('auth.checkEmailTitle')}>
      <div className="flex flex-col items-center gap-4 rounded-2xl border border-slate-200 bg-white p-6 text-center">
        <span className="flex h-14 w-14 items-center justify-center rounded-2xl bg-indigo-50 text-indigo-600">
          <MailCheck size={28} />
        </span>
        <p className="text-slate-700">{t('auth.checkEmailText', { email })}</p>
        <p className="text-sm text-slate-500">{t('auth.checkEmailSpam')}</p>
        <Button
          variant="ghost"
          disabled={resent}
          onClick={async () => {
            await api.post('/api/auth/resend-confirmation', { email })
            setResent(true)
          }}
        >
          {resent ? t('auth.resent') : t('auth.resend')}
        </Button>
      </div>
    </AuthShell>
  )
}

/** Odkaz z e-mailu: potvrdí e-mail, přihlásí a pošle dál (do kostela, kam byl pozvaný, nebo na uvítání). */
export function ConfirmEmailPage() {
  const { t } = useTranslation()
  const { reload } = useAuth()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const [error, setError] = useState<unknown>(null)
  const started = useRef(false)

  useEffect(() => {
    if (started.current) return
    started.current = true
    api
      .post('/api/auth/confirm-email', { userId: params.get('userId'), token: params.get('token') })
      .then(async () => {
        await reload()
        const returnUrl = sessionStorage.getItem('chrm.returnUrl') ?? '/'
        sessionStorage.removeItem('chrm.returnUrl')
        navigate(returnUrl, { replace: true })
      })
      .catch(setError)
  }, [params, reload, navigate])

  return (
    <AuthShell title={t('auth.confirmTitle')}>
      {error ? (
        <>
          <ErrorMessage error={error} />
          <Link to="/login" className="text-sm text-indigo-700 hover:underline">
            {t('auth.backToLogin')}
          </Link>
        </>
      ) : (
        <Spinner />
      )}
    </AuthShell>
  )
}

export function ForgotPasswordPage() {
  const { t } = useTranslation()
  const [sent, setSent] = useState(false)
  const form = useForm({ resolver: zodResolver(z.object({ email: z.email(tr('validation.email')) })), defaultValues: { email: '' } })

  const onSubmit = form.handleSubmit(async ({ email }) => {
    await api.post('/api/auth/forgot-password', { email })
    setSent(true)
  })

  return (
    <AuthShell title={t('auth.forgotTitle')} subtitle={sent ? undefined : t('auth.forgotSubtitle')}>
      {sent ? (
        <p className="rounded-lg bg-emerald-50 p-3 text-sm text-emerald-900">{t('auth.forgotSent')}</p>
      ) : (
        <form onSubmit={onSubmit} className="space-y-4" noValidate>
          <Field label={t('fields.email')} error={form.formState.errors.email?.message}>
            <Input type="email" autoComplete="email" {...form.register('email')} />
          </Field>
          <Button type="submit" className="w-full py-2.5" disabled={form.formState.isSubmitting}>
            {t('auth.sendLink')}
          </Button>
        </form>
      )}
      <Link to="/login" className="block text-sm text-indigo-700 hover:underline">
        {t('auth.backToLogin')}
      </Link>
    </AuthShell>
  )
}

export function ResetPasswordPage() {
  const { t } = useTranslation()
  const [params] = useSearchParams()
  const navigate = useNavigate()
  const [error, setError] = useState<unknown>(null)
  const form = useForm({
    resolver: zodResolver(z.object({ password: z.string().min(10, tr('validation.passwordLength')) })),
    defaultValues: { password: '' },
  })

  const onSubmit = form.handleSubmit(async ({ password }) => {
    setError(null)
    try {
      await api.post('/api/auth/reset-password', { userId: params.get('userId'), token: params.get('token'), password })
      navigate('/login', { replace: true })
    } catch (e) {
      setError(e)
    }
  })

  return (
    <AuthShell title={t('auth.resetTitle')}>
      <form onSubmit={onSubmit} className="space-y-4" noValidate>
        <Field label={t('fields.newPassword')} error={form.formState.errors.password?.message}>
          <PasswordInput autoComplete="new-password" placeholder={t('auth.passwordHint')} {...form.register('password')} />
        </Field>
        <ErrorMessage error={error} />
        <Button type="submit" className="w-full py-2.5" disabled={form.formState.isSubmitting}>
          {t('auth.savePassword')}
        </Button>
      </form>
    </AuthShell>
  )
}

import { useQuery } from '@tanstack/react-query'
import { CheckCircle2, Church, Clock, Link2, MapPin, Sparkles } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate, useParams } from 'react-router'
import { ApiError, api } from '../api/client'
import { useAuthOptions } from '../api/hooks'
import type { InviteInfo, JoinResult, MyChurch, PersonSuggestion } from '../api/types'
import { useAuth } from '../auth/authContext'
import { LanguageSwitch } from '../components/Layout'
import { Button, Card, ErrorMessage, Field, Input, Spinner, Textarea } from '../components/ui'

/** Účet bez kostela (nebo „přidat další kostel“): založit vlastní, nebo se přidat odkazem. */
export function WelcomePage() {
  const { t } = useTranslation()
  const { me, church, reload } = useAuth()
  const navigate = useNavigate()
  const [name, setName] = useState('')
  const [city, setCity] = useState('')
  const [link, setLink] = useState('')
  const [error, setError] = useState<unknown>(null)
  const [busy, setBusy] = useState(false)
  const options = useAuthOptions()
  const canCreate = !!me?.isPlatformAdmin || options.data?.churchCreationOpen === true

  const create = async () => {
    setError(null)
    setBusy(true)
    try {
      await api.post<MyChurch>('/api/churches', { name, city: city || null })
      await reload()
      navigate('/schedule')
    } catch (e) {
      setError(e)
    } finally {
      setBusy(false)
    }
  }

  const openLink = () => {
    const code = link.trim().split('/').filter(Boolean).pop()
    if (code) navigate(`/join/${code}`)
  }

  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <div className="pt-2">
        <h1 className="text-2xl font-bold tracking-tight">
          {church ? t('welcome.addTitle') : t('welcome.title', { name: me?.firstName })}
        </h1>
        <p className="mt-1 text-slate-600">{t('welcome.subtitle')}</p>
      </div>

      <div className={canCreate ? 'grid gap-4 md:grid-cols-2' : 'mx-auto max-w-md'}>
        <Card className="space-y-4">
          <div className="flex items-center gap-3">
            <span className="flex h-11 w-11 items-center justify-center rounded-xl bg-indigo-50 text-indigo-600">
              <Link2 size={22} />
            </span>
            <div>
              <h2 className="font-semibold">{t('welcome.joinTitle')}</h2>
              <p className="text-sm text-slate-500">{t('welcome.joinText')}</p>
            </div>
          </div>
          <Field label={t('welcome.inviteLink')}>
            <Input value={link} onChange={(e) => setLink(e.target.value)} placeholder="https://…/join/abc123" />
          </Field>
          <Button variant="secondary" className="w-full" onClick={openLink} disabled={!link.trim()}>
            {t('welcome.open')}
          </Button>
          <p className="text-xs text-slate-500">{t('welcome.joinHint')}</p>
        </Card>

        {canCreate && (
        <Card className="space-y-4">
          <div className="flex items-center gap-3">
            <span className="flex h-11 w-11 items-center justify-center rounded-xl bg-emerald-50 text-emerald-700">
              <Sparkles size={22} />
            </span>
            <div>
              <h2 className="font-semibold">{t('welcome.createTitle')}</h2>
              <p className="text-sm text-slate-500">{t('welcome.createText')}</p>
            </div>
          </div>
          <Field label={t('fields.churchName')}>
            <Input value={name} onChange={(e) => setName(e.target.value)} placeholder={t('welcome.namePlaceholder')} />
          </Field>
          <Field label={t('fields.city')}>
            <Input value={city} onChange={(e) => setCity(e.target.value)} />
          </Field>
          <ErrorMessage error={error} />
          <Button className="w-full" onClick={create} disabled={!name.trim() || busy}>
            {t('welcome.create')}
          </Button>
          <p className="text-xs text-slate-500">{t('welcome.createHint')}</p>
        </Card>
        )}
      </div>
    </div>
  )
}

/** Pozvánkový odkaz /join/{kód} – funguje i bez přihlášení (nejdřív se zaregistruje, pak se sem vrátí). */
export function JoinPage() {
  const { t } = useTranslation()
  const { code = '' } = useParams()
  const { me, reload } = useAuth()
  const navigate = useNavigate()
  const [message, setMessage] = useState('')
  const [result, setResult] = useState<JoinResult | null>(null)
  const [error, setError] = useState<unknown>(null)
  // „Nejste to vy?“ – předvyplní se jméno z účtu, dá se přepsat (v rozpisu může být pod přezdívkou).
  const [name, setName] = useState(me ? `${me.firstName} ${me.lastName}`.trim() : '')
  const [claimedId, setClaimedId] = useState<string | null>(null)
  const info = useQuery({ queryKey: ['invite', code, !!me], queryFn: () => api.get<InviteInfo>(`/api/churches/invite/${code}`) })
  const canRequest = !!me && !!info.data && !info.data.isMember && !info.data.hasPendingRequest && !result
  const suggestions = useQuery({
    queryKey: ['invite-suggestions', code, name.trim()],
    queryFn: () => api.get<PersonSuggestion[]>(`/api/churches/invite/${code}/suggestions?name=${encodeURIComponent(name.trim())}`),
    enabled: canRequest && name.trim().length >= 2,
    staleTime: 60_000,
  })

  const join = async () => {
    setError(null)
    try {
      const joined = await api.post<JoinResult>(`/api/churches/invite/${code}/join`, { message: message || null, claimedPersonId: claimedId })
      if (joined.joined) {
        await reload()
        navigate('/')
      } else setResult(joined)
    } catch (e) {
      setError(e)
    }
  }

  const returnState = { from: `/join/${code}` }

  return (
    <div className="flex min-h-screen flex-col bg-gradient-to-b from-indigo-50 to-slate-50">
      <div className="flex justify-end p-3">
        <LanguageSwitch />
      </div>
      <div className="flex flex-1 items-start justify-center px-4 pt-6 pb-10 sm:items-center">
        <div className="w-full max-w-md">
          {info.isLoading && <Spinner />}
          {info.error && (
            <Card className="space-y-3 text-center">
              <p className="font-semibold">{t('join.invalid')}</p>
              <p className="text-sm text-slate-500">{info.error instanceof ApiError && info.error.status === 404 ? t('join.invalidText') : t('common.somethingWrong')}</p>
              <Link to="/" className="text-sm text-indigo-700 hover:underline">
                {t('join.home')}
              </Link>
            </Card>
          )}
          {info.data && (
            <Card className="space-y-5 p-6">
              <div className="flex flex-col items-center gap-3 text-center">
                <span className="flex h-16 w-16 items-center justify-center rounded-2xl bg-gradient-to-br from-indigo-500 to-emerald-600 text-white shadow-lg">
                  <Church size={32} />
                </span>
                <div>
                  <p className="text-sm text-slate-500">{t('join.invitedTo')}</p>
                  <h1 className="text-2xl font-bold">{info.data.churchName}</h1>
                  {info.data.city && (
                    <p className="mt-1 flex items-center justify-center gap-1 text-sm text-slate-500">
                      <MapPin size={14} /> {info.data.city}
                    </p>
                  )}
                </div>
              </div>

              {!me && (
                <div className="space-y-3">
                  <p className="text-center text-sm text-slate-600">{t('join.needAccount')}</p>
                  <Link to="/register" state={returnState} className="block">
                    <Button className="w-full py-2.5">{t('join.register')}</Button>
                  </Link>
                  <Link to="/login" state={returnState} className="block">
                    <Button variant="secondary" className="w-full py-2.5">
                      {t('join.login')}
                    </Button>
                  </Link>
                </div>
              )}

              {me && info.data.isMember && (
                <div className="space-y-3 text-center">
                  <p className="flex items-center justify-center gap-2 text-emerald-700">
                    <CheckCircle2 size={18} /> {t('join.alreadyMember')}
                  </p>
                  <Button className="w-full" onClick={join}>
                    {t('join.open')}
                  </Button>
                </div>
              )}

              {me && !info.data.isMember && (info.data.hasPendingRequest || result?.pending) && (
                <div className="space-y-2 rounded-xl bg-amber-50 p-4 text-center text-amber-900">
                  <Clock className="mx-auto" size={24} />
                  <p className="font-semibold">{t('join.pendingTitle')}</p>
                  <p className="text-sm">{t('join.pendingText')}</p>
                </div>
              )}

              {canRequest && (
                <div className="space-y-3">
                  <div className="space-y-2 rounded-xl border border-slate-200 p-3">
                    <Field label={t('join.nameInList')}>
                      <Input value={name} onChange={(e) => { setName(e.target.value); setClaimedId(null) }} />
                    </Field>
                    {(suggestions.data?.length ?? 0) > 0 && (
                      <div className="space-y-1.5">
                        <p className="text-sm font-medium text-slate-700">{t('join.isThisYou')}</p>
                        {suggestions.data!.map((s) => (
                          <label key={s.personId} className="flex cursor-pointer items-center gap-2 rounded-lg px-2 py-1.5 text-sm hover:bg-slate-50">
                            <input type="radio" name="claim" checked={claimedId === s.personId} onChange={() => setClaimedId(s.personId)} />
                            {t('join.thatsMe', { name: s.displayName })}
                          </label>
                        ))}
                        <label className="flex cursor-pointer items-center gap-2 rounded-lg px-2 py-1.5 text-sm text-slate-600 hover:bg-slate-50">
                          <input type="radio" name="claim" checked={claimedId === null} onChange={() => setClaimedId(null)} />
                          {t('join.noneOfThem')}
                        </label>
                        <p className="text-xs text-slate-500">{t('join.claimHint')}</p>
                      </div>
                    )}
                  </div>
                  <Field label={t('join.message')}>
                    <Textarea rows={3} value={message} onChange={(e) => setMessage(e.target.value)} placeholder={t('join.messagePlaceholder')} />
                  </Field>
                  <ErrorMessage error={error} />
                  <Button className="w-full py-2.5" onClick={join}>
                    {t('join.request')}
                  </Button>
                  <p className="text-center text-xs text-slate-500">{t('join.requestHint')}</p>
                </div>
              )}
            </Card>
          )}
          {me && (
            <p className="mt-4 text-center text-sm">
              <Link to="/" className="text-indigo-700 hover:underline">
                {t('join.home')}
              </Link>
            </p>
          )}
        </div>
      </div>
    </div>
  )
}


import { Ban, Check, KeyRound, Lock, Sparkles, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { api } from '../api/client'
import { usePlatform, useApiMutation } from '../api/hooks'
import type { ChurchMe } from '../api/types'
import { useAuth } from '../auth/authContext'
import { RequireAbility } from '../auth/guards'
import { Badge, Button, Card, ErrorMessage, Field, Input, PageHeader, PasswordInput, Spinner, Toggle, cx } from '../components/ui'
import { setLanguage, type Language } from '../i18n'
import { formatDate, fullName } from '../lib/labels'
import { viewAs } from '../lib/viewAs'
import { KeyHelp } from './reading/KeyHelp'

function Saved({ show }: { show: boolean }) {
  const { t } = useTranslation()
  return show ? (
    <span className="flex items-center gap-1 text-sm text-emerald-700">
      <Check size={16} /> {t('common.saved')}
    </span>
  ) : null
}

/** Přezdívka platí v otevřeném kostele – jméno tam vede správce, přezdívku si řídí každý sám. */
function NicknameCard({ church }: { church: ChurchMe }) {
  const { t } = useTranslation()
  const { reload } = useAuth()
  const [nickname, setNickname] = useState(church.nickname ?? '')
  const [show, setShow] = useState(church.showNickname)
  const save = useApiMutation(
    () => api.put('/api/me/nickname', { nickname: nickname.trim() || null, showNickname: show }),
    [['forum'], ['schedule'], ['my-schedule'], ['people'], ['person'], ['teams'], ['groups'], ['group'], ['bands']],
  )
  const first = nickname.split(',').map((n) => n.trim()).find(Boolean)

  return (
    <Card title={t('settings.nickname')}>
      <div className="space-y-3">
        <Input aria-label={t('settings.nickname')} value={nickname} maxLength={200} placeholder={t('settings.nicknameHint')} onChange={(e) => setNickname(e.target.value)} />
        <Toggle checked={show} onChange={setShow} label={t('settings.showNickname')} />
        <p className="text-sm text-slate-600">{t('settings.shownAs', { name: fullName({ ...church, shownAs: show ? first : null }) })}</p>
        <p className="text-xs text-slate-500">{t('settings.nicknameExplain')}</p>
        <ErrorMessage error={save.error} />
        <div className="flex items-center justify-end gap-3">
          <Saved show={save.isSuccess} />
          <Button
            disabled={save.isPending}
            onClick={async () => {
              await save.mutateAsync(undefined)
              await reload()
            }}
          >
            {t('common.save')}
          </Button>
        </div>
      </div>
    </Card>
  )
}

export function SettingsPage() {
  const { t, i18n } = useTranslation()
  const { me, reload } = useAuth()
  const [firstName, setFirstName] = useState(me?.firstName ?? '')
  const [lastName, setLastName] = useState(me?.lastName ?? '')
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [aiKey, setAiKey] = useState('')
  const profile = useApiMutation(() => api.put('/api/account/profile', { firstName, lastName: lastName || null }), [])
  const password = useApiMutation(() => api.put('/api/account/password', { currentPassword: current || null, newPassword: next }), [])
  const saveKey = useApiMutation(() => api.put('/api/account/ai-key', { key: aiKey.trim() }), [['bible', 'key']])
  const shareKey = useApiMutation((shared: boolean) => api.put('/api/account/ai-key/shared', { shared }), [['bible', 'key']])
  const removeKey = useApiMutation(() => api.delete('/api/account/ai-key'), [['bible', 'key']])
  if (!me) return null

  const changeLanguage = async (language: Language) => {
    await setLanguage(language)
    await api.put('/api/account/language', { language })
    await reload()
  }

  return (
    <div className="mx-auto max-w-2xl space-y-5">
      <PageHeader title={t('settings.title')} subtitle={me.email} />

      <Card title={t('settings.profile')}>
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label={t('fields.firstName')}>
            <Input value={firstName} onChange={(e) => setFirstName(e.target.value)} />
          </Field>
          <Field label={t('fields.lastName')}>
            <Input value={lastName} onChange={(e) => setLastName(e.target.value)} />
          </Field>
        </div>
        <p className="mt-2 text-xs text-slate-500">{t('settings.profileHint')}</p>
        <ErrorMessage error={profile.error} />
        <div className="mt-3 flex items-center justify-end gap-3">
          <Saved show={profile.isSuccess} />
          <Button
            onClick={async () => {
              await profile.mutateAsync(undefined)
              await reload()
            }}
            disabled={!firstName.trim() || profile.isPending}
          >
            {t('common.save')}
          </Button>
        </div>
      </Card>

      {me.church && <NicknameCard key={me.church.churchId} church={me.church} />}

      <Card title={t('settings.language')}>
        <div className="flex gap-2">
          {(['cs', 'en'] as const).map((language) => (
            <button
              key={language}
              type="button"
              onClick={() => changeLanguage(language)}
              className={cx(
                'flex-1 rounded-xl border px-4 py-3 text-sm font-medium transition',
                i18n.language === language ? 'border-indigo-500 bg-indigo-50 text-indigo-700' : 'border-slate-200 hover:border-slate-300',
              )}
            >
              {language === 'cs' ? 'Čeština' : 'English'}
            </button>
          ))}
        </div>
      </Card>

      {!viewAs && <>
      <Card title={<span className="flex items-center gap-2"><Sparkles size={18} className="text-indigo-600" />{t('settings.aiTitle')}</span>}>
        <p className="mb-3 text-sm text-slate-600">{t('settings.aiText')}</p>
        {me.aiKey ? (
          <div className="flex flex-wrap items-center gap-3 rounded-xl bg-slate-50 p-3">
            <KeyRound size={18} className="text-slate-500" />
            <span className="flex-1 text-sm">
              <Badge color="indigo">{t(`settings.provider.${me.aiKey.provider}`, { defaultValue: me.aiKey.provider })}</Badge>{' '}
              <code className="text-slate-600">{me.aiKey.hint}</code>
            </span>
            <Button
              variant="ghost"
              className="text-rose-700 hover:bg-rose-50"
              onClick={async () => {
                await removeKey.mutateAsync(undefined)
                await reload()
              }}
            >
              <Trash2 size={16} /> {t('common.remove')}
            </Button>
          </div>
        ) : (
          <div className="space-y-3">
            <KeyHelp inSettings />
            <Field label={t('settings.aiKey')}>
              <PasswordInput autoComplete="off" value={aiKey} onChange={(e) => setAiKey(e.target.value)} placeholder="AIza… / AQ.… / sk-ant-…" />
            </Field>
            <ErrorMessage error={saveKey.error} />
            <div className="flex justify-end">
              <Button
                onClick={async () => {
                  await saveKey.mutateAsync(undefined)
                  setAiKey('')
                  await reload()
                }}
                disabled={aiKey.trim().length < 20 || saveKey.isPending}
              >
                {t('settings.aiSave')}
              </Button>
            </div>
          </div>
        )}
        {me.isPlatformAdmin && me.aiKey?.provider === 'gemini' && (
          <div className="mt-3 rounded-xl border border-slate-200 p-3">
            <Toggle
              checked={me.aiKey.shared}
              disabled={shareKey.isPending}
              label={t('settings.aiShare')}
              onChange={async (shared) => {
                await shareKey.mutateAsync(shared)
                await reload()
              }}
            />
            <p className="text-xs text-slate-500">{t('settings.aiShareText')}</p>
            <ErrorMessage error={shareKey.error} />
          </div>
        )}
        <p className="mt-3 flex items-center gap-1.5 text-xs text-slate-500">
          <Lock size={13} /> {t('settings.aiSecurity')}
        </p>
      </Card>

      <Card title={me.hasPassword ? t('settings.changePassword') : t('settings.addPassword')}>
        <div className="space-y-3">
          {me.hasPassword && (
            <Field label={t('fields.currentPassword')}>
              <PasswordInput autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} />
            </Field>
          )}
          <Field label={t('fields.newPassword')}>
            <PasswordInput autoComplete="new-password" placeholder={t('auth.passwordHint')} value={next} onChange={(e) => setNext(e.target.value)} />
          </Field>
          <ErrorMessage error={password.error} />
          <div className="flex items-center justify-end gap-3">
            <Saved show={password.isSuccess} />
            <Button
              onClick={async () => {
                await password.mutateAsync(undefined)
                setCurrent('')
                setNext('')
              }}
              disabled={next.length < 10 || password.isPending}
            >
              {t('common.save')}
            </Button>
          </div>
        </div>
        {me.hasGoogleLogin && <p className="mt-3 text-xs text-slate-500">{t('settings.googleLinked')}</p>}
      </Card>
      </>}
    </div>
  )
}

export function PlatformPage() {
  const { t } = useTranslation()
  const { me } = useAuth()
  const platform = usePlatform()
  const block = useApiMutation(({ id, blocked }: { id: string; blocked: boolean }) => api.post(`/api/platform/churches/${id}/${blocked ? 'block' : 'unblock'}`), [['platform']])
  const remove = useApiMutation((id: string) => api.delete(`/api/platform/churches/${id}`), [['platform']])

  return (
    <RequireAbility allowed={!!me?.isPlatformAdmin}>
      <div className="mx-auto max-w-4xl space-y-5">
        <PageHeader title={t('platform.title')} subtitle={t('platform.subtitle')} />
        {platform.isLoading && <Spinner />}
        {platform.data && (
          <>
            <div className="grid grid-cols-2 gap-3">
              <Card className="text-center">
                <p className="text-3xl font-bold">{platform.data.churches}</p>
                <p className="text-sm text-slate-500">{t('platform.churches')}</p>
              </Card>
              <Card className="text-center">
                <p className="text-3xl font-bold">{platform.data.users}</p>
                <p className="text-sm text-slate-500">{t('platform.accounts')}</p>
              </Card>
            </div>
            <ErrorMessage error={block.error ?? remove.error} />
            <Card className="overflow-x-auto p-0">
              <table className="w-full text-sm">
                <thead className="bg-slate-50 text-left text-xs text-slate-500">
                  <tr>
                    <th className="px-4 py-2">{t('platform.church')}</th>
                    <th className="px-4 py-2">{t('platform.created')}</th>
                    <th className="px-4 py-2 text-right">{t('platform.members')}</th>
                    <th className="px-4 py-2 text-right">{t('platform.people')}</th>
                    <th className="px-4 py-2" />
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {platform.data.items.map((church) => (
                    <tr key={church.id} className={cx(church.isBlocked && 'bg-rose-50/50')}>
                      <td className="px-4 py-2">
                        <span className="font-medium">{church.name}</span>
                        {church.city && <span className="text-slate-500"> · {church.city}</span>}
                        {church.isBlocked && <Badge color="rose">{t('platform.blocked')}</Badge>}
                      </td>
                      <td className="px-4 py-2 text-slate-500">{formatDate(church.createdAt)}</td>
                      <td className="px-4 py-2 text-right">{church.membersWithAccess}</td>
                      <td className="px-4 py-2 text-right">{church.peopleCount}</td>
                      <td className="px-4 py-2 text-right whitespace-nowrap">
                        <Button variant="ghost" className="px-2" onClick={() => block.mutate({ id: church.id, blocked: !church.isBlocked })}>
                          <Ban size={16} /> {church.isBlocked ? t('platform.unblock') : t('platform.block')}
                        </Button>
                        <Button
                          variant="ghost"
                          className="px-2 text-rose-700 hover:bg-rose-50"
                          onClick={() => prompt(t('platform.deleteConfirm', { name: church.name })) === church.name && remove.mutate(church.id)}
                        >
                          <Trash2 size={16} />
                        </Button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </Card>
            <p className="text-xs text-slate-500">{t('platform.privacy')}</p>
          </>
        )}
      </div>
    </RequireAbility>
  )
}

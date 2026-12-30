import { ArrowRight, BadgeCheck, BookOpen, Check, Church, Gamepad2, Hand, HandHeart, Music, Sparkles, User, UserPlus, type LucideIcon } from 'lucide-react'
import { useEffect, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { useAuth } from '../auth/authContext'
import { InstallSteps } from '../components/InstallApp'
import { LanguageSwitch } from '../components/Layout'
import { cx } from '../components/ui'
import { defaultRoleGuide, guideItems, markGuideSeen } from '../lib/guide'
import { roleLabel } from '../lib/labels'

function Step({ number, title, className, children }: { number: number; title: string; className: string; children: ReactNode }) {
  return (
    <section className={cx('rounded-3xl p-5 shadow-sm sm:p-6', className)}>
      <h2 className="mb-3 flex items-center gap-3 text-xl font-bold">
        <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-white text-base shadow-sm">{number}</span>
        {title}
      </h2>
      {children}
    </section>
  )
}

/** Krátký barevný návod pro nové lidi. Je veřejný (odkaz v pozvánce); přihlášenému ukáže i jeho roli. */
export function GuidePage() {
  const { t } = useTranslation()
  const { me, church } = useAuth()
  useEffect(markGuideSeen, [])

  const guide = { ...defaultRoleGuide, ...church?.roleGuide }
  const people: { key: string; icon: LucideIcon; title: string; items: string[]; note?: string; color: string }[] = [
    { key: 'Neclen', icon: UserPlus, title: t('roles.Neclen'), items: guideItems(guide.Neclen), note: t('guide.nonMemberText'), color: 'bg-slate-100 text-slate-700' },
    { key: 'Clen', icon: User, title: t('roles.Clen'), items: guideItems(guide.Clen), color: 'bg-sky-100 text-sky-800' },
    { key: 'Hudebnik', icon: Music, title: t('roles.Hudebnik'), items: guideItems(guide.Hudebnik), color: 'bg-emerald-100 text-emerald-800' },
    { key: 'Sluzba', icon: HandHeart, title: t('roles.Sluzba'), items: guideItems(guide.Sluzba), note: t('guide.serving'), color: 'bg-rose-100 text-rose-800' },
  ]
  const otherApps = [BookOpen, Gamepad2]

  return (
    <div className="min-h-screen bg-gradient-to-b from-amber-50 via-white to-sky-50">
      <div className="mx-auto max-w-2xl space-y-4 px-4 pt-3 pb-12">
        <div className="flex justify-end">
          <LanguageSwitch />
        </div>
        <header className="pb-2 text-center">
          <span className="mx-auto mb-3 flex h-16 w-16 items-center justify-center rounded-3xl bg-gradient-to-br from-amber-400 to-rose-400 text-white shadow-lg">
            <Sparkles size={32} />
          </span>
          <h1 className="text-3xl font-extrabold tracking-tight">{me ? t('guide.titleName', { name: me.firstName }) : t('guide.title')}</h1>
          <p className="mt-1 text-slate-600">{t('guide.subtitle')}</p>
        </header>

        <Step number={1} title={t('guide.install')} className="bg-violet-100 text-violet-950">
          <InstallSteps />
        </Step>

        <Step number={2} title={t('guide.step1')} className="bg-sky-100 text-sky-950">
          <div className="flex items-center gap-3 rounded-2xl bg-white p-3 shadow-md ring-4 ring-sky-300">
            <span className="flex h-12 w-12 shrink-0 items-center justify-center rounded-2xl bg-gradient-to-br from-indigo-500 to-emerald-600 text-white">
              <Church size={24} />
            </span>
            <span className="flex-1 text-lg font-semibold text-slate-900">{t('apps.church')}</span>
            <ArrowRight size={20} className="text-sky-500" />
          </div>
          <div className="mt-3 flex items-center gap-2 text-sm">
            {otherApps.map((Icon, index) => (
              <span key={index} className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-white/60 text-slate-400">
                <Icon size={18} />
              </span>
            ))}
            <span>{t('guide.step1Text')}</span>
          </div>
        </Step>

        <Step number={3} title={t('guide.step2')} className="bg-amber-100 text-amber-950">
          {church ? (
            <div className="flex flex-wrap items-center gap-2">
              <span>{t('guide.yourRole')}</span>
              {church.roles.map((role) => (
                <span key={role} className="inline-flex items-center gap-1.5 rounded-full bg-white px-3 py-1.5 font-semibold shadow-sm">
                  <BadgeCheck size={17} className="text-amber-500" /> {church.tags.find((tag) => tag.code === role)?.name ?? roleLabel[role]}
                </span>
              ))}
              {church.roles.includes('Neclen') && <p className="w-full text-sm">{t('guide.noRole')}</p>}
            </div>
          ) : (
            <p>{t('guide.roleText')}</p>
          )}
          <p className="mt-4 font-bold">{t('guide.selfTitle')}</p>
          <p className="mt-1 text-sm">{t('guide.selfText')}</p>
          {church ? (
            <Link to="/ask" className="mt-3 inline-flex min-h-11 items-center gap-2 rounded-xl bg-white px-4 font-semibold text-amber-900 shadow-sm hover:shadow">
              <Hand size={18} /> {t('ask.cta')}
            </Link>
          ) : (
            <p className="mt-2 text-sm">{t('guide.askText')}</p>
          )}
        </Step>

        <Step number={4} title={t('guide.step3')} className="bg-emerald-50 text-emerald-950">
          <div className="grid gap-3 sm:grid-cols-2">
            {people.map((p) => (
              <div key={p.key} className={cx('rounded-2xl p-4', p.color)}>
                <p className="mb-2 flex items-center gap-2 text-lg font-bold">
                  <p.icon size={20} /> {p.title}
                </p>
                {p.note && <p className="mb-1 text-sm">{p.note}</p>}
                {p.items.length > 0 ? (
                  <ul className="space-y-1 text-sm">
                    {p.items.map((item) => (
                      <li key={item} className="flex items-center gap-2">
                        <Check size={16} className="shrink-0" /> {t(`guide.can.${item.replace('.', '_')}`)}
                      </li>
                    ))}
                  </ul>
                ) : (
                  <p className="text-sm">{t(p.key === 'Neclen' ? 'guide.nonMemberEmpty' : 'guide.nothing')}</p>
                )}
              </div>
            ))}
          </div>
          {!church && <p className="mt-3 text-sm">{t('guide.usualSetup')}</p>}
          {guideItems(guide.Sluzba).includes('schedule.read') && <p className="mt-3 text-sm">{t('guide.servingTip')}</p>}
        </Step>

        <section className="rounded-3xl bg-gradient-to-r from-amber-400 via-orange-400 to-rose-400 p-5 text-center text-white shadow-md sm:p-6">
          <h2 className="text-xl font-bold">{t('guide.outroTitle')}</h2>
          <p className="mt-1 font-medium">{t('guide.outroText')}</p>
        </section>

        <Link
          to={church ? '/church' : me ? '/' : '/login'}
          className="flex items-center justify-center gap-2 rounded-3xl bg-gradient-to-r from-indigo-600 to-emerald-600 p-4 text-lg font-bold text-white shadow-md transition hover:shadow-lg"
        >
          {t(church ? 'guide.go' : me ? 'guide.goHome' : 'guide.signIn')} <ArrowRight size={22} />
        </Link>
      </div>
    </div>
  )
}

import { Check, Copy, Eye, EyeOff, FileUp, X } from 'lucide-react'
import { useEffect, useRef, useState, type ButtonHTMLAttributes, type InputHTMLAttributes, type ReactNode, type Ref, type SelectHTMLAttributes, type TextareaHTMLAttributes } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../api/client'
import { t } from '../i18n'

export const cx = (...classes: (string | false | null | undefined)[]) => classes.filter(Boolean).join(' ')

type Variant = 'primary' | 'secondary' | 'danger' | 'ghost'

const variants: Record<Variant, string> = {
  primary: 'bg-indigo-600 text-white hover:bg-indigo-700 disabled:bg-indigo-300',
  secondary: 'border border-slate-300 bg-white text-slate-800 hover:bg-slate-50 disabled:text-slate-400',
  danger: 'bg-rose-600 text-white hover:bg-rose-700 disabled:bg-rose-300',
  ghost: 'text-indigo-700 hover:bg-indigo-50',
}

export function Button({ variant = 'primary', className, ...props }: ButtonHTMLAttributes<HTMLButtonElement> & { variant?: Variant }) {
  return (
    <button
      type="button"
      {...props}
      className={cx(
        'inline-flex items-center justify-center gap-1.5 rounded-lg px-3 py-2 text-sm font-medium transition active:scale-[0.98] disabled:cursor-not-allowed',
        variants[variant],
        className,
      )}
    />
  )
}

const fieldClass =
  'w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm shadow-sm focus:border-indigo-500 focus:outline-none focus:ring-2 focus:ring-indigo-200'

export const Input = ({ className, ...props }: InputHTMLAttributes<HTMLInputElement>) => (
  <input {...props} className={cx(fieldClass, className)} />
)

/** Pole pro heslo s okem – klik heslo ukáže, další klik zase skryje (hlavně kvůli psaní na mobilu). */
export function PasswordInput({ className, ref, ...props }: Omit<InputHTMLAttributes<HTMLInputElement>, 'type'> & { ref?: Ref<HTMLInputElement> }) {
  const { t: tt } = useTranslation()
  const [visible, setVisible] = useState(false)
  return (
    <div className="relative">
      <input {...props} ref={ref} type={visible ? 'text' : 'password'} className={cx(fieldClass, 'pr-11', className)} />
      <button
        type="button"
        onClick={() => setVisible((v) => !v)}
        className="absolute inset-y-0 right-0 flex items-center px-3 text-slate-400 hover:text-slate-700"
        aria-label={visible ? tt('auth.hidePassword') : tt('auth.showPassword')}
        aria-pressed={visible}
        title={visible ? tt('auth.hidePassword') : tt('auth.showPassword')}
      >
        {visible ? <EyeOff size={18} /> : <Eye size={18} />}
      </button>
    </div>
  )
}

export const Select = ({ className, ...props }: SelectHTMLAttributes<HTMLSelectElement>) => (
  <select {...props} className={cx(fieldClass, 'select-arrow cursor-pointer', className)} />
)

export const Textarea = ({ className, ...props }: TextareaHTMLAttributes<HTMLTextAreaElement>) => (
  <textarea {...props} className={cx(fieldClass, className)} />
)

export function Field({ label, error, children }: { label: string; error?: string; children: ReactNode }) {
  return (
    <label className="block space-y-1">
      <span className="text-sm font-medium text-slate-700">{label}</span>
      {children}
      {error && <span className="text-xs text-rose-600">{error}</span>}
    </label>
  )
}

export function Card({ title, actions, children, className }: { title?: ReactNode; actions?: ReactNode; children: ReactNode; className?: string }) {
  return (
    <section className={cx('rounded-2xl border border-slate-200 bg-white p-4 shadow-sm', className)}>
      {(title || actions) && (
        <header className="mb-3 flex items-center justify-between gap-2">
          {title && <h2 className="font-semibold text-slate-900">{title}</h2>}
          {actions}
        </header>
      )}
      {children}
    </section>
  )
}

export function PageHeader({ title, subtitle, actions }: { title: string; subtitle?: ReactNode; actions?: ReactNode }) {
  return (
    <div className="mb-5 flex flex-wrap items-end justify-between gap-3">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-slate-900">{title}</h1>
        {subtitle && <p className="text-sm text-slate-500">{subtitle}</p>}
      </div>
      {actions && <div className="flex flex-wrap gap-2">{actions}</div>}
    </div>
  )
}

const badgeColors = {
  gray: 'bg-slate-100 text-slate-700',
  indigo: 'bg-indigo-100 text-indigo-800',
  green: 'bg-emerald-100 text-emerald-800',
  amber: 'bg-amber-100 text-amber-800',
  rose: 'bg-rose-100 text-rose-800',
  red: 'bg-rose-600 text-white',
}

export function Badge({ color = 'gray', children }: { color?: keyof typeof badgeColors; children: ReactNode }) {
  return <span className={cx('inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium', badgeColors[color])}>{children}</span>
}

export const Spinner = () => (
  <div className="flex justify-center p-8" role="status" aria-label={t('common.loading')}>
    <span className="h-6 w-6 animate-spin rounded-full border-2 border-indigo-200 border-t-indigo-600" />
  </div>
)

export function ErrorMessage({ error }: { error: unknown }) {
  if (!error) return null
  const messages = error instanceof ApiError ? (error.fieldErrors.length ? error.fieldErrors : [error.message]) : [t('common.somethingWrong')]
  return (
    <div className="rounded-lg bg-rose-50 p-3 text-sm text-rose-800" role="alert">
      {messages.map((message) => (
        <p key={message}>{message}</p>
      ))}
    </div>
  )
}

export const Empty = ({ children }: { children: ReactNode }) => <p className="py-4 text-center text-sm text-slate-500">{children}</p>

/** Dialog: na mobilu vyjede zespodu, na počítači uprostřed. Esc a klik vedle zavře. */
export function Modal({ title, onClose, children, footer, wide }: { title: ReactNode; onClose: () => void; children: ReactNode; footer?: ReactNode; wide?: boolean }) {
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => event.key === 'Escape' && onClose()
    document.addEventListener('keydown', onKey)
    const overflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    return () => {
      document.removeEventListener('keydown', onKey)
      document.body.style.overflow = overflow
    }
  }, [onClose])

  return (
    <div className="fixed inset-0 z-50 flex items-end justify-center bg-slate-900/40 backdrop-blur-[1px] sm:items-center sm:p-4" onMouseDown={onClose}>
      <div
        role="dialog"
        aria-modal="true"
        className={cx('flex max-h-[92vh] w-full flex-col rounded-t-3xl bg-white shadow-xl sm:rounded-2xl', wide ? 'sm:max-w-2xl' : 'sm:max-w-md')}
        onMouseDown={(event) => event.stopPropagation()}
      >
        <header className="flex items-start justify-between gap-3 border-b border-slate-100 px-5 py-4">
          <div className="min-w-0 font-semibold text-slate-900">{title}</div>
          <button type="button" onClick={onClose} className="-m-1 rounded-lg p-1 text-slate-400 hover:bg-slate-100 hover:text-slate-700" aria-label={t('common.close')}>
            <X size={20} />
          </button>
        </header>
        <div className="flex-1 overflow-y-auto px-5 py-4">{children}</div>
        {footer && <footer className="flex flex-wrap justify-end gap-2 border-t border-slate-100 px-5 py-3">{footer}</footer>}
      </div>
    </div>
  )
}

/** Tlačítko „Kopírovat“ se zpětnou vazbou „Zkopírováno“. */
export function CopyButton({ text, label, variant = 'secondary', className }: { text: string; label?: string; variant?: Variant; className?: string }) {
  const { t: tr } = useTranslation()
  const [copied, setCopied] = useState(false)
  const copy = async () => {
    await navigator.clipboard.writeText(text)
    setCopied(true)
    setTimeout(() => setCopied(false), 1800)
  }
  return (
    <Button variant={variant} onClick={copy} className={className}>
      {copied ? <Check size={16} /> : <Copy size={16} />}
      {copied ? tr('common.copied') : (label ?? tr('common.copy'))}
    </Button>
  )
}

export function Toggle({ checked, onChange, label, disabled }: { checked: boolean; onChange: (value: boolean) => void; label: ReactNode; disabled?: boolean }) {
  return (
    <label className={cx('flex cursor-pointer items-center justify-between gap-3 py-1', disabled && 'cursor-not-allowed opacity-50')}>
      <span className="text-sm text-slate-700">{label}</span>
      <button
        type="button"
        role="switch"
        aria-checked={checked}
        disabled={disabled}
        onClick={() => onChange(!checked)}
        className={cx('relative h-6 w-11 shrink-0 rounded-full transition', checked ? 'bg-indigo-600' : 'bg-slate-300')}
      >
        <span className={cx('absolute top-0.5 h-5 w-5 rounded-full bg-white shadow transition', checked ? 'left-[22px]' : 'left-0.5')} />
      </button>
    </label>
  )
}

const avatarColors = ['bg-rose-100 text-rose-700', 'bg-amber-100 text-amber-800', 'bg-emerald-100 text-emerald-700', 'bg-sky-100 text-sky-700', 'bg-violet-100 text-violet-700', 'bg-pink-100 text-pink-700', 'bg-teal-100 text-teal-700']

export function Avatar({ firstName, lastName, size = 'md' }: { firstName: string; lastName?: string | null; size?: 'sm' | 'md' | 'lg' }) {
  const initials = `${firstName[0] ?? ''}${lastName?.[0] ?? ''}`.toUpperCase()
  const color = avatarColors[(firstName.charCodeAt(0) + (lastName?.charCodeAt(0) ?? 0)) % avatarColors.length]
  const sizes = { sm: 'h-6 w-6 text-[10px]', md: 'h-8 w-8 text-xs', lg: 'h-12 w-12 text-base' }
  return <span className={cx('inline-flex shrink-0 items-center justify-center rounded-full font-semibold', color, sizes[size])}>{initials}</span>
}

/** Výběr souboru jako pořádné tlačítko „Vybrat soubor“ + název vybraného souboru vedle (místo holého input type=file). */
export function FilePicker({ accept, file, onChange, disabled }: { accept: string; file: File | null; onChange: (file: File | null) => void; disabled?: boolean }) {
  const { t: tt } = useTranslation()
  const input = useRef<HTMLInputElement>(null)
  return (
    <div className="flex min-w-0 flex-wrap items-center gap-2">
      <input
        ref={input}
        type="file"
        accept={accept}
        className="hidden"
        onChange={(e) => {
          onChange(e.target.files?.[0] ?? null)
          e.target.value = ''
        }}
      />
      <Button variant="secondary" disabled={disabled} onClick={() => input.current?.click()}>
        <FileUp size={16} /> {tt('common.chooseFile')}
      </Button>
      <span className={cx('truncate text-sm', file ? 'font-medium text-slate-800' : 'text-slate-500')}>{file ? file.name : tt('common.noFile')}</span>
    </div>
  )
}

/** Zelená hláška o úspěchu (např. „Hotovo: 98 písní, 668 zápisů“). */
export const Success = ({ children }: { children: ReactNode }) => (
  <div className="flex items-start gap-2 rounded-lg bg-emerald-50 p-3 text-sm text-emerald-800" role="status">
    <Check size={18} className="mt-0.5 shrink-0" />
    <div>{children}</div>
  </div>
)

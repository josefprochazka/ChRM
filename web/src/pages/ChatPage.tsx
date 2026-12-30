import { useTranslation } from 'react-i18next'
import { ChatRoom } from '../components/ChatRoom'
import { PushHint } from '../components/PushCard'
import { PageHeader } from '../components/ui'

/** „Šalomounovo sloupoví“ – jeden společný chat jako skupina na WhatsAppu. */
export function ChatPage() {
  const { t } = useTranslation()
  return (
    <div className="mx-auto flex h-[calc(100dvh-10rem)] max-w-3xl flex-col lg:h-[calc(100dvh-7.5rem)]">
      <PageHeader title={t('forum.title')} subtitle={t('forum.subtitle')} />
      <PushHint />
      <ChatRoom path="/api/chat" queryKey="forum" none={t('forum.none')} />
    </div>
  )
}

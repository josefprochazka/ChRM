import { lazy, Suspense } from 'react'
import { Navigate, Route, Routes } from 'react-router'
import { RequireChurch, RequireSignedIn } from './auth/guards'
import { Layout } from './components/Layout'
import { AdminPage } from './pages/admin/AdminPage'
import { ConfirmEmailPage, ForgotPasswordPage, LoginPage, RegisterPage, ResetPasswordPage } from './pages/AuthPages'
import { AboutPage } from './pages/AboutPage'
import { AskRolePage } from './pages/AskRolePage'
import { ChurchSettingsPage, ColumnsPage, JoinRequestsPage } from './pages/church/ChurchAdminPages'
import { ScheduleImportPage } from './pages/church/ScheduleImportPage'
import { ScheduleWeekPage } from './pages/church/ScheduleWeekPage'
import { GroupDetailPage } from './pages/GroupDetailPage'
import { EldersPage } from './pages/EldersPage'
import { ChatPage } from './pages/ChatPage'
import { GuidePage } from './pages/GuidePage'
import { GroupsPage } from './pages/GroupsPage'
import { ChurchHomePage, HomePage } from './pages/HomePage'
import { SongPage } from './pages/SongPage'
import { TeamsPage } from './pages/TeamsPage'
import { SongsPage } from './pages/SongsPage'
import { BandsPage } from './pages/BandsPage'
import { PeoplePage } from './pages/PeoplePage'
import { PersonDetailPage } from './pages/PersonDetailPage'
import { MySchedulePage } from './pages/schedule/MySchedulePage'
import { SchedulePage } from './pages/schedule/SchedulePage'
import { PlatformPage, SettingsPage } from './pages/SettingsPage'
import { JoinPage, WelcomePage } from './pages/WelcomePages'
import { NotFound } from './components/NotFound'
import { Spinner } from './components/ui'

// Editor dokumentů je velký, stáhne se až při otevření zápisu.
const ElderNotePage = lazy(() => import('./pages/ElderNotePage').then((m) => ({ default: m.ElderNotePage })))

const ReadingPage = lazy(() => import('./pages/reading/ReadingPage').then((m) => ({ default: m.ReadingPage })))

export function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/register" element={<RegisterPage />} />
      <Route path="/confirm-email" element={<ConfirmEmailPage />} />
      <Route path="/forgot-password" element={<ForgotPasswordPage />} />
      <Route path="/reset-password" element={<ResetPasswordPage />} />
      {/* Pozvánka funguje i bez přihlášení – ukáže, kam člověk jde, a nabídne registraci. */}
      <Route path="/join/:code" element={<JoinPage />} />
      {/* Návod je veřejný – odkazuje na něj pozvánka v e-mailu. */}
      <Route path="/navod" element={<GuidePage />} />

      <Route element={<RequireSignedIn />}>
        <Route element={<Layout />}>
          <Route index element={<HomePage />} />
          <Route path="welcome" element={<WelcomePage />} />
          <Route path="about" element={<AboutPage />} />
          <Route path="settings" element={<SettingsPage />} />
          <Route path="platform" element={<PlatformPage />} />
          <Route
            path="reading/*"
            element={
              <Suspense fallback={<Spinner />}>
                <ReadingPage />
              </Suspense>
            }
          />
          <Route path="commentary" element={<Navigate to="/reading/comments" replace />} />

          <Route element={<RequireChurch />}>
            <Route path="schedule" element={<SchedulePage />} />
            <Route path="my" element={<MySchedulePage />} />
            <Route path="ask" element={<AskRolePage />} />
            <Route path="who" element={<Navigate to="/people/who" replace />} />
            <Route path="forum" element={<ChatPage />} />
            <Route path="people" element={<PeoplePage />} />
            <Route path="people/who" element={<TeamsPage />} />
            <Route path="people/:id" element={<PersonDetailPage />} />
            <Route path="groups" element={<GroupsPage />} />
            <Route path="groups/:id" element={<GroupDetailPage />} />
            <Route path="church" element={<ChurchHomePage />} />
            <Route path="songs" element={<SongsPage />} />
            <Route path="songs/:id" element={<SongPage />} />
            <Route path="bands" element={<BandsPage />} />
            <Route path="elders/*" element={<EldersPage />} />
            <Route
              path="elders/notes/:id"
              element={
                <Suspense fallback={<Spinner />}>
                  <ElderNotePage />
                </Suspense>
              }
            />
            <Route path="church/settings" element={<ChurchSettingsPage />} />
            <Route path="church/requests" element={<JoinRequestsPage />} />
            <Route path="church/columns" element={<ColumnsPage />} />
            <Route path="church/import" element={<ScheduleImportPage />} />
            <Route path="church/week" element={<ScheduleWeekPage />} />
            <Route path="admin/*" element={<AdminPage />} />
          </Route>
          <Route path="*" element={<NotFound />} />
        </Route>
      </Route>
    </Routes>
  )
}

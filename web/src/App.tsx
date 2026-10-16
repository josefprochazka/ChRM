import { Route, Routes } from 'react-router'
import { RequireAuth } from './auth/guards'
import { Layout } from './components/Layout'
import { AdminPage } from './pages/admin/AdminPage'
import { AcceptInvitationPage, ForgotPasswordPage, LoginPage, ResetPasswordPage } from './pages/AuthPages'
import { GroupDetailPage } from './pages/GroupDetailPage'
import { GroupsPage } from './pages/GroupsPage'
import { HomePage } from './pages/HomePage'
import { MusicPage } from './pages/MusicPage'
import { PeoplePage } from './pages/PeoplePage'
import { PersonDetailPage } from './pages/PersonDetailPage'

export function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/forgot-password" element={<ForgotPasswordPage />} />
      <Route path="/reset-password" element={<ResetPasswordPage />} />
      <Route path="/accept-invitation" element={<AcceptInvitationPage />} />

      <Route element={<RequireAuth />}>
        <Route element={<Layout />}>
          <Route index element={<HomePage />} />
          <Route path="people" element={<PeoplePage />} />
          <Route path="people/:id" element={<PersonDetailPage />} />
          <Route path="groups" element={<GroupsPage />} />
          <Route path="groups/:id" element={<GroupDetailPage />} />
          <Route path="music" element={<MusicPage />} />
          <Route path="admin/*" element={<AdminPage />} />
          <Route path="*" element={<p className="text-slate-600">Stránka neexistuje.</p>} />
        </Route>
      </Route>
    </Routes>
  )
}

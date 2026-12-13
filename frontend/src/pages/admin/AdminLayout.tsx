import { NavLink, Outlet } from 'react-router-dom'
import { Banknote, BarChart3, Briefcase, HandCoins, Megaphone, ReceiptText, Users } from 'lucide-react'
import { PageHeader } from '@/components/ui'
import { useAdminStats } from '@/features/admin/api'
import { cn } from '@/lib/cn'

const tabs = [
  { to: '/admin', label: 'Overview', icon: <BarChart3 className="size-4" />, end: true },
  { to: '/admin/users', label: 'Users', icon: <Users className="size-4" /> },
  { to: '/admin/post-payments', label: 'Post payments', icon: <ReceiptText className="size-4" />, badge: 'posts' as const },
  { to: '/admin/claims', label: 'Payment claims', icon: <HandCoins className="size-4" />, badge: 'claims' as const },
  { to: '/admin/withdrawals', label: 'Withdrawals', icon: <Banknote className="size-4" /> },
  { to: '/admin/vacancies', label: 'Vacancies', icon: <Briefcase className="size-4" /> },
  { to: '/admin/ads', label: 'Ads', icon: <Megaphone className="size-4" /> },
]

export function AdminLayout() {
  const stats = useAdminStats().data
  const pending = { claims: stats?.pendingClaims ?? 0, posts: stats?.pendingPostPayments ?? 0 }
  return (
    <div>
      <PageHeader title="Super Admin" description="Verify post payments, pay job claims, verify cash withdrawals, post vacancies, monitor activity, manage users and run the advertising spaces." />
      <nav aria-label="Admin sections" className="scrollbar-none mb-6 flex gap-1 overflow-x-auto rounded-xl bg-slate-200/60 p-1">
        {tabs.map((t) => (
          <NavLink
            key={t.to}
            to={t.to}
            end={t.end}
            className={({ isActive }) =>
              cn(
                'flex flex-1 items-center justify-center gap-2 rounded-lg px-4 py-2 text-sm font-semibold whitespace-nowrap transition',
                isActive ? 'bg-white text-slate-900 shadow-card' : 'text-slate-600 hover:text-slate-900',
              )
            }
          >
            {t.icon}
            {t.label}
            {t.badge && pending[t.badge] > 0 && (
              <span className="rounded-full bg-accent-500 px-1.5 text-xs font-bold text-white tabular-nums">{pending[t.badge]}</span>
            )}
          </NavLink>
        ))}
      </nav>
      <Outlet />
    </div>
  )
}

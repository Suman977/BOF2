import { Badge, Card } from '@/components/ui'
import { formatMoney, timeAgo } from '@/lib/format'
import type { Purchase } from '@/lib/types'
import { useAdminOrders } from './api'

function orderState(o: Purchase) {
  if (o.status === 'Refunded') return { label: 'Refunded', tone: 'slate' as const }
  if (o.status === 'Settled') return { label: 'Seller paid', tone: 'green' as const }
  if (o.released) return { label: 'In seller’s wallet', tone: 'green' as const }
  return { label: o.deliveredAt ? 'Waiting for buyer to confirm' : 'Waiting for delivery', tone: 'amber' as const }
}

/** Products bought with wallet money. Nothing to do here: sellers are paid through their withdrawal requests. */
export function AdminOrders() {
  const orders = useAdminOrders().data
  if (!orders?.length) return null

  return (
    <Card>
      <h2 className="border-b border-slate-100 px-4 py-3 text-base font-bold">Product orders paid from wallets</h2>
      <ul className="divide-y divide-slate-100">
        {orders.map((o) => {
          const state = orderState(o)
          return (
            <li key={o.id} className="flex flex-wrap items-start gap-3 p-4">
              <div className="min-w-0 flex-1">
                <p className="font-semibold text-slate-900">
                  {o.buyer.displayName} → {o.seller.displayName}
                </p>
                <p className="truncate text-sm text-slate-600">{o.postTitle}</p>
                <p className="text-xs break-words text-slate-500">
                  {o.message} · {timeAgo(o.createdAt)}
                </p>
              </div>
              <p className="font-display text-lg font-extrabold text-slate-900 tabular-nums">{formatMoney(o.amount)}</p>
              <Badge tone={state.tone}>{state.label}</Badge>
            </li>
          )
        })}
      </ul>
    </Card>
  )
}

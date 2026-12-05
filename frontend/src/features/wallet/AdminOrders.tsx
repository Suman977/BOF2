import { Badge, Button, Card, toast } from '@/components/ui'
import { PayoutBox } from '@/features/applications/PayoutBox'
import { getErrorMessage, getProblem } from '@/lib/api'
import { formatMoney, timeAgo } from '@/lib/format'
import { useAdminOrders, useSettleOrder } from './api'

/** Products bought with wallet money. Once delivered, the admin pays the seller outside the app, then marks it settled. */
export function AdminOrders() {
  const orders = useAdminOrders().data
  const settle = useSettleOrder()
  if (!orders?.length) return null

  return (
    <Card>
      <h2 className="border-b border-slate-100 px-4 py-3 text-base font-bold">Product orders paid from wallets</h2>
      <ul className="divide-y divide-slate-100">
        {orders.map((o) => (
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
            {o.status === 'Held' && !o.deliveredAt ? (
              <Badge tone="amber">Waiting for delivery</Badge>
            ) : o.status === 'Held' ? (
              <Button
                size="sm"
                variant="accent"
                disabled={settle.isPending}
                onClick={() => settle.mutate(o.id, { onSuccess: () => toast.success('Marked as paid to the seller.'), onError: (e) => toast.error(getProblem(e)?.errors?.Amount?.[0] ?? getErrorMessage(e)) })}
              >
                Mark seller paid
              </Button>
            ) : (
              <Badge tone={o.status === 'Settled' ? 'green' : 'slate'}>{o.status === 'Settled' ? 'Seller paid' : 'Refunded'}</Badge>
            )}
            {o.deliveredAt && o.status !== 'Refunded' && (
              <div className="w-full">
                <PayoutBox method={o.payoutMethod} name={o.payoutAccountName} number={o.payoutAccountNumber} />
              </div>
            )}
          </li>
        ))}
      </ul>
    </Card>
  )
}

import { Link } from 'react-router-dom'
import { Banknote } from 'lucide-react'
import { Alert, Badge, Card, EmptyState, Spinner } from '@/components/ui'
import { getErrorMessage } from '@/lib/api'
import { formatDate, formatMoney } from '@/lib/format'
import type { Sale, SaleStatus } from '@/lib/types'
import { useSales } from './api'

const statusMeta: Record<SaleStatus, { label: string; tone: 'brand' | 'slate' | 'green' | 'amber' }> = {
  NewOrder: { label: 'New order', tone: 'brand' },
  WaitingForDelivery: { label: 'Waiting for delivery', tone: 'slate' },
  WaitingForBuyer: { label: 'Waiting for buyer', tone: 'amber' },
  Available: { label: 'Added to wallet', tone: 'green' },
  Paid: { label: 'Paid to you', tone: 'green' },
  CashCollected: { label: 'Cash collected', tone: 'green' },
}

/** Company wallet: the product orders behind the balance. */
export function SalesSection() {
  const sales = useSales()
  const data = sales.data

  return (
    <Card className="mt-6">
      <h2 className="border-b border-slate-100 px-5 py-3 text-base font-bold">Product sales</h2>
      {sales.isError ? (
        <div className="p-4">
          <Alert>{getErrorMessage(sales.error)}</Alert>
        </div>
      ) : !data ? (
        <div className="flex justify-center py-8 text-brand-500">
          <Spinner />
        </div>
      ) : data.orders.length === 0 ? (
        <EmptyState icon={<Banknote className="size-6" />} title="No sales yet" description="Orders for your products show up here." />
      ) : (
        <>
          <p className="px-5 pt-3 text-xs text-slate-500">
            Waiting to be added: <b>{formatMoney(data.waiting)}</b> · Cash on delivery collected: <b>{formatMoney(data.cashCollected)}</b>. Wallet orders are added after the buyer confirms, or 3 days after delivery.
          </p>
          <ul className="divide-y divide-slate-100">
            {data.orders.map((o) => (
              <Row key={o.applicationId} sale={o} />
            ))}
          </ul>
        </>
      )}
    </Card>
  )
}

function Row({ sale: o }: { sale: Sale }) {
  const meta = statusMeta[o.status]
  return (
    <li className="flex items-start gap-3 px-5 py-3">
      <div className="min-w-0 flex-1">
        <Link to={`/applications?id=${o.applicationId}`} className="block truncate text-sm font-semibold text-slate-900 hover:underline">
          {o.productTitle}
        </Link>
        <p className="text-xs text-slate-500">
          {o.buyerName} · {formatDate(o.orderedAt)} · {o.fromWallet ? 'Wallet' : 'Cash on delivery'}
        </p>
        <Badge tone={meta.tone} className="mt-1.5">
          {meta.label}
        </Badge>
      </div>
      <div className="shrink-0 text-right">
        <p className="text-sm font-bold text-slate-900 tabular-nums">{o.total > 0 ? formatMoney(o.total) : 'Price in chat'}</p>
        {o.total > 0 && o.deliveryCharge !== null && (
          <p className="text-xs text-slate-500">
            {formatMoney(o.total - o.deliveryCharge)} + {formatMoney(o.deliveryCharge)} delivery
          </p>
        )}
      </div>
    </li>
  )
}

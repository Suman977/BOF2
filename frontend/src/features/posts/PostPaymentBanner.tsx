import { Link } from 'react-router-dom'
import { BadgeCheck, Clock3, XCircle } from 'lucide-react'
import { ButtonLink } from '@/components/ui'
import { cn } from '@/lib/cn'
import { formatMoney } from '@/lib/format'
import type { PostPayment } from '@/lib/types'

/** Where a post's payment stands. Only its company and admins receive one. */
export function PostPaymentBanner({ postId, payment, isOwner, isAdmin }: { postId: string; payment: PostPayment; isOwner: boolean; isAdmin: boolean }) {
  const view = {
    Pending: {
      icon: <Clock3 className="size-5" />,
      title: 'Waiting for payment verification',
      text: 'Not in the public feed yet. It is published as soon as the admin confirms the money.',
      tone: 'bg-amber-50 text-amber-900 ring-amber-200',
    },
    Rejected: {
      icon: <XCircle className="size-5" />,
      title: 'Payment not verified',
      text: payment.rejectReason ?? 'The admin could not confirm the payment.',
      tone: 'bg-red-50 text-red-800 ring-red-200',
    },
    Verified: {
      icon: <BadgeCheck className="size-5" />,
      title: 'Payment verified',
      text: 'This post is live in the feed.',
      tone: 'bg-emerald-50 text-emerald-900 ring-emerald-200',
    },
  }[payment.status]

  return (
    <div className={cn('mx-4 mt-3 rounded-xl p-3 ring-1 sm:mx-5', view.tone)}>
      <div className="flex items-start gap-2.5">
        <span className="shrink-0" aria-hidden>
          {view.icon}
        </span>
        <div className="min-w-0 flex-1">
          <p className="text-sm font-bold">{view.title}</p>
          <p className="text-xs break-words opacity-90">{view.text}</p>
          <p className="mt-1.5 text-xs break-words tabular-nums opacity-90">
            {payment.budget > 0 ? (
              <>
                Creators {formatMoney(payment.budget)} + fee {formatMoney(payment.fee)} = <b>{formatMoney(payment.total)}</b>
              </>
            ) : (
              <>
                Listing fee <b>{formatMoney(payment.total)}</b>
              </>
            )}
            {payment.transactionId && <> · Transaction ID {payment.transactionId}</>}
          </p>
        </div>
      </div>
      {payment.status === 'Rejected' && isOwner && (
        <ButtonLink to={`/posts/${postId}/edit`} size="sm" variant="secondary" className="mt-2 w-full">
          Fix the payment
        </ButtonLink>
      )}
      {payment.status === 'Pending' && isAdmin && (
        <Link to="/admin/post-payments" className="mt-2 block text-center text-sm font-bold underline">
          Verify this payment
        </Link>
      )}
    </div>
  )
}

import { useState, type ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { BadgeCheck, Building2, Check, HandCoins, Hourglass, Mail, Megaphone, Phone, PiggyBank, Upload, Wallet, X } from 'lucide-react'
import { Alert, Badge, Button, Card, ConfirmDialog, Dialog, EmptyState, Field, Input, Spinner, Textarea, toast } from '@/components/ui'
import {
  useAdminPostPayments,
  usePaymentInfo,
  usePlatformWallet,
  useReviewPostPayment,
  useSavePaymentInfo,
  type AdminPostPayment,
  type PaymentInfo,
} from '@/features/postPayments/api'
import { useDocumentTitle } from '@/hooks/useDocumentTitle'
import { useObjectUrl } from '@/hooks/useObjectUrl'
import { getErrorMessage, getProblem } from '@/lib/api'
import { cn } from '@/lib/cn'
import { formatMoney, timeAgo } from '@/lib/format'
import { shrinkImage } from '@/lib/image'
import type { PostPaymentStatus } from '@/lib/types'

const tabs: { status: PostPaymentStatus; label: string }[] = [
  { status: 'Pending', label: 'To verify' },
  { status: 'Verified', label: 'Published' },
  { status: 'Rejected', label: 'Rejected' },
]

const emptyText: Record<PostPaymentStatus, { title: string; description: string }> = {
  Pending: { title: 'Nothing to verify', description: 'When a company pays to publish a post, it shows up here.' },
  Verified: { title: 'No published payments yet', description: 'Payments you verify are listed here.' },
  Rejected: { title: 'No rejected payments', description: 'Payments you could not confirm are listed here.' },
}

const firstError = (error: unknown) => Object.values(getProblem(error)?.errors ?? {})[0]?.[0] ?? getErrorMessage(error)

/** Money companies sent to publish posts: check it arrived and publish the post, and set the QR they pay to. */
export function AdminPostPaymentsPage() {
  useDocumentTitle('Post payments · Admin')
  const [status, setStatus] = useState<PostPaymentStatus>('Pending')
  const [page, setPage] = useState(1)
  const wallet = usePlatformWallet().data
  const list = useAdminPostPayments(status, page)
  const data = list.data

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <Tile highlight icon={<PiggyBank className="size-5" />} label="Admin wallet (fee earned)" value={wallet && formatMoney(wallet.feeEarned)} />
        <Tile icon={<Wallet className="size-5" />} label="Total received" value={wallet && formatMoney(wallet.totalReceived)} />
        <Tile
          icon={<HandCoins className="size-5" />}
          label="Held for creators"
          value={wallet && formatMoney(wallet.heldForCreators)}
          hint={wallet && `${formatMoney(wallet.paidToCreators)} paid to creators`}
        />
        <Tile
          icon={<Hourglass className="size-5" />}
          label="Waiting to verify"
          value={wallet && String(wallet.pendingCount)}
          hint={wallet && formatMoney(wallet.pendingAmount)}
        />
      </div>

      <div className="grid items-start gap-4 lg:grid-cols-[minmax(0,1fr)_320px]">
        <Card>
          <div role="tablist" aria-label="Post payments" className="flex gap-1 border-b border-slate-100 p-2">
            {tabs.map((t) => (
              <button
                key={t.status}
                type="button"
                role="tab"
                aria-selected={status === t.status}
                onClick={() => {
                  setStatus(t.status)
                  setPage(1)
                }}
                className={cn(
                  'flex-1 rounded-lg px-3 py-2 text-sm font-semibold transition sm:flex-none sm:px-4',
                  status === t.status ? 'bg-brand-600 text-white' : 'text-slate-600 hover:bg-slate-100',
                )}
              >
                {t.label}
              </button>
            ))}
          </div>

          {list.isError ? (
            <div className="p-4">
              <Alert>{getErrorMessage(list.error)}</Alert>
            </div>
          ) : !data ? (
            <div className="flex justify-center py-16 text-brand-500">
              <Spinner />
            </div>
          ) : data.items.length === 0 ? (
            <EmptyState icon={<Megaphone className="size-6" />} title={emptyText[status].title} description={emptyText[status].description} />
          ) : (
            <ul className="divide-y divide-slate-100">
              {data.items.map((p) => (
                <PaymentRow key={p.postId} payment={p} />
              ))}
            </ul>
          )}

          {data && (page > 1 || data.hasMore) && (
            <div className="flex items-center justify-between border-t border-slate-100 px-4 py-3 text-sm text-slate-500">
              <span>
                Page {page} · {data.totalCount} posts
              </span>
              <div className="flex gap-2">
                <Button size="sm" variant="secondary" disabled={page === 1} onClick={() => setPage((p) => p - 1)}>
                  Previous
                </Button>
                <Button size="sm" variant="secondary" disabled={!data.hasMore} onClick={() => setPage((p) => p + 1)}>
                  Next
                </Button>
              </div>
            </div>
          )}
        </Card>

        <QrSettings />
      </div>
    </div>
  )
}

function Tile({ icon, label, value, hint, highlight }: { icon: ReactNode; label: string; value: string | undefined; hint?: string; highlight?: boolean }) {
  return (
    <Card className={cn('p-4', highlight && 'bg-gradient-to-br from-brand-700 to-brand-900 text-white')}>
      <div className="flex items-start justify-between gap-2">
        <p className={cn('text-xs font-medium', highlight ? 'text-white/80' : 'text-slate-500')}>{label}</p>
        <span className={highlight ? 'text-white/80' : 'text-brand-500'} aria-hidden>
          {icon}
        </span>
      </div>
      <p className={cn('mt-2 font-display text-xl font-extrabold break-words tabular-nums sm:text-2xl', !highlight && 'text-slate-900')}>{value ?? '…'}</p>
      {hint && <p className={cn('mt-0.5 text-xs', highlight ? 'text-white/70' : 'text-slate-500')}>{hint}</p>}
    </Card>
  )
}

function PaymentRow({ payment: p }: { payment: AdminPostPayment }) {
  const review = useReviewPostPayment()
  const [dialog, setDialog] = useState<'verify' | 'reject' | null>(null)
  const [reason, setReason] = useState('')

  const run = (rejectReason?: string) =>
    review.mutate(
      { postId: p.postId, reason: rejectReason },
      {
        onSuccess: () => {
          setDialog(null)
          toast.success(rejectReason === undefined ? 'Verified. The post is now live.' : 'Rejected. The company has been told.')
        },
        onError: (error) => {
          setDialog(null)
          toast.error(firstError(error))
        },
      },
    )

  return (
    <li className="p-4">
      <div className="flex items-start gap-3">
        {p.mediaUrl ? (
          <img src={p.mediaUrl} alt="" className="size-14 shrink-0 rounded-xl bg-slate-900 object-cover" />
        ) : (
          <span className="flex size-14 shrink-0 items-center justify-center rounded-xl bg-brand-50 text-brand-500" aria-hidden>
            <Megaphone className="size-6" />
          </span>
        )}
        <div className="min-w-0 flex-1">
          <Link to={`/posts/${p.postId}`} className="block font-semibold text-slate-900 hover:text-brand-700 hover:underline">
            {p.title}
          </Link>
          <p className="line-clamp-2 text-xs break-words text-slate-500">{p.requirement}</p>
          <div className="mt-1.5 flex flex-wrap gap-x-4 gap-y-1 text-xs text-slate-500">
            <Link to={`/u/${p.companyId}`} className="flex items-center gap-1 font-medium text-slate-700 hover:underline">
              <Building2 className="size-3.5" /> {p.companyName}
            </Link>
            {p.companyPhone && (
              <a href={`tel:${p.companyPhone}`} className="flex items-center gap-1 hover:underline">
                <Phone className="size-3.5" /> {p.companyPhone}
              </a>
            )}
            <a href={`mailto:${p.companyEmail}`} className="flex items-center gap-1 break-all hover:underline">
              <Mail className="size-3.5 shrink-0" /> {p.companyEmail}
            </a>
          </div>
        </div>
        <Badge tone={p.status === 'Verified' ? 'green' : p.status === 'Rejected' ? 'red' : 'amber'}>
          {p.status === 'Verified' ? 'Published' : p.status === 'Rejected' ? 'Rejected' : 'Pending'}
        </Badge>
      </div>

      <div className="mt-3 grid gap-3 rounded-2xl bg-slate-50 p-3 ring-1 ring-slate-200 sm:grid-cols-[1fr_auto] sm:items-end">
        <dl className="space-y-1 text-sm">
          {p.type === 'Type2' ? (
            <Line label="Product listing fee" value={formatMoney(p.fee)} />
          ) : (
            <>
              <Line label={`${p.creators.toLocaleString()} creator${p.creators === 1 ? '' : 's'} × ${formatMoney(p.payPerCreator)}`} value={formatMoney(p.budget)} />
              <Line label="Platform fee" value={formatMoney(p.fee)} />
            </>
          )}
          <Line label="Transaction ID" value={p.transactionId} strong />
        </dl>
        <div className="sm:pl-6 sm:text-right">
          <p className="text-xs font-semibold tracking-wide text-slate-500 uppercase">Should have received</p>
          <p className="font-display text-2xl font-extrabold text-accent-600 tabular-nums">{formatMoney(p.total)}</p>
        </div>
      </div>

      <div className="mt-3 flex flex-wrap items-center gap-2">
        <p className="mr-auto text-xs text-slate-500">
          {p.status === 'Pending' ? `Sent ${timeAgo(p.submittedAt)}` : p.reviewedAt && `${p.status === 'Verified' ? 'Verified' : 'Rejected'} ${timeAgo(p.reviewedAt)}`}
          {p.status === 'Rejected' && p.rejectReason && <> · “{p.rejectReason}”</>}
        </p>
        {p.status === 'Pending' && (
          <div className="flex gap-2 max-sm:w-full max-sm:*:flex-1">
            <Button variant="secondary" size="sm" icon={<X className="size-4" />} onClick={() => setDialog('reject')}>
              Reject
            </Button>
            <Button size="sm" icon={<BadgeCheck className="size-4" />} onClick={() => setDialog('verify')}>
              Verify & publish
            </Button>
          </div>
        )}
      </div>

      <ConfirmDialog
        open={dialog === 'verify'}
        onClose={() => setDialog(null)}
        onConfirm={() => run()}
        loading={review.isPending}
        title={`Did ${formatMoney(p.total)} arrive?`}
        description={`Check your bank or wallet for transaction ID ${p.transactionId}. Clicking OK publishes “${p.title}” in the feed.`}
        confirmLabel="OK, publish"
      />
      <Dialog
        open={dialog === 'reject'}
        onClose={() => setDialog(null)}
        title="Reject this payment?"
        description={`${p.companyName} sees your reason and can send the transaction ID again.`}
        footer={
          <>
            <Button variant="secondary" onClick={() => setDialog(null)}>
              Cancel
            </Button>
            <Button variant="accent" loading={review.isPending} disabled={!reason.trim()} onClick={() => run(reason.trim())}>
              Reject payment
            </Button>
          </>
        }
      >
        <label htmlFor={`reason-${p.postId}`} className="mb-2 block text-sm font-medium text-slate-700">
          Reason
        </label>
        <Textarea id={`reason-${p.postId}`} rows={3} maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} placeholder="e.g. No payment with this transaction ID was received." />
      </Dialog>
    </li>
  )
}

function Line({ label, value, strong }: { label: string; value: string; strong?: boolean }) {
  return (
    <div className="flex justify-between gap-3">
      <dt className="text-slate-500">{label}</dt>
      <dd className={cn('text-right break-all tabular-nums', strong ? 'font-bold text-slate-900' : 'font-medium text-slate-700')}>{value}</dd>
    </div>
  )
}

function QrSettings() {
  const info = usePaymentInfo()
  if (info.isError) return <Alert>{getErrorMessage(info.error)}</Alert>
  if (!info.data)
    return (
      <Card className="flex justify-center p-10 text-brand-500">
        <Spinner />
      </Card>
    )
  return <QrForm info={info.data} />
}

function QrForm({ info }: { info: PaymentInfo }) {
  const save = useSavePaymentInfo()
  const [file, setFile] = useState<File | null>(null)
  const [accountName, setAccountName] = useState(info.accountName ?? '')
  const [instructions, setInstructions] = useState(info.instructions ?? '')
  const preview = useObjectUrl(file)
  const image = preview ?? info.qrImageUrl

  const submit = () => {
    const form = new FormData()
    if (file) form.append('qr', file)
    form.append('accountName', accountName)
    form.append('instructions', instructions)
    save.mutate(form, {
      onSuccess: () => {
        setFile(null)
        toast.success('Payment QR saved')
      },
      onError: (error) => toast.error(firstError(error)),
    })
  }

  return (
    <Card className="space-y-4 p-4">
      <div>
        <p className="font-bold text-slate-900">Payment QR code</p>
        <p className="text-xs text-slate-500">Companies scan this to pay before their post is published.</p>
      </div>

      <label className="group flex cursor-pointer flex-col items-center justify-center gap-2 rounded-2xl border-2 border-dashed border-slate-300 p-4 text-center transition hover:border-brand-300 hover:bg-slate-50">
        {image ? (
          <img src={image} alt="Payment QR code" className="size-44 rounded-xl bg-white object-contain" />
        ) : (
          <Upload className="size-8 text-brand-500" />
        )}
        <span className="text-sm font-semibold text-brand-600">{image ? 'Change QR image' : 'Upload QR image'}</span>
        <input
          type="file"
          accept="image/jpeg,image/png,image/webp"
          className="sr-only"
          onChange={async (e) => {
            const picked = e.target.files?.[0]
            e.target.value = ''
            if (picked) setFile(await shrinkImage(picked))
          }}
        />
      </label>

      <Field label="Account name" htmlFor="accountName">
        <Input id="accountName" maxLength={150} value={accountName} onChange={(e) => setAccountName(e.target.value)} placeholder="Name shown on the QR" />
      </Field>
      <Field label="Instructions" htmlFor="instructions">
        <Textarea id="instructions" rows={3} maxLength={500} value={instructions} onChange={(e) => setInstructions(e.target.value)} placeholder="Optional, e.g. write your company name in the remarks." />
      </Field>

      {!info.qrImageUrl && <p className="rounded-lg bg-amber-50 px-3 py-2 text-xs text-amber-900">Companies can't publish posts until you add a QR code.</p>}

      <Button className="w-full" icon={<Check className="size-4" />} loading={save.isPending} disabled={!image} onClick={submit}>
        Save
      </Button>
    </Card>
  )
}

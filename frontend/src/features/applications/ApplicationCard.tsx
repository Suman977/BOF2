import { useState, type ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { Banknote, BriefcaseBusiness, Check, CircleAlert, Clock, Hand, MessageSquare, PackageCheck, Paperclip, Phone, ShoppingBag, Truck, UserPlus, X, XCircle } from 'lucide-react'
import { Avatar, Badge, Button, ButtonLink, buttonClasses, Card, ConfirmDialog, Dialog, Field, Input, Textarea, toast } from '@/components/ui'
import { useAuth } from '@/features/auth/AuthContext'
import { postTypeHasPayments } from '@/features/posts/labels'
import { getErrorMessage, getProblem } from '@/lib/api'
import { cn } from '@/lib/cn'
import { ageFrom, formatMoney, timeAgo } from '@/lib/format'
import type { Application } from '@/lib/types'
import { useApproveClaim, useDeclineClaim, useOrderAction, usePayApplicant, useSetApplicationStatus } from './api'
import { ClaimPaymentDialog } from './ClaimPaymentDialog'
import { JobProgress } from './JobProgress'
import { PayoutBox } from './PayoutBox'
import { PayoutFields, usePayout } from './PayoutFields'
import { stageMetaOf, stageOf, type Tone } from './labels'

/**
 * A job: Applied → Hired → Claimed → Approved (company) → Paid (admin).
 * A product order: Ordered → Accepted → Delivered (seller) → Received (buyer).
 * The card answers three things at a glance: who / which job, where it stands, and what to do next.
 * Talking happens in Messages (one conversation per application); the card links there.
 */
export function ApplicationCard({ application, highlighted }: { application: Application; highlighted?: boolean }) {
  const { user } = useAuth()
  const a = application
  const isCompany = user?.id === a.company.id
  const stage = stageOf(a)
  const phone = isCompany ? a.applicant.phoneNumber : null
  const isOrder = !postTypeHasPayments(a.postType)

  return (
    <Card className={cn('animate-fade-in overflow-hidden', highlighted && 'ring-2 ring-accent-400')}>
      <div className="space-y-3 p-4">
        {isCompany ? <ApplicantHeader application={a} /> : <JobHeader application={a} />}

        {stage !== 'Declined' && <JobProgress job={a} payments={!isOrder} />}

        <NextStep application={a} isCompany={isCompany} />

        {isOrder && <OrderPayment application={a} isCompany={isCompany} />}

        {/* A new applicant's note is what the company decides on, so show it right away. */}
        {/* Sellers need the delivery location until the order is done. */}
        {isCompany && a.message && (stage === 'New' || (isOrder && (stage === 'Hired' || stage === 'Delivered'))) && (
          <p className="line-clamp-3 border-l-2 border-slate-200 pl-3 text-sm whitespace-pre-line text-slate-600">{a.message}</p>
        )}
      </div>

      <div className="flex items-center gap-1 border-t border-slate-100 px-2 py-2 sm:px-3">
        <ButtonLink to={`/messages/${a.id}`} variant="ghost" size="sm" icon={<MessageSquare className="size-4" />}>
          Chat{a.messageCount > 0 && <span className="text-slate-400">{a.messageCount}</span>}
        </ButtonLink>
        {phone && (
          <a href={`tel:${phone}`} className={buttonClasses({ variant: 'ghost', size: 'sm' })} aria-label={`Call ${a.applicant.fullName}`}>
            <Phone className="size-4" />
            <span className="max-sm:hidden">Call</span>
          </a>
        )}
        <div className="ml-auto flex items-center gap-2">
          <JobActions application={a} />
        </div>
      </div>
    </Card>
  )
}

/** How a product order is paid: from the wallet, or cash on delivery. */
function OrderPayment({ application: a, isCompany }: { application: Application; isCompany: boolean }) {
  const amount = a.orderAmount === null ? null : formatMoney(a.orderAmount)
  const done = a.status === 'Completed'
  let text: string
  if (a.orderStatus === 'Refunded') text = `${amount} was returned to the buyer’s wallet.`
  else if (a.status === 'Rejected') return null
  else if (a.orderStatus === 'Settled') text = isCompany ? `Wallet payment ${amount}: the admin has paid you.` : `You paid ${amount} from your wallet.`
  else if (a.orderStatus === 'Held') text = isCompany ? `Wallet payment ${amount}: the admin pays you after delivery.` : `You paid ${amount} from your wallet.`
  else if (!amount) text = 'Cash on delivery. Agree on the price in chat.'
  else if (done) text = `Cash on delivery: ${amount}.`
  else text = isCompany ? `Cash on delivery: collect ${amount} when you deliver.` : `Cash on delivery: pay ${amount} when it arrives.`
  return <p className="rounded-lg bg-emerald-50 px-3 py-2 text-xs font-semibold text-emerald-800">{text}</p>
}

/** Where the applicant asked to be paid. */
export function PayoutDetails({ application: a }: { application: Application }) {
  if (!a.payoutMethod) return null
  return (
    <span className="mt-1 block w-fit max-w-full rounded-md bg-white px-2 py-1 text-xs font-medium break-words text-slate-700 ring-1 ring-slate-200">
      Pay to <b>{a.payoutMethod}</b> · {a.payoutAccountName} · <b className="select-all">{a.payoutAccountNumber}</b>
    </span>
  )
}

/** Company view: the person first (name, age, gender, place), the job as a small line under it. */
function ApplicantHeader({ application: a }: { application: Application }) {
  const p = a.applicant
  const meta = stageMetaOf(a)
  const facts = [p.dateOfBirth && `${ageFrom(p.dateOfBirth)} yrs`, p.gender, p.district ?? p.province].filter(Boolean)

  return (
    <div className="flex items-start gap-3">
      <Link to={`/u/${p.id}`} className="shrink-0">
        <Avatar name={p.fullName} src={p.avatarUrl} />
      </Link>
      <div className="min-w-0 flex-1">
        <div className="flex items-start justify-between gap-2">
          <Link to={`/u/${p.id}`} className="truncate font-semibold text-slate-900 hover:underline">
            {p.fullName}
          </Link>
          <Badge tone={meta.tone} className="shrink-0">
            {meta.company}
          </Badge>
        </div>
        {facts.length > 0 && <p className="text-sm text-slate-500">{facts.join(' · ')}</p>}
        <p className="mt-0.5 flex min-w-0 items-center gap-1 text-xs text-slate-400">
          <BriefcaseBusiness className="size-3 shrink-0" />
          <Link to={`/posts/${a.postId}`} className="truncate hover:text-brand-700 hover:underline">
            {a.postTitle}
          </Link>
          <span className="shrink-0">· {timeAgo(a.createdAt)}</span>
        </p>
      </div>
    </div>
  )
}

/** Individual view: the job first, then who posted it and the pay. */
function JobHeader({ application: a }: { application: Application }) {
  const meta = stageMetaOf(a)
  const isOrder = !postTypeHasPayments(a.postType)
  return (
    <div className="flex items-start gap-3">
      <Link to={`/u/${a.company.id}`} className="shrink-0">
        <Avatar name={a.company.displayName} src={a.company.avatarUrl} />
      </Link>
      <div className="min-w-0 flex-1">
        <div className="flex items-start justify-between gap-2">
          <Link to={`/posts/${a.postId}`} className="truncate font-semibold text-slate-900 hover:underline">
            {a.postTitle}
          </Link>
          <Badge tone={meta.tone} className="shrink-0">
            {meta.individual}
          </Badge>
        </div>
        <p className="truncate text-sm text-slate-500">
          {a.company.displayName}
          {a.postMaximumPayment > 0 && <> · {isOrder ? 'price' : 'up to'} {formatMoney(a.postMaximumPayment)}</>}
        </p>
        <p className="mt-0.5 text-xs text-slate-400">{isOrder ? 'Ordered' : 'Applied'} {timeAgo(a.createdAt)}</p>
      </div>
    </div>
  )
}

const toneText: Record<Tone, string> = {
  brand: 'text-brand-700 [&_svg]:text-brand-500',
  green: 'text-emerald-700 [&_svg]:text-emerald-500',
  amber: 'text-amber-800 [&_svg]:text-amber-500',
  red: 'text-red-700 [&_svg]:text-red-500',
  slate: 'text-slate-600 [&_svg]:text-slate-400',
}

function NextStep({ application: a, isCompany }: { application: Application; isCompany: boolean }) {
  const stage = stageOf(a)
  const company = a.company.displayName
  let step: { tone: Tone; icon: ReactNode; text: ReactNode }

  if (!postTypeHasPayments(a.postType)) {
    const buyer = a.applicant.fullName
    const orderSteps: Partial<Record<typeof stage, { tone: Tone; icon: ReactNode; text: string }>> = {
      New: isCompany
        ? { tone: 'brand', icon: <ShoppingBag />, text: 'New order. Check the delivery location, then accept or decline.' }
        : { tone: 'brand', icon: <Clock />, text: `Order sent. Waiting for ${company} to accept.` },
      Hired: isCompany
        ? { tone: 'green', icon: <Truck />, text: 'Deliver the product, then tap “Mark delivered”.' }
        : { tone: 'green', icon: <Truck />, text: `${company} accepted your order and will deliver it.` },
      Delivered: isCompany
        ? { tone: 'amber', icon: <Clock />, text: `Marked delivered. Waiting for ${buyer} to confirm.` }
        : { tone: 'amber', icon: <PackageCheck />, text: 'Delivered. Tap “I received it” once you have it.' },
      Paid: { tone: 'green', icon: <PackageCheck />, text: isCompany ? `Order completed. ${buyer} received it.` : 'Order completed.' },
      Declined: { tone: 'slate', icon: <XCircle />, text: 'This order was cancelled.' },
    }
    step = orderSteps[stage] ?? orderSteps.Hired!
  } else if (stage === 'New')
    step = isCompany
      ? { tone: 'brand', icon: <UserPlus />, text: 'New applicant. Read their note, then hire or decline.' }
      : { tone: 'brand', icon: <Clock />, text: `Waiting for ${company} to reply.` }
  else if (stage === 'Hired' && a.claimDeclineReason)
    step = isCompany
      ? { tone: 'red', icon: <CircleAlert />, text: <>You declined the claim: “{a.claimDeclineReason}”</> }
      : { tone: 'red', icon: <CircleAlert />, text: <>Claim declined: “{a.claimDeclineReason}”. Fix it and claim again.</> }
  else if (stage === 'Hired')
    step = isCompany
      ? { tone: 'green', icon: <BriefcaseBusiness />, text: 'Working. They claim payment when the work is done.' }
      : { tone: 'green', icon: <BriefcaseBusiness />, text: 'You’re hired! Claim payment when the work is done.' }
  else if (stage === 'Claimed')
    step = isCompany
      ? {
          tone: 'amber',
          icon: <Hand />,
          text: (
            <>
              Claimed {formatMoney(a.claimedAmount!)}
              {a.claimNote && <> · “{a.claimNote}”</>}. Check the proof, then approve or decline.
              <ClaimProofLink application={a} />
              <PayoutDetails application={a} />
            </>
          ),
        }
      : { tone: 'amber', icon: <Hand />, text: <>You claimed {formatMoney(a.claimedAmount!)}. Waiting for {company} to approve.<ClaimProofLink application={a} /><PayoutDetails application={a} /></> }
  else if (stage === 'Approved')
    step = isCompany
      ? { tone: 'amber', icon: <Clock />, text: <>You approved {formatMoney(a.claimedAmount!)}. The admin will pay it.<ClaimProofLink application={a} /><PayoutDetails application={a} /></> }
      : { tone: 'amber', icon: <Clock />, text: <>{company} approved {formatMoney(a.claimedAmount!)}. Waiting for the admin to pay into your wallet.<ClaimProofLink application={a} /><PayoutDetails application={a} /></> }
  else if (stage === 'Paid')
    step = isCompany
      ? { tone: 'green', icon: <Banknote />, text: `Paid ${formatMoney(a.paidAmount)}. Job closed.` }
      : { tone: 'green', icon: <Banknote />, text: `${formatMoney(a.paidAmount)} is in your wallet.` }
  else
    step = isCompany
      ? { tone: 'slate', icon: <XCircle />, text: 'You declined this application.' }
      : { tone: 'slate', icon: <XCircle />, text: 'Not selected this time. Keep applying!' }

  return (
    <p className={cn('flex items-start gap-2 text-sm font-medium [&_svg]:mt-0.5 [&_svg]:size-4 [&_svg]:shrink-0', toneText[step.tone])}>
      {step.icon}
      <span className="min-w-0">{step.text}</span>
    </p>
  )
}

export function ClaimProofLink({ application: a }: { application: Application }) {
  if (!a.claimAttachmentUrl) return null
  return (
    <a
      href={a.claimAttachmentUrl}
      target="_blank"
      rel="noreferrer"
      className="mt-1 flex w-fit max-w-full items-center gap-1.5 rounded-md bg-white px-2 py-1 text-xs font-semibold text-brand-700 ring-1 ring-slate-200 hover:bg-brand-50"
    >
      <Paperclip className="mt-0! size-3.5!" aria-hidden />
      <span className="truncate">{a.claimAttachmentName ?? 'Proof of work'}</span>
    </a>
  )
}

/**
 * The next step for whoever is looking: Hire/Decline, Pay/Decline claim, Claim payment…
 * Used on the application card and at the top of the chat, so the job can move on from either place.
 */
export function JobActions({ application: a }: { application: Application }) {
  const { user } = useAuth()
  const [dialog, setDialog] = useState<'approve' | 'decline-claim' | 'claim' | 'hire' | 'decline' | 'cancel-hire' | 'delivered' | 'received' | 'cancel' | null>(null)
  const order = useOrderAction()
  const setStatus = useSetApplicationStatus()
  const approve = useApproveClaim()
  const isCompany = user?.id === a.company.id
  const stage = stageOf(a)
  const name = a.applicant.fullName
  const payments = postTypeHasPayments(a.postType)

  // Hiring and declining notify the other person, so ask first.
  const changeStatus = (to: 'Accepted' | 'Rejected') =>
    setStatus.mutate(
      { id: a.id, status: to },
      {
        onSuccess: () => {
          setDialog(null)
          toast.success(to !== 'Accepted' ? 'Done. They were notified.' : payments ? `${name} is hired and was notified.` : 'Order accepted. The buyer was notified.')
        },
        onError: (error) => toast.error(getProblem(error)?.errors?.Status?.[0] ?? getErrorMessage(error)),
      },
    )
  const confirm = {
    hire: {
      title: `Hire ${name}?`,
      description: payments
        ? `${name} will be notified and can start the work. When it's done they claim payment with proof; you approve it and the admin pays them.`
        : `${name} will be notified. Use the chat to agree on the details.`,
      label: 'Yes, hire',
      to: 'Accepted' as const,
    },
    decline: {
      title: `Decline ${name}?`,
      description: 'They will be told you chose someone else. You can still hire them later.',
      label: 'Decline',
      to: 'Rejected' as const,
    },
    'cancel-hire': {
      title: `Cancel hiring ${name}?`,
      description: 'They will be told the job is off. You can hire them again later.',
      label: 'Cancel hire',
      to: 'Rejected' as const,
    },
  }
  const orderConfirm = {
    hire: { title: `Accept ${name}’s order?`, description: 'The buyer is told you will deliver it.', label: 'Accept order', to: 'Accepted' as const },
    decline: {
      title: `Decline ${name}’s order?`,
      description: a.orderStatus === 'Held' ? 'Their wallet money is returned. This can’t be undone.' : 'The buyer is told. This can’t be undone.',
      label: 'Decline order',
      to: 'Rejected' as const,
    },
    'cancel-hire': {
      title: `Cancel ${name}’s order?`,
      description: a.orderStatus === 'Held' ? 'Their wallet money is returned. This can’t be undone.' : 'The buyer is told. This can’t be undone.',
      label: 'Cancel order',
      to: 'Rejected' as const,
    },
  }
  const asking = dialog === 'hire' || dialog === 'decline' || dialog === 'cancel-hire' ? (payments ? confirm : orderConfirm)[dialog] : null
  const orderStep = {
    delivered: { title: 'Mark as delivered?', description: `${name} is asked to confirm they received it.`, label: 'Yes, delivered', done: 'Marked delivered. The buyer was notified.' },
    received: { title: 'Did you receive the product?', description: 'This completes the order. Only confirm once you have it.', label: 'Yes, I received it', done: 'Order completed.' },
    cancel: {
      title: 'Cancel this order?',
      description: a.orderStatus === 'Held' ? 'The money returns to your wallet. You can’t order this post again.' : 'You can’t order this post again.',
      label: 'Cancel order',
      done: 'Order cancelled.',
    },
  }
  const step = dialog === 'delivered' || dialog === 'received' || dialog === 'cancel' ? orderStep[dialog] : null

  return (
    <>
      {isCompany && stage === 'New' && (
        <>
          <Button variant="ghost" size="sm" icon={<X className="size-4" />} onClick={() => setDialog('decline')}>
            Decline
          </Button>
          <Button size="sm" icon={<Check className="size-4" />} onClick={() => setDialog('hire')}>
            {payments ? 'Hire' : 'Accept order'}
          </Button>
        </>
      )}
      {isCompany && stage === 'Declined' && payments && (
        <Button variant="secondary" size="sm" icon={<Check className="size-4" />} onClick={() => setDialog('hire')}>
          Hire anyway
        </Button>
      )}
      {isCompany && stage === 'Hired' && (
        <Button variant="ghost" size="sm" icon={<X className="size-4" />} onClick={() => setDialog('cancel-hire')}>
          {payments ? 'Cancel hire' : 'Cancel order'}
        </Button>
      )}
      {isCompany && stage === 'Hired' && !payments && (
        <Button size="sm" icon={<Truck className="size-4" />} onClick={() => setDialog('delivered')}>
          Mark delivered
        </Button>
      )}
      {!isCompany && stage === 'New' && !payments && (
        <Button variant="ghost" size="sm" icon={<X className="size-4" />} onClick={() => setDialog('cancel')}>
          Cancel order
        </Button>
      )}
      {!isCompany && stage === 'Delivered' && (
        <Button variant="accent" size="sm" icon={<PackageCheck className="size-4" />} onClick={() => setDialog('received')}>
          I received it
        </Button>
      )}
      {isCompany && stage === 'Claimed' && (
        <>
          <Button variant="ghost" size="sm" icon={<X className="size-4" />} onClick={() => setDialog('decline-claim')}>
            Decline claim
          </Button>
          <Button variant="accent" size="sm" icon={<Check className="size-4" />} onClick={() => setDialog('approve')}>
            Approve {formatMoney(a.claimedAmount!)}
          </Button>
        </>
      )}

      {!isCompany && stage === 'Hired' && payments && (
        <Button variant="accent" size="sm" icon={<Hand className="size-4" />} onClick={() => setDialog('claim')}>
          {a.claimDeclineReason ? 'Claim again' : 'Claim payment'}
        </Button>
      )}
      {!isCompany && stage === 'Paid' && payments && (
        <ButtonLink to="/wallet" variant="soft" size="sm" icon={<Banknote className="size-4" />}>
          Open wallet
        </ButtonLink>
      )}
      {!isCompany && stage === 'Declined' && (
        <ButtonLink to="/feed" variant="secondary" size="sm">
          {payments ? 'Find other jobs' : 'Browse products'}
        </ButtonLink>
      )}

      <ConfirmDialog
        open={!!asking}
        onClose={() => setDialog(null)}
        onConfirm={() => asking && changeStatus(asking.to)}
        title={asking?.title ?? ''}
        description={asking?.description}
        confirmLabel={asking?.label}
        danger={asking?.to === 'Rejected'}
        loading={setStatus.isPending}
      />
      {dialog === 'delivered' && a.orderStatus === 'Held' && <DeliverDialog application={a} onClose={() => setDialog(null)} />}
      <ConfirmDialog
        open={!!step && !(dialog === 'delivered' && a.orderStatus === 'Held')}
        onClose={() => setDialog(null)}
        onConfirm={() =>
          step &&
          order.mutate(
            { id: a.id, action: dialog as 'delivered' | 'received' | 'cancel' },
            {
              onSuccess: () => {
                setDialog(null)
                toast.success(step.done)
              },
              onError: (error) => toast.error(getProblem(error)?.errors?.Status?.[0] ?? getErrorMessage(error)),
            },
          )
        }
        title={step?.title ?? ''}
        description={step?.description}
        confirmLabel={step?.label}
        danger={dialog === 'cancel'}
        loading={order.isPending}
      />
      <ConfirmDialog
        open={dialog === 'approve'}
        onClose={() => setDialog(null)}
        onConfirm={() =>
          approve.mutate(a.id, {
            onSuccess: () => {
              setDialog(null)
              toast.success('Claim approved. It is now with the admin.')
            },
            onError: (error) => toast.error(getProblem(error)?.errors?.Status?.[0] ?? getErrorMessage(error)),
          })
        }
        title={`Approve ${formatMoney(a.claimedAmount ?? 0)} for ${name}?`}
        description="Check their proof first. After you approve, the admin pays this amount into their wallet. You can't take the approval back."
        confirmLabel="Yes, approve"
        loading={approve.isPending}
      />
      {dialog === 'decline-claim' && <DeclineClaimDialog application={a} onClose={() => setDialog(null)} />}
      {payments && (
        <ClaimPaymentDialog
          applicationId={a.id}
          companyName={a.company.displayName}
          maxAmount={a.postMaximumPayment}
          declineReason={a.claimDeclineReason}
          open={dialog === 'claim'}
          onClose={() => setDialog(null)}
        />
      )}
    </>
  )
}

/** Wallet orders: the seller says where the admin should pay them while marking the order delivered. */
function DeliverDialog({ application: a, onClose }: { application: Application; onClose: () => void }) {
  const order = useOrderAction()
  const payout = usePayout()
  const [error, setError] = useState<string>()

  const submit = () => {
    setError(undefined)
    order.mutate(
      { id: a.id, action: 'delivered', payout: payout.value },
      {
        onSuccess: () => {
          toast.success('Marked delivered. The buyer and the admin were notified.')
          onClose()
        },
        onError: (e) => setError(getProblem(e)?.errors?.PayoutMethod?.[0] ?? getProblem(e)?.errors?.Status?.[0] ?? getErrorMessage(e)),
      },
    )
  }

  return (
    <Dialog
      open
      onClose={onClose}
      size="sm"
      title="Mark as delivered"
      description={`The buyer paid ${formatMoney(a.orderAmount ?? 0)} from their wallet. Tell the admin where to pay you.`}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            Cancel
          </Button>
          <Button variant="accent" loading={order.isPending} disabled={!payout.ready} onClick={submit}>
            Mark delivered
          </Button>
        </>
      }
    >
      <div className="space-y-3">
        {error && <p className="rounded-lg bg-red-50 px-3 py-2 text-sm font-medium text-red-700">{error}</p>}
        <PayoutFields id={a.id} payout={payout} />
      </div>
    </Dialog>
  )
}

/** Pays exactly the claimed amount. To pay something else, decline the claim and say why. */
export function PayDialog({ application, onClose }: { application: Application; onClose: () => void }) {
  const pay = usePayApplicant()
  const [note, setNote] = useState('')
  const [error, setError] = useState<string>()
  const amount = application.claimedAmount ?? 0

  const submit = () => {
    setError(undefined)
    pay.mutate(
      { id: application.id, note: note.trim() || undefined },
      {
        onSuccess: () => {
          toast.success(`${formatMoney(amount)} sent to ${application.applicant.fullName}'s wallet`)
          onClose()
        },
        onError: (e) => setError(getProblem(e)?.errors?.Amount?.[0] ?? getErrorMessage(e)),
      },
    )
  }

  return (
    <Dialog
      open
      onClose={onClose}
      size="sm"
      title={`Pay ${formatMoney(amount)} to ${application.applicant.fullName}?`}
      description="This is the amount they claimed. It goes to their wallet and the job closes. You can't undo it."
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            Cancel
          </Button>
          <Button variant="accent" loading={pay.isPending} onClick={submit}>
            Pay {formatMoney(amount)}
          </Button>
        </>
      }
    >
      <div className="space-y-3">
        {error && <p className="rounded-lg bg-red-50 px-3 py-2 text-sm font-medium text-red-700">{error}</p>}
        <PayoutBox method={application.payoutMethod} name={application.payoutAccountName} number={application.payoutAccountNumber} />
        <Field label="Note" htmlFor={`pay-note-${application.id}`} optional hint="Shown in their wallet.">
          <Input id={`pay-note-${application.id}`} maxLength={200} placeholder="e.g. Thanks for 3 days of work" value={note} onChange={(e) => setNote(e.target.value)} />
        </Field>
        <p className="text-xs text-slate-500">Proof doesn’t match? Cancel and use “Decline claim” to tell them why.</p>
      </div>
    </Dialog>
  )
}

export function DeclineClaimDialog({ application, onClose }: { application: Application; onClose: () => void }) {
  const decline = useDeclineClaim()
  const [reason, setReason] = useState('')
  const [error, setError] = useState<string>()

  const submit = () => {
    setError(undefined)
    decline.mutate(
      { id: application.id, reason: reason.trim() },
      {
        onSuccess: () => {
          toast.success(`Claim declined. ${application.applicant.fullName} was told why and can claim again.`)
          onClose()
        },
        onError: (e) => setError(getProblem(e)?.errors?.Reason?.[0] ?? getErrorMessage(e)),
      },
    )
  }

  return (
    <Dialog
      open
      onClose={onClose}
      size="sm"
      title="Decline this claim?"
      description={`${application.applicant.fullName} stays hired and can send a corrected claim.`}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>
            Cancel
          </Button>
          <Button variant="danger" loading={decline.isPending} disabled={!reason.trim()} onClick={submit}>
            Decline claim
          </Button>
        </>
      }
    >
      <Field label="Reason" htmlFor={`decline-${application.id}`} error={error}>
        <Textarea
          id={`decline-${application.id}`}
          rows={3}
          maxLength={300}
          placeholder="e.g. We agreed Rs. 3,000 for 2 days, please claim that amount"
          value={reason}
          onChange={(e) => setReason(e.target.value)}
        />
      </Field>
    </Dialog>
  )
}

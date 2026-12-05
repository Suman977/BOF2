import { cn } from '@/lib/cn'
import type { Application } from '@/lib/types'
import { jobSteps, orderSteps, stepsDone } from './labels'

/**
 * A slim bar so both sides see at a glance how far things have come.
 * Jobs: Applied → Hired → Claimed → Approved → Paid. Product orders: Ordered → Accepted → Delivered → Received.
 */
export function JobProgress({
  job,
  payments = true,
  className,
}: {
  job: Pick<Application, 'status' | 'claimedAmount' | 'claimApprovedAt' | 'deliveredAt'>
  /** False for product orders (see postTypeHasPayments). */
  payments?: boolean
  className?: string
}) {
  const steps: readonly string[] = payments ? jobSteps : orderSteps
  const done = stepsDone(job, payments)

  return (
    <ol className={cn('grid gap-1', payments ? 'grid-cols-5' : 'grid-cols-4', className)} aria-label={`Step ${done} of ${steps.length}: ${steps[done - 1]}`}>
      {steps.map((step, i) => {
        const complete = i < done
        return (
          <li key={step} className="min-w-0">
            <span aria-hidden className={cn('block h-1 rounded-full', complete ? 'bg-emerald-500' : 'bg-slate-200')} />
            <span className={cn('mt-1 block truncate text-[11px]', i === done - 1 ? 'font-semibold text-slate-700' : 'text-slate-400')}>{step}</span>
          </li>
        )
      })}
    </ol>
  )
}

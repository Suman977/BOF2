import { postTypeHasPayments } from '@/features/posts/labels'
import type { Application, ApplicationStatus, WithdrawalStatus } from '@/lib/types'

export type Tone = 'brand' | 'slate' | 'green' | 'amber' | 'red'

/**
 * Where a job or order really is. Jobs: New → Hired → Claimed → Approved → Paid.
 * Product orders: New → Hired (accepted) → Delivered → Paid (completed).
 */
export type ApplicationStage = 'New' | 'Hired' | 'Claimed' | 'Approved' | 'Delivered' | 'Paid' | 'Declined'

export function stageOf(a: Pick<Application, 'status' | 'claimedAmount' | 'claimApprovedAt' | 'deliveredAt'>): ApplicationStage {
  switch (a.status) {
    case 'Pending':
      return 'New'
    case 'Accepted':
      if (a.deliveredAt) return 'Delivered'
      if (a.claimedAmount === null) return 'Hired'
      return a.claimApprovedAt ? 'Approved' : 'Claimed'
    case 'Completed':
      return 'Paid'
    case 'Rejected':
      return 'Declined'
  }
}

type StageMeta = { company: string; individual: string; tone: Tone }

const jobStageMeta: Record<ApplicationStage, StageMeta> = {
  New: { company: 'New applicant', individual: 'Applied', tone: 'brand' },
  Hired: { company: 'Hired · working', individual: 'Hired', tone: 'green' },
  Claimed: { company: 'Approve claim', individual: 'Claimed', tone: 'amber' },
  Approved: { company: 'Approved · with admin', individual: 'Approved', tone: 'amber' },
  Delivered: { company: 'Delivered', individual: 'Delivered', tone: 'amber' },
  Paid: { company: 'Paid', individual: 'Paid', tone: 'green' },
  Declined: { company: 'Declined', individual: 'Not selected', tone: 'red' },
}

const orderStageMeta: Record<ApplicationStage, StageMeta> = {
  ...jobStageMeta,
  New: { company: 'New order', individual: 'Order sent', tone: 'brand' },
  Hired: { company: 'Accepted · to deliver', individual: 'Accepted', tone: 'green' },
  Delivered: { company: 'Delivered · waiting', individual: 'Confirm receipt', tone: 'amber' },
  Paid: { company: 'Completed', individual: 'Received', tone: 'green' },
  Declined: { company: 'Cancelled', individual: 'Cancelled', tone: 'red' },
}

/** Badge wording and colour for one job or product order. */
export function stageMetaOf(a: Parameters<typeof stageOf>[0] & Pick<Application, 'postType'>): StageMeta {
  return (postTypeHasPayments(a.postType) ? jobStageMeta : orderStageMeta)[stageOf(a)]
}

export const stageTabs: { stage?: ApplicationStage; company: string; individual: string }[] = [
  { company: 'All', individual: 'All' },
  { stage: 'New', company: 'New', individual: 'Pending' },
  { stage: 'Hired', company: 'In progress', individual: 'Accepted' },
  { stage: 'Claimed', company: 'To approve', individual: 'Claimed' },
  { stage: 'Approved', company: 'With admin', individual: 'Approved' },
  { stage: 'Delivered', company: 'Delivered', individual: 'Delivered' },
  { stage: 'Paid', company: 'Completed', individual: 'Completed' },
  { stage: 'Declined', company: 'Declined', individual: 'Declined' },
]

/** Kept for places that only know the raw status. */
export const applicationStatusMeta: Record<ApplicationStatus, { label: string; tone: Tone }> = {
  Pending: { label: 'Applied', tone: 'brand' },
  Accepted: { label: 'Hired', tone: 'green' },
  Rejected: { label: 'Not selected', tone: 'red' },
  Completed: { label: 'Paid', tone: 'green' },
}

export const withdrawalStatusMeta: Record<WithdrawalStatus, { label: string; tone: Tone }> = {
  Pending: { label: 'Pending', tone: 'amber' },
  Paid: { label: 'Done', tone: 'green' },
  Rejected: { label: 'Rejected', tone: 'red' },
}

/** The steps of one job, in order, and of one product order. */
export const jobSteps = ['Applied', 'Hired', 'Claimed', 'Approved', 'Paid'] as const
export const orderSteps = ['Ordered', 'Accepted', 'Delivered', 'Received'] as const

/** How many steps are done, counting from 1. */
export function stepsDone(a: Pick<Application, 'status' | 'claimedAmount' | 'claimApprovedAt' | 'deliveredAt'>, payments: boolean) {
  const done: Record<ApplicationStage, number> = payments
    ? { New: 1, Hired: 2, Claimed: 3, Approved: 4, Delivered: 2, Paid: 5, Declined: 1 }
    : { New: 1, Hired: 2, Claimed: 2, Approved: 2, Delivered: 3, Paid: 4, Declined: 1 }
  return done[stageOf(a)]
}

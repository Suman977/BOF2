import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { adminKeys } from '@/features/admin/api'
import { postKeys } from '@/features/posts/api'
import { api } from '@/lib/api'
import type { PagedResult, PostPaymentStatus, PostType } from '@/lib/types'

/** How a company pays the platform: the admin's QR code, the advertisement fee rate and the product listing fee. */
export interface PaymentInfo {
  qrImageUrl: string | null
  accountName: string | null
  instructions: string | null
  feeRate: number
  productFee: number
}

export interface AdminPostPayment {
  postId: string
  title: string
  requirement: string
  mediaUrl: string | null
  companyId: string
  companyName: string
  companyEmail: string
  companyPhone: string | null
  creators: number
  payPerCreator: number
  budget: number
  fee: number
  total: number
  transactionId: string
  status: PostPaymentStatus
  submittedAt: string
  reviewedAt: string | null
  rejectReason: string | null
  type: PostType
}

export interface PlatformWallet {
  feeEarned: number
  totalReceived: number
  paidToCreators: number
  heldForCreators: number
  pendingCount: number
  pendingAmount: number
}

const keys = {
  info: ['payment-info'] as const,
  list: (status: PostPaymentStatus, page: number) => ['admin', 'post-payments', status, page] as const,
  lists: ['admin', 'post-payments'] as const,
  wallet: ['admin', 'platform-wallet'] as const,
}

export function usePaymentInfo(enabled = true) {
  return useQuery({
    queryKey: keys.info,
    queryFn: async () => (await api.get<PaymentInfo>('/payment-info')).data,
    enabled,
  })
}

export function useSavePaymentInfo() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (form: FormData) => (await api.put<PaymentInfo>('/admin/payment-info', form)).data,
    onSuccess: (info) => queryClient.setQueryData(keys.info, info),
  })
}

export function useAdminPostPayments(status: PostPaymentStatus, page: number) {
  return useQuery({
    queryKey: keys.list(status, page),
    queryFn: async () =>
      (await api.get<PagedResult<AdminPostPayment>>('/admin/post-payments', { params: { status, page, pageSize: 20 } })).data,
    placeholderData: keepPreviousData,
  })
}

export function usePlatformWallet() {
  return useQuery({
    queryKey: keys.wallet,
    queryFn: async () => (await api.get<PlatformWallet>('/admin/platform-wallet')).data,
  })
}

/** Verify (publishes the post) or reject with a reason. */
export function useReviewPostPayment() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ postId, reason }: { postId: string; reason?: string }) => {
      if (reason === undefined) await api.post(`/admin/post-payments/${postId}/verify`)
      else await api.post(`/admin/post-payments/${postId}/reject`, { reason })
    },
    // Also after a failure: someone else may have reviewed it already.
    onSettled: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: keys.lists }),
        queryClient.invalidateQueries({ queryKey: keys.wallet }),
        queryClient.invalidateQueries({ queryKey: adminKeys.stats }),
        queryClient.invalidateQueries({ queryKey: postKeys.all }),
      ]),
  })
}

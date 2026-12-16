import type { UseFormRegisterReturn } from 'react-hook-form'
import { Expand, QrCode, ShieldCheck } from 'lucide-react'
import { Alert, Card, Field, Input, Spinner } from '@/components/ui'
import type { PaymentInfo } from '@/features/postPayments/api'
import { getErrorMessage } from '@/lib/api'
import { formatMoney } from '@/lib/format'

/** What the company owes for an advertisement. Matches the server's rounding (2 decimals). */
export function paymentBreakdown(creators: number, pay: number, feeRate: number) {
  const budget = creators > 0 && pay > 0 ? creators * pay : 0
  const fee = Math.round((budget * feeRate + Number.EPSILON) * 100) / 100
  return { budget, fee, total: budget + fee }
}

/** The "pay to publish" step: amount, the admin's QR code and the transaction ID. */
export function PaymentSection({
  isProduct,
  info,
  loading,
  error,
  creators,
  pay,
  register,
  fieldError,
}: {
  /** Product posts pay a fixed listing fee instead of creators × pay plus a percentage. */
  isProduct: boolean
  info: PaymentInfo | undefined
  loading: boolean
  error: unknown
  creators: number
  pay: number
  register: UseFormRegisterReturn
  fieldError?: string
}) {
  const rate = info?.feeRate ?? 0
  const percent = Math.round(rate * 100)
  const advert = paymentBreakdown(creators, pay, rate)
  const total = isProduct ? (info?.productFee ?? 0) : advert.total

  return (
    <Card className="overflow-hidden">
      <div className="bg-gradient-to-br from-brand-700 to-brand-900 px-5 py-5 text-white sm:px-7">
        <p className="flex items-center gap-2 font-display text-lg font-bold">
          <ShieldCheck className="size-5" aria-hidden /> Pay to publish
        </p>
        <p className="mt-1 text-sm text-white/80">Pay the total below, then enter the transaction ID. Your post goes live once the admin verifies the money.</p>
      </div>

      <div className="space-y-6 p-5 sm:p-7">
        {!!error && <Alert>{getErrorMessage(error)}</Alert>}

        <div className="grid gap-5 sm:grid-cols-2">
          <div className="flex flex-col">
            <Step number={1} label="Check the amount" />
            <dl className="mt-3 flex-1 rounded-2xl bg-slate-50 p-4 ring-1 ring-slate-200">
              {isProduct ? (
                <Row label="Product listing fee (fixed)" value={formatMoney(total)} />
              ) : (
                <>
                  <Row label={creators > 0 && pay > 0 ? `${creators.toLocaleString()} creator${creators === 1 ? '' : 's'} × ${formatMoney(pay)}` : 'Creators × pay each'} value={formatMoney(advert.budget)} />
                  <Row label={`Platform fee (${percent}%)`} value={formatMoney(advert.fee)} />
                </>
              )}
              <div className="mt-3 border-t border-dashed border-slate-300 pt-3">
                <dt className="text-xs font-semibold tracking-wide text-slate-500 uppercase">{isProduct ? 'Pay exactly' : 'Total to pay'}</dt>
                <dd className="mt-1 font-display text-3xl font-extrabold break-words text-accent-600 tabular-nums">{formatMoney(total)}</dd>
              </div>
              {!isProduct && total === 0 && <p className="mt-2 text-xs text-slate-500">Enter the number of creators and the pay per creator above.</p>}
            </dl>
          </div>

          <div className="flex flex-col">
            <Step number={2} label="Scan and pay" />
            <div className="mt-3 flex flex-1 flex-col items-center justify-center rounded-2xl bg-white p-4 text-center ring-1 ring-slate-200">
              {loading ? (
                <span className="py-12 text-brand-500">
                  <Spinner />
                </span>
              ) : info?.qrImageUrl ? (
                <>
                  <a href={info.qrImageUrl} target="_blank" rel="noreferrer" className="group relative block" aria-label="Open the QR code larger">
                    <img src={info.qrImageUrl} alt="Payment QR code" className="size-48 rounded-xl object-contain ring-1 ring-slate-100" />
                    <span className="absolute right-1.5 bottom-1.5 flex size-7 items-center justify-center rounded-lg bg-slate-900/70 text-white opacity-80 group-hover:opacity-100">
                      <Expand className="size-3.5" />
                    </span>
                  </a>
                  {info.accountName && <p className="mt-3 text-sm font-bold text-slate-900">{info.accountName}</p>}
                  {info.instructions && <p className="mt-1 text-xs whitespace-pre-line text-slate-500">{info.instructions}</p>}
                </>
              ) : (
                <div className="py-8 text-slate-500">
                  <QrCode className="mx-auto size-10 text-slate-300" aria-hidden />
                  <p className="mt-2 text-sm font-semibold text-slate-700">Payment isn't set up yet</p>
                  <p className="mt-1 text-xs">The admin hasn't added a QR code. Please try again later.</p>
                </div>
              )}
            </div>
          </div>
        </div>

        <div>
          <Step number={3} label="Enter the transaction ID" />
          <div className="mt-3">
            <Field label="Transaction ID" htmlFor="transactionId" error={fieldError} hint="Copy it from your bank or wallet receipt after paying.">
              <Input id="transactionId" maxLength={100} autoComplete="off" placeholder="e.g. 0012AB34CD" {...register} disabled={!info?.qrImageUrl} aria-invalid={!!fieldError} />
            </Field>
          </div>
        </div>
      </div>
    </Card>
  )
}

function Step({ number, label }: { number: number; label: string }) {
  return (
    <p className="flex items-center gap-2 text-sm font-bold text-slate-900">
      <span className="flex size-6 items-center justify-center rounded-full bg-brand-600 text-xs text-white">{number}</span>
      {label}
    </p>
  )
}

function Row({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex items-baseline justify-between gap-3 py-1 text-sm">
      <dt className="text-slate-600">{label}</dt>
      <dd className="font-semibold text-slate-900 tabular-nums">{value}</dd>
    </div>
  )
}

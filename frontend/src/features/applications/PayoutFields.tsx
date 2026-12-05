import { useState } from 'react'
import { Field, Input, Select } from '@/components/ui'

const BANK = 'Bank account'
const PAYOUT_METHODS = ['eSewa', 'Khalti', 'IME Pay', BANK]

export interface Payout {
  payoutMethod: string
  payoutAccountName: string
  payoutAccountNumber: string
}

/** Where someone wants to be paid. `ready` is true once every detail is filled in. */
export function usePayout() {
  const [method, setMethod] = useState('')
  const [bankName, setBankName] = useState('')
  const [accountName, setAccountName] = useState('')
  const [accountNumber, setAccountNumber] = useState('')
  const value: Payout = {
    payoutMethod: method === BANK ? bankName.trim() : method,
    payoutAccountName: accountName.trim(),
    payoutAccountNumber: accountNumber.trim(),
  }
  const ready = !!value.payoutMethod && !!value.payoutAccountName && !!value.payoutAccountNumber
  return { value, ready, fields: { method, setMethod, bankName, setBankName, accountName, setAccountName, accountNumber, setAccountNumber } }
}

export function PayoutFields({ id, payout }: { id: string; payout: ReturnType<typeof usePayout> }) {
  const f = payout.fields
  const isBank = f.method === BANK
  return (
    <fieldset className="space-y-3 rounded-lg p-3 ring-1 ring-slate-200">
      <legend className="px-1 text-sm font-semibold text-slate-800">Your bank or wallet details</legend>
      <Field label="Pay me by" htmlFor={`payout-method-${id}`}>
        <Select id={`payout-method-${id}`} value={f.method} onChange={(e) => f.setMethod(e.target.value)}>
          <option value="">Choose bank or wallet</option>
          {PAYOUT_METHODS.map((m) => (
            <option key={m} value={m}>
              {m}
            </option>
          ))}
        </Select>
      </Field>
      {isBank && (
        <Field label="Bank name" htmlFor={`payout-bank-${id}`}>
          <Input id={`payout-bank-${id}`} maxLength={60} placeholder="e.g. Nabil Bank" value={f.bankName} onChange={(e) => f.setBankName(e.target.value)} />
        </Field>
      )}
      <Field label="Account holder name" htmlFor={`payout-holder-${id}`}>
        <Input id={`payout-holder-${id}`} maxLength={100} value={f.accountName} onChange={(e) => f.setAccountName(e.target.value)} />
      </Field>
      <Field label={isBank ? 'Account number' : 'Wallet ID / mobile number'} htmlFor={`payout-account-${id}`}>
        <Input id={`payout-account-${id}`} maxLength={60} value={f.accountNumber} onChange={(e) => f.setAccountNumber(e.target.value)} />
      </Field>
    </fieldset>
  )
}

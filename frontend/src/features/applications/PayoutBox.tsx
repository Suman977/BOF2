/** The admin's view of where to send money: large, one detail per line, easy to copy. */
export function PayoutBox({ method, name, number }: { method?: string | null; name?: string | null; number?: string | null }) {
  if (!method)
    return <p className="rounded-lg bg-amber-50 px-3 py-2 text-sm font-medium text-amber-900">No bank or wallet details were given.</p>

  return (
    <dl className="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 rounded-lg bg-brand-50 px-3 py-2.5 text-sm ring-1 ring-brand-200">
      <dt className="text-slate-500">Pay by</dt>
      <dd className="font-semibold break-words text-slate-900">{method}</dd>
      <dt className="text-slate-500">Account name</dt>
      <dd className="font-semibold break-words text-slate-900">{name}</dd>
      <dt className="text-slate-500">Account / ID</dt>
      <dd className="font-bold break-all text-slate-900 select-all">{number}</dd>
    </dl>
  )
}

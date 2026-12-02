import { useEffect, useState } from 'react'

/** A temporary blob URL for previewing a picked file; revoked automatically. */
export function useObjectUrl(file: File | null) {
  const [url, setUrl] = useState<string | null>(null)
  // Created and revoked inside the effect so React StrictMode's mount/unmount/mount cycle never leaves a revoked URL in use.
  useEffect(() => {
    if (!file) {
      setUrl(null)
      return
    }
    const next = URL.createObjectURL(file)
    setUrl(next)
    return () => URL.revokeObjectURL(next)
  }, [file])
  return url
}

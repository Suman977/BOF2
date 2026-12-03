import { useEffect, useState } from 'react'
import { createPortal } from 'react-dom'
import { ChevronLeft, ChevronRight, Download, Image as ImageIcon, Maximize2, Play, X } from 'lucide-react'
import { Spinner } from '@/components/ui'
import { cn } from '@/lib/cn'
import type { Post } from '@/lib/types'

type Item = { url: string; kind: 'image' | 'video' }

/** All of a post's photos and its video: a large viewer with thumbnails, and a full-screen preview. */
export function PostMedia({ post, onDownload, downloading }: { post: Post; onDownload: (url: string) => void; downloading: boolean }) {
  const items: Item[] = [
    ...[post.mediaUrl, ...(post.extraMediaUrls ?? [])].filter((u): u is string => !!u).map((url) => ({ url, kind: 'image' as const })),
    ...(post.videoUrl ? [{ url: post.videoUrl, kind: 'video' as const }] : []),
  ]
  const [index, setIndex] = useState(0)
  const [preview, setPreview] = useState(false)
  const current = items[Math.min(index, items.length - 1)]
  const move = (step: number) => setIndex((i) => (i + step + items.length) % items.length)

  useEffect(() => {
    if (!preview) return
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setPreview(false)
      if (e.key === 'ArrowLeft') setIndex((i) => (i - 1 + items.length) % items.length)
      if (e.key === 'ArrowRight') setIndex((i) => (i + 1) % items.length)
    }
    const overflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    window.addEventListener('keydown', onKey)
    return () => {
      document.body.style.overflow = overflow
      window.removeEventListener('keydown', onKey)
    }
  }, [preview, items.length])

  if (!current)
    return (
      <div className="flex min-h-40 flex-col items-center justify-center gap-2 rounded-xl bg-gradient-to-br from-brand-50 to-accent-50 text-sm font-medium text-brand-700">
        <ImageIcon className="size-6 text-brand-300" aria-hidden />
        No photo
      </div>
    )

  return (
    <div className="relative h-full min-h-48 overflow-hidden rounded-xl bg-slate-100 ring-1 ring-slate-200 sm:min-h-64">
      {current.kind === 'video' ? (
        // While the full-screen preview is open only that copy plays.
        !preview && <video key={current.url} src={`${current.url}#t=0.1`} controls playsInline preload="metadata" className="absolute inset-0 size-full bg-black object-contain" />
      ) : (
        <button type="button" onClick={() => setPreview(true)} aria-label="Preview photo" className="absolute inset-0 cursor-zoom-in">
          {/* The whole photo is shown; a blurred copy fills the space around it. */}
          <img src={current.url} alt="" aria-hidden loading="lazy" className="absolute inset-0 size-full scale-110 object-cover opacity-40 blur-xl" />
          <img src={current.url} alt="" loading="lazy" className="relative size-full object-contain" />
        </button>
      )}

      <div className="absolute top-2 right-2 flex gap-1.5">
        {current.kind === 'image' && (
          <button type="button" onClick={() => onDownload(current.url)} disabled={downloading} aria-label="Download photo" title="Download photo" className={overlayButton}>
            {downloading ? <Spinner className="size-4" /> : <Download className="size-4" />}
          </button>
        )}
        <button type="button" onClick={() => setPreview(true)} aria-label="Full screen preview" title="Full screen" className={overlayButton}>
          <Maximize2 className="size-4" />
        </button>
      </div>

      {items.length > 1 && (
        <div className={cn('absolute left-2 flex max-w-[calc(100%-1rem)] gap-1.5 overflow-x-auto rounded-lg bg-slate-900/50 p-1.5 backdrop-blur-sm', current.kind === 'video' ? 'top-2 max-w-[calc(100%-4rem)]' : 'bottom-2')}>
          {items.map((item, i) => (
            <button
              key={item.url}
              type="button"
              onClick={() => setIndex(i)}
              aria-label={item.kind === 'video' ? 'Show video' : `Show photo ${i + 1}`}
              aria-current={i === index}
              className={cn('relative size-10 shrink-0 overflow-hidden rounded-md bg-slate-900', i === index ? 'ring-2 ring-white' : 'opacity-70 hover:opacity-100')}
            >
              {item.kind === 'video' ? (
                <span className="grid size-full place-items-center text-white">
                  <Play className="size-4 fill-current" />
                </span>
              ) : (
                <img src={item.url} alt="" loading="lazy" className="size-full object-cover" />
              )}
            </button>
          ))}
        </div>
      )}

      {/* Portal: cards are animated, which would otherwise trap a fixed overlay inside the card. */}
      {preview && createPortal(
        <div role="dialog" aria-modal="true" aria-label="Media preview" className="fixed inset-0 z-[100] flex items-center justify-center bg-black/90 p-4" onClick={() => setPreview(false)}>
          {current.kind === 'video' ? (
            <video key={current.url} src={current.url} controls autoPlay playsInline className="max-h-full max-w-full" onClick={(e) => e.stopPropagation()} />
          ) : (
            <img src={current.url} alt="" className="max-h-full max-w-full object-contain" onClick={(e) => e.stopPropagation()} />
          )}
          <button type="button" onClick={() => setPreview(false)} aria-label="Close preview" className={cn(overlayButton, 'absolute top-4 right-4')}>
            <X className="size-5" />
          </button>
          {items.length > 1 && (
            <>
              <button type="button" aria-label="Previous" className={cn(overlayButton, 'absolute top-1/2 left-3 -translate-y-1/2')} onClick={(e) => { e.stopPropagation(); move(-1) }}>
                <ChevronLeft className="size-5" />
              </button>
              <button type="button" aria-label="Next" className={cn(overlayButton, 'absolute top-1/2 right-3 -translate-y-1/2')} onClick={(e) => { e.stopPropagation(); move(1) }}>
                <ChevronRight className="size-5" />
              </button>
            </>
          )}
        </div>,
        document.body,
      )}
    </div>
  )
}

const overlayButton = 'inline-flex size-9 items-center justify-center rounded-lg bg-slate-900/70 text-white backdrop-blur-sm transition hover:bg-slate-900 disabled:opacity-60'

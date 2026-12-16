import { useCallback, useEffect, useRef, useState } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { Check, ChevronDown, ImagePlus, Video, X } from 'lucide-react'
import { Alert, Button, Card, Checkbox, Field, FieldError, FormSection, Input, Textarea } from '@/components/ui'
import { LocationFields } from '@/features/locations/LocationFields'
import { usePaymentInfo } from '@/features/postPayments/api'
import { useObjectUrl } from '@/hooks/useObjectUrl'
import { shrinkImage } from '@/lib/image'
import { cn } from '@/lib/cn'
import { formatMoney } from '@/lib/format'
import { applyServerErrors } from '@/lib/formErrors'
import type { Post } from '@/lib/types'
import { useSavePost } from './api'
import { PaymentSection } from './PaymentSection'
import { defaultPostOption, postOptions, postTypes, promotionalActivities } from './labels'

const genderOptions = [
  { value: 'Male', label: 'Male' },
  { value: 'Female', label: 'Female' },
  { value: 'Both', label: 'Both' },
] as const

const preferredMedia = ['Facebook', 'TikTok', 'Instagram', 'WhatsApp', 'Other']
/** Advertisement posts save the chosen media as one comma-separated value. */
const splitMedia = (value: string) => value.split(',').map((m) => m.trim()).filter(Boolean)

const MAX_VIDEO_BYTES = 50 * 1024 * 1024
const MAX_VIDEO_SECONDS = 20
const VIDEO_TYPES = ['video/mp4', 'video/webm', 'video/quicktime']

function videoDuration(file: File): Promise<number> {
  return new Promise((resolve, reject) => {
    const url = URL.createObjectURL(file)
    const el = document.createElement('video')
    el.preload = 'metadata'
    el.onloadedmetadata = () => {
      URL.revokeObjectURL(url)
      resolve(el.duration)
    }
    el.onerror = () => {
      URL.revokeObjectURL(url)
      reject(new Error('unreadable'))
    }
    el.src = url
  })
}

const MAX_FILE_BYTES = 5 * 1024 * 1024
const ACCEPTED_TYPES = ['image/jpeg', 'image/png', 'image/webp', 'image/gif']

const schema = z
  .object({
    type: z.enum(['Type1', 'Type2'], 'Choose a post type'),
    // Type 1 only; required there (see refine below).
    option: z.enum(['A', 'B'], 'Choose option A or B').optional(),
    title: z.string().trim().min(1, 'This field is required').max(120),
    requirement: z.string().trim().min(1, 'Describe what you need').max(4000),
    gender: z.enum(['Male', 'Female', 'Both'], 'Choose Male, Female or Both').optional(),
    // Type 1: minimum followers/subscribers (digits). Type 2: a phone number.
    contactNumber: z.string().trim().min(1, 'This field is required'),
    // Type 1: preferred media (optional, any number of them). Type 2: delivery charge, digits only.
    witnessContactNumber: z.string().trim(),
    minimumNumber: z.number('Enter a number').int('Whole numbers only').min(1, 'At least 1').max(10000, 'Too large').optional(),
    maximumPayment: z.number('Enter an amount').min(0, 'Cannot be negative').max(999_999_999, 'Too large'),
    // Advertisement posts only; required there (see refine below).
    socialMediaIds: z.string().trim().max(500, 'Keep it under 500 characters').optional(),
    isFromAnywhere: z.boolean(),
    province: z.string(),
    district: z.string(),
    localLevel: z.string(),
    // Advertisement posts: the payment made to the admin's QR code. The server checks it.
    transactionId: z.string().trim().max(100).optional(),
  })
  .refine((v) => v.type !== 'Type1' || v.option, { path: ['option'], message: 'Choose option A or B' })
  .refine((v) => v.isFromAnywhere || v.province, { path: ['province'], message: 'Select a province' })
  // Type 2 posts have no gender or number of people.
  .refine((v) => v.type === 'Type2' || v.gender, { path: ['gender'], message: 'Choose Male, Female or Both' })
  .refine((v) => v.type === 'Type2' ? /^\+?[0-9][0-9\s-]{5,18}$/.test(v.contactNumber) : /^[0-9]{1,12}$/.test(v.contactNumber), {
    path: ['contactNumber'],
    message: 'Enter a number',
  })
  .refine((v) => v.type !== 'Type2' || /^[0-9]{1,20}$/.test(v.witnessContactNumber), {
    path: ['witnessContactNumber'],
    message: 'Enter a number',
  })
  .refine((v) => v.type === 'Type2' || !!v.socialMediaIds, { path: ['socialMediaIds'], message: 'Fill in Tag To' })
  .refine((v) => v.type === 'Type2' || v.minimumNumber !== undefined, { path: ['minimumNumber'], message: 'Enter a number' })
  .refine((v) => v.type !== 'Type1' || v.maximumPayment > 0, { path: ['maximumPayment'], message: 'Enter the pay per creator' })

type Values = z.infer<typeof schema>
const fieldNames: (keyof Values)[] = [
  'type',
  'option',
  'title',
  'requirement',
  'gender',
  'contactNumber',
  'witnessContactNumber',
  'minimumNumber',
  'maximumPayment',
  'socialMediaIds',
  'isFromAnywhere',
  'province',
  'district',
  'localLevel',
  'transactionId',
]

/** Dropdown for one promotional activity; its full wording is saved as the post title. */
function MediaPicker({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  const chosen = splitMedia(value)
  const toggle = (media: string) =>
    onChange(preferredMedia.filter((m) => (m === media ? !chosen.includes(m) : chosen.includes(m))).join(', '))

  return (
    <div id="witnessContactNumber" role="group" aria-label="Prefer media" className="flex flex-wrap gap-2">
      {preferredMedia.map((m) => {
        const on = chosen.includes(m)
        return (
          <button
            key={m}
            type="button"
            aria-pressed={on}
            onClick={() => toggle(m)}
            className={cn('flex items-center gap-1.5 rounded-full px-3.5 py-2 text-sm font-semibold ring-1 transition', on ? 'bg-brand-600 text-white ring-brand-600' : 'bg-white text-slate-700 ring-slate-300 hover:bg-slate-50')}
          >
            {on && <Check className="size-4" />}
            {m}
          </button>
        )
      })}
    </div>
  )
}

function ActivityPicker({ value, onChange, invalid }: { value: string; onChange: (title: string) => void; invalid: boolean }) {
  const [open, setOpen] = useState(false)
  const box = useRef<HTMLDivElement>(null)
  useEffect(() => {
    if (!open) return
    const close = (e: MouseEvent) => !box.current?.contains(e.target as Node) && setOpen(false)
    document.addEventListener('mousedown', close)
    return () => document.removeEventListener('mousedown', close)
  }, [open])

  return (
    <div ref={box} className="relative">
      <button
        type="button"
        onClick={() => setOpen((o) => !o)}
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-invalid={invalid}
        className={cn('flex min-h-10 w-full items-center justify-between gap-2 rounded-lg bg-white px-3 py-2 text-left text-sm ring-1', invalid ? 'ring-red-300' : 'ring-slate-300')}
      >
        <span className={cn('min-w-0', value ? 'text-slate-900' : 'text-slate-400')}>{value || 'Choose Your Promotional Activity'}</span>
        <ChevronDown className="size-4 shrink-0 text-slate-400" />
      </button>
      {open && (
        <ul role="listbox" className="absolute z-20 mt-1 max-h-80 w-full overflow-auto rounded-xl bg-white p-1.5 shadow-lg ring-1 ring-slate-200">
          {promotionalActivities.map((a) => {
            const on = value === a.label
            return (
              <li key={a.value} role="option" aria-selected={on}>
                <button
                  type="button"
                  onClick={() => {
                    onChange(a.label)
                    setOpen(false)
                  }}
                  className={cn('flex w-full items-start gap-3 rounded-lg px-3 py-2.5 text-left text-sm text-slate-800 hover:bg-slate-50', on && 'bg-brand-50')}
                >
                  <span className="mt-0.5 grid size-4 shrink-0 place-items-center text-brand-600">{on && <Check className="size-4" />}</span>
                  {a.label}
                </button>
              </li>
            )
          })}
        </ul>
      )}
    </div>
  )
}

type Photo = { key: string; url?: string; file?: File }

function PhotoThumb({ photo, onRemove }: { photo: Photo; onRemove: () => void }) {
  const preview = useObjectUrl(photo.file ?? null)
  return (
    <div className="relative aspect-square overflow-hidden rounded-xl bg-slate-100 ring-1 ring-slate-200">
      <img src={preview ?? photo.url} alt="Selected" className="size-full bg-slate-900 object-contain" />
      <Button size="icon" variant="secondary" onClick={onRemove} aria-label="Remove image" className="absolute top-2 right-2 size-8">
        <X className="size-4" />
      </Button>
    </div>
  )
}

function toDefaults(post?: Post): Partial<Values> {
  if (!post) {
    return {
      option: defaultPostOption,
      contactNumber: '',
      witnessContactNumber: '',
      socialMediaIds: '',
      isFromAnywhere: false,
      province: '',
      district: '',
      localLevel: '',
      title: '',
      requirement: '',
    }
  }
  return {
    type: post.type,
    option: post.option ?? undefined,
    // Advertisement titles must be one of the activities; older multi/short titles have to be picked again.
    title: post.type === 'Type1' && !promotionalActivities.some((a) => a.label === post.title) ? '' : post.title,
    requirement: post.requirement,
    gender: post.acceptsMale && post.acceptsFemale ? 'Both' : post.acceptsMale ? 'Male' : 'Female',
    contactNumber: post.contactNumber ?? '',
    witnessContactNumber: post.witnessContactNumber ?? '',
    socialMediaIds: post.socialMediaIds ?? '',
    minimumNumber: post.minimumNumber,
    maximumPayment: post.maximumPayment,
    isFromAnywhere: post.isFromAnywhere,
    province: post.province ?? '',
    district: post.district ?? '',
    localLevel: post.localLevel ?? '',
  }
}

export function PostForm({ post, onSaved }: { post?: Post; onSaved: (post: Post) => void }) {
  const save = useSavePost(post?.id)
  const [formError, setFormError] = useState<string | null>(null)
  // Photos in order: ones already on the post (url) and newly picked ones (file). The first is the main photo.
  const [photos, setPhotos] = useState<Photo[]>(() =>
    post ? [post.mediaUrl, ...(post.extraMediaUrls ?? [])].filter((u): u is string => !!u).map((url) => ({ key: url, url })) : [],
  )
  // One short video: the one already on the post (url) or a newly picked one (file).
  const [video, setVideo] = useState<{ url?: string; file?: File } | null>(post?.videoUrl ? { url: post.videoUrl } : null)
  const [videoError, setVideoError] = useState<string | null>(null)
  const videoInput = useRef<HTMLInputElement>(null)
  const videoPreview = useObjectUrl(video?.file ?? null)
  const [fileError, setFileError] = useState<string | null>(null)
  const [dragging, setDragging] = useState(false)
  const fileInput = useRef<HTMLInputElement>(null)

  const {
    register,
    handleSubmit,
    watch,
    setValue,
    setError,
    formState: { errors, isSubmitting },
    // Hidden fields (gender and number of people on Type 2) drop out of the values.
  } = useForm<Values>({ resolver: zodResolver(schema), defaultValues: toDefaults(post), shouldUnregister: true })

  const selectedType = watch('type')
  const isType2 = selectedType === 'Type2'
  const selectedOption = watch('option')
  const selectedGender = watch('gender')
  const isFromAnywhere = watch('isFromAnywhere')
  const clearDistrict = useCallback(() => setValue('district', ''), [setValue])
  const clearLocalLevel = useCallback(() => setValue('localLevel', ''), [setValue])

  // A new post is paid for before it is published; a rejected payment is sent again.
  const paymentStatus = post?.payment?.status
  const needsPayment = !!selectedType && (!post || paymentStatus === 'Rejected')
  // Money already sent: the number of creators and the pay stay as paid.
  const amountsLocked = !isType2 && (paymentStatus === 'Pending' || paymentStatus === 'Verified')
  const paymentInfo = usePaymentInfo(needsPayment)
  const creators = watch('minimumNumber') || 0
  const pay = watch('maximumPayment') || 0
  const transactionId = watch('transactionId')?.trim() ?? ''
  const paymentReady = !needsPayment || (!!paymentInfo.data?.qrImageUrl && (isType2 || (creators > 0 && pay > 0)) && transactionId.length >= 4)



  const maxPhotos: number = 6

  const pickFiles = async (picked: File[]) => {
    if (!picked.length) return
    const room = maxPhotos - photos.length
    if (room <= 0 && maxPhotos > 1) return setFileError(`You can add up to ${maxPhotos} photos.`)
    const batch = maxPhotos === 1 ? picked.slice(0, 1) : picked.slice(0, room)
    const added: Photo[] = []
    for (const original of batch) {
      if (!ACCEPTED_TYPES.includes(original.type)) return setFileError('Only JPG, PNG, WEBP or GIF images are allowed.')
      // Shrink first: big phone photos usually end up well under the limit.
      const image = await shrinkImage(original)
      if (image.size > MAX_FILE_BYTES) return setFileError('Each image must be 5 MB or smaller.')
      added.push({ key: `${image.name}-${image.size}-${Math.random()}`, file: image })
    }
    setFileError(picked.length > batch.length ? `Only ${maxPhotos} photo${maxPhotos === 1 ? '' : 's'} can be added.` : null)
    setPhotos((current) => (maxPhotos === 1 ? added : [...current, ...added]))
  }

  const pickVideo = async (picked: File | undefined) => {
    if (!picked) return
    if (!VIDEO_TYPES.includes(picked.type)) return setVideoError('Only an MP4, WEBM or MOV video is allowed.')
    if (picked.size > MAX_VIDEO_BYTES) return setVideoError('The video must be 50 MB or smaller.')
    try {
      const seconds = await videoDuration(picked)
      if (seconds > MAX_VIDEO_SECONDS + 0.5) return setVideoError(`The video must be ${MAX_VIDEO_SECONDS} seconds or shorter (this one is ${Math.round(seconds)} s).`)
    } catch {
      return setVideoError('This video could not be read. Try an MP4 file.')
    }
    setVideoError(null)
    setVideo({ file: picked })
  }

  const removePhoto = (key: string) => setPhotos((current) => current.filter((p) => p.key !== key))

  const onSubmit = handleSubmit(async (values) => {
    setFormError(null)
    const form = new FormData()
    form.append('type', values.type)
    if (values.type === 'Type1' && values.option) form.append('option', values.option)
    form.append('title', values.title)
    form.append('requirement', values.requirement)
    if (values.type !== 'Type2') {
      form.append('acceptsMale', String(values.gender !== 'Female'))
      form.append('acceptsFemale', String(values.gender !== 'Male'))
      form.append('minimumNumber', String(values.minimumNumber))
    }
    form.append('contactNumber', values.contactNumber)
    // Left out when empty (no preferred media chosen).
    if (values.witnessContactNumber) form.append('witnessContactNumber', values.witnessContactNumber)
    if (values.type === 'Type1' && values.socialMediaIds) form.append('socialMediaIds', values.socialMediaIds)
    form.append('maximumPayment', String(values.maximumPayment))
    form.append('isFromAnywhere', String(values.isFromAnywhere))
    if (!values.isFromAnywhere) {
      form.append('province', values.province)
      if (values.district) form.append('district', values.district)
      if (values.localLevel) form.append('localLevel', values.localLevel)
    }
    const kept = photos.filter((p) => p.url)
    if (post) {
      // Editing: say which existing photos stay (an empty value means none).
      if (kept.length) kept.forEach((p) => form.append('keepMedia', p.url!))
      else form.append('keepMedia', '')
    }
    photos.forEach((p) => p.file && form.append('newMedia', p.file))
    if (needsPayment && values.transactionId) form.append('transactionId', values.transactionId)
    if (video?.file) form.append('video', video.file)
    else if (!video && post?.videoUrl) form.append('removeVideo', 'true')

    try {
      onSaved(await save.mutateAsync(form))
    } catch (error) {
      setFormError(applyServerErrors(error, setError, fieldNames))
      window.scrollTo({ top: 0, behavior: 'smooth' })
    }
  })

  return (
    <form onSubmit={onSubmit} noValidate className="space-y-5">
      {formError && <Alert>{formError}</Alert>}
      {paymentStatus === 'Rejected' && (
        <Alert>
          Your payment was not verified: {post?.payment?.rejectReason} Send the correct transaction ID below.
        </Alert>
      )}

      <Card className="space-y-6 p-5 sm:p-7">
        <FormSection title="Post type">
          <div className="grid grid-cols-2 gap-3" role="radiogroup">
            {postTypes.filter((t) => !post || t.value === post.type).map((t) => (
              <label
                key={t.value}
                className={cn(
                  'relative flex cursor-pointer flex-col rounded-xl p-4 ring-1 transition',
                  selectedType === t.value ? 'bg-brand-50/60 ring-2 ring-brand-500' : 'ring-slate-200 hover:ring-slate-300',
                )}
              >
                <input type="radio" value={t.value} {...register('type')} className="sr-only" />
                <span className="font-semibold text-slate-900">{t.label}</span>
                <span className="text-xs text-slate-500">{t.description}</span>
                <span
                  className={cn(
                    'absolute top-4 right-4 size-4 rounded-full ring-1',
                    selectedType === t.value ? 'bg-brand-600 ring-4 ring-brand-200' : 'bg-white ring-slate-300',
                  )}
                  aria-hidden
                />
              </label>
            ))}
          </div>
          <FieldError message={errors.type?.message} />

          {selectedType === 'Type1' && (
            <div className="animate-slide-up rounded-xl bg-slate-50 p-4 ring-1 ring-slate-200">
              <p className="mb-2.5 text-sm font-semibold text-slate-800">Choose an option</p>
              <div className="grid grid-cols-2 gap-3" role="radiogroup" aria-label="Type 1 option">
                {postOptions.map((o) => (
                  <label
                    key={o.value}
                    aria-disabled={o.disabled}
                    className={cn(
                      'flex items-center gap-3 rounded-xl bg-white p-3.5 ring-1 transition',
                      o.disabled
                        ? 'cursor-not-allowed bg-slate-50 opacity-60 ring-slate-200'
                        : selectedOption === o.value
                          ? 'cursor-pointer ring-2 ring-brand-500'
                          : 'cursor-pointer ring-slate-200 hover:ring-slate-300',
                    )}
                  >
                    <input type="radio" value={o.value} disabled={o.disabled} {...register('option')} className="size-4 shrink-0 accent-brand-600" />
                    <span className="min-w-0">
                      <span className="flex items-center gap-2 font-semibold text-slate-900">
                        {o.label}
                        {o.disabled && <span className="rounded-full bg-slate-200 px-2 py-0.5 text-[11px] font-semibold text-slate-600">Coming soon</span>}
                      </span>
                      <span className="block text-xs text-slate-500">{o.description}</span>
                    </span>
                  </label>
                ))}
              </div>
              <FieldError message={errors.option?.message} />
            </div>
          )}
        </FormSection>

        <FormSection title={isType2 ? undefined : 'Details'}>
          {isType2 ? (
            <Field label="Product name" htmlFor="title" error={errors.title?.message}>
              <Input id="title" maxLength={120} placeholder="e.g. Handmade wool sweater" {...register('title')} aria-invalid={!!errors.title} />
            </Field>
          ) : (
            <Field label="How Would You Like to Create It?" htmlFor="title" error={errors.title ? 'Choose a promotional activity' : undefined}>
              <input type="hidden" {...register('title')} />
              <ActivityPicker value={watch('title') ?? ''} onChange={(title) => setValue('title', title, { shouldValidate: true })} invalid={!!errors.title} />
            </Field>
          )}
          <Field
            label={isType2 ? 'Description of your products' : 'Specific requirement'}
            htmlFor="requirement"
            error={errors.requirement?.message}
            hint={isType2 ? undefined : 'Describe the work, timing, skills and anything else people should know.'}
          >
            <Textarea id="requirement" rows={6} maxLength={4000} {...register('requirement')} aria-invalid={!!errors.requirement} />
          </Field>
        </FormSection>

        <FormSection
          title={isType2 ? 'Photo of your products' : 'Relevant image'}
          description={`Optional. Add up to ${maxPhotos} photos. JPG, PNG, WEBP or GIF up to 5 MB each.`}
        >
          <input
            ref={fileInput}
            type="file"
            accept={ACCEPTED_TYPES.join(',')}
            multiple={maxPhotos > 1}
            className="sr-only"
            tabIndex={-1}
            onChange={(e) => {
              void pickFiles(Array.from(e.target.files ?? []))
              e.target.value = ''
            }}
          />
          <div className="grid grid-cols-2 gap-3 sm:grid-cols-3">
            {photos.map((p) => (
              <PhotoThumb key={p.key} photo={p} onRemove={() => removePhoto(p.key)} />
            ))}
            {(photos.length < maxPhotos || (maxPhotos === 1 && photos.length === 1)) && (
              <button
                type="button"
                onClick={() => fileInput.current?.click()}
                onDragOver={(e) => {
                  e.preventDefault()
                  setDragging(true)
                }}
                onDragLeave={() => setDragging(false)}
                onDrop={(e) => {
                  e.preventDefault()
                  setDragging(false)
                  void pickFiles(Array.from(e.dataTransfer.files ?? []))
                }}
                className={cn(
                  'flex min-h-32 flex-col items-center justify-center gap-2 rounded-xl border-2 border-dashed px-4 py-6 text-center transition',
                  photos.length === 0 && 'col-span-2 sm:col-span-3',
                  dragging ? 'border-brand-400 bg-brand-50' : 'border-slate-300 hover:border-brand-300 hover:bg-slate-50',
                )}
              >
                <ImagePlus className="size-7 text-brand-500" />
                <span className="text-sm font-semibold text-slate-700">
                  {maxPhotos === 1 ? (photos.length ? 'Replace image' : 'Click to browse or drag an image here') : photos.length ? 'Add more photos' : 'Click to browse or drag photos here'}
                </span>
              </button>
            )}
          </div>
          <FieldError message={fileError ?? undefined} />
        </FormSection>

        <FormSection title="Video" description={`Optional. One video up to ${MAX_VIDEO_SECONDS} seconds (MP4, WEBM or MOV, up to 50 MB).`}>
          <input
            ref={videoInput}
            type="file"
            accept={VIDEO_TYPES.join(',')}
            className="sr-only"
            tabIndex={-1}
            onChange={(e) => {
              void pickVideo(e.target.files?.[0])
              e.target.value = ''
            }}
          />
          {video ? (
            <div className="relative overflow-hidden rounded-xl bg-black ring-1 ring-slate-200">
              <video src={videoPreview ?? video.url} controls playsInline className="mx-auto max-h-72 w-full" />
              <div className="absolute top-3 right-3 flex gap-2">
                <Button size="sm" variant="secondary" onClick={() => videoInput.current?.click()}>
                  Change
                </Button>
                <Button size="icon" variant="secondary" onClick={() => setVideo(null)} aria-label="Remove video" className="size-8">
                  <X className="size-4" />
                </Button>
              </div>
            </div>
          ) : (
            <button
              type="button"
              onClick={() => videoInput.current?.click()}
              className="flex w-full flex-col items-center gap-2 rounded-xl border-2 border-dashed border-slate-300 px-6 py-6 text-center transition hover:border-brand-300 hover:bg-slate-50"
            >
              <Video className="size-7 text-brand-500" />
              <span className="text-sm font-semibold text-slate-700">Click to add a video (max {MAX_VIDEO_SECONDS} seconds)</span>
            </button>
          )}
          <FieldError message={videoError ?? undefined} />
        </FormSection>

        <FormSection title={isType2 ? 'Payment and contact' : 'What Type of Influencer Are You Looking For?'}>
          {!isType2 && (
          <div>
            <p className="mb-2 text-sm font-medium text-slate-700">Gender</p>
            <div className="grid grid-cols-3 gap-2" role="radiogroup" aria-label="Gender">
              {genderOptions.map((g) => (
                <label
                  key={g.value}
                  className={cn(
                    'flex cursor-pointer items-center justify-center rounded-xl px-3 py-2.5 text-sm font-semibold ring-1 transition',
                    selectedGender === g.value ? 'bg-brand-50/60 text-brand-700 ring-2 ring-brand-500' : 'text-slate-700 ring-slate-200 hover:ring-slate-300',
                  )}
                >
                  <input type="radio" value={g.value} {...register('gender')} className="sr-only" />
                  {g.label}
                </label>
              ))}
            </div>
            <FieldError message={errors.gender?.message} />
          </div>
          )}
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            {!isType2 && (
              <Field label="The maximum number of creators who will be paid" htmlFor="minimumNumber" error={errors.minimumNumber?.message}>
                <Input id="minimumNumber" type="number" inputMode="numeric" min={1} readOnly={amountsLocked} {...register('minimumNumber', { valueAsNumber: true })} aria-invalid={!!errors.minimumNumber} />
              </Field>
            )}
            <Field label={isType2 ? 'Price (Rs.)' : 'Maximum payment per creator (Rs.)'} htmlFor="maximumPayment" error={errors.maximumPayment?.message}>
              <Input id="maximumPayment" type="number" inputMode="decimal" min={0} step="1" readOnly={amountsLocked} {...register('maximumPayment', { valueAsNumber: true })} aria-invalid={!!errors.maximumPayment} />
            </Field>
          </div>
          {amountsLocked && (
            <p className="rounded-lg bg-slate-50 px-3 py-2 text-xs text-slate-600 ring-1 ring-slate-200">
              You paid {formatMoney(post!.payment!.total)} for this post, so the number of creators and the pay can't be changed.
            </p>
          )}
          {isType2 ? (
            <>
              <Field label="Contact number" htmlFor="contactNumber" error={errors.contactNumber?.message} hint="Phone number people can call about this post.">
                <Input id="contactNumber" type="tel" inputMode="tel" autoComplete="tel" maxLength={20} placeholder="e.g. 98XXXXXXXX" {...register('contactNumber')} aria-invalid={!!errors.contactNumber} />
              </Field>
              <Field label="Delivery charge (Rs.)" htmlFor="witnessContactNumber" error={errors.witnessContactNumber?.message} hint="Numbers only.">
                <Input
                  id="witnessContactNumber"
                  type="text"
                  inputMode="numeric"
                  pattern="[0-9]*"
                  maxLength={20}
                  placeholder="e.g. 9812345678"
                  // Drop anything that isn't a digit as the user types or pastes (runs before the form reads the value).
                  onInput={(e) => {
                    e.currentTarget.value = e.currentTarget.value.replace(/[^0-9]/g, '')
                  }}
                  {...register('witnessContactNumber')}
                  aria-invalid={!!errors.witnessContactNumber}
                />
              </Field>
            </>
          ) : (
            <>
              <Field label="Minimum Required Followers or Subscribers" htmlFor="contactNumber" error={errors.contactNumber?.message}>
                <Input
                  id="contactNumber"
                  type="text"
                  inputMode="numeric"
                  maxLength={12}
                  placeholder="e.g. 5000"
                  onInput={(e) => {
                    e.currentTarget.value = e.currentTarget.value.replace(/[^0-9]/g, '')
                  }}
                  {...register('contactNumber')}
                  aria-invalid={!!errors.contactNumber}
                />
              </Field>
              <Field label="Prefer media" htmlFor="witnessContactNumber" error={errors.witnessContactNumber?.message} hint="Optional. You can choose more than one.">
                <input type="hidden" {...register('witnessContactNumber')} />
                <MediaPicker value={watch('witnessContactNumber') ?? ''} onChange={(value) => setValue('witnessContactNumber', value, { shouldValidate: true })} />
              </Field>
              <Field label="Tag To" htmlFor="socialMediaIds" error={errors.socialMediaIds?.message} hint="Mention your social media IDs or page links.">
                <Textarea id="socialMediaIds" rows={3} maxLength={500} placeholder="e.g. Facebook: @yourpage, TikTok: @yourid" {...register('socialMediaIds')} aria-invalid={!!errors.socialMediaIds} />
              </Field>
            </>
          )}
        </FormSection>

        <FormSection
          title={isType2 ? 'In Which Location Would You Like to Sell This Product?' : 'In Which Location Would You Like Creators to Promote Your Advertisement?'}
        >
          <Checkbox label="From anywhere in Nepal" {...register('isFromAnywhere')} />
          <div className={cn('transition-opacity', isFromAnywhere && 'pointer-events-none opacity-50')}>
            <LocationFields
              province={register('province')}
              district={register('district')}
              localLevel={register('localLevel')}
              selectedProvince={watch('province')}
              selectedDistrict={watch('district')}
              onProvinceChanged={clearDistrict}
              onDistrictChanged={clearLocalLevel}
              localLevelOptional
              districtOptional
              disabled={isFromAnywhere}
              errors={isFromAnywhere ? undefined : { province: errors.province?.message, district: errors.district?.message, localLevel: errors.localLevel?.message }}
            />
          </div>
        </FormSection>
      </Card>

      {needsPayment && (
        <PaymentSection
          isProduct={isType2}
          info={paymentInfo.data}
          loading={paymentInfo.isLoading}
          error={paymentInfo.error}
          creators={creators}
          pay={pay}
          register={register('transactionId')}
          fieldError={errors.transactionId?.message}
        />
      )}

      <div className="flex flex-wrap items-center justify-end gap-3">
        {needsPayment && !paymentReady && <p className="mr-auto text-xs text-slate-500">Pay and enter the transaction ID to enable publishing.</p>}
        <Button variant="secondary" onClick={() => window.history.back()}>
          Cancel
        </Button>
        <Button type="submit" loading={isSubmitting} disabled={!paymentReady} className="min-w-32">
          {!post ? 'Publish post' : needsPayment ? 'Send payment again' : 'Save changes'}
        </Button>
      </div>
    </form>
  )
}

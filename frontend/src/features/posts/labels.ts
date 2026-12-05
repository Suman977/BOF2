import type { Post, PostOption, PostType, ReactionType } from '@/lib/types'

/**
 * Post types: the name and description people see, and what each type allows.
 * Rename here once the client decides the names. `payments` must match PostTypeRules.UsesPayments on the server.
 */
export const postTypes: { value: PostType; label: string; description: string; payments: boolean }[] = [
  // Apply → hire → chat → claim payment → paid.
  { value: 'Type1', label: 'Post Your Advertisement', description: 'First post category', payments: true },
  // Apply → hire → chat. No claim or payment in the app.
  { value: 'Type2', label: 'Sell Your Products', description: 'Second post category', payments: false },
]

/** Individuals see the posts from the other side: advertisements they can take on, and products they can buy. */
const individualTypeLabels: Record<PostType, string> = { Type1: 'Available Advertisement', Type2: 'Buy Products' }

export const postTypeLabel = (type: PostType, forIndividual = false) =>
  forIndividual ? individualTypeLabels[type] : (postTypes.find((t) => t.value === type)?.label ?? type)

/** Whether hired people claim payment and the company pays in the app for this type of post. */
export const postTypeHasPayments = (type: PostType) => postTypes.find((t) => t.value === type)?.payments ?? true

/** The A / B choice on Type 1 posts. Rename here once their business meaning is final. */
export const postOptions: { value: PostOption; label: string; description: string; disabled?: boolean }[] = [
  { value: 'A', label: 'Option A', description: 'First Type 1 option' },
  // Option B is hidden for now. Add `{ value: 'B', label: 'Option B', description: '...' }` back to show it.
]

/** Pre-selected on new Type 1 posts: the first option people can pick. */
export const defaultPostOption = postOptions.find((o) => !o.disabled)?.value

export const postOptionLabel = (option: PostOption) => postOptions.find((o) => o.value === option)?.label ?? option

/** What a company asks creators to do (pick one). The full `label` is saved as the post title (max 120 chars). */
export const promotionalActivities: { value: string; label: string; short: string }[] = [
  { value: '1', label: 'Visit Our Business Location & Create a Promotional Video', short: 'Location Video' },
  { value: '2', label: 'Create a Promotional Video Using Provided Photos and Videos', short: 'Promo Video' },
  { value: '3', label: 'Add Our Promotional Banner or Footer Image to Your Video Content', short: 'Banner Ad' },
  { value: '4', label: 'Create an Informative Video Explaining Our Business and Services', short: 'Info Video' },
  { value: '5', label: 'Engage With Our Social Media Content (Like, Subscribe, and Comment using the provided links)', short: 'Social Engagement' },
  { value: '6', label: 'Promote Our Platform (Download Our App or Visit Our Website)', short: 'Platform Promotion' },
]

/** The title to show: older advertisement posts saved short names, so expand those to the full wording. */
export function displayTitle(post: Pick<Post, 'type' | 'title'>) {
  if (post.type !== 'Type1') return post.title
  const parts = post.title.split(',').map((p) => p.trim())
  const matched = promotionalActivities.filter((a) => parts.includes(a.short))
  return matched.length === parts.length ? matched.map((a) => a.label).join('; ') : post.title
}

export const reactions: { type: ReactionType; emoji: string; label: string }[] = [
  { type: 'Like', emoji: '👍', label: 'Like' },
  { type: 'Love', emoji: '❤️', label: 'Love' },
  { type: 'Haha', emoji: '😂', label: 'Haha' },
  { type: 'Wow', emoji: '😮', label: 'Wow' },
  { type: 'Sad', emoji: '😢', label: 'Sad' },
]

export const reactionMeta = (type: ReactionType) => reactions.find((r) => r.type === type)!

export function genderLabel(post: Pick<Post, 'acceptsMale' | 'acceptsFemale'>) {
  if (post.acceptsMale && post.acceptsFemale) return 'Both (Male & Female)'
  return post.acceptsMale ? 'Male only' : 'Female only'
}

export function locationLabel(post: Pick<Post, 'isFromAnywhere' | 'province' | 'district' | 'localLevel'>) {
  if (post.isFromAnywhere) return 'Anywhere in Nepal'
  return [post.localLevel, post.district, post.province].filter(Boolean).join(', ')
}

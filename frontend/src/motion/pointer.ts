import type { PointerEvent } from 'react'

/** Only a mouse moves without pressing. Some people get dizzy from motion and switched it off on their device. */
export const mayMove = (event: { pointerType: string }) =>
  event.pointerType === 'mouse' && !window.matchMedia('(prefers-reduced-motion: reduce)').matches

/** Where the mouse is inside the element, from -1 to 1. The styles turn it into a tilt or a shift. */
export function followPointer(event: PointerEvent<HTMLElement>) {
  if (!mayMove(event)) return
  const element = event.currentTarget
  const box = element.getBoundingClientRect()
  element.style.setProperty('--x', String(((event.clientX - box.left) / box.width) * 2 - 1))
  element.style.setProperty('--y', String(((event.clientY - box.top) / box.height) * 2 - 1))
}

export function releasePointer({ currentTarget }: PointerEvent<HTMLElement>) {
  currentTarget.style.removeProperty('--x')
  currentTarget.style.removeProperty('--y')
}

import { useLayoutEffect, useRef } from 'react'

/** The green field behind the chosen menu item. It slides to the next item. */
export function MenuHighlight({ selected, tone }: { selected: string; tone: string }) {
  const field = useRef<HTMLSpanElement>(null)

  useLayoutEffect(() => {
    const element = field.current
    const item = element?.parentElement?.querySelector<HTMLElement>('.ant-menu-item-selected')
    if (!element) return
    element.style.opacity = item ? '1' : '0'
    if (!item) return
    element.style.height = `${item.offsetHeight}px`
    element.style.transform = `translateY(${item.offsetTop}px)`
  }, [selected])

  return <span ref={field} className={`menu-highlight ${tone}`} aria-hidden="true" />
}

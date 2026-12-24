import type { ConfigProviderProps } from 'antd'

const DURATION = 600

/** A light wave from the point of the click. Replaces the wave of Ant Design. */
export const wave: ConfigProviderProps['wave'] = {
  showEffect: (element, { event, component }) => {
    if (component !== 'Button') return
    const box = element.getBoundingClientRect()
    const ripple = document.createElement('span')
    ripple.className = 'ripple'
    // A click with the keyboard has no place, so it starts in the middle.
    const fromKeyboard = event.detail === 0
    ripple.style.left = `${fromKeyboard ? box.width / 2 : event.clientX - box.left}px`
    ripple.style.top = `${fromKeyboard ? box.height / 2 : event.clientY - box.top}px`
    ripple.style.width = `${Math.max(box.width, box.height) * 2}px`
    element.append(ripple)
    setTimeout(() => ripple.remove(), DURATION)
  },
}

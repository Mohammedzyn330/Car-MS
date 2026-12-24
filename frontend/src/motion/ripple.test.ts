import type { ConfigProviderProps } from 'antd'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { wave } from './ripple'

type Info = Parameters<NonNullable<NonNullable<ConfigProviderProps['wave']>['showEffect']>>[1]

const click = (component: Info['component']) => {
  const button = document.createElement('button')
  wave?.showEffect?.(button, { component, event: new MouseEvent('click', { detail: 1 }) } as Info)
  return button
}

beforeEach(() => void vi.useFakeTimers())
afterEach(() => void vi.useRealTimers())

it('shows a wave on a button and cleans it up', () => {
  const button = click('Button')
  expect(button.querySelectorAll('.ripple')).toHaveLength(1)
  vi.runAllTimers()
  expect(button.childElementCount).toBe(0)
})

it('leaves switches and checkboxes alone', () => {
  expect(click('Switch').childElementCount).toBe(0)
})

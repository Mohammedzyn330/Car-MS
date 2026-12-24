import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterEach, vi } from 'vitest'

configure({ asyncUtilTimeout: 4000 }) // The first page of a test file is slow on a busy computer.

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

// jsdom does not know which motion the user wants.
window.matchMedia ??= (query) => Object.assign(new EventTarget(), { matches: false, media: query, onchange: null, addListener() {}, removeListener() {} })

// jsdom has no layout, so it lacks this browser feature that Ant Design's tables need.
globalThis.ResizeObserver ??= class {
  observe() {}
  unobserve() {}
  disconnect() {}
}

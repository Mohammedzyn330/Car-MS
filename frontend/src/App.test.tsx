import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import i18n from './i18n'

function stubApi(...answers: (Response | Error)[]) {
  const fetchMock = vi.fn<typeof fetch>()
  for (const answer of answers) {
    if (answer instanceof Error) fetchMock.mockRejectedValueOnce(answer)
    else fetchMock.mockResolvedValueOnce(answer)
  }
  vi.stubGlobal('fetch', fetchMock)
}

const healthy = () => Response.json({ status: 'ok' })

describe('App', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en')
  })

  it('shows that the system is working', async () => {
    stubApi(healthy())
    render(<App />)
    expect(screen.getByRole('status')).toHaveTextContent('Checking the system')
    expect(await screen.findByText('The system is working')).toBeInTheDocument()
  })

  it('switches to Arabic, right to left', async () => {
    stubApi(healthy())
    render(<App />)
    await screen.findByText('The system is working')
    await userEvent.click(screen.getByText('العربية'))
    expect(await screen.findByText('النظام يعمل')).toBeInTheDocument()
    expect(document.documentElement).toHaveAttribute('dir', 'rtl')
    expect(document.documentElement).toHaveAttribute('lang', 'ar')
  })

  it('says what to do and shows the reference after a server error', async () => {
    stubApi(Response.json({ code: 'unexpected_error', title: 'server text', traceId: 'abc123' }, { status: 500 }))
    render(<App />)
    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Press “Check again”')
    expect(alert).toHaveTextContent('abc123')
    expect(alert).not.toHaveTextContent('server text')
  })

  it('recovers with "Check again" when the server was unreachable', async () => {
    stubApi(new TypeError('Failed to fetch'), healthy())
    render(<App />)
    expect(await screen.findByText('Cannot reach the system')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: /check again/i }))
    expect(await screen.findByText('The system is working')).toBeInTheDocument()
  })

  it('treats an answer that is not JSON as unreachable', async () => {
    stubApi(new Response('<html>proxy error</html>', { status: 502 }))
    render(<App />)
    expect(await screen.findByText('Cannot reach the system')).toBeInTheDocument()
  })
})

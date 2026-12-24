import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'

/** Waits until the button is there and can be clicked. A table blocks clicks while its loading picture fades out. */
export async function clickButton(name: string | RegExp): Promise<void> {
  await waitFor(() => userEvent.click(screen.getByRole('button', { name })), { timeout: 5000 })
}

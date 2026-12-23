import dayjs from 'dayjs'

export const DATE_FORMAT = 'DD/MM/YYYY'

export function formatDate(day: string): string {
  return dayjs(day).format(DATE_FORMAT)
}

/** Today where the company is, also for someone who is travelling. The server checks dates the same way. */
export function companyToday(): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Riyadh' }).format(new Date())
}

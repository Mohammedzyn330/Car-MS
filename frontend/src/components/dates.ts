import dayjs from 'dayjs'

export const DATE_FORMAT = 'DD/MM/YYYY'

export function formatDate(day: string): string {
  return dayjs(day).format(DATE_FORMAT)
}

/** A moment, in the time of the company, for example 25/12/2026, 14:05. */
export function formatMoment(moment: string): string {
  return new Intl.DateTimeFormat('en-GB', {
    timeZone: 'Asia/Riyadh', day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit',
  }).format(new Date(moment))
}

/** Today where the company is, also for someone who is travelling. The server checks dates the same way. */
export function companyToday(): string {
  return companyDay(new Date())
}

/** The day at this moment where the company is. */
export function companyDay(moment: Date): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Riyadh' }).format(moment)
}

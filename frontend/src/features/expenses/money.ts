/** The system works in SAR only. */
export function formatMoney(amount: number): string {
  return `SAR ${amount.toLocaleString('en', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`
}

import type { Setting } from '../../services/settings'

/** The dots in the keys have a meaning in the text files, so each setting has a short name there. */
export const settingTexts = {
  'Vat.Rate': 'vatRate',
  'Advance.MaxAmount': 'advanceMax',
  'Advance.SettlementDays': 'advanceDays',
  'Advance.RestrictWhenOverdue': 'advanceOverdue',
  'Approval.SeparatePayerFromApprover': 'separatePayer',
  'Files.MaxSizeMb': 'filesMaxSize',
} as const satisfies Record<Setting['key'], string>

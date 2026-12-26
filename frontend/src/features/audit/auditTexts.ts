import type { TFunction } from 'i18next'
import { formatDate, formatMoment } from '../../components/dates'
import { languages } from '../../i18n'
import type en from '../../i18n/en.json'
import type { AuditEntry } from '../../services/audit'
import type { PermissionName } from '../access/permissions'
import { settingTexts } from '../settings/settingTexts'

// The server sends names from its own code. A backend test checks that each of them has a text in both languages.
type Texts = typeof en
type RecordName = keyof Texts['audit']['record']
type FieldName = keyof Texts['audit']['fields']

export function recordLabel(t: TFunction, type: string): string {
  return t(`audit.record.${type as RecordName}`)
}

export function fieldLabel(t: TFunction, field: string): string {
  return t(`audit.fields.${field as FieldName}`)
}

export function entryName(t: TFunction, { entityType, entityName }: AuditEntry): string {
  if (entityType === 'SystemSetting' && entityName !== null && entityName in settingTexts) {
    return t(`settings.${settingTexts[entityName as keyof typeof settingTexts]}.title`)
  }
  return entityName ?? '—'
}

export function whoLabel(t: TFunction, { user, action }: AuditEntry): string {
  return user ?? t(action === 'SignInFailed' ? 'audit.nobody' : 'audit.system')
}

/** The value in words the user knows. */
export function valueLabel(t: TFunction, type: string, field: string, value: string | undefined): string {
  if (value === undefined) return '—'
  if (value === '***') return t('audit.hidden')
  if (value === 'true' || value === 'false') return t(value === 'true' ? 'assignmentTypes.yes' : 'assignmentTypes.no')
  if (/^\d{4}-\d\d-\d\d$/.test(value)) return formatDate(value)
  if (/^\d{4}-\d\d-\d\dT[\d:]+Z$/.test(value)) return formatMoment(value)
  switch (field) {
    case 'PermissionsAdded':
    case 'PermissionsRemoved':
      return value.split(', ')
        .map((key) => t(`permission.${key.replaceAll('.', '_') as PermissionName}`)).join(t('list.comma'))
    case 'Reason':
      return t(`audit.reason.${value as keyof Texts['audit']['reason']}`)
    case 'PreferredLanguage':
      return languages.find((language) => language.value === value)?.label ?? value
    case 'ApproverType':
      return t(`approverType.${value as keyof Texts['approverType']}`)
    case 'ScopeRule':
      return t(`approverScope.${value as keyof Texts['approverScope']}`)
    case 'Action':
      return t(`approvalAction.${value as keyof Texts['approvalAction']}`)
    case 'FineLiability':
      return t(`fineLiability.${value as keyof Texts['fineLiability']}`)
    case 'RequestStatus':
    case 'FromStatus':
    case 'ToStatus':
      return t(`requestStatus.${value as keyof Texts['requestStatus']}`)
    case 'RequestType':
      return t(`requestType.${value as keyof Texts['requestType']}`)
    case 'Kind':
      return t(`attachmentKind.${value as keyof Texts['attachmentKind']}`)
    case 'ScanStatus':
      return t(`fileScan.${value as keyof Texts['fileScan']}`)
    case 'Confirmation':
      return t(`accessConfirmation.${value as keyof Texts['accessConfirmation']}`)
    case 'ScopeType':
      return t(`scope.${value as keyof Texts['scope']}`)
    case 'EmploymentStatus':
      return t(`employmentStatus.${value as keyof Texts['employmentStatus']}`)
    case 'Ownership':
      return t(`ownership.${value as keyof Texts['ownership']}`)
    case 'Status':
      return t(`vehicleStatus.${value as keyof Texts['vehicleStatus']}`)
    case 'Type':
      return type === 'Vendor'
        ? t(`vendorType.${value as keyof Texts['vendorType']}`)
        : t(`documentType.${value as keyof Texts['documentType']}`)
    default:
      return value
  }
}

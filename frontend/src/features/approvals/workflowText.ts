import type { TFunction } from 'i18next'
import type { WorkflowChoices, WorkflowRule, WorkflowStep } from '../../services/workflows'
import { formatMoney } from '../expenses/money'

const nameOf = (list: { id: number; name: string }[], id: number | null) =>
  list.find((item) => item.id === id)?.name ?? '—'

/** Who approves this step, in words. */
export function approverText(t: TFunction, step: WorkflowStep, choices: WorkflowChoices): string {
  if (step.approverType === 'Role') {
    const role = nameOf(choices.roles, step.roleId)
    return step.scopeRule === 'Any' ? role : `${role} (${t(`approverScope.${step.scopeRule}`)})`
  }
  if (step.approverType === 'SpecificUser') return nameOf(choices.users, step.userId)
  return t(`approverType.${step.approverType}`)
}

/** Which requests a rule is for, in words. */
export function ruleText(t: TFunction, rule: WorkflowRule, choices: WorkflowChoices, language: string): string {
  const category = choices.categories.find((item) => item.id === rule.categoryId)
  const parts = [
    rule.requestType && t(`requestType.${rule.requestType}`),
    rule.minAmount !== null && t('workflows.above', { amount: formatMoney(rule.minAmount) }),
    rule.maxAmount !== null && t('workflows.upTo', { amount: formatMoney(rule.maxAmount) }),
    rule.branchId !== null && nameOf(choices.branches, rule.branchId),
    rule.departmentId !== null && nameOf(choices.departments, rule.departmentId),
    category && (language === 'ar' ? category.nameAr : category.nameEn),
  ].filter(Boolean)
  return parts.length ? parts.join(t('list.comma')) : t('workflows.allRequests')
}

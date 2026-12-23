/**
 * All permissions, in the order an admin thinks about them. The names have "_" where the server has ".",
 * because a "." has its own meaning in the translation files.
 */
export const permissionGroups = {
  Admin: [
    'admin_users_manage',
    'admin_roles_manage',
    'admin_masters_manage',
    'admin_categories_manage',
    'admin_workflows_manage',
    'admin_settings_manage',
    'audit_view',
  ],
  Vehicles: [
    'vehicle_view',
    'vehicle_manage',
    'vehicle_assign',
    'vehicle_documents_manage',
    'maintenance_view',
    'maintenance_manage',
  ],
  Requests: [
    'expense_create',
    'expense_view_own',
    'expense_cancel_own',
    'payment_confirm_own',
  ],
  Approval: [
    'expense_view_scope',
    'expense_approve',
    'expense_approve_exception_invoice',
  ],
  Finance: [
    'finance_queue_view',
    'finance_verify',
    'finance_payment_prepare',
    'finance_payment_record',
    'finance_payment_adjust',
    'finance_advance_reconcile',
    'finance_fine_decide',
    'vendor_bank_manage',
  ],
  Reports: [
    'dashboard_management',
    'report_view',
    'report_export',
  ],
} as const

export type PermissionGroup = keyof typeof permissionGroups
export type PermissionName = (typeof permissionGroups)[PermissionGroup][number]

export const groupNames = Object.keys(permissionGroups) as PermissionGroup[]

export function toKey(name: PermissionName): string {
  return name.replaceAll('_', '.')
}

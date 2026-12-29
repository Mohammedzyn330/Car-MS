import {
  ApartmentOutlined, AppstoreOutlined, AuditOutlined, BankOutlined, CarOutlined, CheckSquareOutlined, ClusterOutlined, HistoryOutlined, SafetyCertificateOutlined, SettingOutlined, ShopOutlined,
  TagsOutlined, TeamOutlined, UnorderedListOutlined, UserOutlined, UserSwitchOutlined, WalletOutlined,
} from '@ant-design/icons'
import type { ReactNode } from 'react'
import { ToApprovePage } from '../features/approvals/ToApprovePage'
import { WorkflowsPage } from '../features/approvals/WorkflowsPage'
import { RolesPage } from '../features/access/RolesPage'
import { MyRequestsPage } from '../features/expenses/MyRequestsPage'
import { UsersPage } from '../features/access/UsersPage'
import { BranchesPage } from '../features/organization/BranchesPage'
import { DepartmentsPage } from '../features/organization/DepartmentsPage'
import { EmployeesPage } from '../features/organization/EmployeesPage'
import { VendorsPage } from '../features/organization/VendorsPage'
import { AuditPage } from '../features/audit/AuditPage'
import { CategoriesPage } from '../features/settings/CategoriesPage'
import { SettingsPage } from '../features/settings/SettingsPage'
import { AssignmentTypesPage, CompaniesPage, VehicleTypesPage } from '../features/vehicles/VehicleTypePages'
import { DriversPage } from '../features/vehicles/DriversPage'
import { VehiclesPage } from '../features/vehicles/VehiclesPage'
import type en from '../i18n/en.json'

/** In the order of the menu. */
export const menuGroups = ['expenses', 'fleet', 'company', 'admin'] as const

export interface PageInfo {
  group: (typeof menuGroups)[number]
  path: string
  label: keyof typeof en.menu
  icon: ReactNode
  /** The user needs one of these to see the page in the menu. */
  permissions: string[]
  element: ReactNode
}

const masters = ['admin.masters.manage']

export const pages: PageInfo[] = [
  {
    group: 'expenses', path: '/to-approve', label: 'toApprove', icon: <CheckSquareOutlined />,
    permissions: ['expense.approve'], element: <ToApprovePage />,
  },
  {
    group: 'expenses', path: '/my-requests', label: 'myRequests', icon: <WalletOutlined />,
    permissions: ['expense.create', 'expense.view.own'], element: <MyRequestsPage />,
  },
  {
    group: 'fleet', path: '/vehicles', label: 'vehicles', icon: <CarOutlined />, element: <VehiclesPage />,
    permissions: ['vehicle.view', 'vehicle.manage', 'vehicle.assign', 'vehicle.documents.manage'],
  },
  {
    group: 'fleet', path: '/vehicle-drivers', label: 'vehicleDrivers', icon: <UserSwitchOutlined />,
    permissions: ['vehicle.assign'], element: <DriversPage />,
  },
  { group: 'company', path: '/employees', label: 'employees', icon: <TeamOutlined />, permissions: masters, element: <EmployeesPage /> },
  { group: 'company', path: '/branches', label: 'branches', icon: <BankOutlined />, permissions: masters, element: <BranchesPage /> },
  { group: 'company', path: '/departments', label: 'departments', icon: <ApartmentOutlined />, permissions: masters, element: <DepartmentsPage /> },
  {
    group: 'company', path: '/vendors', label: 'vendors', icon: <ShopOutlined />,
    permissions: [...masters, 'vendor.bank.manage'], element: <VendorsPage />,
  },
  {
    group: 'fleet', path: '/vehicle-types', label: 'vehicleTypes', icon: <TagsOutlined />,
    permissions: ['vehicle.manage'], element: <VehicleTypesPage />,
  },
  {
    group: 'fleet', path: '/companies', label: 'companies', icon: <ClusterOutlined />,
    permissions: ['vehicle.manage'], element: <CompaniesPage />,
  },
  {
    group: 'fleet', path: '/assignment-types', label: 'assignmentTypes', icon: <UnorderedListOutlined />,
    permissions: ['vehicle.manage'], element: <AssignmentTypesPage />,
  },
  {
    group: 'admin', path: '/categories', label: 'categories', icon: <AppstoreOutlined />,
    permissions: ['admin.categories.manage'], element: <CategoriesPage />,
  },
  { group: 'admin', path: '/users', label: 'users', icon: <UserOutlined />, permissions: ['admin.users.manage'], element: <UsersPage /> },
  {
    group: 'admin', path: '/roles', label: 'roles', icon: <SafetyCertificateOutlined />,
    permissions: ['admin.roles.manage'], element: <RolesPage />,
  },
  {
    group: 'admin', path: '/approval-routes', label: 'approvalRoutes', icon: <AuditOutlined />,
    permissions: ['admin.workflows.manage'], element: <WorkflowsPage />,
  },
  {
    group: 'admin', path: '/settings', label: 'settings', icon: <SettingOutlined />,
    permissions: ['admin.settings.manage'], element: <SettingsPage />,
  },
  {
    group: 'admin', path: '/audit-log', label: 'auditLog', icon: <HistoryOutlined />, permissions: ['audit.view'], element: <AuditPage />,
  },
]

/** Only the groups in which the user has a page. */
export function groupPages(list: PageInfo[]) {
  return menuGroups
    .map((group) => ({ group, pages: list.filter((page) => page.group === group) }))
    .filter(({ pages: found }) => found.length > 0)
}

export function pagesFor(permissions: string[]): PageInfo[] {
  return pages.filter((page) => page.permissions.some((key) => permissions.includes(key)))
}

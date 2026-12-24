import {
  ApartmentOutlined, AppstoreOutlined, BankOutlined, CarOutlined, HistoryOutlined, SafetyCertificateOutlined, SettingOutlined, ShopOutlined,
  TagsOutlined, TeamOutlined, UnorderedListOutlined, UserOutlined,
} from '@ant-design/icons'
import type { ReactNode } from 'react'
import { RolesPage } from '../features/access/RolesPage'
import { UsersPage } from '../features/access/UsersPage'
import { BranchesPage } from '../features/organization/BranchesPage'
import { DepartmentsPage } from '../features/organization/DepartmentsPage'
import { EmployeesPage } from '../features/organization/EmployeesPage'
import { VendorsPage } from '../features/organization/VendorsPage'
import { AuditPage } from '../features/audit/AuditPage'
import { CategoriesPage } from '../features/settings/CategoriesPage'
import { SettingsPage } from '../features/settings/SettingsPage'
import { AssignmentTypesPage, VehicleTypesPage } from '../features/vehicles/VehicleTypePages'
import { VehiclesPage } from '../features/vehicles/VehiclesPage'
import type en from '../i18n/en.json'

export interface PageInfo {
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
    path: '/vehicles', label: 'vehicles', icon: <CarOutlined />, element: <VehiclesPage />,
    permissions: ['vehicle.view', 'vehicle.manage', 'vehicle.assign', 'vehicle.documents.manage'],
  },
  { path: '/employees', label: 'employees', icon: <TeamOutlined />, permissions: masters, element: <EmployeesPage /> },
  { path: '/branches', label: 'branches', icon: <BankOutlined />, permissions: masters, element: <BranchesPage /> },
  { path: '/departments', label: 'departments', icon: <ApartmentOutlined />, permissions: masters, element: <DepartmentsPage /> },
  {
    path: '/vendors', label: 'vendors', icon: <ShopOutlined />,
    permissions: [...masters, 'vendor.bank.manage'], element: <VendorsPage />,
  },
  {
    path: '/vehicle-types', label: 'vehicleTypes', icon: <TagsOutlined />,
    permissions: ['vehicle.manage'], element: <VehicleTypesPage />,
  },
  {
    path: '/assignment-types', label: 'assignmentTypes', icon: <UnorderedListOutlined />,
    permissions: ['vehicle.manage'], element: <AssignmentTypesPage />,
  },
  {
    path: '/categories', label: 'categories', icon: <AppstoreOutlined />,
    permissions: ['admin.categories.manage'], element: <CategoriesPage />,
  },
  { path: '/users', label: 'users', icon: <UserOutlined />, permissions: ['admin.users.manage'], element: <UsersPage /> },
  {
    path: '/roles', label: 'roles', icon: <SafetyCertificateOutlined />,
    permissions: ['admin.roles.manage'], element: <RolesPage />,
  },
  {
    path: '/settings', label: 'settings', icon: <SettingOutlined />,
    permissions: ['admin.settings.manage'], element: <SettingsPage />,
  },
  {
    path: '/audit-log', label: 'auditLog', icon: <HistoryOutlined />, permissions: ['audit.view'], element: <AuditPage />,
  },
]

export function pagesFor(permissions: string[]): PageInfo[] {
  return pages.filter((page) => page.permissions.some((key) => permissions.includes(key)))
}

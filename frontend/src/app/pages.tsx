import { ApartmentOutlined, BankOutlined, SafetyCertificateOutlined, ShopOutlined, TeamOutlined, UserOutlined } from '@ant-design/icons'
import type { ReactNode } from 'react'
import { RolesPage } from '../features/access/RolesPage'
import { UsersPage } from '../features/access/UsersPage'
import { BranchesPage } from '../features/organization/BranchesPage'
import { DepartmentsPage } from '../features/organization/DepartmentsPage'
import { EmployeesPage } from '../features/organization/EmployeesPage'
import { VendorsPage } from '../features/organization/VendorsPage'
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
  { path: '/employees', label: 'employees', icon: <TeamOutlined />, permissions: masters, element: <EmployeesPage /> },
  { path: '/branches', label: 'branches', icon: <BankOutlined />, permissions: masters, element: <BranchesPage /> },
  { path: '/departments', label: 'departments', icon: <ApartmentOutlined />, permissions: masters, element: <DepartmentsPage /> },
  {
    path: '/vendors', label: 'vendors', icon: <ShopOutlined />,
    permissions: [...masters, 'vendor.bank.manage'], element: <VendorsPage />,
  },
  { path: '/users', label: 'users', icon: <UserOutlined />, permissions: ['admin.users.manage'], element: <UsersPage /> },
  {
    path: '/roles', label: 'roles', icon: <SafetyCertificateOutlined />,
    permissions: ['admin.roles.manage'], element: <RolesPage />,
  },
]

export function pagesFor(permissions: string[]): PageInfo[] {
  return pages.filter((page) => page.permissions.some((key) => permissions.includes(key)))
}

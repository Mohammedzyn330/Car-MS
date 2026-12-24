import {
  ApartmentOutlined, BankOutlined, CarOutlined, SafetyCertificateOutlined, ShopOutlined, TagsOutlined, TeamOutlined,
  UnorderedListOutlined, UserOutlined,
} from '@ant-design/icons'
import type { ReactNode } from 'react'
import { RolesPage } from '../features/access/RolesPage'
import { UsersPage } from '../features/access/UsersPage'
import { BranchesPage } from '../features/organization/BranchesPage'
import { DepartmentsPage } from '../features/organization/DepartmentsPage'
import { EmployeesPage } from '../features/organization/EmployeesPage'
import { VendorsPage } from '../features/organization/VendorsPage'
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
  { path: '/users', label: 'users', icon: <UserOutlined />, permissions: ['admin.users.manage'], element: <UsersPage /> },
  {
    path: '/roles', label: 'roles', icon: <SafetyCertificateOutlined />,
    permissions: ['admin.roles.manage'], element: <RolesPage />,
  },
]

export function pagesFor(permissions: string[]): PageInfo[] {
  return pages.filter((page) => page.permissions.some((key) => permissions.includes(key)))
}

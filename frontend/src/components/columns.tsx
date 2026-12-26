import type { TableColumnsType } from 'antd'
import { StatusTag } from './StatusTag'

type Column<T> = TableColumnsType<T>[number]

/** The name with the code below it. This is the column that a phone always shows. */
export function nameColumn<T extends { name: string }>(title: string, code: (record: T) => string): Column<T> {
  return {
    key: 'name',
    title,
    render: (_, record) => (
      <>
        <strong>{record.name}</strong>
        <div className="secondary">
          <bdi>{code(record)}</bdi>
        </div>
      </>
    ),
  }
}

/** Hidden on phones and tablets, where there is no room; the edit form shows it. */
export function textColumn<T>(key: string, title: string, text: (record: T) => string | null | undefined): Column<T> {
  return { key, title, responsive: ['xl'], render: (_, record) => <bdi>{text(record) ?? '—'}</bdi> }
}

export function activeColumn<T extends { isActive: boolean }>(title: string, active: string, inactive: string): Column<T> {
  return {
    key: 'isActive',
    title,
    render: (_, { isActive }) => <StatusTag look={isActive ? 'good' : 'off'} label={isActive ? active : inactive} />,
  }
}

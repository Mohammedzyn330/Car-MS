import { EditOutlined, PlusOutlined, SearchOutlined } from '@ant-design/icons'
import { Button, Card, Empty, Input as TextInput, Switch, Table, Typography, type TableColumnsType } from 'antd'
import { useCallback, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { useDelayed } from '../hooks/useDelayed'
import { useLoad } from '../hooks/useLoad'
import type { Resource, Row } from '../services/resource'
import { ErrorResult } from './ErrorResult'
import { FormDrawer } from './FormDrawer'

const PAGE_SIZE = 20

interface ResourcePageProps<View extends Row, Input extends object> {
  resource: Resource<View, Input>
  title: string
  addLabel: string
  searchHint: string
  columns: TableColumnsType<View>
  canEdit: boolean
  newInput: Partial<Input>
  toInput: (record: View) => Partial<Input>
  /** The form fields. The record is undefined for a new one. */
  fields: (record: View | undefined) => ReactNode
  /** More buttons in a row. Call `reload` when one of them changed the record. */
  rowActions?: (record: View, reload: () => void) => ReactNode
  /** Shown above the list. Call `reload` when it changed a record. */
  intro?: (reload: () => void) => ReactNode
  onSaved?: () => void
}

/** List, search, add and edit one kind of record. */
export function ResourcePage<View extends Row, Input extends object>(props: ResourcePageProps<View, Input>) {
  const { resource, title, addLabel, searchHint, columns, canEdit, newInput, toInput, fields, rowActions, intro, onSaved } = props
  const { t } = useTranslation()
  const [search, setSearch] = useState('')
  const [includeInactive, setIncludeInactive] = useState(false)
  const [page, setPage] = useState(1)
  const [editing, setEditing] = useState<View | 'new'>()
  const delayedSearch = useDelayed(search.trim())
  const { data, error, loading, reload } = useLoad(
    useCallback(
      () => resource.list({ search: delayedSearch, includeInactive, page, pageSize: PAGE_SIZE }),
      [resource, delayedSearch, includeInactive, page],
    ),
  )

  const record = editing === 'new' ? undefined : editing
  const actions: TableColumnsType<View> =
    canEdit || rowActions
      ? [
          {
            key: 'actions',
            align: 'end',
            render: (_, row) => (
              <div className="row-actions">
                {rowActions?.(row, reload)}
                {canEdit && (
                  <Button icon={<EditOutlined />} onClick={() => setEditing(row)}>
                    {t('list.edit')}
                  </Button>
                )}
              </div>
            ),
          },
        ]
      : []

  return (
    <Card className="list-card">
      <div className="list-head">
        <Typography.Title level={1} className="list-title">
          {title}
        </Typography.Title>
        {canEdit && (
          <Button type="primary" size="large" icon={<PlusOutlined />} onClick={() => setEditing('new')}>
            {addLabel}
          </Button>
        )}
      </div>
      {intro?.(reload)}
      <div className="list-filters">
        <TextInput
          size="large"
          allowClear
          prefix={<SearchOutlined />}
          aria-label={t('list.search')}
          placeholder={searchHint}
          maxLength={100}
          value={search}
          onChange={(event) => {
            setSearch(event.target.value)
            setPage(1)
          }}
        />
        <label className="list-switch">
          <Switch
            checked={includeInactive}
            onChange={(next) => {
              setIncludeInactive(next)
              setPage(1)
            }}
          />
          {t('list.showInactive')}
        </label>
      </div>

      {error ? (
        <ErrorResult error={error} onRetry={reload} />
      ) : (
        <Table<View>
          rowKey="id"
          scroll={{ x: true }}
          columns={[...columns, ...actions]}
          dataSource={data?.items}
          loading={loading}
          locale={{ emptyText: <Empty description={t(loading ? 'app.loading' : 'list.empty')} /> }}
          pagination={{
            current: page,
            pageSize: PAGE_SIZE,
            total: data?.total,
            onChange: setPage,
            showSizeChanger: false,
            hideOnSinglePage: true,
          }}
        />
      )}

      {editing && (
        <FormDrawer<Input>
          title={record ? t('list.edit') : addLabel}
          initial={record ? toInput(record) : newInput}
          onSave={(input) => (record ? resource.update(record, input) : resource.create(input))}
          onClose={(saved) => {
            setEditing(undefined)
            if (!saved) return
            reload()
            onSaved?.()
          }}
        >
          {fields(record)}
        </FormDrawer>
      )}
    </Card>
  )
}

import { EyeOutlined, SearchOutlined } from '@ant-design/icons'
import { Button, Card, Drawer, Empty, Input, Select, Table, Typography } from 'antd'
import { useCallback, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { DateInput } from '../../components/DateField'
import { formatMoment } from '../../components/dates'
import { ErrorResult } from '../../components/ErrorResult'
import { StatusTag } from '../../components/StatusTag'
import { useDelayed } from '../../hooks/useDelayed'
import { useLoad } from '../../hooks/useLoad'
import en from '../../i18n/en.json'
import { auditActions, loadAuditLog, type AuditEntry, type AuditQuery } from '../../services/audit'
import { entryName, fieldLabel, recordLabel, valueLabel, whoLabel } from './auditTexts'

const PAGE_SIZE = 20

const looks = {
  Added: 'good', Changed: 'info', Removed: 'bad', SignedIn: 'good', SignInFailed: 'bad', SignedOut: 'off', Opened: 'info',
} as const

/** Who did what, and when. Only for reading. */
export function AuditPage() {
  const { t } = useTranslation()
  const [search, setSearch] = useState('')
  const [filters, setFilters] = useState<Omit<AuditQuery, 'search' | 'pageSize'>>({ page: 1 })
  const [details, setDetails] = useState<AuditEntry>()
  const delayedSearch = useDelayed(search.trim())
  const { data, error, loading, reload } = useLoad(
    useCallback(() => loadAuditLog({ ...filters, search: delayedSearch, pageSize: PAGE_SIZE }), [filters, delayedSearch]),
  )
  const filter = (change: Partial<typeof filters>) => setFilters((current) => ({ ...current, page: 1, ...change }))

  return (
    <Card className="list-card">
      <div className="list-head">
        <Typography.Title level={1} className="list-title">
          {t('audit.title')}
        </Typography.Title>
      </div>
      <div className="audit-filters">
        <Input
          size="large"
          allowClear
          prefix={<SearchOutlined />}
          aria-label={t('list.search')}
          placeholder={t('audit.search')}
          maxLength={100}
          value={search}
          onChange={(event) => {
            setSearch(event.target.value)
            filter({})
          }}
        />
        <Select<string>
          size="large"
          allowClear
          aria-label={t('audit.whatHappened')}
          placeholder={t('audit.whatHappened')}
          options={auditActions.map((action) => ({ value: action, label: t(`audit.action.${action}`) }))}
          onChange={(action?: string) => filter({ action })}
        />
        <Select<string>
          size="large"
          allowClear
          aria-label={t('audit.about')}
          placeholder={t('audit.about')}
          options={Object.keys(en.audit.record).map((type) => ({ value: type, label: recordLabel(t, type) }))}
          onChange={(entityType?: string) => filter({ entityType })}
        />
        <DateInput
          placeholder={t('period.firstDay')} value={filters.from} max={filters.to ?? undefined}
          onChange={(from) => filter({ from })}
        />
        <DateInput
          placeholder={t('period.lastDay')} value={filters.to} min={filters.from ?? undefined}
          onChange={(to) => filter({ to })}
        />
      </div>

      {error ? (
        <ErrorResult error={error} onRetry={reload} />
      ) : (
        <Table<AuditEntry>
          rowKey="id"
          scroll={{ x: true }}
          columns={[
            {
              key: 'what',
              title: t('audit.whatHappened'),
              render: (_, entry) => (
                <div className="long-text">
                  <StatusTag look={looks[entry.action]} label={t(`audit.action.${entry.action}`)} />{' '}
                  <strong>{recordLabel(t, entry.entityType)}</strong>
                  {/* Someone who signs in is both the user and the record. */}
                  {entry.entityName !== entry.user && (
                    <div className="secondary">
                      <bdi>{entryName(t, entry)}</bdi>
                    </div>
                  )}
                  <div className="secondary phone-only">
                    <bdi>{whoLabel(t, entry)}</bdi>
                    <br />
                    <bdi>{formatMoment(entry.at)}</bdi>
                  </div>
                </div>
              ),
            },
            { key: 'who', title: t('audit.who'), responsive: ['md'], render: (_, entry) => <bdi>{whoLabel(t, entry)}</bdi> },
            { key: 'when', title: t('audit.when'), responsive: ['md'], render: (_, entry) => <bdi>{formatMoment(entry.at)}</bdi> },
            {
              key: 'actions',
              align: 'end',
              render: (_, entry) => (
                <Button icon={<EyeOutlined />} onClick={() => setDetails(entry)}>
                  {t('audit.details')}
                </Button>
              ),
            },
          ]}
          dataSource={data?.items}
          loading={loading}
          locale={{ emptyText: <Empty description={t(loading ? 'app.loading' : 'list.empty')} /> }}
          pagination={{
            current: filters.page, pageSize: PAGE_SIZE, total: data?.total, onChange: (page) => filter({ page }),
            showSizeChanger: false, hideOnSinglePage: true,
          }}
        />
      )}
      {details && <AuditDetails entry={details} onClose={() => setDetails(undefined)} />}
    </Card>
  )
}

function AuditDetails({ entry, onClose }: { entry: AuditEntry; onClose: () => void }) {
  const { t } = useTranslation()
  const { action, entityType, oldValues, newValues } = entry
  const fields = [...new Set([...Object.keys(oldValues), ...Object.keys(newValues)])]
  const value = (field: string, values: Record<string, string>) => (
    <bdi className="long-text">{valueLabel(t, entityType, field, values[field])}</bdi>
  )
  const facts = [
    [t('audit.about'), `${recordLabel(t, entityType)}: ${entryName(t, entry)}`],
    [t('audit.who'), whoLabel(t, entry)],
    [t('audit.when'), formatMoment(entry.at)],
    [t('audit.address'), entry.ipAddress ?? '—'],
    [t('audit.reference'), entry.correlationId ?? '—'],
  ]

  return (
    <Drawer open size={640} title={t(`audit.action.${action}`)} onClose={onClose}>
      <dl className="audit-facts">
        {facts.map(([label, text]) => (
          <div key={label}>
            <dt className="secondary">{label}</dt>
            <dd className="long-text">
              <bdi>{text}</bdi>
            </dd>
          </div>
        ))}
      </dl>
      {fields.length > 0 && (
        <Table<string>
          rowKey={(field) => field}
          size="small"
          pagination={false}
          dataSource={fields}
          columns={[
            { key: 'field', title: t('audit.field'), render: (_, field) => fieldLabel(t, field) },
            ...(action === 'Changed'
              ? [{ key: 'old', title: t('audit.before'), render: (_: unknown, field: string) => value(field, oldValues) }]
              : []),
            {
              key: 'new',
              title: t(action === 'Changed' ? 'audit.after' : 'audit.value'),
              render: (_, field) => value(field, action === 'Removed' ? oldValues : newValues),
            },
          ]}
        />
      )}
    </Drawer>
  )
}

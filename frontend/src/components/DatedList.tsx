import { CalendarOutlined, PlusOutlined, StopOutlined } from '@ant-design/icons'
import { Alert, App, Button, Popconfirm, Spin, Typography } from 'antd'
import { useCallback, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { DateField } from './DateField'
import { companyDay, companyToday, formatDate } from './dates'
import { ErrorResult } from './ErrorResult'
import { FormDrawer } from './FormDrawer'
import { StatusTag } from './StatusTag'
import { useLoad } from '../hooks/useLoad'
import { toApiError } from '../services/apiClient'
import type { DatedResource, DatedRow, PeriodInput } from '../services/dated'

interface DatedListProps<View extends DatedRow, Input extends PeriodInput> {
  resource: DatedResource<View, Input>
  ownerId: number
  title: string
  help?: string
  addLabel: string
  /** Shown in place of the button, when this user may not add here. */
  cannotAdd?: string
  empty: string
  name: (record: View) => string
  detail?: (record: View) => ReactNode
  /** Says more than the dates, for example that it still waits for someone. */
  tag?: (record: View) => ReactNode
  newInput: Partial<Input>
  /** The form fields above the two dates, or a function that places the dates itself. */
  fields: ReactNode | ((dates: (lastDayRequired: boolean) => ReactNode) => ReactNode)
  /** The first day may be before today. */
  allowPast?: boolean
  /** This record may not go on without an end. */
  needsLastDay?: (record: View) => boolean
}

const looks = { Active: 'good', Upcoming: 'waiting', Ended: 'off' } as const

/** Records with dates. They can be added and ended; ended ones stay visible as history. */
export function DatedList<View extends DatedRow, Input extends PeriodInput>(props: DatedListProps<View, Input>) {
  const {
    resource, ownerId, title, help, addLabel, cannotAdd, empty, name, detail, tag, newInput, fields, allowPast, needsLastDay,
  } = props
  const { t } = useTranslation()
  const { message } = App.useApp()
  const [adding, setAdding] = useState(false)
  const [changing, setChanging] = useState<View>()
  const { data, error, loading, reload } = useLoad(useCallback(() => resource.list(ownerId), [resource, ownerId]))
  const today = companyToday()
  const min = allowPast ? undefined : today
  const dates = (lastDayRequired: boolean) => (
    <>
      <DateField name="validFrom" label={t('period.firstDay')} required min={min} />
      <DateField
        name="validTo" label={t('period.lastDay')} required={lastDayRequired} min={min}
        help={lastDayRequired ? undefined : t('period.lastDayHelp')}
      />
    </>
  )

  const endNow = async (record: View) => {
    try {
      await resource.changeEnd(ownerId, record, { endNow: true })
      message.success(t('form.saved'))
    } catch (caught) {
      message.error(t(`error.${toApiError(caught).code}.text`))
    }
    reload()
  }

  return (
    <section className="dated-list">
      <div className="list-head">
        <Typography.Title level={2} className="section-title">
          {title}
        </Typography.Title>
        {!cannotAdd && (
          <Button type="primary" icon={<PlusOutlined />} onClick={() => setAdding(true)}>
            {addLabel}
          </Button>
        )}
      </div>
      {cannotAdd && <Alert className="form-message" type="info" showIcon title={cannotAdd} />}
      {help && <p className="secondary">{help}</p>}
      {error && <ErrorResult error={error} onRetry={reload} />}
      {loading && !data && <Spin />}
      {data?.length === 0 && <p>{empty}</p>}
      <ul>
        {data?.map((record) => (
          <li key={record.id}>
            <div className="dated-text">
              <strong>{name(record)}</strong> {tag?.(record) ?? <StatusTag look={looks[record.status]} label={t(`period.${record.status}`)} />}
              {detail && <div>{detail(record)}</div>}
              <div className="secondary">
                {t('period.from')} <bdi>{formatDate(record.validFrom)}</bdi>{' '}
                {record.validTo ? (
                  <>
                    {t('period.to')} <bdi>{formatDate(record.validTo)}</bdi>
                  </>
                ) : (
                  record.status !== 'Ended' && t('period.noEnd')
                )}
                {record.endedAt && (
                  <div>
                    {t('period.stopped')} <bdi>{formatDate(companyDay(new Date(record.endedAt)))}</bdi>
                  </div>
                )}
              </div>
            </div>
            {record.status !== 'Ended' && (
              <div className="row-actions">
                <Button icon={<CalendarOutlined />} onClick={() => setChanging(record)}>
                  {t('period.changeEnd')}
                </Button>
                <Popconfirm
                  title={t('period.endQuestion')}
                  description={t('period.endHelp')}
                  okText={t('period.endNow')}
                  okButtonProps={{ danger: true, size: 'middle' }}
                  cancelButtonProps={{ size: 'middle' }}
                  cancelText={t('form.cancel')}
                  onConfirm={() => endNow(record)}
                >
                  <Button danger icon={<StopOutlined />}>
                    {t('period.endNow')}
                  </Button>
                </Popconfirm>
              </div>
            )}
          </li>
        ))}
      </ul>

      {adding && (
        <FormDrawer<Input>
          title={addLabel}
          initial={{ validFrom: today, ...newInput }}
          onSave={(input) => resource.add(ownerId, input)}
          onClose={(saved) => {
            setAdding(false)
            if (saved) reload()
          }}
        >
          {typeof fields === 'function' ? (
            fields(dates)
          ) : (
            <>
              {fields}
              {dates(false)}
            </>
          )}
        </FormDrawer>
      )}
      {changing && (
        <FormDrawer<Pick<PeriodInput, 'validTo'>>
          title={`${t('period.changeEnd')}: ${name(changing)}`}
          initial={{ validTo: changing.validTo }}
          onSave={({ validTo }) => resource.changeEnd(ownerId, changing, { validTo, endNow: false })}
          onClose={(saved) => {
            setChanging(undefined)
            if (saved) reload()
          }}
        >
          <DateField
            name="validTo"
            label={t('period.lastDay')}
            required={needsLastDay?.(changing)}
            help={needsLastDay?.(changing) ? undefined : t('period.lastDayHelp')}
            min={changing.validFrom > today ? changing.validFrom : today}
          />
        </FormDrawer>
      )}
    </section>
  )
}

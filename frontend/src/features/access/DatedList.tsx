import { CalendarOutlined, PlusOutlined, StopOutlined } from '@ant-design/icons'
import { Alert, App, Button, Popconfirm, Spin, Typography } from 'antd'
import { useCallback, useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { DateField } from '../../components/DateField'
import { companyToday, formatDate } from '../../components/dates'
import { ErrorResult } from '../../components/ErrorResult'
import { FormDrawer } from '../../components/FormDrawer'
import { StatusTag } from '../../components/StatusTag'
import { useLoad } from '../../hooks/useLoad'
import type { DatedResource, DatedRow, PeriodInput } from '../../services/access'
import { toApiError } from '../../services/apiClient'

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
  detail?: (record: View) => string
  newInput: Partial<Input>
  /** The form fields above the two dates. */
  fields: ReactNode
}

const looks = { Active: 'good', Upcoming: 'waiting', Ended: 'off' } as const

/** Records with dates. They can be added and ended; ended ones stay visible as history. */
export function DatedList<View extends DatedRow, Input extends PeriodInput>(props: DatedListProps<View, Input>) {
  const { resource, ownerId, title, help, addLabel, cannotAdd, empty, name, detail, newInput, fields } = props
  const { t } = useTranslation()
  const { message } = App.useApp()
  const [adding, setAdding] = useState(false)
  const [changing, setChanging] = useState<View>()
  const { data, error, loading, reload } = useLoad(useCallback(() => resource.list(ownerId), [resource, ownerId]))
  const today = companyToday()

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
              <strong>{name(record)}</strong> <StatusTag look={looks[record.status]} label={t(`period.${record.status}`)} />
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
          {fields}
          <DateField name="validFrom" label={t('period.firstDay')} required min={today} />
          <DateField name="validTo" label={t('period.lastDay')} help={t('period.lastDayHelp')} min={today} />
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
            help={t('period.lastDayHelp')}
            min={changing.validFrom > today ? changing.validFrom : today}
          />
        </FormDrawer>
      )}
    </section>
  )
}

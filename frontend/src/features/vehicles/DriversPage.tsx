import { CheckOutlined, SearchOutlined, UserSwitchOutlined } from '@ant-design/icons'
import { Alert, Button, Card, Empty, Form, Input, Radio, Switch, Table, Typography } from 'antd'
import { useCallback, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { textColumn } from '../../components/columns'
import { ErrorResult } from '../../components/ErrorResult'
import { Field, TextField } from '../../components/fields'
import { FormDrawer } from '../../components/FormDrawer'
import { PickList } from '../../components/PickList'
import { StatusTag } from '../../components/StatusTag'
import { useDelayed } from '../../hooks/useDelayed'
import { useLoad } from '../../hooks/useLoad'
import { toReference } from '../../services/pickLists'
import {
  listVehicleDrivers, setDriver, type Driver, type VehicleDriver, type VehicleDriverInput,
} from '../../services/vehicleDrivers'
import { useCan } from '../session/SessionContext'

const PAGE_SIZE = 20
const nameOf = (driver: Driver) => `${driver.name} (${driver.employeeNo})`

/** Links each vehicle to its main driver. Starts with the vehicles that still need one. */
export function DriversPage() {
  const { t, i18n } = useTranslation()
  const [search, setSearch] = useState('')
  const [needsDriver, setNeedsDriver] = useState(true)
  const [page, setPage] = useState(1)
  const [open, setOpen] = useState<{ vehicle: VehicleDriver; driver?: Driver }>()
  const delayedSearch = useDelayed(search.trim())
  const { data, error, loading, reload } = useLoad(
    useCallback(
      () => listVehicleDrivers({ search: delayedSearch, needsDriver, page, pageSize: PAGE_SIZE }),
      [delayedSearch, needsDriver, page],
    ),
  )

  return (
    <Card className="list-card">
      <div className="list-head">
        <Typography.Title level={1} className="list-title">{t('drivers.title')}</Typography.Title>
      </div>
      <p>{t('drivers.help')}</p>
      <div className="list-filters">
        <Input
          size="large" allowClear prefix={<SearchOutlined />} aria-label={t('list.search')} placeholder={t('drivers.search')}
          maxLength={100} value={search}
          onChange={(event) => {
            setSearch(event.target.value)
            setPage(1)
          }}
        />
        <label className="list-switch">
          <Switch
            checked={needsDriver}
            onChange={(next) => {
              setNeedsDriver(next)
              setPage(1)
            }}
          />
          {t('drivers.onlyWithout')}
        </label>
      </div>

      {error ? <ErrorResult error={error} onRetry={reload} /> : (
        <>
          {data && needsDriver && <p>{t('drivers.waiting', { number: data.total })}</p>}
          <Table<VehicleDriver>
            rowKey="id" scroll={{ x: true }} dataSource={data?.items} loading={loading}
            locale={{
              emptyText: <Empty description={t(loading ? 'app.loading' : needsDriver && !delayedSearch ? 'drivers.allDone' : 'list.empty')} />,
            }}
            pagination={{
              current: page, pageSize: PAGE_SIZE, total: data?.total, onChange: setPage, showSizeChanger: false, hideOnSinglePage: true,
            }}
            columns={[
              {
                key: 'vehicle', title: t('vehicles.vehicle'),
                render: (_, v) => (
                  <>
                    <strong><bdi>{v.plateNumber}</bdi></strong>
                    <div><bdi>{`${v.brand} ${v.model} ${v.year}`}</bdi></div>
                  </>
                ),
              },
              textColumn('company', t('vehicles.company'), (v) => (v.company ? toReference(v.company, i18n.language).name : '—')),
              textColumn('branch', t('field.branch'), (v) => v.branch.name),
              { key: 'driver', title: t('drivers.driver'), render: (_, v) => <DriverCell vehicle={v} /> },
              {
                key: 'actions', align: 'end',
                render: (_, v) => (
                  <div className="row-actions">
                    {v.suggested && (
                      <Button type="primary" icon={<CheckOutlined />} onClick={() => setOpen({ vehicle: v, driver: v.suggested ?? undefined })}>
                        {t('drivers.useSuggested')}
                      </Button>
                    )}
                    <Button icon={<UserSwitchOutlined />} onClick={() => setOpen({ vehicle: v })}>
                      {t(v.driver ? 'drivers.change' : 'drivers.choose')}
                    </Button>
                  </div>
                ),
              },
            ]}
          />
        </>
      )}
      {open && (
        <DriverForm
          vehicle={open.vehicle} suggested={open.driver}
          onClose={(saved) => {
            setOpen(undefined)
            if (!saved) return
            // The last vehicle of a page goes away with its driver.
            if (needsDriver && data?.items.length === 1 && page > 1) setPage(page - 1)
            else reload()
          }}
        />
      )}
    </Card>
  )
}

function DriverCell({ vehicle: { driver, driverLeft, suggested } }: { vehicle: VehicleDriver }) {
  const { t } = useTranslation()
  return (
    <>
      {driver ? <bdi>{nameOf(driver)}</bdi> : <StatusTag look="waiting" label={t('drivers.none')} />}
      {driverLeft && <StatusTag look="bad" label={t('drivers.left')} />}
      {suggested && <div>{t('drivers.suggested')} <bdi>{nameOf(suggested)}</bdi></div>}
    </>
  )
}

function DriverForm({ vehicle, suggested, onClose }: {
  vehicle: VehicleDriver
  suggested?: Driver
  onClose: (saved: boolean) => void
}) {
  const { t } = useTranslation()
  const canMove = useCan('vehicle.manage')
  const [branchId, setBranchId] = useState(suggested?.branchId)
  const otherBranch = branchId !== undefined && branchId !== vehicle.branch.id
  return (
    <FormDrawer<VehicleDriverInput>
      title={t('drivers.formTitle', { plate: vehicle.plateNumber })}
      initial={{ employeeId: suggested?.id, moveVehicle: canMove }}
      onSave={(input) => setDriver(vehicle.id, { ...input, moveVehicle: otherBranch && input.moveVehicle === true })}
      onClose={onClose}
    >
      <Field name="employeeId" label={t('drivers.driver')} help={t('drivers.driverHelp')} required>
        <PickList
          kind="employees" current={suggested && { id: suggested.id, name: nameOf(suggested) }}
          onPick={(item) => setBranchId(item?.branchId)}
        />
      </Field>
      {otherBranch && (
        <>
          <Alert className="form-message" type="warning" showIcon title={t('drivers.otherBranch', { branch: vehicle.branch.name })} />
          {canMove && (
            <Field name="moveVehicle" label={t('drivers.whatToDo')}>
              <Radio.Group options={[{ value: true, label: t('drivers.move') }, { value: false, label: t('drivers.stay') }]} />
            </Field>
          )}
          <Form.Item noStyle dependencies={['moveVehicle']}>
            {({ getFieldValue }) => (!canMove || getFieldValue('moveVehicle') === false) && (
              <TextField name="remarks" label={t('drivers.reason')} required maxLength={500} />
            )}
          </Form.Item>
        </>
      )}
    </FormDrawer>
  )
}

import { CameraOutlined, FileExcelOutlined, FileTextOutlined, TeamOutlined } from '@ant-design/icons'
import { Button, Form, Select } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { textColumn } from '../../components/columns'
import { DateField } from '../../components/DateField'
import { companyToday } from '../../components/dates'
import { Field, NumberField, TextField } from '../../components/fields'
import { PickList } from '../../components/PickList'
import { ResourcePage } from '../../components/ResourcePage'
import { StatusTag } from '../../components/StatusTag'
import { toReference } from '../../services/pickLists'
import { ownerships, vehicles, vehicleStatuses, type Vehicle, type VehicleInput } from '../../services/vehicles'
import { useCan } from '../session/SessionContext'
import { ImportVehicles } from './ImportVehicles'
import { VehicleAssignments } from './VehicleAssignments'
import { VehicleDocuments } from './VehicleDocuments'
import { VehiclePhoto } from './VehiclePhoto'

const looks = { Active: 'good', UnderMaintenance: 'waiting', Unavailable: 'waiting', Inactive: 'off', Disposed: 'off' } as const

export function VehiclesPage() {
  const { t, i18n } = useTranslation()
  const canEdit = useCan('vehicle.manage')
  const canAssign = useCan('vehicle.assign')
  const canManageDocuments = useCan('vehicle.documents.manage')
  const canImport = canEdit && canManageDocuments
  const [importing, setImporting] = useState<{ reload: () => void }>()
  const [open, setOpen] = useState<{ what: 'assignments' | 'documents' | 'photo'; vehicle: Vehicle; reload: () => void }>()

  const close = () => {
    open?.reload()
    setOpen(undefined)
  }

  return (
    <>
      <ResourcePage<Vehicle, VehicleInput>
        resource={vehicles}
        title={t('vehicles.title')}
        addLabel={t('vehicles.add')}
        searchHint={t('vehicles.search')}
        canEdit={canEdit}
        intro={canImport ? (reload) => (
          <Button className="form-message" icon={<FileExcelOutlined />} onClick={() => setImporting({ reload })}>
            {t('import.vehicles.open')}
          </Button>
        ) : undefined}
        columns={[
          {
            key: 'name',
            title: t('vehicles.vehicle'),
            render: (_, vehicle) => (
              <>
                <strong>
                  <bdi>{vehicle.plateNumber}</bdi>
                </strong>
                <div>
                  <bdi>{`${vehicle.brand} ${vehicle.model} ${vehicle.year}`}</bdi>
                </div>
                <div className="phone-only">
                  <VehicleState vehicle={vehicle} />
                </div>
              </>
            ),
          },
          textColumn('number', t('vehicles.number'), (v) => v.vehicleNo),
          textColumn('type', t('vehicles.type'), (v) => toReference(v.vehicleType, i18n.language).name),
          textColumn('company', t('vehicles.company'), (v) => (v.company ? toReference(v.company, i18n.language).name : '—')),
          textColumn('branch', t('field.branch'), (v) => v.branch.name),
          textColumn('department', t('field.department'), (v) => v.department.name),
          {
            key: 'status', title: t('field.status'), responsive: ['md'], // On a phone it is below the name.
            render: (_, vehicle) => <VehicleState vehicle={vehicle} />,
          },
        ]}
        newInput={{ ownership: 'Company', status: 'Active' }}
        toInput={({ vehicleType, company, branch, department, ...vehicle }) => ({
          ...vehicle, vehicleTypeId: vehicleType.id, companyId: company?.id, branchId: branch.id, departmentId: department.id,
        })}
        rowActions={(vehicle, reload) => (
          <>
            {canAssign && (
              <Button icon={<TeamOutlined />} onClick={() => setOpen({ what: 'assignments', vehicle, reload })}>
                {t('assignments.title')}
              </Button>
            )}
            <Button icon={<FileTextOutlined />} onClick={() => setOpen({ what: 'documents', vehicle, reload })}>
              {t('documents.title')}
            </Button>
            {(canEdit || vehicle.photoFileId !== null) && (
              <Button icon={<CameraOutlined />} onClick={() => setOpen({ what: 'photo', vehicle, reload })}>
                {t('vehicles.photo')}
              </Button>
            )}
          </>
        )}
        fields={(vehicle) => <VehicleFields vehicle={vehicle} />}
      />
      {importing && (
        <ImportVehicles
          onClose={(saved) => {
            if (saved) importing.reload()
            setImporting(undefined)
          }}
        />
      )}
      {open?.what === 'assignments' && <VehicleAssignments vehicle={open.vehicle} onClose={close} />}
      {open?.what === 'documents' && <VehicleDocuments vehicle={open.vehicle} onClose={close} />}
      {open?.what === 'photo' && <VehiclePhoto vehicle={open.vehicle} onClose={close} />}
    </>
  )
}

function VehicleState({ vehicle }: { vehicle: Vehicle }) {
  const { t } = useTranslation()
  return (
    <>
      <StatusTag look={looks[vehicle.status]} label={t(`vehicleStatus.${vehicle.status}`)} />
      {vehicle.hasExpiredDocument && <StatusTag look="bad" label={t('vehicles.documentExpired')} />}
    </>
  )
}

function VehicleFields({ vehicle }: { vehicle?: Vehicle }) {
  const { t, i18n } = useTranslation()
  const form = Form.useFormInstance<VehicleInput>()
  const branchId = Form.useWatch('branchId', form)
  const odometer = Form.useWatch('latestOdometer', form)
  const today = companyToday()

  return (
    <>
      <TextField name="plateNumber" label={t('vehicles.plate')} help={t('vehicles.plateHelp')} required mixed maxLength={20} />
      <TextField name="brand" label={t('vehicles.brand')} help={t('vehicles.brandHelp')} required maxLength={50} />
      <TextField name="model" label={t('vehicles.model')} help={t('vehicles.modelHelp')} required maxLength={50} />
      {/* Next year's models are sold before the year starts. */}
      <NumberField name="year" label={t('vehicles.year')} required min={1950} max={Number(today.slice(0, 4)) + 1} />
      <Field name="vehicleTypeId" label={t('vehicles.type')} required>
        <PickList kind="vehicle-types" current={vehicle && toReference(vehicle.vehicleType, i18n.language)} />
      </Field>
      <Field name="companyId" label={t('vehicles.company')} required>
        <PickList kind="companies" current={vehicle?.company ? toReference(vehicle.company, i18n.language) : undefined} />
      </Field>
      <Field name="branchId" label={t('field.branch')} required>
        <PickList kind="branches" current={vehicle?.branch} />
      </Field>
      <Field name="departmentId" label={t('field.department')} required>
        <PickList kind="departments" current={vehicle?.department} branchId={branchId} />
      </Field>
      <Field name="status" label={t('field.status')} required>
        <Select options={vehicleStatuses.map((value) => ({ value, label: t(`vehicleStatus.${value}`) }))} />
      </Field>
      <Field name="ownership" label={t('vehicles.ownership')} required>
        <Select options={ownerships.map((value) => ({ value, label: t(`ownership.${value}`) }))} />
      </Field>
      <TextField name="color" label={t('vehicles.color')} maxLength={30} />
      <TextField
        name="vin" label={t('vehicles.vin')} ltr maxLength={17}
        rules={[{ pattern: /^[A-Za-z0-9]{5,17}$/, message: t('vehicles.vinWrong') }]}
      />
      <TextField
        name="sequenceNumber" label={t('vehicles.sequenceNumber')} ltr inputMode="numeric" maxLength={20}
        rules={[{ pattern: /^[0-9]+$/, message: t('vehicles.sequenceNumberWrong') }]}
      />
      <NumberField
        name="latestOdometer" label={t('vehicles.odometer')} min={0} max={9_999_999}
        onEdit={() => form.setFieldValue('latestOdometerDate', null)} // The old day belongs to the old reading.
      />
      {typeof odometer === 'number' && (
        <DateField name="latestOdometerDate" label={t('vehicles.odometerDate')} required max={today} />
      )}
    </>
  )
}

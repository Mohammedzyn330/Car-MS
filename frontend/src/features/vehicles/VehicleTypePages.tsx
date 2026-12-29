import type { TableColumnsType } from 'antd'
import { useTranslation } from 'react-i18next'
import { activeColumn, textColumn } from '../../components/columns'
import { SwitchField, TextField } from '../../components/fields'
import { ResourcePage } from '../../components/ResourcePage'
import { toReference } from '../../services/pickLists'
import {
  assignmentTypes, companies, vehicleTypes, type AssignmentType, type AssignmentTypeInput, type Company, type CompanyInput, type VehicleType,
  type VehicleTypeInput,
} from '../../services/vehicles'

export function VehicleTypesPage() {
  const { t } = useTranslation()
  return (
    <ResourcePage<VehicleType, VehicleTypeInput>
      resource={vehicleTypes}
      title={t('vehicleTypes.title')}
      addLabel={t('vehicleTypes.add')}
      searchHint={t('roles.search')}
      canEdit
      columns={useNameColumns<VehicleType>()}
      newInput={{ isActive: true }}
      toInput={(type) => type}
      fields={() => <NameFields />}
    />
  )
}

export function CompaniesPage() {
  const { t } = useTranslation()
  const [names, status] = useNameColumns<Company>()
  return (
    <ResourcePage<Company, CompanyInput>
      resource={companies}
      title={t('companies.title')}
      addLabel={t('companies.add')}
      searchHint={t('roles.search')}
      canEdit
      columns={[names, textColumn('moiNumber', t('companies.moiNumber'), (company) => company.moiNumber ?? '—'), status]}
      newInput={{ isActive: true }}
      toInput={(company) => company}
      fields={() => (
        <>
          <NameFields />
          <TextField
            name="moiNumber" label={t('companies.moiNumber')} help={t('companies.moiNumberHelp')} ltr inputMode="numeric" maxLength={20}
            rules={[{ pattern: /^[0-9]+$/, message: t('vehicles.sequenceNumberWrong') }]}
          />
        </>
      )}
    />
  )
}

export function AssignmentTypesPage() {
  const { t } = useTranslation()
  const [names, status] = useNameColumns<AssignmentType>()
  return (
    <ResourcePage<AssignmentType, AssignmentTypeInput>
      resource={assignmentTypes}
      title={t('assignmentTypes.title')}
      addLabel={t('assignmentTypes.add')}
      searchHint={t('roles.search')}
      canEdit
      columns={[
        names,
        textColumn('lastDay', t('assignmentTypes.lastDay'), (type) =>
          t(type.requiresLastDay ? 'assignmentTypes.yes' : 'assignmentTypes.no'),
        ),
        status,
      ]}
      newInput={{ isActive: true, requiresLastDay: false }}
      toInput={(type) => type}
      fields={() => (
        <>
          <NameFields />
          <SwitchField name="requiresLastDay" label={t('assignmentTypes.lastDay')} help={t('assignmentTypes.lastDayHelp')} />
        </>
      )}
    />
  )
}

/** The name in the language of the user, with the other one below it. */
function useNameColumns<T extends VehicleType>(): [Column<T>, Column<T>] {
  const { t, i18n } = useTranslation()
  const other = i18n.language === 'ar' ? 'en' : 'ar'
  return [
    {
      key: 'name',
      title: t('field.name'),
      render: (_, type) => (
        <>
          <strong>{toReference(type, i18n.language).name}</strong>
          <div className="secondary">
            <bdi>{toReference(type, other).name}</bdi>
          </div>
        </>
      ),
    },
    activeColumn(t('field.status'), t('status.active'), t('status.inactive')),
  ]
}

type Column<T> = TableColumnsType<T>[number]

function NameFields() {
  const { t } = useTranslation()
  return (
    <>
      <TextField name="nameEn" label={t('field.nameEn')} required ltr maxLength={100} />
      <TextField name="nameAr" label={t('field.nameAr')} required maxLength={100} />
      <SwitchField name="isActive" label={t('status.active')} />
    </>
  )
}

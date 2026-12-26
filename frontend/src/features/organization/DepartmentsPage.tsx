import { useTranslation } from 'react-i18next'
import { activeColumn, nameColumn, textColumn } from '../../components/columns'
import { Field, SwitchField, TextField } from '../../components/fields'
import { PickList } from '../../components/PickList'
import { ResourcePage } from '../../components/ResourcePage'
import { departments, type Department, type DepartmentInput } from '../../services/organization'

export function DepartmentsPage() {
  const { t } = useTranslation()
  return (
    <ResourcePage<Department, DepartmentInput>
      resource={departments}
      title={t('departments.title')}
      addLabel={t('departments.add')}
      searchHint={t('list.searchNameCode')}
      canEdit
      columns={[
        nameColumn(t('field.name'), (d) => d.code),
        textColumn('branch', t('field.branch'), (d) => d.branch?.name ?? t('departments.allBranches')),
        textColumn('manager', t('field.manager'), (d) => d.manager?.name),
        activeColumn(t('field.status'), t('status.active'), t('status.inactive')),
      ]}
      newInput={{ isActive: true }}
      toInput={({ branch, manager, ...department }) => ({
        ...department, branchId: branch?.id, managerId: manager?.id,
      })}
      fields={(department) => (
        <>
          <TextField name="code" label={t('field.code')} required ltr maxLength={20} />
          <TextField name="name" label={t('field.name')} required maxLength={150} />
          <Field name="branchId" label={t('field.branch')} help={t('departments.branchHelp')}>
            <PickList kind="branches" current={department?.branch} />
          </Field>
          <Field name="managerId" label={t('field.manager')}>
            <PickList kind="employees" current={department?.manager} />
          </Field>
          <SwitchField name="isActive" label={t('status.active')} />
        </>
      )}
    />
  )
}

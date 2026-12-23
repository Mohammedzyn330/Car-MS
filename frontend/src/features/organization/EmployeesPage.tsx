import { Form, Select } from 'antd'
import { useTranslation } from 'react-i18next'
import { nameColumn, textColumn } from '../../components/columns'
import { EmailField, Field, PhoneField, SwitchField, TextField } from '../../components/fields'
import { PickList } from '../../components/PickList'
import { ResourcePage } from '../../components/ResourcePage'
import { StatusTag } from '../../components/StatusTag'
import { employees, employmentStatuses, type Employee, type EmployeeInput } from '../../services/organization'

const looks = { Active: 'good', OnLeave: 'waiting', Left: 'off' } as const

export function EmployeesPage() {
  const { t } = useTranslation()
  return (
    <ResourcePage<Employee, EmployeeInput>
      resource={employees}
      title={t('employees.title')}
      addLabel={t('employees.add')}
      searchHint={t('employees.search')}
      canEdit
      columns={[
        nameColumn(t('field.name'), (e) => e.employeeNo),
        textColumn('jobTitle', t('field.jobTitle'), (e) => e.jobTitle),
        textColumn('branch', t('field.branch'), (e) => e.branch.name),
        textColumn('department', t('field.department'), (e) => e.department.name),
        textColumn('mobile', t('field.mobile'), (e) => e.mobile),
        {
          key: 'status',
          title: t('field.status'),
          render: (_, { employmentStatus: status }) => (
            <StatusTag look={looks[status]} label={t(`employmentStatus.${status}`)} />
          ),
        },
      ]}
      newInput={{ employmentStatus: 'Active', whatsAppOptIn: false }}
      toInput={({ branch, department, reportingManager, ...employee }) => ({
        ...employee, branchId: branch.id, departmentId: department.id, reportingManagerId: reportingManager?.id,
      })}
      fields={(employee) => <EmployeeFields employee={employee} />}
    />
  )
}

function EmployeeFields({ employee }: { employee?: Employee }) {
  const { t } = useTranslation()
  const form = Form.useFormInstance<EmployeeInput>()
  const branchId = Form.useWatch('branchId', form)

  return (
    <>
      <TextField name="employeeNo" label={t('field.employeeNo')} required ltr maxLength={20} />
      <TextField name="name" label={t('field.fullName')} required maxLength={150} />
      <PhoneField name="mobile" label={t('field.mobile')} required />
      <TextField name="jobTitle" label={t('field.jobTitle')} required maxLength={100} />
      <Field name="branchId" label={t('field.branch')} required>
        <PickList kind="branches" current={employee?.branch} />
      </Field>
      <Field name="departmentId" label={t('field.department')} required>
        <PickList kind="departments" current={employee?.department} branchId={branchId} />
      </Field>
      <Field name="reportingManagerId" label={t('field.reportingManager')}>
        <PickList kind="employees" current={employee?.reportingManager} />
      </Field>
      <EmailField name="email" label={t('field.email')} />
      <Field name="employmentStatus" label={t('field.status')} required>
        <Select options={employmentStatuses.map((value) => ({ value, label: t(`employmentStatus.${value}`) }))} />
      </Field>
      <SwitchField name="whatsAppOptIn" label={t('employees.whatsApp')} help={t('employees.whatsAppHelp')} />
    </>
  )
}

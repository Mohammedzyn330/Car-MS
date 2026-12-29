import { FileExcelOutlined } from '@ant-design/icons'
import { Button, Form, Input, Select } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { nameColumn, textColumn } from '../../components/columns'
import { EmailField, Field, PhoneField, SwitchField, TextField } from '../../components/fields'
import { PickList } from '../../components/PickList'
import { ResourcePage } from '../../components/ResourcePage'
import { StatusTag } from '../../components/StatusTag'
import { toReference } from '../../services/pickLists'
import { employees, employmentStatuses, type Employee, type EmployeeInput } from '../../services/organization'
import { useCan } from '../session/SessionContext'
import { ImportEmployees } from './ImportEmployees'

const looks = { Active: 'good', OnLeave: 'waiting', Left: 'off' } as const

export function EmployeesPage() {
  const { t } = useTranslation()
  const canImport = useCan('vehicle.manage') // The list can add companies.
  const [importing, setImporting] = useState<{ reload: () => void }>()
  return (
    <>
      <ResourcePage<Employee, EmployeeInput>
        resource={employees}
        title={t('employees.title')}
        addLabel={t('employees.add')}
        searchHint={t('employees.search')}
        canEdit
        intro={canImport ? (reload) => (
          <Button className="form-message" icon={<FileExcelOutlined />} onClick={() => setImporting({ reload })}>
            {t('import.employees.open')}
          </Button>
        ) : undefined}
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
        toInput={({ company, branch, department, reportingManager, ...employee }) => ({
          ...employee, companyId: company?.id, branchId: branch.id, departmentId: department.id, reportingManagerId: reportingManager?.id,
        })}
        fields={(employee) => <EmployeeFields employee={employee} />}
      />
      {importing && (
        <ImportEmployees
          onClose={(saved) => {
            if (saved) importing.reload()
            setImporting(undefined)
          }}
        />
      )}
    </>
  )
}

function EmployeeFields({ employee }: { employee?: Employee }) {
  const { t, i18n } = useTranslation()
  const canChooseCompany = useCan('vehicle.manage') // Only they may see the list of companies.
  const form = Form.useFormInstance<EmployeeInput>()
  const branchId = Form.useWatch('branchId', form)

  return (
    <>
      {employee ? (
        <Form.Item label={t('field.employeeNo')} extra={t('employees.numberFixed')}>
          <strong><bdi>{employee.employeeNo}</bdi></strong>
        </Form.Item>
      ) : (
        <TextField name="employeeNo" label={t('field.employeeNo')} help={t('employees.numberHelp')} ltr maxLength={20} />
      )}
      <TextField name="name" label={t('field.fullName')} required maxLength={150} />
      <TextField name="nameAr" label={t('employees.nameAr')} maxLength={150} />
      <TextField
        name="nationalId" label={t('employees.nationalId')} ltr inputMode="numeric" maxLength={10}
        rules={[{ pattern: /^[12][0-9]{9}$/, message: t('employees.nationalIdWrong') }]}
      />
      {canChooseCompany ? (
        <Field name="companyId" label={t('employees.company')}>
          <PickList kind="companies" current={employee?.company ? toReference(employee.company, i18n.language) : undefined} />
        </Field>
      ) : (
        // Sent back as it was. Without the field, saving would empty it.
        <Form.Item name="companyId" hidden><Input /></Form.Item>
      )}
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

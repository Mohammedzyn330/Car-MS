import { Alert, Drawer, Form, Input } from 'antd'
import { useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { DatedList } from '../../components/DatedList'
import { companyToday } from '../../components/dates'
import { Field, SwitchField } from '../../components/fields'
import { PickList } from '../../components/PickList'
import { StatusTag } from '../../components/StatusTag'
import { toReference } from '../../services/pickLists'
import { assignments, type Assignment, type AssignmentInput, type Vehicle } from '../../services/vehicles'

/** Who may use one vehicle and when, with everyone who had it before. */
export function VehicleAssignments({ vehicle, onClose }: { vehicle: Vehicle; onClose: () => void }) {
  const { t, i18n } = useTranslation()
  return (
    <Drawer open size={620} onClose={onClose} title={<bdi>{`${vehicle.plateNumber} · ${vehicle.brand} ${vehicle.model}`}</bdi>}>
      <DatedList<Assignment, AssignmentInput>
        resource={assignments}
        ownerId={vehicle.id}
        title={t('assignments.title')}
        help={t('assignments.help')}
        addLabel={t('assignments.add')}
        empty={t('assignments.empty')}
        name={({ employee }) => employee.name}
        detail={({ assignmentType, isPrimary, otherBranch, remarks }) => (
          <>
            {toReference(assignmentType, i18n.language).name}
            {isPrimary && ` · ${t('assignments.main')}`}{' '}
            {otherBranch && <StatusTag look="waiting" label={t('assignments.otherBranch')} />}
            {remarks && (
              <div className="long-text">
                <bdi>{remarks}</bdi>
              </div>
            )}
          </>
        )}
        newInput={{ isPrimary: false }}
        allowPast
        needsLastDay={({ assignmentType }) => assignmentType.requiresLastDay}
        fields={(dates) => <AssignmentFields vehicle={vehicle} dates={dates} />}
      />
    </Drawer>
  )
}

function AssignmentFields({ vehicle, dates }: { vehicle: Vehicle; dates: (lastDayRequired: boolean) => ReactNode }) {
  const { t } = useTranslation()
  const [employeeBranch, setEmployeeBranch] = useState<number>()
  const [lastDayRequired, setLastDayRequired] = useState(false)
  const firstDay = Form.useWatch('validFrom', Form.useFormInstance<AssignmentInput>())
  const otherBranch = employeeBranch !== undefined && employeeBranch !== vehicle.branch.id
  const late = typeof firstDay === 'string' && firstDay < companyToday()

  return (
    <>
      <Field name="employeeId" label={t('assignments.employee')} required>
        <PickList kind="employees" onPick={(employee) => setEmployeeBranch(employee?.branchId)} />
      </Field>
      {otherBranch && (
        <Alert
          className="form-message" type="warning" showIcon
          title={t('assignments.otherBranchTitle')} description={t('assignments.otherBranchText')}
        />
      )}
      <Field name="assignmentTypeId" label={t('assignments.type')} required>
        <PickList
          kind="vehicle-assignment-types"
          onPick={(type) => setLastDayRequired(type?.requiresLastDay ?? false)}
        />
      </Field>
      {dates(lastDayRequired)}
      <SwitchField name="isPrimary" label={t('assignments.main')} help={t('assignments.mainHelp')} />
      <Field
        name="remarks" label={t('assignments.remarks')} help={late ? t('assignments.lateHelp') : undefined}
        required={otherBranch || late} rules={otherBranch || late ? [{ whitespace: true, message: t('form.required') }] : []}
      >
        <Input.TextArea rows={3} maxLength={500} />
      </Field>
    </>
  )
}

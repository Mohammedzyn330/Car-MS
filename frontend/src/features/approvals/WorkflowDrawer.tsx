import { DeleteOutlined, LockOutlined, PlusOutlined } from '@ant-design/icons'
import { Alert, Button, Card, Form, InputNumber, Select, Typography } from 'antd'
import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { SwitchField, TextField } from '../../components/fields'
import { FormDrawer } from '../../components/FormDrawer'
import { saveWorkflow, type ApproverChoice, type Workflow, type WorkflowChoices, type WorkflowInput } from '../../services/workflows'

const approverTypes = ['DepartmentManager', 'BranchManager', 'RequesterManager', 'Role', 'SpecificUser'] as const
const scopes = ['Any', 'SameBranch', 'SameDepartment'] as const

const newStep = { approverType: 'Role', scopeRule: 'Any', roleId: null, userId: null, minAmount: null } as const
const newRule = {
  priority: 10, minAmount: null, maxAmount: null, branchId: null, departmentId: null, categoryId: null,
  requestType: null,
} as const

/** Names in the other language keep their own direction. */
const isolated = {
  optionRender: ({ label }: { label?: ReactNode }) => <bdi>{label}</bdi>,
  labelRender: ({ label }: { label?: ReactNode }) => <bdi>{label}</bdi>,
}

interface Props {
  /** Nothing for a new workflow. */
  workflow?: Workflow
  choices: WorkflowChoices
  onClose: (saved: boolean) => void
}

export function WorkflowDrawer({ workflow, choices, onClose }: Props) {
  const { t, i18n } = useTranslation()
  // The label is plain text, because the search looks in it.
  const toOptions = (list: { id: number; name: string }[]) => list.map(({ id, name }) => ({ value: id, label: name }))
  /** Who may approve, and the one that is chosen already. */
  const toApprovers = (list: ApproverChoice[], chosen: number | null) =>
    toOptions(list.filter(({ id, canApprove }) => canApprove || id === chosen))
  const categories = choices.categories.map(({ id, nameEn, nameAr }) => ({
    value: id, label: i18n.language === 'ar' ? nameAr : nameEn,
  }))
  const amount = <InputNumber className="wide-input" controls={false} inputMode="decimal" min={0} />
  const required = [{ required: true, message: t('form.required') }]

  return (
    <FormDrawer<WorkflowInput>
      title={workflow ? t('list.edit') : t('workflows.add')}
      initial={workflow ?? { name: '', isActive: true, rules: [newRule], steps: [{ ...newStep }] }}
      onSave={(input) => saveWorkflow(input, workflow)}
      onClose={onClose}
    >
      {workflow && <Alert className="form-message" type="info" showIcon title={t('workflows.newVersion')} />}
      <TextField name="name" label={t('field.name')} required maxLength={100} />
      <SwitchField name="isActive" label={t('workflows.inUse')} />

      <Typography.Title level={2} className="workflow-heading">{t('workflows.steps')}</Typography.Title>
      <Form.List name="steps">
        {(fields, { add, remove }) => (
          <>
            {fields.map(({ key, name }, index) => (
              <Card key={key} size="small" className="workflow-part" title={t('workflows.step', { number: index + 1 })}
                extra={fields.length > 1 && (
                  <Button icon={<DeleteOutlined />} onClick={() => remove(name)}>{t('workflows.remove')}</Button>
                )}>
                <Form.Item name={[name, 'approverType']} label={t('workflows.approver')}>
                  <Select options={approverTypes.map((value) => ({ value, label: t(`approverType.${value}`) }))} />
                </Form.Item>
                <Form.Item noStyle shouldUpdate>
                  {({ getFieldValue }) => {
                    const type = getFieldValue(['steps', name, 'approverType']) as string
                    if (type === 'Role') {
                      return (
                        <>
                          <Form.Item name={[name, 'roleId']} label={t('workflows.role')} rules={required}
                            extra={t('workflows.roleHelp')}>
                            <Select {...isolated} placeholder={t('form.choose')}
                              options={toApprovers(choices.roles, workflow?.steps[name]?.roleId ?? null)} />
                          </Form.Item>
                          <Form.Item name={[name, 'scopeRule']} label={t('workflows.scope')}>
                            <Select options={scopes.map((value) => ({ value, label: t(`approverScope.${value}`) }))} />
                          </Form.Item>
                        </>
                      )
                    }
                    return type === 'SpecificUser' && (
                      <Form.Item name={[name, 'userId']} label={t('workflows.person')} rules={required}
                        extra={t('workflows.personHelp')}>
                        <Select {...isolated} showSearch optionFilterProp="label" placeholder={t('form.choose')}
                          notFoundContent={t('form.nothingFound')}
                          options={toApprovers(choices.users, workflow?.steps[name]?.userId ?? null)} />
                      </Form.Item>
                    )
                  }}
                </Form.Item>
                <Form.Item name={[name, 'minAmount']} label={t('workflows.stepAbove')} extra={t('workflows.stepAboveHelp')}>
                  {amount}
                </Form.Item>
              </Card>
            ))}
            <Button block icon={<PlusOutlined />} onClick={() => add({ ...newStep })}>{t('workflows.addStep')}</Button>
          </>
        )}
      </Form.List>

      <Typography.Title level={2} className="workflow-heading">{t('workflows.usedFor')}</Typography.Title>
      <p className="secondary">{t('workflows.usedForHelp')}</p>
      <Form.List name="rules">
        {(fields, { add, remove }) => (
          <>
            {fields.map(({ key, name }) => (
              <Card key={key} size="small" className="workflow-part"
                extra={fields.length > 1 && (
                  <Button icon={<DeleteOutlined />} onClick={() => remove(name)}>{t('workflows.remove')}</Button>
                )}>
                <Form.Item name={[name, 'priority']} label={t('workflows.priority')} extra={t('workflows.priorityHelp')}
                  rules={required}>
                  <InputNumber className="wide-input" controls={false} inputMode="numeric" min={1} max={9999} />
                </Form.Item>
                <Form.Item name={[name, 'requestType']} label={t('workflows.requestType')}>
                  <Select allowClear placeholder={t('workflows.any')}
                    options={(['Reimbursement', 'Advance'] as const)
                      .map((value) => ({ value, label: t(`requestType.${value}`) }))} />
                </Form.Item>
                <Form.Item name={[name, 'minAmount']} label={t('workflows.amountAbove')}>{amount}</Form.Item>
                <Form.Item name={[name, 'maxAmount']} label={t('workflows.amountUpTo')}>{amount}</Form.Item>
                <Form.Item name={[name, 'branchId']} label={t('workflows.branch')}>
                  <Select {...isolated} allowClear placeholder={t('workflows.any')} options={toOptions(choices.branches)} />
                </Form.Item>
                <Form.Item name={[name, 'departmentId']} label={t('workflows.department')}>
                  <Select {...isolated} allowClear placeholder={t('workflows.any')} options={toOptions(choices.departments)} />
                </Form.Item>
                <Form.Item name={[name, 'categoryId']} label={t('workflows.category')}>
                  <Select allowClear showSearch optionFilterProp="label" placeholder={t('workflows.any')}
                    options={categories} />
                </Form.Item>
              </Card>
            ))}
            <Button block icon={<PlusOutlined />} onClick={() => add({ ...newRule })}>{t('workflows.addRule')}</Button>
          </>
        )}
      </Form.List>

      <Alert
        className="form-message workflow-locked" type="info" showIcon icon={<LockOutlined />}
        title={t('workflows.locked')}
        description={
          <ul>
            <li>{t('workflows.lockedSelf')}</li>
            <li>{t('workflows.lockedPayment')}</li>
            <li>{t('workflows.lockedBeforePayment')}</li>
          </ul>
        }
      />
    </FormDrawer>
  )
}

import { EditOutlined, PlusOutlined } from '@ant-design/icons'
import { Button, Card, Spin, Typography } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ErrorResult } from '../../components/ErrorResult'
import { StatusTag } from '../../components/StatusTag'
import { useLoad } from '../../hooks/useLoad'
import { listWorkflows, loadWorkflowChoices, type Workflow } from '../../services/workflows'
import { formatMoney } from '../expenses/money'
import { WorkflowDrawer } from './WorkflowDrawer'
import { approverText, ruleText } from './workflowText'

const load = () => Promise.all([listWorkflows(), loadWorkflowChoices()])

export function WorkflowsPage() {
  const { t, i18n } = useTranslation()
  const { data, error, reload } = useLoad(load)
  const [editing, setEditing] = useState<{ workflow?: Workflow }>()
  const [workflows, choices] = data ?? []

  return (
    <Card className="list-card">
      <div className="list-head">
        <Typography.Title level={1} className="list-title">
          {t('workflows.title')}
        </Typography.Title>
        {choices && !error && (
          <Button type="primary" size="large" icon={<PlusOutlined />} onClick={() => setEditing({})}>
            {t('workflows.add')}
          </Button>
        )}
      </div>
      {error ? <ErrorResult error={error} onRetry={reload} /> : !data && <Spin aria-label={t('app.loading')} />}
      {!error && workflows?.length === 0 && <p>{t('list.empty')}</p>}
      {!error && choices && workflows?.map((workflow) => (
        <section key={workflow.id} className="workflow" aria-labelledby={`workflow-${workflow.id}`}>
          <Typography.Title level={2} className="setting-title" id={`workflow-${workflow.id}`}>
            <bdi>{workflow.name}</bdi>
          </Typography.Title>
          <StatusTag
            look={workflow.isActive ? 'good' : 'off'}
            label={t(workflow.isActive ? 'workflows.inUse' : 'workflows.notInUse')}
          />
          <span className="secondary">{t('workflows.version', { number: workflow.version })}</span>
          <ul className="secondary">
            {workflow.rules.map((rule) => (
              <li key={rule.priority}>{ruleText(t, rule, choices, i18n.language)}</li>
            ))}
          </ul>
          <ol>
            {workflow.steps.map((step, index) => (
              <li key={index}>
                <strong><bdi>{approverText(t, step, choices)}</bdi></strong>
                {step.minAmount !== null && (
                  <span> — {t('workflows.onlyAbove', { amount: formatMoney(step.minAmount) })}</span>
                )}
              </li>
            ))}
          </ol>
          <Button icon={<EditOutlined />} onClick={() => setEditing({ workflow })}>
            {t('list.edit')}
          </Button>
        </section>
      ))}
      {editing && choices && (
        <WorkflowDrawer
          workflow={editing.workflow}
          choices={choices}
          onClose={(saved) => {
            setEditing(undefined)
            if (saved) reload()
          }}
        />
      )}
    </Card>
  )
}

import { DownloadOutlined, FileExcelOutlined, SaveOutlined } from '@ant-design/icons'
import { Alert, App, Button, Descriptions, Drawer, Table } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { FileButton } from '../../components/FileButton'
import { toApiError } from '../../services/apiClient'
import { importVehicles, templateUrl, type ImportIssue, type ImportResult } from '../../services/vehicleImport'

/** Checks a filled-in template first and shows what it would add. Saves only after that. */
export function ImportVehicles({ onClose }: { onClose: (saved: boolean) => void }) {
  const { t } = useTranslation()
  const { message } = App.useApp()
  const [checked, setChecked] = useState<{ file: File; result: ImportResult }>()
  const [busy, setBusy] = useState(false)
  const ready = checked !== undefined && checked.result.issues.length === 0

  const check = async (file: File) => {
    setChecked(undefined)
    setChecked({ file, result: await importVehicles(file, false) })
  }

  const save = async (file: File) => {
    setBusy(true)
    try {
      const result = await importVehicles(file, true)
      if (result.saved) {
        void message.success(t('vehicleImport.done'))
        onClose(true)
        return
      }
      setChecked({ file, result }) // Someone changed something since the check.
    } catch (caught) {
      const { code } = toApiError(caught)
      void message.error(`${t(`error.${code}.title`)}. ${t(`error.${code}.text`)}`, 8)
    }
    setBusy(false)
  }

  return (
    <Drawer
      open size={720} title={t('vehicleImport.open')} mask={{ closable: false }} closable={!busy} keyboard={!busy}
      onClose={() => onClose(false)}
      footer={ready && (
        <Button
          block size="large" type="primary" icon={<SaveOutlined />} loading={busy} onClick={() => void save(checked.file)}
        >
          {t('vehicleImport.save')}
        </Button>
      )}
    >
      <p>{t('vehicleImport.help')}</p>
      <div className="row-actions form-message">
        <Button icon={<DownloadOutlined />} href={templateUrl} download>
          {t('vehicleImport.template')}
        </Button>
        {!busy && (
          <FileButton
            type={ready ? undefined : 'primary'} icon={<FileExcelOutlined />} accept=".xlsx" saysSaved={false} onFile={check}
            label={t(checked ? 'vehicleImport.chooseAgain' : 'vehicleImport.choose')}
          />
        )}
      </div>
      {checked && (ready ? <Summary result={checked.result} /> : <Issues issues={checked.result.issues} />)}
    </Drawer>
  )
}

function Summary({ result }: { result: ImportResult }) {
  const { t } = useTranslation()
  const numbers = (['vehicles', 'drivers', 'documents', 'newEmployees', 'knownEmployees'] as const)
    .map((key) => ({ key, label: t(`vehicleImport.${key}`), children: result[key] }))
  const names = (['newCompanies', 'newVehicleTypes', 'newBranches', 'newDepartments'] as const)
    .filter((key) => result[key].length > 0)
    .map((key) => ({ key, label: t(`vehicleImport.${key}`), children: <bdi>{result[key].join(t('list.comma'))}</bdi> }))
  return (
    <>
      <Alert
        className="form-message" type="success" showIcon
        title={t('vehicleImport.ready')} description={t('vehicleImport.readyText')}
      />
      <Descriptions bordered column={1} items={[...numbers, ...names]} />
    </>
  )
}

function Issues({ issues }: { issues: ImportIssue[] }) {
  const { t } = useTranslation()
  return (
    <>
      <Alert
        className="form-message" type="error" showIcon
        title={t('vehicleImport.mistakes', { number: issues.length })} description={t('vehicleImport.mistakesText')}
      />
      <Table<ImportIssue>
        rowKey={({ sheet, row, column }) => `${sheet} ${row} ${column}`}
        scroll={{ x: true }} dataSource={issues} pagination={{ pageSize: 50, hideOnSinglePage: true, showSizeChanger: false }}
        columns={[
          { key: 'sheet', title: t('vehicleImport.sheet'), render: (_, issue) => <bdi>{issue.sheet}</bdi> },
          { key: 'row', title: t('vehicleImport.row'), dataIndex: 'row' },
          { key: 'column', title: t('vehicleImport.column'), render: (_, issue) => <bdi>{issue.column}</bdi> },
          { key: 'problem', title: t('vehicleImport.what'), render: (_, issue) => t(`vehicleImport.problem.${issue.problem}`) },
        ]}
      />
    </>
  )
}

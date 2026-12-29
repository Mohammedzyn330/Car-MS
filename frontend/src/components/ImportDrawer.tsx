import { FileExcelOutlined, SaveOutlined } from '@ant-design/icons'
import { Alert, App, Button, Drawer, Table } from 'antd'
import { useState, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { toApiError } from '../services/apiClient'
import type { ImportIssue, ImportResult } from '../services/imports'
import { FileButton } from './FileButton'

interface ImportDrawerProps<Result extends ImportResult> {
  title: string
  help: string
  /** Only checks the file, unless `save` is true. */
  upload: (file: File, save: boolean) => Promise<Result>
  /** What the file would change. */
  summary: (result: Result, checkAgain: (check: (file: File) => Promise<Result>) => void) => ReactNode
  canSave?: (result: Result) => boolean
  onClose: (saved: boolean) => void
}

/** Checks an Excel file first and shows what it would change. Saves only after that. */
export function ImportDrawer<Result extends ImportResult>(props: ImportDrawerProps<Result>) {
  const { title, help, upload, summary, canSave = () => true, onClose } = props
  const { t } = useTranslation()
  const { message } = App.useApp()
  const [checked, setChecked] = useState<{ file: File; result: Result }>()
  const [busy, setBusy] = useState(false)
  const good = checked !== undefined && checked.result.issues.length === 0
  const nothing = good && checked.result.added + checked.result.changed === 0

  const check = async (file: File) => {
    setChecked(undefined)
    setChecked({ file, result: await upload(file, false) })
  }

  const run = async (file: File, send: (file: File) => Promise<Result>) => {
    setBusy(true)
    try {
      const result = await send(file)
      if (result.saved) {
        void message.success(t('import.done'))
        onClose(true)
        return
      }
      setChecked({ file, result }) // After saving: someone changed something since the check.
    } catch (caught) {
      const { code } = toApiError(caught)
      void message.error(`${t(`error.${code}.title`)}. ${t(`error.${code}.text`)}`, 8)
    }
    setBusy(false)
  }

  return (
    <Drawer
      open size={720} title={title} mask={{ closable: false }} closable={!busy} keyboard={!busy}
      onClose={() => onClose(false)}
      footer={good && !nothing && (
        <Button
          block size="large" type="primary" icon={<SaveOutlined />} loading={busy} disabled={!canSave(checked.result)}
          onClick={() => void run(checked.file, (file) => upload(file, true))}
        >
          {t('import.save')}
        </Button>
      )}
    >
      <p>{help}</p>
      {!busy && (
        <div className="row-actions form-message">
          <FileButton
            type={good ? undefined : 'primary'} icon={<FileExcelOutlined />} accept=".xlsx" saysSaved={false} onFile={check}
            label={t(checked ? 'import.chooseAgain' : 'import.choose')}
          />
        </div>
      )}
      {good && (
        <Alert
          className="form-message" type={nothing ? 'info' : 'success'} showIcon
          title={t(nothing ? 'import.nothing' : 'import.ready')}
          description={nothing ? undefined : t('import.readyText')}
        />
      )}
      {checked && (good ? summary(checked.result, (check) => void run(checked.file, check)) : <Issues issues={checked.result.issues} />)}
    </Drawer>
  )
}

function Issues({ issues }: { issues: ImportIssue[] }) {
  const { t } = useTranslation()
  return (
    <>
      <Alert
        className="form-message" type="error" showIcon
        title={t('import.mistakes', { number: issues.length })} description={t('import.mistakesText')}
      />
      <Table<ImportIssue>
        rowKey={({ row, column }) => `${row} ${column}`}
        scroll={{ x: true }} dataSource={issues} pagination={{ pageSize: 50, hideOnSinglePage: true, showSizeChanger: false }}
        columns={[
          { key: 'row', title: t('import.row'), dataIndex: 'row' },
          { key: 'column', title: t('import.column'), render: (_, issue) => <bdi>{issue.column}</bdi> },
          { key: 'problem', title: t('import.what'), render: (_, issue) => t(`import.problem.${issue.problem}`) },
        ]}
      />
    </>
  )
}

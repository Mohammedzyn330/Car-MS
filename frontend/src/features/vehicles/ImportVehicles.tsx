import { Alert, Descriptions, Form } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ImportDrawer } from '../../components/ImportDrawer'
import { PickList } from '../../components/PickList'
import { toReference, type PickListKind } from '../../services/pickLists'
import { importTamm, type TammChoices, type TammImportResult } from '../../services/imports'

const typesOfNew = ['carTypeId', 'otherTypeId'] as const

/** Adds and updates vehicles from the vehicle list, as Tamm exports it. */
export function ImportVehicles({ onClose }: { onClose: (saved: boolean) => void }) {
  const { t, i18n } = useTranslation()
  const [choices, setChoices] = useState<TammChoices>({})

  const field = (key: keyof TammChoices, kind: PickListKind, onPicked?: (value?: number) => void) => (
    <Form.Item key={key} label={t(`import.vehicles.${key}`)} htmlFor={key} required>
      <PickList
        id={key} kind={kind} value={choices[key]}
        onChange={(value) => {
          setChoices((before) => ({ ...before, [key]: value ?? undefined }))
          onPicked?.(value ?? undefined)
        }}
      />
    </Form.Item>
  )

  const upload = (file: File, save: boolean) => {
    if (save) return importTamm(file, choices, true)
    setChoices((before) => ({ ...before, companyId: undefined })) // Another file can be of another company.
    return importTamm(file, {}, false)
  }

  return (
    <ImportDrawer
      title={t('import.vehicles.open')} help={t('import.vehicles.help')} onClose={onClose}
      upload={upload}
      canSave={({ company, added }) =>
        company !== null && (added === 0 || typesOfNew.every((key) => choices[key] !== undefined))}
      summary={(result, checkAgain) => (
        <>
          {result.recognised && result.company ? (
            <p>{t('import.vehicles.companyFound')} <strong><bdi>{toReference(result.company, i18n.language).name}</bdi></strong></p>
          ) : (
            <Form layout="vertical" size="large" component="div">
              <p className="import-new">{t('import.vehicles.companyNew')}</p>
              {/* The company decides which vehicles are missing from the file. */}
              {field('companyId', 'companies', (companyId) => checkAgain((file) => importTamm(file, { companyId }, false)))}
            </Form>
          )}
          <Summary result={result} />
          {result.added > 0 && (
            <Form layout="vertical" size="large" component="div">
              <p className="import-new">{t('import.vehicles.forNew')}</p>
              {typesOfNew.map((key) => field(key, 'vehicle-types'))}
            </Form>
          )}
        </>
      )}
    />
  )
}

function Summary({ result }: { result: TammImportResult }) {
  const { t } = useTranslation()
  const { expected, rows, missing } = result
  const numbers = (['added', 'changed', 'unchanged', 'documents'] as const)
    .map((key) => ({ key, label: t(`import.vehicles.${key}`), children: result[key] }))
  return (
    <>
      {expected !== null && expected !== rows && (
        <Alert
          className="form-message" type="warning" showIcon
          title={t('import.vehicles.incomplete', { expected, rows })} description={t('import.vehicles.incompleteText')}
        />
      )}
      {missing.length > 0 && (
        <Alert
          className="form-message" type="warning" showIcon
          title={t('import.vehicles.missing', { number: missing.length })}
          description={(
            <>
              <p>{t('import.vehicles.missingText')}</p>
              {missing.map((plate) => <div key={plate}><bdi>{plate}</bdi></div>)}
            </>
          )}
        />
      )}
      <Descriptions bordered column={1} items={numbers} />
    </>
  )
}

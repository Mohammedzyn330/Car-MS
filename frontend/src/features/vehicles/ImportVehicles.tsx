import { Alert, Descriptions, Form } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ImportDrawer } from '../../components/ImportDrawer'
import { PickList } from '../../components/PickList'
import type { PickListKind } from '../../services/pickLists'
import { importTamm, type TammChoices, type TammImportResult } from '../../services/imports'

const forNewVehicles = [
  ['branchId', 'branches'], ['departmentId', 'departments'], ['carTypeId', 'vehicle-types'], ['otherTypeId', 'vehicle-types'],
] as const satisfies [keyof TammChoices, PickListKind][]

/** Adds and updates vehicles from the vehicle list, as Tamm exports it. */
export function ImportVehicles({ onClose }: { onClose: (saved: boolean) => void }) {
  const { t } = useTranslation()
  const [choices, setChoices] = useState<TammChoices>({})

  const field = (key: keyof TammChoices, kind: PickListKind) => (
    <Form.Item key={key} label={t(`import.vehicles.${key}`)} htmlFor={key} required>
      <PickList
        id={key} kind={kind} value={choices[key]} branchId={key === 'departmentId' ? choices.branchId : undefined}
        onChange={(value) => setChoices((before) => ({
          ...before, [key]: value ?? undefined,
          ...(key === 'branchId' && { departmentId: undefined }), // It may not work for the other branch.
        }))}
      />
    </Form.Item>
  )

  return (
    <ImportDrawer
      // Another company needs another check.
      key={choices.companyId ?? 'none'}
      title={t('import.vehicles.open')} help={t('import.vehicles.help')} onClose={onClose}
      before={<Form layout="vertical" size="large" component="div">{field('companyId', 'companies')}</Form>}
      canChoose={choices.companyId !== undefined}
      upload={(file, save) => importTamm(file, save ? choices : { companyId: choices.companyId }, save)}
      canSave={({ added }) => added === 0 || forNewVehicles.every(([key]) => choices[key] !== undefined)}
      summary={(result) => (
        <>
          <Summary result={result} />
          {result.added > 0 && (
            <Form layout="vertical" size="large" component="div">
              <p className="import-new">{t('import.vehicles.forNew')}</p>
              {forNewVehicles.map(([key, kind]) => field(key, kind))}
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

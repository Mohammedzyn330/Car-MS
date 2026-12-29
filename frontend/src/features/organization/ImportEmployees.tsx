import { Descriptions } from 'antd'
import { useTranslation } from 'react-i18next'
import { ImportDrawer } from '../../components/ImportDrawer'
import { importEmployees, type EmployeeImportResult } from '../../services/imports'

/** Adds and updates people from the employee list of HR. */
export function ImportEmployees({ onClose }: { onClose: (saved: boolean) => void }) {
  const { t } = useTranslation()
  return (
    <ImportDrawer
      title={t('import.employees.open')} help={t('import.employees.help')} upload={importEmployees} onClose={onClose}
      summary={(result) => <Summary result={result} />}
    />
  )
}

function Summary({ result }: { result: EmployeeImportResult }) {
  const { t } = useTranslation()
  const numbers = (['added', 'changed', 'unchanged'] as const)
    .map((key) => ({ key, label: t(`import.employees.${key}`), children: result[key] }))
  const names = (['newCompanies', 'newBranches', 'newDepartments'] as const)
    .filter((key) => result[key].length > 0)
    .map((key) => ({ key, label: t(`import.employees.${key}`), children: <bdi>{result[key].join(t('list.comma'))}</bdi> }))
  return <Descriptions bordered column={1} items={[...numbers, ...names]} />
}

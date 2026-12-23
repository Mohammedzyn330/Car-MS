import { useTranslation } from 'react-i18next'
import { activeColumn, nameColumn, textColumn } from '../../components/columns'
import { EmailField, Field, PhoneField, SwitchField, TextField } from '../../components/fields'
import { PickList } from '../../components/PickList'
import { ResourcePage } from '../../components/ResourcePage'
import { branches, type Branch, type BranchInput } from '../../services/organization'

export function BranchesPage() {
  const { t } = useTranslation()
  return (
    <ResourcePage<Branch, BranchInput>
      resource={branches}
      title={t('branches.title')}
      addLabel={t('branches.add')}
      searchHint={t('list.searchNameCode')}
      canEdit
      columns={[
        nameColumn(t('field.name'), (b) => b.code),
        textColumn('manager', t('field.manager'), (b) => b.manager?.name),
        textColumn('phone', t('field.phone'), (b) => b.phone),
        activeColumn(t('field.status'), t('status.active'), t('status.inactive')),
      ]}
      newInput={{ isActive: true }}
      toInput={({ manager, ...branch }) => ({ ...branch, managerId: manager?.id })}
      fields={(branch) => (
        <>
          <TextField name="code" label={t('field.code')} required ltr maxLength={20} help={t('branches.codeHelp')} />
          <TextField name="name" label={t('field.name')} required maxLength={150} />
          <TextField name="address" label={t('field.address')} maxLength={300} />
          <PhoneField name="phone" label={t('field.phone')} />
          <EmailField name="email" label={t('field.email')} />
          <Field name="managerId" label={t('field.manager')}>
            <PickList kind="employees" current={branch?.manager} />
          </Field>
          <SwitchField name="isActive" label={t('status.active')} />
        </>
      )}
    />
  )
}

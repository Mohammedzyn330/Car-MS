import { useTranslation } from 'react-i18next'
import { activeColumn, nameColumn, textColumn } from '../../components/columns'
import { Field, SwitchField, TextField } from '../../components/fields'
import { ResourcePage } from '../../components/ResourcePage'
import { roles, type Role, type RoleInput } from '../../services/access'
import { PermissionPicker } from './PermissionPicker'

export function RolesPage() {
  const { t } = useTranslation()
  return (
    <ResourcePage<Role, RoleInput>
      resource={roles}
      title={t('roles.title')}
      addLabel={t('roles.add')}
      searchHint={t('roles.search')}
      canEdit
      columns={[
        nameColumn(t('field.name'), (role) => role.description ?? ''),
        textColumn('permissions', t('roles.count'), (role) => String(role.permissions.length)),
        activeColumn(t('field.status'), t('status.active'), t('status.inactive')),
      ]}
      newInput={{ permissions: [], isActive: true }}
      toInput={(role) => role}
      fields={() => (
        <>
          <TextField name="name" label={t('field.name')} required maxLength={100} />
          <TextField name="description" label={t('field.description')} maxLength={300} />
          <Field name="permissions" label={t('roles.permissions')}>
            <PermissionPicker />
          </Field>
          <SwitchField name="isActive" label={t('status.active')} help={t('roles.activeHelp')} />
        </>
      )}
    />
  )
}

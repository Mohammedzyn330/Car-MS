import { Drawer, Form, Select } from 'antd'
import { useTranslation } from 'react-i18next'
import { DatedList } from '../../components/DatedList'
import { Field } from '../../components/fields'
import { StatusTag } from '../../components/StatusTag'
import { PickList } from '../../components/PickList'
import { backups, scopeTypes, userRoles, type Backup, type BackupInput, type User, type UserRole, type UserRoleInput } from '../../services/access'
import { useCurrentSession } from '../session/SessionContext'

/** What one user may do, for which data and until when, and who stands in for them. */
export function UserAccess({ user, onClose }: { user: User; onClose: () => void }) {
  const { t } = useTranslation()
  const { email } = useCurrentSession()

  const area = ({ scopeType, branch, department }: UserRole) =>
    branch?.name ?? department?.name ?? t(`scope.${scopeType}`)

  return (
    <Drawer open title={`${t('users.access')}: ${user.employee?.name ?? user.email}`} size={620} onClose={onClose}>
      <DatedList<UserRole, UserRoleInput>
        resource={userRoles}
        ownerId={user.id}
        title={t('users.roles')}
        help={t('confirm.roleHelp')}
        tag={({ confirmation, status }) => {
          if (confirmation === 'Refused') return <StatusTag look="off" label={t('confirm.refused')} />
          return confirmation === 'Waiting' && status !== 'Ended'
            ? <StatusTag look="waiting" label={t('confirm.roleWaiting')} />
            : undefined
        }}
        addLabel={t('users.addRole')}
        cannotAdd={user.email === email ? t('error.own_role.text') : undefined}
        empty={t('users.noRoles')}
        name={(role) => role.role.name}
        detail={area}
        newInput={{ scopeType: 'All' }}
        fields={<RoleFields />}
      />
      <DatedList<Backup, BackupInput>
        resource={backups}
        ownerId={user.id}
        title={t('users.backups')}
        help={t('users.backupsHelp')}
        addLabel={t('users.addBackup')}
        empty={t('users.noBackups')}
        name={(backup) => backup.backup.name}
        newInput={{}}
        fields={
          <Field name="backupUserId" label={t('users.backup')} required>
            <PickList kind="users" />
          </Field>
        }
      />
    </Drawer>
  )
}

function RoleFields() {
  const { t } = useTranslation()
  const scope = Form.useWatch('scopeType', Form.useFormInstance<UserRoleInput>())
  return (
    <>
      <Field name="roleId" label={t('users.role')} required>
        <PickList kind="roles" />
      </Field>
      <Field name="scopeType" label={t('users.scope')} required>
        <Select options={scopeTypes.map((value) => ({ value, label: t(`scope.${value}`) }))} />
      </Field>
      {scope === 'Branch' && (
        <Field name="branchId" label={t('field.branch')} required>
          <PickList kind="branches" />
        </Field>
      )}
      {scope === 'Department' && (
        <Field name="departmentId" label={t('field.department')} required>
          <PickList kind="departments" />
        </Field>
      )}
    </>
  )
}

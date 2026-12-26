import { KeyOutlined } from '@ant-design/icons'
import { Button, Input } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { textColumn } from '../../components/columns'
import { ErrorResult } from '../../components/ErrorResult'
import { EmailField, Field, SwitchField } from '../../components/fields'
import { PickList } from '../../components/PickList'
import { ResourcePage } from '../../components/ResourcePage'
import { StatusTag } from '../../components/StatusTag'
import { useLoad } from '../../hooks/useLoad'
import { listWaitingAccess, users, type User, type UserInput } from '../../services/access'
import { useCurrentSession } from '../session/SessionContext'
import { UserAccess } from './UserAccess'
import { WaitingAccessList } from './WaitingAccessList'

export function UsersPage() {
  const { t } = useTranslation()
  const { email } = useCurrentSession()
  const waiting = useLoad(listWaitingAccess)
  const [access, setAccess] = useState<{ user: User; reload: () => void }>()

  return (
    <>
      <ResourcePage<User, UserInput>
        resource={users}
        title={t('users.title')}
        addLabel={t('users.add')}
        searchHint={t('users.search')}
        canEdit
        onSaved={waiting.reload}
        intro={(reload) => waiting.error && waiting.error.code !== 'forbidden' ? (
          <ErrorResult error={waiting.error} onRetry={waiting.reload} />
        ) : (
          <WaitingAccessList
            items={waiting.data ?? []}
            onDecided={() => {
              waiting.reload()
              reload()
            }}
          />
        )}
        columns={[
          {
            key: 'name',
            title: t('field.name'),
            render: (_, user) => (
              <>
                <strong>{user.employee?.name ?? <bdi className="long-text">{user.email}</bdi>}</strong>
                {user.employee && (
                  <div className="secondary">
                    <bdi className="long-text">{user.email}</bdi>
                  </div>
                )}
                <div className="phone-only">
                  <UserStatus user={user} />
                </div>
              </>
            ),
          },
          textColumn('roles', t('users.roles'), (user) => user.roles.join(t('list.comma')) || undefined),
          {
            key: 'status', title: t('field.status'), responsive: ['md'], // On a phone it is below the name.
            render: (_, user) => <UserStatus user={user} />,
          },
        ]}
        newInput={{ isActive: true }}
        toInput={({ email, employee, isActive }) => ({ email, employeeId: employee?.id, isActive })}
        rowActions={(user, reload) => (
          <Button icon={<KeyOutlined />} onClick={() => setAccess({ user, reload })}>
            {t('users.access')}
          </Button>
        )}
        fields={(user) => (
          <>
            <EmailField name="email" label={t('field.email')} required />
            <Field name="employeeId" label={t('users.employee')} help={t(user?.email === email ? 'error.own_employee_link.text' : 'users.employeeHelp')}>
              <PickList kind="employees" current={user?.employee} disabled={user?.email === email} />
            </Field>
            <Field
              name="temporaryPassword"
              label={t(user ? 'users.newPassword' : 'users.firstPassword')}
              help={t(user ? 'users.newPasswordHelp' : 'users.firstPasswordHelp')}
              required={!user}
            >
              <Input.Password dir="ltr" autoComplete="new-password" maxLength={256} />
            </Field>
            <SwitchField name="isActive" label={t('status.active')} help={t('users.activeHelp')} />
          </>
        )}
      />
      {access && (
        <UserAccess
          user={access.user}
          onClose={() => {
            access.reload()
            waiting.reload()
            setAccess(undefined)
          }}
        />
      )}
    </>
  )
}

function UserStatus({ user }: { user: User }) {
  const { t } = useTranslation()
  if (!user.isActive) return <StatusTag look="off" label={t('status.inactive')} />
  if (user.passwordWaiting) return <StatusTag look="waiting" label={t('confirm.passwordWaiting')} />
  if (user.isLocked) return <StatusTag look="bad" label={t('users.locked')} />
  if (user.mustChangePassword) return <StatusTag look="waiting" label={t('users.waiting')} />
  return <StatusTag look="good" label={t('status.active')} />
}

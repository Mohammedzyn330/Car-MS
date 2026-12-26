import { Card, Descriptions, Typography } from 'antd'
import { useTranslation } from 'react-i18next'
import { LanguageSwitch } from '../../components/LanguageSwitch'
import type { Language } from '../../i18n'
import { useCurrentSession } from './SessionContext'

export function ProfilePage({ onLanguage }: { onLanguage: (language: Language) => Promise<void> }) {
  const { t } = useTranslation()
  const { name, email, roles } = useCurrentSession()

  return (
    <Card className="page-card">
      <Typography.Title level={1} className="list-title">
        {t('menu.profile')}
      </Typography.Title>
      <Descriptions
        className="profile"
        colon={false}
        column={1}
        layout="vertical"
        items={[
          ...(name ? [{ key: 'name', label: t('profile.name'), children: <bdi>{name}</bdi> }] : []),
          { key: 'email', label: t('login.email'), children: <bdi className="long-text">{email}</bdi> },
          {
            key: 'roles', label: t('profile.roles'),
            children: roles.length === 0 ? t('profile.noRoles') : (
              <ul className="profile-roles">{roles.map((role) => <li key={role}><bdi>{role}</bdi></li>)}</ul>
            ),
          },
          { key: 'language', label: t('app.language'), children: <LanguageSwitch size="large" onSave={onLanguage} /> },
        ]}
      />
    </Card>
  )
}

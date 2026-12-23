import { Card, Typography } from 'antd'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import type { PageInfo } from '../../app/pages'
import { useCurrentSession } from '../session/SessionContext'

/** Big buttons to everything the user may open. */
export function HomePage({ pages }: { pages: PageInfo[] }) {
  const { t } = useTranslation()
  const { email } = useCurrentSession()

  return (
    <>
      <Typography.Title level={1} className="list-title">
        {t('home.title')}
      </Typography.Title>
      <Typography.Paragraph>
        <bdi>{email}</bdi>
      </Typography.Paragraph>
      {pages.length === 0 && <Typography.Paragraph>{t('home.noAccess')}</Typography.Paragraph>}
      <div className="home-tiles">
        {pages.map(({ path, icon, label }) => (
          <Link key={path} to={path}>
            <Card hoverable className="home-tile">
              <span className="home-icon">{icon}</span>
              {t(`menu.${label}`)}
            </Card>
          </Link>
        ))}
      </div>
    </>
  )
}

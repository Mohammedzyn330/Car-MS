import { Card, Typography } from 'antd'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { groupPages, type PageInfo } from '../../app/pages'
import { WaitingCount } from '../approvals/WaitingCount'
import { listWaitingAccess } from '../../services/access'
import { listWaiting } from '../../services/approvals'
import { useCurrentSession } from '../session/SessionContext'

/** Big buttons to everything the user may open. */
export function HomePage({ pages }: { pages: PageInfo[] }) {
  const { t } = useTranslation()
  const { name, email } = useCurrentSession()

  return (
    <>
      <section className="home-hero app-backdrop">
        <Typography.Title level={1} className="home-title">
          {t('home.title')}
        </Typography.Title>
        <bdi>{name ?? email}</bdi>
      </section>
      {pages.length === 0 && <Typography.Paragraph>{t('home.noAccess')}</Typography.Paragraph>}
      {groupPages(pages).map(({ group, pages: found }) => (
        <section key={group} aria-labelledby={`home-${group}`}>
          <Typography.Title level={2} className="home-group" id={`home-${group}`}>
            {t(`menuGroup.${group}`)}
          </Typography.Title>
          <div className="home-tiles">
            {found.map(({ path, icon, label }) => (
              <Link key={path} to={path}>
                <Card hoverable className="home-tile">
                  <span className="home-icon">{icon}</span>
                  {t(`menu.${label}`)}
                  {label === 'toApprove' && <WaitingCount load={listWaiting} />}
                  {label === 'users' && <WaitingCount load={listWaitingAccess} />}
                </Card>
              </Link>
            ))}
          </div>
        </section>
      ))}
    </>
  )
}

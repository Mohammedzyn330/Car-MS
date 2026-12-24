import { Card, Typography } from 'antd'
import type { CSSProperties } from 'react'
import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { groupPages, type PageInfo } from '../../app/pages'
import { FloatingCards } from '../../motion/FloatingCards'
import { KineticText } from '../../motion/KineticText'
import { followPointer, releasePointer } from '../../motion/pointer'
import { useCurrentSession } from '../session/SessionContext'

/** Big buttons to everything the user may open. */
export function HomePage({ pages }: { pages: PageInfo[] }) {
  const { t } = useTranslation()
  const { name, email } = useCurrentSession()

  return (
    <>
      <section className="home-hero" onPointerMove={followPointer} onPointerLeave={releasePointer}>
        <FloatingCards count={3} />
        <Typography.Title level={1} className="home-title">
          <KineticText text={t('home.title')} />
        </Typography.Title>
        <bdi>{name ?? email}</bdi>
      </section>
      {pages.length === 0 && <Typography.Paragraph>{t('home.noAccess')}</Typography.Paragraph>}
      {groupPages(pages).map(({ group, pages: found }, row) => (
        <section key={group} className={`tone-${group}`} aria-labelledby={`home-${group}`}>
          <Typography.Title level={2} className="home-group" id={`home-${group}`}>
            {t(`menuGroup.${group}`)}
          </Typography.Title>
          <div className="home-tiles">
            {found.map(({ path, icon, label }, index) => (
              <Link
                key={path} to={path} className={`home-link tone-${group}`} style={{ '--i': row * 2 + index } as CSSProperties}
                onPointerMove={followPointer} onPointerLeave={releasePointer}
              >
                <Card hoverable className="home-tile">
                  <span className="home-icon">{icon}</span>
                  {t(`menu.${label}`)}
                </Card>
              </Link>
            ))}
          </div>
        </section>
      ))}
    </>
  )
}

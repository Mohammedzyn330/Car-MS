import { HomeOutlined, IdcardOutlined } from '@ant-design/icons'
import { Button, Drawer, Layout, Menu, Result } from 'antd'
import { useTranslation } from 'react-i18next'
import { Link, Route, Routes, useLocation } from 'react-router'
import { HomePage } from '../features/home/HomePage'
import { ProfilePage } from '../features/session/ProfilePage'
import { SessionContext } from '../features/session/SessionContext'
import type { Language } from '../i18n'
import { MenuHighlight } from '../motion/MenuHighlight'
import type { Session } from '../services/authService'
import { groupPages, pagesFor, type PageInfo } from './pages'

interface SignedInAreaProps {
  session: Session
  /** The menu on a phone, which opens with the button in the header. */
  menuOpen: boolean
  onMenuClose: () => void
  onLanguage: (language: Language) => Promise<void>
}

export function SignedInArea({ session, menuOpen, onMenuClose, onLanguage }: SignedInAreaProps) {
  const { t, i18n } = useTranslation()
  const { pathname } = useLocation()
  const pages = pagesFor(session.permissions)
  const groups = groupPages(pages)
  const tone = `tone-${pages.find((page) => page.path === pathname)?.group ?? 'fleet'}`
  const toItem = ({ group, path, icon, label }: PageInfo) => ({
    key: path, icon, className: `tone-${group}`, label: <Link to={path}>{t(`menu.${label}`)}</Link>,
  })

  const menu = (
    <Menu
      mode="inline"
      selectedKeys={[pathname]}
      onClick={onMenuClose}
      items={[
        { key: '/', icon: <HomeOutlined />, label: <Link to="/">{t('menu.home')}</Link> },
        { key: '/profile', icon: <IdcardOutlined />, label: <Link to="/profile">{t('menu.profile')}</Link> },
        // Headings only help when there is more than one.
        ...(groups.length > 1
          ? groups.map(({ group, pages: found }) => ({
              key: group, type: 'group' as const, label: t(`menuGroup.${group}`), children: found.map(toItem),
            }))
          : pages.map(toItem)),
      ]}
    />
  )

  return (
    <SessionContext value={session}>
      <Layout className="app-body">
        <Layout.Sider className="app-sider" theme="light" width={272}>
          <nav aria-label={t('menu.title')}>
            <MenuHighlight selected={pathname} tone={tone} />
            {menu}
          </nav>
        </Layout.Sider>
        <Drawer
          open={menuOpen}
          title={t('menu.title')}
          placement={i18n.language === 'ar' ? 'right' : 'left'}
          size={280}
          styles={{ body: { padding: 0 } }}
          onClose={onMenuClose}
        >
          {menu}
        </Drawer>
        <Layout.Content className="app-page">
          <div key={pathname} className={`page-enter ${tone}`}>
            <Routes>
              <Route path="/" element={<HomePage pages={pages} />} />
              <Route path="/profile" element={<ProfilePage onLanguage={onLanguage} />} />
              {pages.map(({ path, element }) => (
                <Route key={path} path={path} element={element} />
              ))}
              <Route path="*" element={<NoPage />} />
            </Routes>
          </div>
        </Layout.Content>
      </Layout>
    </SessionContext>
  )
}

function NoPage() {
  const { t } = useTranslation()
  return (
    <Result
      status="404"
      title={t('error.not_found.title')}
      subTitle={t('error.not_found.text')}
      extra={
        <Link to="/">
          <Button type="primary" size="large" icon={<HomeOutlined />}>
            {t('menu.home')}
          </Button>
        </Link>
      }
    />
  )
}

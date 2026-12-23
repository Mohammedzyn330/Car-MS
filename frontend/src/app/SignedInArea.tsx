import { HomeOutlined } from '@ant-design/icons'
import { Button, Drawer, Layout, Menu, Result } from 'antd'
import { useTranslation } from 'react-i18next'
import { Link, Route, Routes, useLocation } from 'react-router'
import { HomePage } from '../features/home/HomePage'
import { SessionContext } from '../features/session/SessionContext'
import type { Session } from '../services/authService'
import { pagesFor } from './pages'

interface SignedInAreaProps {
  session: Session
  /** The menu on a phone, which opens with the button in the header. */
  menuOpen: boolean
  onMenuClose: () => void
}

export function SignedInArea({ session, menuOpen, onMenuClose }: SignedInAreaProps) {
  const { t, i18n } = useTranslation()
  const { pathname } = useLocation()
  const pages = pagesFor(session.permissions)

  const menu = (
    <Menu
      mode="inline"
      selectedKeys={[pathname]}
      onClick={onMenuClose}
      items={[
        { key: '/', icon: <HomeOutlined />, label: <Link to="/">{t('menu.home')}</Link> },
        ...pages.map(({ path, icon, label }) => ({ key: path, icon, label: <Link to={path}>{t(`menu.${label}`)}</Link> })),
      ]}
    />
  )

  return (
    <SessionContext value={session}>
      <Layout className="app-body">
        <Layout.Sider className="app-sider" theme="light" width={240}>
          <nav aria-label={t('menu.title')}>{menu}</nav>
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
          <Routes>
            <Route path="/" element={<HomePage pages={pages} />} />
            {pages.map(({ path, element }) => (
              <Route key={path} path={path} element={element} />
            ))}
            <Route path="*" element={<NoPage />} />
          </Routes>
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

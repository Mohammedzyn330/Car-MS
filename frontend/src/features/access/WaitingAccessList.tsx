import { CheckOutlined, CloseOutlined } from '@ant-design/icons'
import { App, Button, Popconfirm, Typography } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { formatDate, formatMoment } from '../../components/dates'
import { decideAccess, type WaitingAccess } from '../../services/access'
import { toApiError } from '../../services/apiClient'

/** Important roles and new passwords that wait for a second admin (decision Q47). Nothing when none wait. */
export function WaitingAccessList({ items, onDecided }: { items: WaitingAccess[]; onDecided: () => void }) {
  const { t } = useTranslation()
  const { message } = App.useApp()
  const [busy, setBusy] = useState(false)
  if (items.length === 0) return null

  const decide = async (item: WaitingAccess, confirm: boolean) => {
    setBusy(true)
    try {
      await decideAccess(item, confirm)
      void message.success(t(confirm ? 'confirm.confirmed' : 'confirm.stopped'))
    } catch (caught) {
      void message.error(t(`error.${toApiError(caught).code}.text`), 8)
    } finally {
      setBusy(false)
      onDecided()
    }
  }

  return (
    <section className="question dated-list" aria-labelledby="waiting-access">
      <Typography.Title level={2} className="drawer-heading" id="waiting-access">{t('confirm.title')}</Typography.Title>
      <p className="secondary">{t('confirm.help')}</p>
      <ul>
        {items.map((item) => (
          <li key={`${item.kind}${item.id}`}>
            <div className="dated-text">
              <strong><bdi className="long-text">{item.user}</bdi></strong>
              <What item={item} />
              <div className="secondary">
                {t('confirm.askedBy')} <bdi className="long-text">{item.askedBy ?? t('audit.system')}</bdi>
                {' · '}<bdi>{formatMoment(item.askedAt)}</bdi>
              </div>
              {!item.mayConfirm && <div className="secondary">{t(item.isMine ? 'confirm.youAsked' : 'confirm.forYou')}</div>}
            </div>
            <div className="row-actions">
              {item.mayConfirm && (
                <Popconfirm
                  title={t('confirm.question')} description={t(`confirm.effect.${item.kind}`)}
                  okText={t('confirm.confirm')} cancelText={t('form.cancel')}
                  okButtonProps={{ size: 'middle' }} cancelButtonProps={{ size: 'middle' }}
                  onConfirm={() => decide(item, true)}
                >
                  <Button type="primary" icon={<CheckOutlined />} disabled={busy}>{t('confirm.confirm')}</Button>
                </Popconfirm>
              )}
              {(item.mayConfirm || item.isMine) && (
                <Popconfirm
                  title={t(item.isMine ? 'confirm.takeBackQuestion' : 'confirm.refuseQuestion')}
                  okText={t(item.isMine ? 'confirm.takeBack' : 'confirm.refuse')} cancelText={t('form.cancel')}
                  okButtonProps={{ size: 'middle', danger: true }} cancelButtonProps={{ size: 'middle' }}
                  onConfirm={() => decide(item, false)}
                >
                  <Button danger icon={<CloseOutlined />} disabled={busy}>
                    {t(item.isMine ? 'confirm.takeBack' : 'confirm.refuse')}
                  </Button>
                </Popconfirm>
              )}
            </div>
          </li>
        ))}
      </ul>
    </section>
  )
}

function What({ item }: { item: WaitingAccess }) {
  const { t } = useTranslation()
  if (item.kind === 'Password') return <div>{t('confirm.newPassword')}</div>
  return (
    <>
      <div>
        {t('users.role')}: <bdi>{item.role}</bdi>
        {' · '}<bdi>{item.area ?? (item.scopeType && t(`scope.${item.scopeType}`))}</bdi>
      </div>
      {item.validFrom && (
        <div className="secondary">
          {t('period.from')} <bdi>{formatDate(item.validFrom)}</bdi>{' '}
          {item.validTo ? <>{t('period.to')} <bdi>{formatDate(item.validTo)}</bdi></> : t('period.noEnd')}
        </div>
      )}
    </>
  )
}

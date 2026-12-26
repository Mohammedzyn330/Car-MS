import { useTranslation } from 'react-i18next'
import { useLoad } from '../../hooks/useLoad'
import { listWaiting } from '../../services/approvals'

/** Shows how many requests wait, on the home page (decision Q30). When it cannot be loaded, the page itself says why. */
export function WaitingCount() {
  const { t } = useTranslation()
  const { data } = useLoad(listWaiting)
  if (!data?.length) return null
  return <span className="waiting-count">{t('approvals.count', { number: data.length })}</span>
}

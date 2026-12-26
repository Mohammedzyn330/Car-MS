import { useTranslation } from 'react-i18next'
import { useLoad } from '../../hooks/useLoad'

/** Shows how much waits, on the home page (decision Q30). When it cannot be loaded, the page itself says why. */
export function WaitingCount({ load }: { load: () => Promise<unknown[]> }) {
  const { t } = useTranslation()
  const { data } = useLoad(load)
  if (!data?.length) return null
  return <span className="waiting-count">{t('approvals.count', { number: data.length })}</span>
}

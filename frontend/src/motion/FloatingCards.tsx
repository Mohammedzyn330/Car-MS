import { CarOutlined, CheckCircleFilled, FileTextOutlined, SafetyCertificateOutlined, WalletOutlined } from '@ant-design/icons'

const cards = [
  { Icon: CarOutlined, tone: 'fleet' },
  { Icon: FileTextOutlined, tone: 'company' },
  { Icon: WalletOutlined, tone: 'gold' },
  { Icon: SafetyCertificateOutlined, tone: 'admin' },
  { Icon: CheckCircleFilled, tone: 'fleet' },
]

/** Solid 3D cards that float in space. Only decoration, so without words or numbers. */
export function FloatingCards({ count = cards.length }: { count?: number }) {
  return (
    <div className="floating" aria-hidden="true">
      {cards.slice(0, count).map(({ Icon, tone }, index) => (
        <span key={index} className={`floating-card floating-${index + 1} tone-${tone}`}>
          <span className="floating-face"><Icon /></span>
        </span>
      ))}
    </div>
  )
}

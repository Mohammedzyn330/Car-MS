import { CheckCircleFilled, ClockCircleFilled, CloseCircleFilled, EditFilled, StopOutlined } from '@ant-design/icons'
import { Tag } from 'antd'

const looks = {
  good: { color: 'success', iconColor: '#237804', icon: <CheckCircleFilled /> },
  waiting: { color: 'warning', iconColor: '#ad4e00', icon: <ClockCircleFilled /> },
  bad: { color: 'error', iconColor: '#cf1322', icon: <CloseCircleFilled /> },
  info: { color: 'processing', iconColor: '#0958d9', icon: <EditFilled /> },
  off: { color: 'default', iconColor: '#595959', icon: <StopOutlined /> },
}

/** Always a colour, an icon and a word, so nobody depends on the colour alone. */
export function StatusTag({ look, label }: { look: keyof typeof looks; label: string }) {
  const { color, icon, iconColor } = looks[look]
  return (
    // Dark words on the pale colour are easy to read, also in the sun.
    <Tag color={color} style={{ color: '#1f1f1f' }} className="status-tag">
      <span style={{ color: iconColor }}>{icon}</span> {label}
    </Tag>
  )
}

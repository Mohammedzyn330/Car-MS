import { EditOutlined } from '@ant-design/icons'
import { Button, Card, Spin, Typography } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ErrorResult } from '../../components/ErrorResult'
import { NumberField, SwitchField } from '../../components/fields'
import { FormDrawer } from '../../components/FormDrawer'
import { StatusTag } from '../../components/StatusTag'
import { useLoad } from '../../hooks/useLoad'
import { loadSettings, saveSetting, type Setting } from '../../services/settings'

/** The dots in the keys have a meaning in the text files, so each setting has a short name there. */
const texts = {
  'Vat.Rate': 'vatRate',
  'Advance.MaxAmount': 'advanceMax',
  'Advance.SettlementDays': 'advanceDays',
  'Advance.RestrictWhenOverdue': 'advanceOverdue',
  'Approval.SeparatePayerFromApprover': 'separatePayer',
} as const

export function SettingsPage() {
  const { t } = useTranslation()
  const { data, error, reload } = useLoad(loadSettings)
  const [editing, setEditing] = useState<Setting>()

  return (
    <Card className="list-card">
      <div className="list-head">
        <Typography.Title level={1} className="list-title">
          {t('settings.title')}
        </Typography.Title>
      </div>
      {error ? <ErrorResult error={error} onRetry={reload} /> : !data && <Spin aria-label={t('app.loading')} />}
      {!error && data?.map((setting) => (
        <section key={setting.key} className="setting" aria-labelledby={setting.key}>
          <div className="setting-text">
            <Typography.Title level={2} className="setting-title" id={setting.key}>
              {t(`settings.${texts[setting.key]}.title`)}
            </Typography.Title>
            <div className="secondary">{t(`settings.${texts[setting.key]}.help`)}</div>
          </div>
          <SettingValue setting={setting} />
          <Button icon={<EditOutlined />} onClick={() => setEditing(setting)}>
            {t('list.edit')}
          </Button>
        </section>
      ))}
      {editing && (
        <SettingForm
          setting={editing}
          onClose={(saved) => {
            setEditing(undefined)
            if (saved) reload()
          }}
        />
      )}
    </Card>
  )
}

function SettingValue({ setting: { key, value, valueType } }: { setting: Setting }) {
  const { t } = useTranslation()
  if (value === null) return <StatusTag look="waiting" label={t('settings.notSet')} />
  if (valueType === 'Boolean') {
    return <StatusTag look={value === 'true' ? 'good' : 'off'} label={t(value === 'true' ? 'settings.on' : 'settings.off')} />
  }
  const number = Number(value).toLocaleString('en')
  return (
    <strong className="setting-value">
      <bdi>{key === 'Vat.Rate' ? `${number}%` : number}</bdi>
    </strong>
  )
}

function SettingForm({ setting, onClose }: { setting: Setting; onClose: (saved: boolean) => void }) {
  const { t } = useTranslation()
  const { value, valueType, required, min, max, decimals } = setting
  const label = t(`settings.${texts[setting.key]}.title`)
  const help = t(`settings.${texts[setting.key]}.help`)
  const isSwitch = valueType === 'Boolean'

  return (
    <FormDrawer<{ value: number | boolean | null }>
      title={t('list.edit')}
      initial={{ value: isSwitch ? value === 'true' : value === null ? null : Number(value) }}
      onSave={(input) => saveSetting(setting, input.value === null ? null : String(input.value))}
      onClose={onClose}
    >
      {isSwitch ? (
        <SwitchField name="value" label={label} help={help} />
      ) : (
        <NumberField name="value" label={label} help={help} required={required} min={min} max={max} decimals={decimals} />
      )}
    </FormDrawer>
  )
}

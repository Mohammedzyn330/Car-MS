import { Drawer, Spin } from 'antd'
import { useCallback } from 'react'
import { useTranslation } from 'react-i18next'
import { ErrorResult } from '../../components/ErrorResult'
import { TextField } from '../../components/fields'
import { FormDrawer } from '../../components/FormDrawer'
import { useLoad } from '../../hooks/useLoad'
import { getVendorBank, saveVendorBank, type Vendor, type VendorBankInput } from '../../services/organization'

export function VendorBankForm({ vendor, onClose }: { vendor: Vendor; onClose: () => void }) {
  const { t } = useTranslation()
  const { data: bank, error, loading, reload } = useLoad(useCallback(() => getVendorBank(vendor.id), [vendor.id]))
  const title = `${t('vendors.bank')}: ${vendor.name}`

  if (loading || error) {
    return (
      <Drawer open title={title} size={520} onClose={onClose}>
        {error ? <ErrorResult error={error} onRetry={reload} /> : <Spin />}
      </Drawer>
    )
  }

  return (
    <FormDrawer<VendorBankInput>
      title={title}
      initial={bank ?? {}}
      onSave={(input) => saveVendorBank(vendor.id, input, bank?.rowVersion)}
      onClose={onClose}
    >
      <TextField name="bankName" label={t('field.bankName')} required maxLength={150} />
      <TextField name="accountName" label={t('field.accountName')} required maxLength={150} />
      <TextField name="iban" label={t('field.iban')} required ltr maxLength={50} help={t('vendors.ibanHelp')} />
    </FormDrawer>
  )
}

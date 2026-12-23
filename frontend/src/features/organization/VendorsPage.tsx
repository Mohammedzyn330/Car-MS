import { BankOutlined } from '@ant-design/icons'
import { Button, Select } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { activeColumn, nameColumn, textColumn } from '../../components/columns'
import { EmailField, Field, PhoneField, SwitchField, TextField } from '../../components/fields'
import { ResourcePage } from '../../components/ResourcePage'
import { vendors, vendorTypes, type Vendor, type VendorInput } from '../../services/organization'
import { useCan } from '../session/SessionContext'
import { VendorBankForm } from './VendorBankForm'

export function VendorsPage() {
  const { t } = useTranslation()
  const canEdit = useCan('admin.masters.manage')
  const canSeeBank = useCan('vendor.bank.manage')
  const [bankOf, setBankOf] = useState<Vendor>()

  return (
    <>
      <ResourcePage<Vendor, VendorInput>
        resource={vendors}
        title={t('vendors.title')}
        addLabel={t('vendors.add')}
        searchHint={t('vendors.search')}
        canEdit={canEdit}
        columns={[
          nameColumn(t('field.name'), (v) => v.code),
          textColumn('type', t('field.type'), (v) => t(`vendorType.${v.type}`)),
          textColumn('phone', t('field.phone'), (v) => v.phone),
          textColumn('vat', t('field.vatNumber'), (v) => v.vatNumber),
          activeColumn(t('field.status'), t('status.active'), t('status.inactive')),
        ]}
        newInput={{ type: 'Workshop', isActive: true }}
        toInput={(vendor) => vendor}
        rowActions={
          canSeeBank
            ? (vendor) => (
                <Button icon={<BankOutlined />} onClick={() => setBankOf(vendor)}>
                  {t('vendors.bank')}
                </Button>
              )
            : undefined
        }
        fields={() => (
          <>
            <TextField name="code" label={t('field.code')} required ltr maxLength={20} />
            <TextField name="name" label={t('field.name')} required maxLength={150} />
            <Field name="type" label={t('field.type')} required>
              <Select options={vendorTypes.map((value) => ({ value, label: t(`vendorType.${value}`) }))} />
            </Field>
            <TextField
              name="vatNumber"
              label={t('field.vatNumber')}
              ltr
              inputMode="numeric"
              maxLength={15}
              rules={[{ pattern: /^3[0-9]{13}3$/, message: t('vendors.vatWrong') }]}
            />
            <TextField name="contactName" label={t('field.contactName')} maxLength={150} />
            <PhoneField name="phone" label={t('field.phone')} />
            <EmailField name="email" label={t('field.email')} />
            <SwitchField name="isActive" label={t('status.active')} />
          </>
        )}
      />
      {bankOf && <VendorBankForm vendor={bankOf} onClose={() => setBankOf(undefined)} />}
    </>
  )
}

import { EditOutlined, PaperClipOutlined, PlusOutlined, ReloadOutlined, UploadOutlined } from '@ant-design/icons'
import { Button, Drawer, Form, Select, Spin, Typography } from 'antd'
import { useCallback, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { DateField } from '../../components/DateField'
import { companyToday, formatDate } from '../../components/dates'
import { ErrorResult } from '../../components/ErrorResult'
import { Field, TextField } from '../../components/fields'
import { FileButton } from '../../components/FileButton'
import { FormDrawer } from '../../components/FormDrawer'
import { PickList } from '../../components/PickList'
import { StatusTag } from '../../components/StatusTag'
import { useLoad } from '../../hooks/useLoad'
import {
  addDocument, correctDocument, documentFileUrl, documentTypes, listDocuments, uploadDocumentFile, type Vehicle,
  type VehicleDocument, type VehicleDocumentInput,
} from '../../services/vehicles'
import { useCan } from '../session/SessionContext'

const looks = { Valid: 'good', Expired: 'bad', Replaced: 'off' } as const

type Editing = { action: 'add' } | { action: 'renew' | 'correct'; document: VehicleDocument }

/** The documents of one vehicle. A renewal adds a new one; the old one stays in the list. */
export function VehicleDocuments({ vehicle, onClose }: { vehicle: Vehicle; onClose: () => void }) {
  const { t } = useTranslation()
  const canManage = useCan('vehicle.documents.manage')
  const [editing, setEditing] = useState<Editing>()
  const { data, error, loading, reload } = useLoad(useCallback(() => listDocuments(vehicle.id), [vehicle.id]))

  return (
    <Drawer open size={620} onClose={onClose} title={<bdi>{`${vehicle.plateNumber} · ${vehicle.brand} ${vehicle.model}`}</bdi>}>
      <section className="dated-list">
        <div className="list-head">
          <Typography.Title level={2} className="section-title">
            {t('documents.title')}
          </Typography.Title>
          {canManage && (
            <Button type="primary" icon={<PlusOutlined />} onClick={() => setEditing({ action: 'add' })}>
              {t('documents.add')}
            </Button>
          )}
        </div>
        {error && <ErrorResult error={error} onRetry={reload} />}
        {loading && !data && <Spin />}
        {data?.length === 0 && <p>{t('documents.empty')}</p>}
        <ul>
          {data?.map((document) => (
            <li key={document.id}>
              <div className="dated-text">
                <strong>{document.name ?? t(`documentType.${document.type}`)}</strong>{' '}
                <StatusTag look={looks[document.status]} label={t(`documentStatus.${document.status}`)} />
                <div>
                  {t('documents.expires')} <bdi>{formatDate(document.expiryDate)}</bdi>
                </div>
                <div className="secondary long-text">
                  {[document.provider, document.reference, document.responsibleEmployee?.name].map(
                    (text, index) =>
                      text && (
                        <div key={index}>
                          <bdi>{text}</bdi>
                        </div>
                      ),
                  )}
                </div>
              </div>
              <div className="row-actions">
                {document.fileName && (
                  <Button icon={<PaperClipOutlined />} href={documentFileUrl(vehicle.id, document.id)} download>
                    {t('files.open')}
                  </Button>
                )}
              {canManage && document.status !== 'Replaced' && (
                <>
                  <FileButton
                    icon={<UploadOutlined />} accept="application/pdf,image/jpeg,image/png"
                    label={t(document.fileName ? 'files.replace' : 'files.add')}
                    onFile={async (file) => {
                      await uploadDocumentFile(vehicle.id, document.id, file)
                      reload()
                    }}
                  />
                  <Button icon={<ReloadOutlined />} onClick={() => setEditing({ action: 'renew', document })}>
                    {t('documents.renew')}
                  </Button>
                  <Button icon={<EditOutlined />} onClick={() => setEditing({ action: 'correct', document })}>
                    {t('documents.correct')}
                  </Button>
                </>
              )}
              </div>
            </li>
          ))}
        </ul>
      </section>

      {editing && (
        <FormDrawer<VehicleDocumentInput>
          title={t(`documents.${editing.action}`)}
          initial={toInput(editing)}
          onSave={(input) =>
            editing.action === 'correct'
              ? correctDocument(vehicle.id, editing.document, input)
              : addDocument(vehicle.id, input)
          }
          onClose={(saved) => {
            setEditing(undefined)
            if (saved) reload()
          }}
        >
          <DocumentFields editing={editing} />
        </FormDrawer>
      )}
    </Drawer>
  )
}

/** A renewal starts with what usually stays the same. The number and the days are new. */
function toInput(editing: Editing): Partial<VehicleDocumentInput> {
  if (editing.action === 'add') return {}
  const { type, name, provider, reference, issueDate, expiryDate, responsibleEmployee } = editing.document
  const same = { type, name, provider, responsibleEmployeeId: responsibleEmployee?.id }
  return editing.action === 'renew' ? same : { ...same, reference, issueDate, expiryDate }
}

function DocumentFields({ editing }: { editing: Editing }) {
  const { t } = useTranslation()
  const type = Form.useWatch('type', Form.useFormInstance<VehicleDocumentInput>())
  const document = editing.action === 'add' ? undefined : editing.document
  const renewing = editing.action === 'renew'

  return (
    <>
      <Field
        name="type" label={t('documents.type')} required
        help={editing.action === 'correct' ? undefined : t('documents.keepsOld')}
      >
        <Select
          disabled={renewing} // Another kind would not replace the old document.
          placeholder={t('form.choose')}
          options={documentTypes.map((value) => ({ value, label: t(`documentType.${value}`) }))}
        />
      </Field>
      {type === 'Other' && <TextField name="name" label={t('documents.name')} required maxLength={100} />}
      <DateField name="expiryDate" label={t('documents.expiryDate')} required />
      <DateField name="issueDate" label={t('documents.issueDate')} max={companyToday()} />
      <TextField name="reference" label={t('documents.reference')} ltr maxLength={100} />
      <TextField name="provider" label={t('documents.provider')} maxLength={150} />
      <Field name="responsibleEmployeeId" label={t('documents.responsible')}>
        <PickList kind="employees" current={document?.responsibleEmployee} />
      </Field>
    </>
  )
}

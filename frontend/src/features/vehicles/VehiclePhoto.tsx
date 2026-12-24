import { CameraOutlined } from '@ant-design/icons'
import { Drawer } from 'antd'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { FileButton } from '../../components/FileButton'
import { photoUrl, uploadPhoto, vehicles, type Vehicle } from '../../services/vehicles'
import { useCan } from '../session/SessionContext'

export function VehiclePhoto({ vehicle, onClose }: { vehicle: Vehicle; onClose: () => void }) {
  const { t } = useTranslation()
  const canEdit = useCan('vehicle.manage')
  const [photoFileId, setPhotoFileId] = useState(vehicle.photoFileId)
  const name = `${vehicle.plateNumber} · ${vehicle.brand} ${vehicle.model}`

  const send = async (file: File) => {
    await uploadPhoto(vehicle.id, file)
    // The list tells the number of the new file.
    const page = await vehicles.list({ search: vehicle.vehicleNo, page: 1, pageSize: 1, includeInactive: true })
    setPhotoFileId(page.items[0]?.photoFileId ?? null)
  }

  return (
    <Drawer open size={620} onClose={onClose} title={<bdi>{name}</bdi>}>
      {photoFileId === null ? (
        <p>{t('vehicles.noPhoto')}</p>
      ) : (
        <img className="vehicle-photo" src={photoUrl({ id: vehicle.id, photoFileId })} alt={name} />
      )}
      {canEdit && (
        <FileButton
          type="primary" icon={<CameraOutlined />} accept="image/jpeg,image/png"
          label={t(photoFileId === null ? 'vehicles.addPhoto' : 'vehicles.replacePhoto')} onFile={send}
        />
      )}
    </Drawer>
  )
}

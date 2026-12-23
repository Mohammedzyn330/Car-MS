import { Select } from 'antd'
import { useCallback, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useDelayed } from '../hooks/useDelayed'
import { useLoad } from '../hooks/useLoad'
import { loadPickList, type PickListKind, type Reference } from '../services/pickLists'

interface PickListProps {
  kind: PickListKind
  /** The saved choice. It may be inactive now, so it may not be in the list any more. */
  current?: Reference | null
  /** Only departments of this branch. */
  branchId?: number
  // Set by the form.
  id?: string
  value?: number | null
  onChange?: (value: number | null) => void
}

/** Chooses another record by name, and searches on the server. */
export function PickList({ kind, current, branchId, id, value, onChange }: PickListProps) {
  const { t } = useTranslation()
  const [search, setSearch] = useState('')
  const delayedSearch = useDelayed(search)
  const [chosen, setChosen] = useState(current)
  const { data, loading, error } = useLoad(
    useCallback(() => loadPickList(kind, delayedSearch, branchId), [kind, delayedSearch, branchId]),
  )

  const items = data ?? []
  const missing = chosen && chosen.id === value && !items.some((item) => item.id === chosen.id) ? [chosen] : []

  return (
    <Select<number>
      id={id}
      value={value ?? undefined}
      onChange={(next: number | undefined) => {
        setChosen(items.find((item) => item.id === next))
        setSearch('')
        onChange?.(next ?? null)
      }}
      options={[...missing, ...items].map((item) => ({ value: item.id, label: item.name }))}
      showSearch={{ filterOption: false, searchValue: search, onSearch: setSearch }}
      allowClear
      loading={loading}
      placeholder={t('form.choose')}
      notFoundContent={error ? t(`error.${error.code}.text`) : loading ? t('app.loading') : t('form.nothingFound')}
    />
  )
}

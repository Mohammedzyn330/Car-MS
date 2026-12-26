import { Select } from 'antd'
import { useCallback, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useDelayed } from '../hooks/useDelayed'
import { useLoad } from '../hooks/useLoad'
import { loadPickList, type PickItem, type PickListKind, type Reference } from '../services/pickLists'

interface PickListProps {
  kind: PickListKind
  /** The saved choice. It may be inactive now, so it may not be in the list any more. */
  current?: Reference | null
  /** Only departments of this branch. */
  branchId?: number
  disabled?: boolean
  // Set by the form.
  id?: string
  value?: number | null
  onChange?: (value: number | null) => void
  /** The whole choice, for a form that needs more than the id. */
  onPick?: (item: PickItem | undefined) => void
}

/** Chooses another record by name, and searches on the server. */
export function PickList({ kind, current, branchId, disabled, id, value, onChange, onPick }: PickListProps) {
  const { t, i18n } = useTranslation()
  const { language } = i18n
  const [search, setSearch] = useState('')
  const delayedSearch = useDelayed(search)
  const [chosen, setChosen] = useState(current)
  const { data, loading, error } = useLoad(
    useCallback(
      () => loadPickList(kind, delayedSearch, language, branchId),
      [kind, delayedSearch, language, branchId],
    ),
  )

  const items = data ?? []
  const missing = chosen && chosen.id === value && !items.some((item) => item.id === chosen.id) ? [chosen] : []

  return (
    <Select<number>
      id={id}
      disabled={disabled}
      value={value ?? undefined}
      onChange={(next: number | undefined) => {
        const item = items.find(({ id }) => id === next)
        setChosen(item)
        onPick?.(item)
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

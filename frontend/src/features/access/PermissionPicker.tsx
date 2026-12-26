import { Button, Checkbox } from 'antd'
import { useTranslation } from 'react-i18next'
import { groupNames, permissionGroups, toKey } from './permissions'

interface PermissionPickerProps {
  // Set by the form.
  value?: string[]
  onChange?: (value: string[]) => void
}

/** Ticks what a role may do. Keeps permissions it does not know, so an old screen never removes a new one. */
export function PermissionPicker({ value = [], onChange }: PermissionPickerProps) {
  const { t } = useTranslation()

  const set = (keys: string[], ticked: boolean) =>
    onChange?.([...value.filter((key) => !keys.includes(key)), ...(ticked ? keys : [])])

  return (
    <>
      {groupNames.map((group) => {
        const names = permissionGroups[group]
        const keys = names.map(toKey)
        const all = keys.every((key) => value.includes(key))
        return (
          <fieldset key={group} className="permission-group">
            <legend>{t(`permissionGroup.${group}`)}</legend>
            <Button type="link" size="small" onClick={() => set(keys, !all)}>
              {t(all ? 'roles.none' : 'roles.all')}
            </Button>
            {names.map((name) => (
              <Checkbox
                key={name}
                checked={value.includes(toKey(name))}
                onChange={(event) => set([toKey(name)], event.target.checked)}
              >
                {t(`permission.${name}`)}
              </Checkbox>
            ))}
          </fieldset>
        )
      })}
    </>
  )
}

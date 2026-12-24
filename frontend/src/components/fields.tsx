import { Form, Input, InputNumber, Switch, type FormItemProps } from 'antd'
import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'

export interface FieldProps {
  name: string
  label: string
  required?: boolean
  help?: string
  rules?: FormItemProps['rules']
}

/** Any form control with its label and, if needed, the "required" check. */
export function Field({ name, label, required, help, rules = [], children }: FieldProps & { children: ReactNode }) {
  const { t } = useTranslation()
  return (
    <Form.Item
      name={name}
      label={label}
      extra={help}
      rules={[...(required ? [{ required: true, message: t('form.required') }] : []), ...rules]}
    >
      {children}
    </Form.Item>
  )
}

interface TextFieldProps extends FieldProps {
  maxLength: number
  /** For codes, numbers and emails, which read left to right in Arabic too. */
  ltr?: boolean
  /** The letters decide the direction, as in a list. For text that mixes numbers and letters, such as a plate. */
  mixed?: boolean
  inputMode?: 'text' | 'tel' | 'email' | 'numeric' | 'decimal'
}

export function TextField({ maxLength, ltr, mixed, inputMode, required, rules = [], ...field }: TextFieldProps) {
  const { t } = useTranslation()
  const notBlank = required ? [{ whitespace: true, message: t('form.required') }] : []
  return (
    <Field {...field} required={required} rules={[...notBlank, ...rules]}>
      <Input maxLength={maxLength} dir={ltr ? 'ltr' : mixed ? 'auto' : undefined} inputMode={inputMode} autoComplete="off" />
    </Field>
  )
}

interface NumberFieldProps extends FieldProps {
  min: number
  max: number
  /** Digits after the point. None for a whole number. */
  decimals?: number
  onEdit?: () => void
}

/**
 * A number, typed with the number keys of a phone. A wrong number is refused with a message. The limits are not given to
 * the input, because it would quietly change 150 to 100, and nobody would notice that something else was saved.
 */
export function NumberField({ min, max, decimals = 0, onEdit, rules = [], ...field }: NumberFieldProps) {
  const { t } = useTranslation()
  const allowed = (value: number) => value >= min && value <= max && Number(value.toFixed(decimals)) === value
  const message = t(decimals > 0 ? 'form.numberWrong' : 'form.wholeNumberWrong', {
    min, max: decimals > 0 ? max.toLocaleString('en') : max, decimals,
  })
  const limits = {
    validator: (_: unknown, value: number | null | undefined) =>
      value == null || allowed(value) ? Promise.resolve() : Promise.reject(new Error(message)),
  }
  return (
    <Field {...field} rules={[limits, ...rules]}>
      <InputNumber
        className="wide-input"
        controls={false}
        inputMode={decimals > 0 ? 'decimal' : 'numeric'}
        onChange={onEdit}
      />
    </Field>
  )
}

export function PhoneField(props: FieldProps) {
  const { t } = useTranslation()
  return (
    <TextField
      {...props}
      ltr
      inputMode="tel"
      maxLength={20}
      rules={[{ pattern: /^\+?[0-9 ]{8,20}$/, message: t('form.phoneWrong') }]}
    />
  )
}

export function EmailField(props: FieldProps) {
  const { t } = useTranslation()
  return (
    <TextField {...props} ltr inputMode="email" maxLength={256} rules={[{ type: 'email', message: t('login.emailWrong') }]} />
  )
}

export function SwitchField({ name, label, help }: { name: string; label: string; help?: string }) {
  return (
    <Form.Item name={name} label={label} extra={help} valuePropName="checked">
      <Switch />
    </Form.Item>
  )
}

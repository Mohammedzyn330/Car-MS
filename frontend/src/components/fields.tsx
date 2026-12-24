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

/** A whole number, typed with the number keys of a phone. */
export function NumberField({ min, max, onEdit, ...field }: FieldProps & { min: number; max: number; onEdit?: () => void }) {
  return (
    <Field {...field}>
      <InputNumber className="wide-input" min={min} max={max} precision={0} controls={false} inputMode="numeric" onChange={onEdit} />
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

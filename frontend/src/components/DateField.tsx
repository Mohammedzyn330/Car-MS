import { DatePicker } from 'antd'
import dayjs from 'dayjs'
import 'dayjs/locale/ar'
import { Field, type FieldProps } from './fields'
import { DATE_FORMAT } from './dates'

interface DateInputProps {
  /** The first day that can be chosen. */
  min?: string
  /** The last day that can be chosen. */
  max?: string
  placeholder?: string
  // Set by the form.
  id?: string
  value?: string | null
  onChange?: (value: string | null) => void
}

export function DateInput({ min, max, placeholder, id, value, onChange }: DateInputProps) {
  return (
    <DatePicker
      id={id}
      placeholder={placeholder}
      aria-label={placeholder}
      className="date-input"
      format={DATE_FORMAT}
      inputReadOnly // No keyboard on a phone; the user taps the day.
      showNow={false} // It would choose the day of the computer, not of the company.
      minDate={min ? dayjs(min) : undefined}
      maxDate={max ? dayjs(max) : undefined}
      value={value ? dayjs(value) : null}
      onChange={(day) => onChange?.(day ? day.format('YYYY-MM-DD') : null)}
    />
  )
}

/** The form gets the day as text, for example 2026-12-31, so no time zone can move it. */
export function DateField({ min, max, ...field }: FieldProps & { min?: string; max?: string }) {
  return (
    <Field {...field}>
      <DateInput min={min} max={max} />
    </Field>
  )
}

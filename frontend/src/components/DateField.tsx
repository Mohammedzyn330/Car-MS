import { DatePicker } from 'antd'
import dayjs from 'dayjs'
import 'dayjs/locale/ar'
import { Field, type FieldProps } from './fields'
import { DATE_FORMAT } from './dates'

interface DateInputProps {
  /** The first day that can be chosen. */
  min?: string
  // Set by the form.
  id?: string
  value?: string | null
  onChange?: (value: string | null) => void
}

function DateInput({ min, id, value, onChange }: DateInputProps) {
  return (
    <DatePicker
      id={id}
      className="date-input"
      format={DATE_FORMAT}
      inputReadOnly // No keyboard on a phone; the user taps the day.
      showNow={false} // It would choose the day of the computer, not of the company.
      minDate={min ? dayjs(min) : undefined}
      value={value ? dayjs(value) : null}
      onChange={(day) => onChange?.(day ? day.format('YYYY-MM-DD') : null)}
    />
  )
}

/** The form gets the day as text, for example 2026-12-31, so no time zone can move it. */
export function DateField({ min, ...field }: FieldProps & { min?: string }) {
  return (
    <Field {...field}>
      <DateInput min={min} />
    </Field>
  )
}

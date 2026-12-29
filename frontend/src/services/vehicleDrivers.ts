import { z } from 'zod'
import { request } from './apiClient'
import { lookupSchema, referenceSchema } from './pickLists'
import { toQuery, type Page } from './resource'

const driverSchema = z.object({ id: z.number(), name: z.string(), employeeNo: z.string() })
export type Driver = z.infer<typeof driverSchema>

const vehicleDriverSchema = z.object({
  id: z.number(), plateNumber: z.string(), brand: z.string(), model: z.string(), year: z.number(),
  company: lookupSchema.nullable(), branch: referenceSchema.nullable(), driver: driverSchema.nullable(), driverLeft: z.boolean(),
  suggested: driverSchema.nullable(),
})
export type VehicleDriver = z.infer<typeof vehicleDriverSchema>
export interface VehicleDriverInput { employeeId: number }

const page = z.object({ items: z.array(vehicleDriverSchema), total: z.number() })

export const listVehicleDrivers = (
  query: { search: string; needsDriver: boolean; page: number; pageSize: number },
): Promise<Page<VehicleDriver>> => request(`/api/vehicles/drivers?${toQuery(query)}`, { parse: (body) => page.parse(body) })

/** Makes this employee the main driver from today. The driver before stays in the history. */
export const setDriver = (vehicleId: number, input: VehicleDriverInput): Promise<void> =>
  request(`/api/vehicles/${vehicleId}/driver`, { method: 'PUT', body: input, parse: () => undefined })

import { trainTypeLabel } from './schedules'

export type ResourceKey = 'stations' | 'traintypes' | 'trains' | 'routes' | 'routestations' | 'schedules' | 'journeys' | 'journeystops' | 'fares'
export type RailwayRow = { id: number; [key: string]: unknown }
export type Lookups = Partial<Record<ResourceKey, Map<number, RailwayRow>>>
type Choice = { value: string | number; label: string }
export type Field = {
  key: string
  label: string
  type?: 'number' | 'date' | 'time' | 'datetime-local'
  lookup?: ResourceKey
  choices?: Choice[]
  optional?: boolean
  defaultValue?: string | number
  maxLength?: number
  min?: number
  max?: number
  step?: number
}
type Resource = {
  title: string
  singular: string
  fields: Field[]
  columns?: string[]
}

const journeyStatuses = [
  { value: 0, label: 'مجدولة' },
  { value: 1, label: 'قيد السير' },
  { value: 2, label: 'مكتملة' },
  { value: 3, label: 'ملغاة' },
]
const travelClasses = ['FirstAirConditioned', 'SecondAirConditioned', 'ThirdAirConditioned', 'ThirdVentilated', 'Vip', 'Talgo', 'Sleeper']
  .map((value) => ({ value, label: trainTypeLabel(value) }))

const trainType: Field = { key: 'trainTypeId', label: 'نوع القطار', lookup: 'traintypes' }
const train: Field = { key: 'trainId', label: 'القطار', lookup: 'trains' }
const route: Field = { key: 'routeId', label: 'المسار', lookup: 'routes' }
const station: Field = { key: 'stationId', label: 'المحطة', lookup: 'stations' }
const origin: Field = { key: 'originStationId', label: 'محطة القيام', lookup: 'stations' }
const destination: Field = { key: 'destinationStationId', label: 'محطة الوصول', lookup: 'stations' }
const order: Field = { key: 'stopOrder', label: 'ترتيب المحطة', type: 'number', min: 1 }
const price: Field = { key: 'price', label: 'السعر (ج.م.)', type: 'number', min: 0, max: 99999999.99, step: 0.01 }

export const resources: Record<ResourceKey, Resource> = {
  stations: {
    title: 'المحطات المسجلة', singular: 'محطة',
    fields: [
      { key: 'name', label: 'المحطة', maxLength: 100 },
      { key: 'city', label: 'المحافظة', optional: true, maxLength: 100 },
    ],
  },
  traintypes: {
    title: 'أنواع القطارات', singular: 'نوع قطار',
    fields: [
      { key: 'name', label: 'اسم النوع', maxLength: 50 },
      { key: 'description', label: 'الوصف', optional: true, maxLength: 250 },
    ],
  },
  trains: {
    title: 'القطارات', singular: 'قطار',
    fields: [
      { key: 'trainNumber', label: 'رقم القطار', maxLength: 20 },
      trainType,
      { key: 'capacity', label: 'السعة', type: 'number', min: 1, optional: true },
    ],
  },
  routes: {
    title: 'المسارات', singular: 'مسار',
    fields: [{ key: 'name', label: 'اسم المسار', maxLength: 100 }],
  },
  routestations: {
    title: 'محطات المسارات', singular: 'محطة مسار',
    fields: [route, station, order],
  },
  schedules: {
    title: 'الجداول الدورية', singular: 'جدول دوري',
    fields: [
      train, origin, destination,
      { key: 'departureTime', label: 'وقت القيام', type: 'time', step: 1 },
      { key: 'arrivalTime', label: 'وقت الوصول', type: 'time', step: 1 },
      { key: 'arrivalDayOffset', label: 'يوم الوصول', choices: [{ value: 0, label: 'نفس اليوم' }, { value: 1, label: 'اليوم التالي' }], defaultValue: 0 },
      { key: 'scheduleKind', label: 'نوع الجدول', defaultValue: 'RecurringTemplate', maxLength: 50 },
    ],
    columns: ['trainId', 'originStationId', 'destinationStationId', 'departureTime', 'arrivalTime', 'arrivalDayOffset'],
  },
  journeys: {
    title: 'الرحلات المؤرخة', singular: 'رحلة',
    fields: [
      train, route,
      { key: 'journeyDate', label: 'تاريخ الرحلة', type: 'date' },
      { key: 'status', label: 'الحالة', choices: journeyStatuses, defaultValue: 0 },
    ],
  },
  journeystops: {
    title: 'محطات الرحلات', singular: 'توقف',
    fields: [
      { key: 'journeyId', label: 'الرحلة', lookup: 'journeys' },
      station, order,
      { key: 'scheduledArrival', label: 'الوصول (UTC)', type: 'datetime-local', optional: true, step: 1 },
      { key: 'scheduledDeparture', label: 'المغادرة (UTC)', type: 'datetime-local', optional: true, step: 1 },
    ],
  },
  fares: {
    title: 'تعريفات الأسعار', singular: 'تعريفة',
    fields: [
      trainType, origin, destination,
      { key: 'travelClass', label: 'الدرجة', choices: travelClasses },
      price,
      { ...price, key: 'priceMax', label: 'الحد الأقصى للسعر (ج.م.)', optional: true },
    ],
  },
}

export type ManagementSection = 'stations' | 'fleet' | 'schedules'
export const managementSections: Record<ManagementSection, ResourceKey[]> = {
  stations: ['stations'],
  fleet: ['trains', 'traintypes', 'routes', 'routestations'],
  schedules: ['schedules', 'journeys', 'journeystops', 'fares'],
}

export function rowLabel(key: ResourceKey, row: RailwayRow, lookups: Lookups): string {
  if (key === 'trains') return String(row.trainNumber)
  if (key === 'journeys') {
    const trainRow = lookups.trains?.get(Number(row.trainId))
    const number = trainRow ? rowLabel('trains', trainRow, lookups) : row.trainId
    return `قطار ${number} · ${row.journeyDate} · #${row.id}`
  }
  return String(row.name ?? `#${row.id}`)
}

export function displayField(field: Field, row: RailwayRow, lookups: Lookups): string {
  const value = row[field.key]
  if (value === undefined) {
    if (field.key === 'originStationId') return (row.originStation as { name: string } | undefined)?.name ?? '—'
    if (field.key === 'destinationStationId') return (row.destinationStation as { name: string } | undefined)?.name ?? '—'
  }
  if (value === null || value === undefined || value === '') return '—'
  if (field.lookup) {
    const related = lookups[field.lookup]?.get(Number(value))
    return related ? rowLabel(field.lookup, related, lookups) : `#${value}`
  }
  const label = field.choices?.find((choice) => String(choice.value) === String(value))?.label
  if (label) return label
  if (field.type === 'datetime-local') return String(value).slice(0, 19).replace('T', ' ')
  if (field.type === 'time') return String(value).slice(0, 5)
  return String(value)
}

const apiRoot = (import.meta.env.VITE_API_BASE_URL ?? '/api').replace(/\/$/, '')

const messages: Record<string, string> = {
  'This journey has active tickets.': 'لا يمكن إلغاء رحلة لها تذاكر سارية.',
  'Stops cannot be changed for a journey with tickets.': 'لا يمكن تعديل محطات رحلة لها تذاكر مسجلة.',
  'Stops cannot be changed for a past or non-scheduled journey.': 'يمكن تعديل محطات الرحلات المجدولة التي لم تبدأ فقط.',
  'Scheduled stop times must be in the future.': 'أدخل موعد توقف في المستقبل.',
  "Scheduled times must follow the journey's stop order.": 'رتّب أوقات التوقف حسب ترتيب المحطات.',
  "The station must belong to the journey's route.": 'اختر محطة على مسار الرحلة.',
  'Supply a scheduled arrival or departure.': 'أدخل وقت الوصول أو المغادرة.',
  'The new capacity would exclude a reserved seat.': 'السعة الجديدة لا تتسع لجميع المقاعد المحجوزة.',
  'A same-day arrival must be after departure.': 'يجب أن يكون الوصول بعد القيام عند اختيار نفس اليوم.',
  'Railway data is being updated. Try again.': 'يجري تحديث بيانات الشبكة. حاول مرة أخرى.',
  'Seats are being updated. Try again.': 'يجري تحديث المقاعد. حاول مرة أخرى.',
}

export async function railwayRequest(path: string, options: RequestInit = {}) {
  const response = await fetch(`${apiRoot}/${path}`, {
    ...options,
    headers: {
      Authorization: `Bearer ${sessionStorage.getItem('trains.accessToken') ?? ''}`,
      ...(options.body ? { 'Content-Type': 'application/json' } : {}),
    },
  })
  if (response.ok) return response
  const message = (await response.text()).trim()
  if (messages[message]) throw new Error(messages[message])
  if (response.status === 401) throw new Error('انتهت جلسة الدخول. سجّل الدخول مرة أخرى.')
  if (response.status === 403) throw new Error('هذا الإجراء متاح لمدير النظام فقط.')
  if (response.status === 404) throw new Error('هذا السجل غير موجود أو تم حذفه.')
  if (response.status === 409) throw new Error('يتعارض هذا الإجراء مع سجل مكرر أو بيانات مرتبطة به.')
  if (response.status === 400) throw new Error('راجع البيانات المدخلة وتأكد من صحة الحقول والقيم المرتبطة.')
  throw new Error('تعذّر إتمام الطلب. حاول مرة أخرى.')
}

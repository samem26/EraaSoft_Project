export type ScheduleStation = {
  id: number
  name: string
}

export type Schedule = {
  id: number
  trainId: number
  trainNumber: string
  trainType: string
  originStation: ScheduleStation
  destinationStation: ScheduleStation
  departureTime: string
  arrivalTime: string
  arrivalDayOffset: number
}

export type TimetableStatus = 'loading' | 'ready' | 'error'

const apiRoot = (import.meta.env.VITE_API_BASE_URL ?? '/api').replace(/\/$/, '')

export async function getSchedules(signal: AbortSignal): Promise<Schedule[]> {
  const response = await fetch(`${apiRoot}/schedules`, { signal })
  if (!response.ok) throw new Error('Could not load schedules.')
  const schedules: Schedule[] = await response.json()
  if (!Array.isArray(schedules)) throw new Error('Unexpected schedule response.')
  return schedules
}

const trainTypeLabels = new Map([
  ['firstairconditioned', 'أولى مكيفة'],
  ['secondairconditioned', 'ثانية مكيفة'],
  ['thirdairconditioned', 'ثالثة مكيفة'],
  ['thirdventilated', 'ثالثة تهوية'],
  ['sleeper', 'نوم'],
  ['talgo', 'تالجو'],
  ['vip', 'VIP'],
  ['russian', 'روسي'],
  ['russian ac', 'روسي مكيف'],
  ['spanish ac', 'إسباني مكيف'],
  ['ordinary', 'عادي'],
])

export function trainTypeLabel(name: string) {
  return trainTypeLabels.get(name.toLowerCase()) ?? name
}

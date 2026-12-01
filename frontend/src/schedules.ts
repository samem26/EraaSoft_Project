import firstAirConditioned from '@schedules/FirstAirConditioned.json'
import secondAirConditioned from '@schedules/SecondAirConditioned.json'
import sleeper from '@schedules/Sleeper.json'
import talgo from '@schedules/Talgo.json'
import thirdAirConditioned from '@schedules/ThirdAirConditioned.json'
import thirdVentilated from '@schedules/ThirdVentilated.json'
import vip from '@schedules/Vip.json'

export type Schedule = {
  trainNumber: string
  trainType: string
  originStation: string
  departureTime: string
  destinationStation: string
  arrivalTime: string
  scheduleKind: string
  intermediateStopsIncluded: boolean
}

type ScheduleFile = { journeys: Schedule[] }

export const schedules = [
  firstAirConditioned,
  secondAirConditioned,
  sleeper,
  talgo,
  thirdAirConditioned,
  thirdVentilated,
  vip,
].flatMap((file) => (file as ScheduleFile).journeys)

export const stations = [...new Set(schedules.flatMap((schedule) => [schedule.originStation, schedule.destinationStation]))]
  .sort((a, b) => a.localeCompare(b, 'ar'))

export const scheduleTypes: Record<string, string> = {
  FirstAirConditioned: 'أولى مكيفة',
  SecondAirConditioned: 'ثانية مكيفة',
  Sleeper: 'نوم',
  Talgo: 'تالجو',
  ThirdAirConditioned: 'ثالثة مكيفة',
  ThirdVentilated: 'ثالثة تهوية',
  Vip: 'VIP',
}

export const sourceUpdatedAt = [
  firstAirConditioned,
  secondAirConditioned,
  sleeper,
  talgo,
  thirdAirConditioned,
  thirdVentilated,
  vip,
].reduce((latest, file) => {
  const retrievedAt = (file as { source: { retrievedAt: string } }).source.retrievedAt
  return retrievedAt > latest ? retrievedAt : latest
}, '0000-00-00')

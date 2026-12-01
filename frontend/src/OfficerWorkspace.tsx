import { useState, type FormEvent } from 'react'
import { ClipboardList, MapPin } from 'lucide-react'
import { trainTypeLabel } from './schedules'
import { useWorkspaceData, WorkspaceDataMessage, WorkspaceTable } from './WorkspaceData'
import { dateInEgypt, errorText, statusLabel, timeInEgypt, workspaceAlert, workspaceRequest } from './workspaceApi'

type Station = { id: number; name: string; city: string | null }
type EventType = 'Arrival' | 'Departure' | 'Passage'
type StationJourney = {
  journeyId: number
  journeyDate: string
  trainNumber: string
  trainType: string
  station: string
  status: string
  scheduledArrival: string | null
  scheduledDeparture: string | null
  expectedArrival: string | null
  expectedDeparture: string | null
  actualArrival: string | null
  actualDeparture: string | null
  events: EventType[]
  availableEvents: EventType[]
}
type StationReport = {
  id: number
  journeyId: number
  journeyDate: string
  trainNumber: string
  station: string
  eventType: EventType
  occurredAt: string
  reportedAt: string
}

const eventLabels: Record<EventType, string> = { Arrival: 'وصول', Departure: 'مغادرة', Passage: 'مرور' }

export default function OfficerWorkspace() {
  const assignment = useWorkspaceData<{ station: Station | null }>('station-officer/station')
  const station = assignment.data?.station
  const [date, setDate] = useState(dateInEgypt)
  const stationJourneys = useWorkspaceData<StationJourney[]>(station && date ? `station-officer/journeys?date=${date}` : null)
  const [selectedId, setSelectedId] = useState<number | null>(null)
  const [eventType, setEventType] = useState<EventType | ''>('')
  const [saving, setSaving] = useState(false)
  const selected = stationJourneys.data?.find((journey) => journey.journeyId === selectedId)

  async function reportEvent(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (saving || !selected || !eventType || !selected.availableEvents.includes(eventType)) return

    setSaving(true)
    try {
      const confirmation = await workspaceAlert.fire({
        icon: 'question',
        title: `تسجيل ${eventLabels[eventType]} القطار ${selected.trainNumber}`,
        text: `ستُسجَّل الملاحظة الآن في محطة ${selected.station}.`,
        showCancelButton: true,
        confirmButtonText: 'تسجيل الحدث',
      })
      if (!confirmation.isConfirmed) return

      await workspaceRequest('station-officer/reports', {
        method: 'POST',
        body: JSON.stringify({ journeyId: selected.journeyId, eventType }),
      })
      setSelectedId(null)
      setEventType('')
      await workspaceAlert.fire({ icon: 'success', title: 'تم تسجيل الحدث' })
    } catch (reason) {
      await workspaceAlert.fire({ icon: 'error', title: 'تعذّر تسجيل الحدث', text: errorText(reason) })
    } finally {
      setSaving(false)
      stationJourneys.reload()
    }
  }

  return <>
    {!assignment.data ? <section className="workspace-data-panel">
      <WorkspaceDataMessage error={assignment.error} retry={assignment.reload} />
    </section> : <section className="workspace-welcome workspace-officer-welcome">
      <div>
        <p>المحطة المسندة</p>
        <h2>{station?.name ?? 'لم تُسند محطة إلى حسابك'}</h2>
        {station?.city && <span>{station.city}</span>}
        {!station && <span>يجب إسناد محطة إلى حسابك لعرض الرحلات وتسجيل الأحداث.</span>}
      </div>
      <MapPin size={47} strokeWidth={1.3} aria-hidden="true" />
    </section>}

    {station && <section className="workspace-data-panel">
      <header>
        <div><h2>الرحلات في محطة {station.name}</h2><p>المواعيد بتوقيت القاهرة</p></div>
        <label className="workspace-dashboard-date">تاريخ المحطة
          <input type="date" value={date} disabled={saving} onChange={(event) => {
            setDate(event.target.value)
            setSelectedId(null)
            setEventType('')
          }} />
        </label>
      </header>
      {!date ? <WorkspaceDataMessage empty="اختر تاريخًا لعرض الرحلات." />
        : !stationJourneys.data ? <WorkspaceDataMessage error={stationJourneys.error} retry={stationJourneys.reload} />
        : stationJourneys.data.length === 0 ? <WorkspaceDataMessage empty="لا توجد رحلات مؤرخة لهذه المحطة في اليوم المحدد." />
        : <WorkspaceTable label="رحلات المحطة" columns={['القطار', 'تاريخ الرحلة', 'الوصول', 'المغادرة', 'الحالة', 'أحداث المحطة']}>
          {stationJourneys.data.map((journey) => <tr key={journey.journeyId}>
            <td><bdi>{journey.trainNumber}</bdi> · {trainTypeLabel(journey.trainType)}</td>
            <td><bdi>{journey.journeyDate}</bdi></td>
            <td><StopTimes scheduled={journey.scheduledArrival} expected={journey.expectedArrival} actual={journey.actualArrival} /></td>
            <td><StopTimes scheduled={journey.scheduledDeparture} expected={journey.expectedDeparture} actual={journey.actualDeparture} /></td>
            <td>{statusLabel(journey.status)}</td>
            <td>
              {journey.events.length > 0 && <div className="workspace-event-summary">{journey.events.map((item) => eventLabels[item] ?? item).join('، ')}</div>}
              {journey.availableEvents.length > 0
                ? <button type="button" className="workspace-public-link" disabled={saving} aria-expanded={selectedId === journey.journeyId}
                  onClick={() => {
                    setSelectedId(journey.journeyId)
                    setEventType('')
                  }}><ClipboardList size={15} /> تسجيل حدث</button>
                : journey.events.length === 0 && '—'}
            </td>
          </tr>)}
        </WorkspaceTable>}
    </section>}

    {selected && selected.availableEvents.length > 0 && <section className="workspace-data-panel">
      <header><div><h2>تسجيل حدث للقطار <bdi>{selected.trainNumber}</bdi></h2><p>{selected.station} · {selected.journeyDate}</p></div></header>
      <form className="workspace-dashboard-form" onSubmit={(event) => void reportEvent(event)}>
        <label>نوع الحدث
          <select required disabled={saving} value={eventType} onChange={(event) => setEventType(event.target.value as EventType | '')}>
            <option value="">اختر الحدث</option>
            {selected.availableEvents.map((item) => <option key={item} value={item}>{eventLabels[item]}</option>)}
          </select>
        </label>
        <button className="workspace-primary-button" type="submit" disabled={saving || !eventType}>
          <ClipboardList size={16} /> {saving ? 'جارٍ التسجيل…' : 'تسجيل الحدث'}
        </button>
      </form>
    </section>}
  </>
}

function StopTimes({ scheduled, expected, actual }: { scheduled: string | null; expected: string | null; actual: string | null }) {
  return <div className="workspace-stop-times">
    <span>مجدول <bdi>{timeInEgypt(scheduled)}</bdi></span>
    <span>متوقع <bdi>{timeInEgypt(expected)}</bdi></span>
    <span>فعلي <bdi>{timeInEgypt(actual)}</bdi></span>
  </div>
}

export function OfficerReports() {
  const reports = useWorkspaceData<StationReport[]>('station-officer/reports')

  return <section className="workspace-data-panel">
    <header><div><h2>التقارير السابقة</h2><p>الأوقات بتوقيت القاهرة</p></div></header>
    {!reports.data ? <WorkspaceDataMessage error={reports.error} retry={reports.reload} />
      : reports.data.length === 0 ? <WorkspaceDataMessage empty="لم تسجّل أي تقارير حتى الآن." />
      : <WorkspaceTable label="تقارير المحطة" columns={['القطار', 'الرحلة', 'المحطة', 'الحدث', 'وقت الملاحظة', 'وقت تسجيل التقرير']}>
        {reports.data.map((report) => <tr key={report.id}>
          <td><bdi>{report.trainNumber}</bdi></td>
          <td><bdi>#{report.journeyId} · {report.journeyDate}</bdi></td>
          <td>{report.station}</td>
          <td>{eventLabels[report.eventType] ?? report.eventType}</td>
          <td>{timeInEgypt(report.occurredAt)}</td>
          <td>{timeInEgypt(report.reportedAt)}</td>
        </tr>)}
      </WorkspaceTable>}
  </section>
}

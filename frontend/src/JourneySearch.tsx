import { useState, type FormEvent } from 'react'
import { Search, Ticket } from 'lucide-react'
import { trainTypeLabel, type ScheduleStation } from './schedules'
import { useWorkspaceData, WorkspaceDataMessage, WorkspaceTable } from './WorkspaceData'
import { dateInEgypt, errorText, money, statusLabel, timeInEgypt, workspaceAlert, workspaceMessage, workspaceRequest } from './workspaceApi'

type SearchFields = { originStationId: string; destinationStationId: string; date: string }
type Journey = {
  journeyId: number
  journeyDate: string
  trainNumber: string
  trainType: string
  originStation: string
  destinationStation: string
  scheduledDeparture: string | null
  scheduledArrival: string | null
  status: string
}
type Fare = { travelClass: string; price: number; priceMax: number | null }
type BookingOptions = {
  capacity: number | null
  fares: Fare[]
  reservedSeatNumbers: number[]
  unavailableReason: string | null
}
type BookingResult = {
  bookingId: number
  ticketId: number
  price: number
  bookingStatus: string
  paymentStatus: string
}

export default function JourneySearch({ onBookings }: { onBookings: () => void }) {
  const [fields, setFields] = useState<SearchFields>(() => ({ originStationId: '', destinationStationId: '', date: dateInEgypt() }))
  const [search, setSearch] = useState<SearchFields | null>(null)
  const [selected, setSelected] = useState<Journey | null>(null)
  const stations = useWorkspaceData<ScheduleStation[]>('stations')
  const results = useWorkspaceData<Journey[]>(search ? `journeys/search?${new URLSearchParams(search)}` : null)
  const stationOptions = [...(stations.data ?? [])].sort((left, right) => left.name.localeCompare(right.name, 'ar'))

  function changeField(field: keyof SearchFields, value: string) {
    setFields({ ...fields, [field]: value })
    setSearch(null)
    setSelected(null)
  }

  function findJourneys(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (fields.originStationId === fields.destinationStationId) return
    setSelected(null)
    setSearch(fields)
    results.reload()
  }

  return <>
    <section className="workspace-data-panel">
      <header><div><h2>محطتا القيام والوصول</h2><p>اختر تاريخ بدء الرحلة للبحث عن قطار متاح للحجز.</p></div></header>
      {!stations.data ? <WorkspaceDataMessage error={stations.error} retry={stations.reload} />
        : stations.data.length === 0 ? <WorkspaceDataMessage empty="لا توجد محطات مسجّلة." />
        : <form className="workspace-dashboard-form" onSubmit={findJourneys}>
          <label>محطة القيام
            <select required value={fields.originStationId} onChange={(event) => changeField('originStationId', event.target.value)}>
              <option value="">اختر محطة القيام</option>
              {stationOptions.map((station) => <option key={station.id} value={station.id}>{station.name}</option>)}
            </select>
          </label>
          <label>محطة الوصول
            <select required value={fields.destinationStationId} onChange={(event) => changeField('destinationStationId', event.target.value)}>
              <option value="">اختر محطة الوصول</option>
              {stationOptions.map((station) => <option key={station.id} value={station.id} disabled={String(station.id) === fields.originStationId}>{station.name}</option>)}
            </select>
          </label>
          <label>تاريخ الرحلة
            <input required type="date" value={fields.date} onChange={(event) => changeField('date', event.target.value)} />
          </label>
          <button className="workspace-primary-button" type="submit" disabled={!fields.originStationId || !fields.destinationStationId ||
            fields.originStationId === fields.destinationStationId || !fields.date}><Search size={16} /> بحث</button>
        </form>}
    </section>

    {search && <section className="workspace-data-panel">
      <header><h2>الرحلات المؤرخة</h2></header>
      {!results.data ? <WorkspaceDataMessage error={results.error} retry={results.reload} />
        : results.data.length === 0 ? <WorkspaceDataMessage empty="لا توجد رحلات مؤرخة بين المحطتين في هذا التاريخ." />
        : <WorkspaceTable label="نتائج البحث" columns={['القطار', 'المقطع', 'القيام المجدول', 'الوصول المجدول', 'الحالة', 'الحجز']}>
          {results.data.map((journey) => <tr key={journey.journeyId}>
            <td><bdi>{journey.trainNumber}</bdi> · {trainTypeLabel(journey.trainType)}</td>
            <td>{journey.originStation} ← {journey.destinationStation}</td>
            <td>{timeInEgypt(journey.scheduledDeparture)}</td>
            <td>{timeInEgypt(journey.scheduledArrival)}</td>
            <td>{statusLabel(journey.status)}</td>
            <td><button type="button" className="workspace-public-link" aria-expanded={selected?.journeyId === journey.journeyId}
              onClick={() => setSelected(journey)}><Ticket size={15} /> الأسعار والمقاعد</button></td>
          </tr>)}
        </WorkspaceTable>}
    </section>}

    {selected && search && <JourneyBooking key={selected.journeyId} journey={selected} search={search} onBookings={onBookings} />}
  </>
}

const seatsPerPage = 50

function JourneyBooking({ journey, search, onBookings }: { journey: Journey; search: SearchFields; onBookings: () => void }) {
  const { originStationId, destinationStationId } = search
  const params = new URLSearchParams({ originStationId, destinationStationId })
  const options = useWorkspaceData<BookingOptions>(`journeys/${journey.journeyId}/availability?${params}`)
  const [travelClass, setTravelClass] = useState('')
  const [seatNumber, setSeatNumber] = useState(0)
  const [page, setPage] = useState(0)
  const [saving, setSaving] = useState(false)
  const data = options.data
  const selectedFare = data?.fares.find((fare) => fare.travelClass === travelClass)
  const reserved = new Set(data?.reservedSeatNumbers)
  const capacity = data?.capacity ?? 0
  const firstSeat = page * seatsPerPage + 1
  const lastSeat = Math.min(firstSeat + seatsPerPage - 1, capacity)
  const availableSeats: number[] = []
  for (let number = firstSeat; number <= lastSeat; number++) {
    if (!reserved.has(number)) availableSeats.push(number)
  }

  function changeSeatPage(nextPage: number) {
    setPage(nextPage)
    setSeatNumber(0)
  }

  async function book(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (saving || !data || data.unavailableReason || !selectedFare || !availableSeats.includes(seatNumber)) return

    setSaving(true)
    let result: BookingResult
    try {
      const response = await workspaceRequest('bookings', {
        method: 'POST',
        body: JSON.stringify({
          journeyId: journey.journeyId,
          originStationId: Number(originStationId),
          destinationStationId: Number(destinationStationId),
          travelClass,
          seatNumber,
        }),
      })
      result = await response.json() as BookingResult
    } catch (reason) {
      await workspaceAlert.fire({ icon: 'error', title: 'تعذّر إنشاء الحجز', text: errorText(reason) })
      return
    } finally {
      setSaving(false)
      setSeatNumber(0)
      setPage(0)
      options.reload()
    }

    const feedback = await workspaceAlert.fire({
      icon: 'success',
      title: `تم إنشاء الحجز رقم ${result.bookingId}`,
      text: `التذكرة رقم ${result.ticketId} · ${money(result.price)} · الحجز ${statusLabel(result.bookingStatus)} · الدفع ${statusLabel(result.paymentStatus)}`,
      confirmButtonText: 'عرض حجوزاتي',
      showCancelButton: true,
      cancelButtonText: 'إغلاق',
    })
    if (feedback.isConfirmed) onBookings()
  }

  return <section className="workspace-data-panel">
    <header>
      <div><h2>قطار <bdi>{journey.trainNumber}</bdi> · {journey.journeyDate}</h2><p>{journey.originStation} ← {journey.destinationStation}</p></div>
      <button className="workspace-public-link" type="button" disabled={saving} onClick={() => {
        setSeatNumber(0)
        setPage(0)
        options.reload()
      }}>تحديث التوفر</button>
    </header>
    {!data ? <WorkspaceDataMessage error={options.error} retry={options.reload} /> : <>
      {data.fares.length > 0 && <WorkspaceTable label="التعريفات لهذا المقطع" columns={['درجة السفر', 'سعر الحجز', 'الحد الأقصى المسجّل']}>
        {data.fares.map((fare) => <tr key={fare.travelClass}>
          <td>{trainTypeLabel(fare.travelClass)}</td><td>{money(fare.price)}</td><td>{fare.priceMax === null ? '—' : money(fare.priceMax)}</td>
        </tr>)}
      </WorkspaceTable>}
      {data.capacity === null && data.unavailableReason !== 'Train capacity is unknown for this journey.' &&
        <p className="workspace-panel-footer">سعة القطار غير مسجّلة.</p>}
      {data.fares.length === 0 && data.unavailableReason !== 'Fare not found for this journey segment and travel class.' &&
        <p className="workspace-panel-footer">لا توجد تعريفة متاحة لهذا المقطع.</p>}
      {data.unavailableReason ? <WorkspaceDataMessage empty={workspaceMessage(data.unavailableReason)} />
        : <form className="workspace-dashboard-form" onSubmit={(event) => void book(event)}>
          <label>درجة السفر
            <select required disabled={saving} value={selectedFare?.travelClass ?? ''} onChange={(event) => setTravelClass(event.target.value)}>
              <option value="">اختر الدرجة</option>
              {data.fares.map((fare) => <option key={fare.travelClass} value={fare.travelClass}>{trainTypeLabel(fare.travelClass)}</option>)}
            </select>
          </label>
          <label>رقم المقعد
            <select required disabled={saving || availableSeats.length === 0} value={seatNumber} onChange={(event) => setSeatNumber(Number(event.target.value))}>
              <option value={0} disabled>{availableSeats.length ? 'اختر المقعد' : 'لا توجد مقاعد متاحة في هذه المجموعة'}</option>
              {availableSeats.map((number) => <option key={number} value={number}>{number}</option>)}
            </select>
          </label>
          {capacity > seatsPerPage && <div className="workspace-dashboard-tools">
            <button className="workspace-public-link" type="button" disabled={saving || page === 0} onClick={() => changeSeatPage(page - 1)}>المقاعد السابقة</button>
            <span>{firstSeat}–{lastSeat}</span>
            <button className="workspace-public-link" type="button" disabled={saving || lastSeat >= capacity} onClick={() => changeSeatPage(page + 1)}>المقاعد التالية</button>
          </div>}
          <button className="workspace-primary-button" type="submit" disabled={saving || !selectedFare || !availableSeats.includes(seatNumber)}>
            <Ticket size={16} /> {saving ? 'جارٍ الحجز…' : selectedFare ? `احجز مقابل ${money(selectedFare.price)}` : 'احجز المقعد'}
          </button>
        </form>}
    </>}
  </section>
}

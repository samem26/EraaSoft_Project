import { useState } from 'react'
import { Check, FileText } from 'lucide-react'
import { trainTypeLabel } from './schedules'
import { useWorkspaceData, WorkspaceDataMessage, WorkspaceTable } from './WorkspaceData'
import { errorText, money, statusLabel, timeInEgypt, workspaceAlert, workspaceRequest } from './workspaceApi'

type Booking = { id: number; bookingDate: string; totalAmount: number; status: string }
type BookingSummary = Booking & { ticketCount: number; paymentStatuses: string[] }
type BookingDetails = Booking & { canCancel: boolean; tickets: Ticket[]; payments: Payment[] }
type Ticket = {
  id: number
  bookingId: number
  journeyId: number
  journeyDate: string
  trainNumber: string
  originStation: string
  destinationStation: string
  seatNumber: number
  travelClass: string
  isCancelled: boolean
  pricePaid: number
}
type Payment = { id: number; bookingId: number; amount: number; status: string; paidAt: string | null }
type Notification = { id: number; message: string; createdAt: string; isRead: boolean; journeyId: number | null }

const historicalClassLabels: Record<string, string> = { First: 'الدرجة الأولى', Second: 'الدرجة الثانية', Third: 'الدرجة الثالثة' }

export function BookingHistory() {
  const [selectedId, setSelectedId] = useState<number | null>(null)
  const [cancelling, setCancelling] = useState(false)
  const bookings = useWorkspaceData<BookingSummary[]>('bookings')
  const details = useWorkspaceData<BookingDetails>(selectedId === null ? null : `bookings/${selectedId}`)

  async function cancelBooking(booking: BookingDetails) {
    if (cancelling || !booking.canCancel) return

    setCancelling(true)
    try {
      const confirmation = await workspaceAlert.fire({
        icon: 'warning',
        title: `إلغاء الحجز رقم ${booking.id}؟`,
        text: 'سيؤدي الإلغاء إلى إلغاء التذاكر المرتبطة بهذا الحجز.',
        showCancelButton: true,
        confirmButtonText: 'إلغاء الحجز',
        cancelButtonText: 'الاحتفاظ بالحجز',
      })
      if (!confirmation.isConfirmed) return

      await workspaceRequest(`bookings/${booking.id}/cancel`, { method: 'POST' })
      await workspaceAlert.fire({ icon: 'success', title: 'تم إلغاء الحجز' })
    } catch (reason) {
      await workspaceAlert.fire({ icon: 'error', title: 'تعذّر إلغاء الحجز', text: errorText(reason) })
    } finally {
      setCancelling(false)
      bookings.reload()
      details.reload()
    }
  }

  return <>
    <section className="workspace-data-panel">
      <header><h2>سجل الحجوزات</h2></header>
      {!bookings.data ? <WorkspaceDataMessage error={bookings.error} retry={bookings.reload} />
        : bookings.data.length === 0 ? <WorkspaceDataMessage empty="لا توجد حجوزات في حسابك حتى الآن." />
        : <WorkspaceTable label="حجوزاتي" columns={['الحجز', 'وقت الحجز', 'المبلغ', 'الحالة', 'التذاكر', 'الدفع', 'التفاصيل']}>
          {bookings.data.map((booking) => <tr key={booking.id}>
            <td><bdi>#{booking.id}</bdi></td><td>{timeInEgypt(booking.bookingDate)}</td><td>{money(booking.totalAmount)}</td>
            <td>{statusLabel(booking.status)}</td><td>{booking.ticketCount}</td>
            <td>{booking.paymentStatuses.map(statusLabel).join('، ') || '—'}</td>
            <td><button className="workspace-public-link" type="button" disabled={cancelling}
              aria-expanded={selectedId === booking.id} onClick={() => setSelectedId(booking.id)}>
              <FileText size={15} /> عرض التفاصيل
            </button></td>
          </tr>)}
        </WorkspaceTable>}
    </section>

    {selectedId !== null && <section className="workspace-data-panel">
      <header>
        <div><h2>الحجز رقم {selectedId}</h2>
          {details.data && <p>{statusLabel(details.data.status)} · {timeInEgypt(details.data.bookingDate)} · {money(details.data.totalAmount)}</p>}
        </div>
        {details.data?.canCancel && <button className="workspace-logout" type="button" disabled={cancelling}
          onClick={() => { if (details.data) void cancelBooking(details.data) }}>
          {cancelling ? 'جارٍ الإلغاء…' : 'إلغاء الحجز'}
        </button>}
      </header>
      {!details.data ? <WorkspaceDataMessage error={details.error} retry={details.reload} /> : <>
        <div className="workspace-history-group"><h3>التذاكر المرتبطة</h3><TicketTable tickets={details.data.tickets} /></div>
        <div className="workspace-history-group"><h3>المدفوعات المرتبطة</h3><PaymentTable payments={details.data.payments} /></div>
      </>}
    </section>}
  </>
}

export function TicketHistory() {
  const tickets = useWorkspaceData<Ticket[]>('bookings/tickets')

  return <section className="workspace-data-panel">
    <header><h2>سجل التذاكر</h2></header>
    {tickets.data ? <TicketTable tickets={tickets.data} /> : <WorkspaceDataMessage error={tickets.error} retry={tickets.reload} />}
  </section>
}

export function PaymentHistory() {
  const payments = useWorkspaceData<Payment[]>('bookings/payments')

  return <section className="workspace-data-panel">
    <header><h2>سجل المدفوعات</h2></header>
    {payments.data ? <PaymentTable payments={payments.data} /> : <WorkspaceDataMessage error={payments.error} retry={payments.reload} />}
  </section>
}

function TicketTable({ tickets }: { tickets: Ticket[] }) {
  if (tickets.length === 0) return <WorkspaceDataMessage empty="لا توجد تذاكر مسجّلة." />

  return <WorkspaceTable label="التذاكر" columns={['التذكرة', 'القطار', 'تاريخ الرحلة', 'محطة القيام', 'محطة الوصول', 'المقعد', 'الدرجة', 'الحالة', 'السعر']}>
    {tickets.map((ticket) => <tr key={ticket.id}>
      <td><bdi>#{ticket.id}</bdi></td><td><bdi>{ticket.trainNumber}</bdi></td><td><bdi>{ticket.journeyDate}</bdi></td>
      <td>{ticket.originStation}</td><td>{ticket.destinationStation}</td><td>{ticket.seatNumber}</td>
      <td>{historicalClassLabels[ticket.travelClass] ?? trainTypeLabel(ticket.travelClass)}</td>
      <td>{ticket.isCancelled ? 'ملغاة' : 'غير ملغاة'}</td><td>{money(ticket.pricePaid)}</td>
    </tr>)}
  </WorkspaceTable>
}

function PaymentTable({ payments }: { payments: Payment[] }) {
  if (payments.length === 0) return <WorkspaceDataMessage empty="لا توجد مدفوعات مسجّلة." />

  return <WorkspaceTable label="المدفوعات" columns={['معرّف الدفع', 'الحجز', 'المبلغ', 'الحالة', 'وقت الدفع']}>
    {payments.map((payment) => <tr key={payment.id}>
      <td><bdi>#{payment.id}</bdi></td><td><bdi>#{payment.bookingId}</bdi></td><td>{money(payment.amount)}</td>
      <td>{statusLabel(payment.status)}</td><td>{timeInEgypt(payment.paidAt)}</td>
    </tr>)}
  </WorkspaceTable>
}

export function NotificationHistory() {
  const notifications = useWorkspaceData<Notification[]>('notifications')
  const [reading, setReading] = useState<number | null>(null)

  async function markAsRead(id: number) {
    if (reading !== null) return
    setReading(id)
    try {
      await workspaceRequest(`notifications/${id}/read`, { method: 'PATCH' })
      notifications.reload()
    } catch (reason) {
      await workspaceAlert.fire({ icon: 'error', title: 'تعذّر تحديث الإشعار', text: errorText(reason) })
    } finally {
      setReading(null)
    }
  }

  return <section className="workspace-data-panel">
    <header><h2>إشعارات حسابك</h2></header>
    {!notifications.data ? <WorkspaceDataMessage error={notifications.error} retry={notifications.reload} />
      : notifications.data.length === 0 ? <WorkspaceDataMessage empty="لا توجد إشعارات حتى الآن." />
      : <WorkspaceTable label="إشعاراتي" columns={['الإشعار', 'الرحلة', 'الوقت', 'الحالة', 'الإجراء']}>
        {notifications.data.map((notification) => <tr key={notification.id}>
          <td>{notification.message}</td><td>{notification.journeyId === null ? '—' : `#${notification.journeyId}`}</td>
          <td>{timeInEgypt(notification.createdAt)}</td>
          <td>{notification.isRead ? 'مقروء' : <strong>غير مقروء</strong>}</td>
          <td>{!notification.isRead && <button className="workspace-public-link" type="button" disabled={reading !== null}
            onClick={() => void markAsRead(notification.id)}>
            <Check size={15} /> {reading === notification.id ? 'جارٍ التحديث…' : 'تحديد كمقروء'}
          </button>}</td>
        </tr>)}
      </WorkspaceTable>}
  </section>
}

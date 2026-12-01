import Swal from 'sweetalert2'
import 'sweetalert2/dist/sweetalert2.min.css'

export const workspaceAlert = Swal.mixin({
  target: '.workspace',
  heightAuto: false,
  buttonsStyling: false,
  confirmButtonText: 'حسنًا',
  cancelButtonText: 'إلغاء',
  customClass: {
    container: 'workspace-alert-container',
    popup: 'workspace-alert',
    title: 'workspace-alert-title',
    htmlContainer: 'workspace-alert-text',
    actions: 'workspace-alert-actions',
    confirmButton: 'workspace-primary-button',
    cancelButton: 'workspace-public-link',
  },
  willOpen: (popup) => { popup.dir = 'rtl' },
})

export function errorText(error: unknown) {
  if (error instanceof TypeError) return 'تعذّر الاتصال بالخادم. حاول مرة أخرى.'
  return error instanceof Error ? error.message : 'تعذّر إتمام الطلب.'
}

const apiRoot = (import.meta.env.VITE_API_BASE_URL ?? '/api').replace(/\/$/, '')

const messages: Record<string, string> = {
  'Choose a valid station date.': 'اختر تاريخًا صالحًا للمحطة.',
  'Your account needs a station assignment.': 'يجب إسناد محطة إلى حسابك أولًا.',
  'Choose a journey and a valid station event.': 'اختر الرحلة ونوع الحدث.',
  'This journey does not serve your assigned station.': 'هذه الرحلة لا تمر بمحطتك المسندة.',
  'This journey is not open for station reports.': 'تسجيل الأحداث غير متاح لهذه الرحلة.',
  'This station event is unavailable or has already been recorded.': 'هذا الحدث غير متاح أو سبق تسجيله.',
  'This event would contradict the order of recorded station events.': 'يتعارض هذا الحدث مع ترتيب الأحداث المسجّلة على الرحلة.',
  'Choose two different stations and a journey date.': 'اختر محطتين مختلفتين وتاريخ الرحلة.',
  'Choose a journey and two different stations.': 'اختر رحلة ومحطتين مختلفتين.',
  'This journey does not serve the selected segment.': 'هذه الرحلة لا تخدم المقطع المحدد.',
  'This journey is not available for booking.': 'هذه الرحلة غير متاحة للحجز.',
  'Train capacity is unknown for this journey.': 'سعة القطار غير مسجّلة، لذلك لا يمكن عرض المقاعد أو الحجز.',
  'Booking is closed for this journey segment.': 'الحجز مغلق لهذا المقطع من الرحلة.',
  'Fare not found for this journey segment and travel class.': 'لا توجد تعريفة متاحة لهذا المقطع والدرجة.',
  'Origin or destination station is not part of this journey.': 'إحدى المحطتين غير موجودة على الرحلة.',
  'Destination must be after origin.': 'اختر محطة وصول تقع بعد محطة القيام.',
  'Invalid travel class.': 'اختر درجة سفر متاحة.',
  'Invalid seat number.': 'اختر رقم مقعد صالحًا.',
  'No seats are available on this journey segment.': 'جميع المقاعد محجوزة لهذا المقطع.',
  'This seat is already booked for part of this journey segment.': 'المقعد محجوز في جزء من المقطع المحدد. اختر مقعدًا آخر.',
  'Could not reserve this seat right now. Please retry.': 'تعذّر حجز المقعد حاليًا. حاول مرة أخرى.',
  'Seat number exceeds train capacity.': 'رقم المقعد خارج سعة القطار.',
  'Booking not found.': 'الحجز غير موجود.',
  'Journey not found.': 'الرحلة غير موجودة.',
  'This booking is already cancelled.': 'سبق إلغاء هذا الحجز.',
  'Cannot cancel a paid booking. Refund is required.': 'يتطلب إلغاء الحجز المدفوع استرداد المبلغ.',
  'Could not cancel this booking right now. Please retry.': 'تعذّر إلغاء الحجز حاليًا. حاول مرة أخرى.',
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

export async function workspaceRequest(path: string, options: RequestInit = {}) {
  const response = await fetch(`${apiRoot}/${path}`, {
    ...options,
    headers: {
      Authorization: `Bearer ${sessionStorage.getItem('trains.accessToken') ?? ''}`,
      ...(options.body ? { 'Content-Type': 'application/json' } : {}),
    },
  })
  if (response.ok) return response
  let message = (await response.text()).trim()
  if (response.headers.get('Content-Type')?.includes('application/json')) {
    try {
      message = JSON.parse(message).message ?? ''
    } catch {
      message = ''
    }
  }
  if (messages[message]) throw new Error(messages[message])
  if (response.status === 401) throw new Error('انتهت جلسة الدخول. سجّل الدخول مرة أخرى.')
  if (response.status === 403) throw new Error('لا تملك الصلاحية لتنفيذ هذا الإجراء.')
  if (response.status === 404) throw new Error('هذا السجل غير موجود أو تم حذفه.')
  if (response.status === 409) throw new Error('يتعارض هذا الإجراء مع سجل مكرر أو بيانات مرتبطة به.')
  if (response.status === 400) throw new Error('راجع البيانات المدخلة وتأكد من صحة الحقول والقيم المرتبطة.')
  throw new Error('تعذّر إتمام الطلب. حاول مرة أخرى.')
}

export function workspaceMessage(message: string) {
  return messages[message] ?? 'تعذّر إتمام الطلب. حاول مرة أخرى.'
}

const cairoDate = new Intl.DateTimeFormat('en-CA', { timeZone: 'Africa/Cairo', year: 'numeric', month: '2-digit', day: '2-digit' })
const cairoDateTime = new Intl.DateTimeFormat('ar-EG', {
  timeZone: 'Africa/Cairo', dateStyle: 'short', timeStyle: 'short',
})
const amountFormat = new Intl.NumberFormat('ar-EG', { style: 'currency', currency: 'EGP' })

export function dateInEgypt() {
  const parts = cairoDate.formatToParts(new Date())
  const year = parts.find((part) => part.type === 'year')?.value
  const month = parts.find((part) => part.type === 'month')?.value
  const day = parts.find((part) => part.type === 'day')?.value
  return [year, month, day].join('-')
}

export function timeInEgypt(value: string | null) {
  return value ? cairoDateTime.format(new Date(value)) : '—'
}

export function money(amount: number) {
  return amountFormat.format(amount)
}

const labels: Record<string, string> = {
  Scheduled: 'مجدولة', InProgress: 'قيد السير', Completed: 'مكتملة', Cancelled: 'ملغاة',
  Pending: 'قيد الانتظار', Confirmed: 'مؤكدة', Successful: 'ناجحة', Failed: 'فشلت',
}

export function statusLabel(status: string) {
  return labels[status] ?? status
}

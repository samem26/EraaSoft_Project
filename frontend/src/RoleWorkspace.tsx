import { useEffect, useState } from 'react'
import {
  AlertCircle,
  ArrowLeft,
  ArrowUpLeft,
  BadgeCheck,
  CalendarDays,
  CheckCircle2,
  CircleDot,
  ClipboardList,
  Clock3,
  FileText,
  LayoutDashboard,
  LogOut,
  MapPin,
  Search,
  ShieldCheck,
  TrainFront,
  Users,
} from 'lucide-react'
import type { TimetableStatus } from './schedules'

export type SignedInUser = {
  id: string
  fullName: string
  email: string
  roles: string[]
}

type Role = 'Admin' | 'StationOfficer' | 'Passenger'
type TimetableProps = {
  timetableStatus: TimetableStatus
  scheduleCount: number
  stationCount: number
  onReloadSchedules: () => void
}
type Props = TimetableProps & {
  user: SignedInUser
  onLogout: () => void
  onPublicHome: () => void
}

type Station = { id: number; name: string; city: string | null }

const apiRoot = (import.meta.env.VITE_API_BASE_URL ?? '/api').replace(/\/$/, '')

const roleDetails: Record<Role, { title: string; subtitle: string; label: string }> = {
  Admin: { title: 'إدارة الشبكة', subtitle: 'إدارة بيانات المحطات والقطارات والجداول.', label: 'مدير النظام' },
  StationOfficer: { title: 'متابعة المحطة', subtitle: 'تسجيل حركة القطارات ومتابعة أحداث المحطة.', label: 'موظف محطة' },
  Passenger: { title: 'رحلاتك وحجوزاتك', subtitle: 'ابحث عن القطارات وتابع تفاصيل رحلتك.', label: 'مسافر' },
}

function getRole(roles: string[]): Role {
  return (['Admin', 'StationOfficer', 'Passenger'] as const).find((role) => roles.includes(role)) ?? 'Passenger'
}

export default function RoleWorkspace({ user, onLogout, onPublicHome, ...timetable }: Props) {
  const role = getRole(user.roles)
  const details = roleDetails[role]
  const [page, setPage] = useState('overview')

  const pages = role === 'Admin'
    ? [
      { id: 'overview', label: 'نظرة عامة', icon: LayoutDashboard },
      { id: 'stations', label: 'المحطات', icon: MapPin },
      { id: 'fleet', label: 'القطارات والمسارات', icon: TrainFront },
      { id: 'schedules', label: 'الجداول والتعريفات', icon: CalendarDays },
      { id: 'staff', label: 'موظفو المحطات', icon: Users },
    ]
    : role === 'StationOfficer'
      ? [
        { id: 'overview', label: 'نظرة عامة', icon: LayoutDashboard },
        { id: 'reports', label: 'تسجيل حركة قطار', icon: ClipboardList },
      ]
      : [
        { id: 'overview', label: 'نظرة عامة', icon: LayoutDashboard },
        { id: 'bookings', label: 'حجوزاتي', icon: FileText },
      ]

  return (
    <div className={`workspace workspace-${role.toLowerCase()}`} dir="rtl">
      <header className="workspace-topbar">
        <a className="workspace-brand" href="#workspace-home" onClick={(event) => { event.preventDefault(); setPage('overview') }}>
          <span className="workspace-brand-mark"><TrainFront size={21} /></span>
          <span>قطارات <b>مصر</b></span>
        </a>
        <div className="workspace-account">
          <span className="workspace-avatar" aria-hidden="true">{user.fullName.trim().charAt(0) || 'م'}</span>
          <span className="workspace-account-copy"><b>{user.fullName}</b><small>{details.label}</small></span>
          <button className="workspace-public-link" type="button" onClick={onPublicHome}><Search size={16} /> الموقع العام</button>
          <button className="workspace-logout" type="button" onClick={onLogout}><LogOut size={16} /><span>خروج</span></button>
        </div>
      </header>

      <div className="workspace-frame">
        <aside className="workspace-sidebar">
          <div className="workspace-role-card">
            <span className="workspace-role-icon">{role === 'Admin' ? <ShieldCheck size={20} /> : role === 'StationOfficer' ? <MapPin size={20} /> : <TrainFront size={20} />}</span>
            <div><small>مساحة العمل</small><strong>{details.label}</strong></div>
          </div>
          <p className="workspace-nav-label">القائمة الرئيسية</p>
          <nav aria-label="قائمة مساحة العمل">
            {pages.map(({ id, label, icon: Icon }) => (
              <button key={id} type="button" className={`workspace-nav-item${page === id ? ' is-active' : ''}`} onClick={() => setPage(id)} aria-current={page === id ? 'page' : undefined}>
                <Icon size={18} /><span>{label}</span>{page === id && <ArrowLeft size={15} />}
              </button>
            ))}
          </nav>
          <div className="workspace-sidebar-note"><ShieldCheck size={16} /><p>كل مستخدم يرى المهام المرتبطة بدوره فقط.</p></div>
        </aside>

        <main className="workspace-content">
          <div className="workspace-breadcrumb"><span>مساحة العمل</span><ArrowLeft size={13} /><b>{pages.find((item) => item.id === page)?.label}</b></div>
          {role === 'Admin' && <AdminContent page={page} user={user} onNavigate={setPage} />}
          {role === 'StationOfficer' && <OfficerContent page={page} user={user} onNavigate={setPage} />}
          {role === 'Passenger' && <PassengerContent page={page} onPublicHome={onPublicHome} {...timetable} />}
        </main>
      </div>
    </div>
  )
}

function PageHeading({ eyebrow, title, children }: { eyebrow: string; title: string; children?: React.ReactNode }) {
  return <div className="workspace-page-heading"><div><span>{eyebrow}</span><h1>{title}</h1></div>{children}</div>
}

function AdminContent({ page, user, onNavigate }: { page: string; user: SignedInUser; onNavigate: (page: string) => void }) {
  if (page === 'stations') return <StationsPage user={user} />
  if (page !== 'overview') return <UnavailablePage title={page === 'fleet' ? 'القطارات والمسارات' : page === 'schedules' ? 'الجداول والتعريفات' : 'موظفو المحطات'} detail="مسؤولية الإدارة تشمل إدارة هذا القسم، لكن الـ API الحالي لا يوفّر نقاط قراءة أو تعديل له بعد." />

  return <>
    <PageHeading eyebrow="إدارة التشغيل" title="إدارة شبكة القطارات">
      <span className="workspace-role-pill"><ShieldCheck size={15} /> مدير النظام</span>
    </PageHeading>
    <section className="workspace-welcome">
      <div><p>مرحبًا، {user.fullName}</p><h2>إدارة بيانات الشبكة من مكان واحد</h2><span>اختر قسمًا لمتابعة بيانات المحطات والقطارات والجداول.</span></div>
      <TrainFront size={47} strokeWidth={1.3} />
    </section>
    <div className="workspace-section-heading"><div><h2>أقسام الإدارة</h2><p>تُعرض الأقسام وفق صلاحيات ومسؤوليات المدير.</p></div></div>
    <div className="workspace-action-grid">
      <ActionCard icon={<MapPin size={20} />} title="المحطات" text="استعراض المحطات المسجلة في النظام." state="متاح للعرض" onClick={() => onNavigate('stations')} />
      <ActionCard icon={<TrainFront size={20} />} title="القطارات والمسارات" text="إدارة القطارات وأنواعها وخطوط السير." state="بانتظار API الإدارة" onClick={() => onNavigate('fleet')} disabled />
      <ActionCard icon={<CalendarDays size={20} />} title="الجداول والتعريفات" text="ضبط الرحلات والأسعار حسب المسار والدرجة." state="بانتظار API الإدارة" onClick={() => onNavigate('schedules')} disabled />
      <ActionCard icon={<Users size={20} />} title="موظفو المحطات" text="إدارة حسابات الموظفين والمحطات المسندة إليهم." state="بانتظار API الإدارة" onClick={() => onNavigate('staff')} disabled />
    </div>
    <div className="workspace-api-note"><AlertCircle size={18} /><p><b>حالة الربط:</b> المتاح حاليًا هو استعراض المحطات. إنشاء البيانات وتعديلها يحتاج endpoints إدارية غير موجودة في الـ API بعد.</p></div>
  </>
}

function StationsPage({ user }: { user: SignedInUser }) {
  const [stations, setStations] = useState<Station[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')

  useEffect(() => {
    let active = true
    fetch(`${apiRoot}/stations`, { headers: { Authorization: `Bearer ${sessionStorage.getItem('trains.accessToken') ?? ''}` } })
      .then(async (response) => {
        if (!response.ok) throw new Error('تعذر تحميل المحطات من الخادم.')
        return response.json() as Promise<Station[]>
      })
      .then((items) => { if (active) setStations(items) })
      .catch((reason: unknown) => { if (active) setError(reason instanceof Error ? reason.message : 'حدث خطأ أثناء تحميل المحطات.') })
      .finally(() => { if (active) setLoading(false) })
    return () => { active = false }
  }, [user.id])

  return <>
    <PageHeading eyebrow="بيانات الشبكة" title="المحطات المسجلة"><span className="workspace-readonly"><CheckCircle2 size={15} /> عرض فقط</span></PageHeading>
    <section className="workspace-data-panel">
      <header><div><h2>قائمة المحطات</h2><p>بيانات مباشرة من النظام.</p></div><span className="workspace-count">{loading ? '…' : stations.length} محطة</span></header>
      {loading ? <div className="workspace-message"><span className="workspace-spinner" /> جارٍ تحميل المحطات…</div>
        : error ? <div className="workspace-message workspace-error"><AlertCircle size={18} />{error}</div>
          : stations.length === 0 ? <div className="workspace-message">لا توجد محطات مسجلة.</div>
            : <div className="workspace-table-wrap"><table className="workspace-table"><thead><tr><th>المحطة</th><th>المحافظة</th><th>المعرّف</th></tr></thead><tbody>{stations.map((station) => <tr key={station.id}><td><span className="station-table-name"><MapPin size={16} />{station.name}</span></td><td>{station.city || '—'}</td><td><code>{station.id}</code></td></tr>)}</tbody></table></div>}
      <div className="workspace-panel-footer"><ShieldCheck size={15} /> لا تتوفر صلاحيات تعديل المحطات من الـ API الحالي.</div>
    </section>
  </>
}

function OfficerContent({ page, user, onNavigate }: { page: string; user: SignedInUser; onNavigate: (page: string) => void }) {
  if (page === 'reports') return <>
    <PageHeading eyebrow="تقارير المحطة" title="تسجيل حركة قطار"><span className="workspace-role-pill"><MapPin size={15} /> موظف محطة</span></PageHeading>
    <section className="workspace-report-panel">
      <div className="workspace-report-icon"><ClipboardList size={23} /></div>
      <div><h2>سجّل حدثًا عند وصول القطار</h2><p>أنواع الأحداث المعتمدة في النظام: وصول، مغادرة، ومرور. يجب أن يرتبط البلاغ بمحطة ووقته الفعلي.</p></div>
      <div className="workspace-event-types"><span><CircleDot size={16} /> وصول</span><span><ArrowUpLeft size={16} /> مغادرة</span><span><TrainFront size={16} /> مرور</span></div>
      <div className="workspace-api-note"><AlertCircle size={18} /><p><b>التسجيل غير متاح بعد:</b> لا توجد واجهة API لقراءة الرحلات أو حفظ تقارير المحطات. لم يُرسل أي بلاغ.</p></div>
    </section>
  </>

  return <>
    <PageHeading eyebrow="التشغيل الميداني" title="متابعة حركة المحطة"><span className="workspace-role-pill"><MapPin size={15} /> موظف محطة</span></PageHeading>
    <section className="workspace-welcome workspace-officer-welcome">
      <div><p>مرحبًا، {user.fullName}</p><h2>سجّل حركة القطارات بدقة</h2><span>أرسل أحداث الوصول والمغادرة والمرور لتحديث حالة الرحلة.</span></div>
      <Clock3 size={47} strokeWidth={1.3} />
    </section>
    <div className="workspace-section-heading"><div><h2>مهام المحطة</h2><p>التقارير مرتبطة بالمحطة المسندة لحساب الموظف.</p></div></div>
    <div className="workspace-action-grid workspace-officer-cards">
      <ActionCard icon={<CircleDot size={20} />} title="تسجيل الوصول" text="أثبت وقت وصول القطار إلى المحطة." state="تفاصيل المهمة" onClick={() => onNavigate('reports')} />
      <ActionCard icon={<ArrowUpLeft size={20} />} title="تسجيل المغادرة" text="سجّل وقت مغادرة القطار بعد التوقف." state="تفاصيل المهمة" onClick={() => onNavigate('reports')} />
      <ActionCard icon={<TrainFront size={20} />} title="تسجيل المرور" text="أثبت مرور القطار بمحطة من دون توقف." state="تفاصيل المهمة" onClick={() => onNavigate('reports')} />
    </div>
    <div className="workspace-api-note"><AlertCircle size={18} /><p><b>حالة الربط:</b> الـ API لا يوفّر قراءة محطة الحساب أو الرحلات أو حفظ التقارير حتى الآن. لذلك إجراءات التسجيل معروضة حسب التوثيق لكنها غير مفعّلة بعد.</p></div>
  </>
}

function PassengerContent({ page, onPublicHome, timetableStatus, scheduleCount, stationCount, onReloadSchedules }: TimetableProps & {
  page: string
  onPublicHome: () => void
}) {
  if (page === 'bookings') return <>
    <PageHeading eyebrow="رحلاتك" title="حجوزاتي"><span className="workspace-readonly"><FileText size={15} /> حساب المسافر</span></PageHeading>
    <section className="workspace-empty-bookings">
      <span className="workspace-empty-icon"><FileText size={23} /></span>
      <h2>عرض الحجوزات غير متاح بعد</h2>
      <p>الـ API يدعم إنشاء الحجز وإلغاءه، لكنه لا يوفّر قائمة بحجوزاتك أو تفاصيلها حتى الآن.</p>
      <button type="button" className="workspace-primary-button" onClick={onPublicHome}><Search size={17} /> استكشف الجداول الدورية</button>
    </section>
  </>

  return <>
    <PageHeading eyebrow="مساحة المسافر" title="رحلاتك وحجوزاتك"><span className="workspace-role-pill"><BadgeCheck size={15} /> مسافر</span></PageHeading>
    <section className="workspace-welcome workspace-passenger-welcome">
      <div><p>أهلًا بك</p><h2>ابدأ باختيار وجهتك</h2><span>اعثر على جدول القطار المناسب لرحلتك.</span></div>
      <TrainFront size={47} strokeWidth={1.3} />
    </section>
    <div className="workspace-passenger-stats">
      <div><span>جداول دورية متاحة</span><b>{timetableStatus === 'ready' ? scheduleCount : '—'}</b><small>من الجداول المسجلة في النظام</small></div>
      <div><span>المحطات المتاحة في البحث</span><b>{timetableStatus === 'ready' ? stationCount : '—'}</b><small>محطات القيام والوصول في الجداول الدورية</small></div>
    </div>
    {timetableStatus === 'loading' && <p className="workspace-message" role="status">جارٍ تحميل إحصاءات الجداول…</p>}
    {timetableStatus === 'error' && <div className="workspace-message workspace-error">
      <span role="alert">تعذّر تحميل إحصاءات الجداول.</span>
      <button className="workspace-primary-button" type="button" onClick={onReloadSchedules}>حاول مرة تانية</button>
    </div>}
    {timetableStatus === 'ready' && scheduleCount === 0 &&
      <p className="workspace-message" role="status">لا توجد جداول قطارات متاحة حاليًا.</p>}
    <section className="workspace-trip-panel">
      <div className="workspace-trip-copy"><span className="workspace-trip-icon"><Search size={20} /></span><div><h2>ابحث في مواعيد القطارات</h2><p>اختر محطة القيام والوصول أو ابحث برقم القطار. البحث متاح بدون تسجيل دخول.</p></div></div>
      <button type="button" className="workspace-primary-button" onClick={onPublicHome}>فتح البحث <ArrowUpLeft size={17} /></button>
    </section>
    <div className="workspace-api-note"><AlertCircle size={18} /><p><b>تنبيه</b> البحث الحالي يعرض جداول دورية بدون تاريخ سفر. البحث عن رحلة بتاريخ محدد ومتابعتها غير متاحين بعد.</p></div>
  </>
}

function ActionCard({ icon, title, text, state, onClick, disabled = false }: { icon: React.ReactNode; title: string; text: string; state: string; onClick: () => void; disabled?: boolean }) {
  return <button type="button" className={`workspace-action-card${disabled ? ' is-disabled' : ''}`} onClick={onClick} disabled={disabled}>
    <span className="workspace-action-icon">{icon}</span><span className="workspace-action-title">{title}</span><span className="workspace-action-text">{text}</span><span className="workspace-action-state">{state}<ArrowUpLeft size={14} /></span>
  </button>
}

function UnavailablePage({ title, detail }: { title: string; detail: string }) {
  return <>
    <PageHeading eyebrow="قسم الإدارة" title={title}><span className="workspace-readonly"><AlertCircle size={15} /> غير متاح بعد</span></PageHeading>
    <section className="workspace-unavailable"><span><AlertCircle size={22} /></span><h2>القسم جاهز للربط</h2><p>{detail}</p></section>
  </>
}

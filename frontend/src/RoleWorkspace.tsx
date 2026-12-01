import { useState } from 'react'
import {
  AlertCircle,
  ArrowLeft,
  ArrowUpLeft,
  Bell,
  CalendarDays,
  ClipboardList,
  CreditCard,
  FileText,
  LayoutDashboard,
  LogOut,
  MapPin,
  Search,
  ShieldCheck,
  Ticket,
  TrainFront,
  Users,
} from 'lucide-react'
import RailwayManagement from './RailwayManagement'
import OfficerWorkspace, { OfficerReports } from './OfficerWorkspace'
import JourneySearch from './JourneySearch'
import { BookingHistory, NotificationHistory, PaymentHistory, TicketHistory } from './PassengerHistory'

export type SignedInUser = {
  id: string
  fullName: string
  email: string
  roles: string[]
}

type Role = 'Admin' | 'StationOfficer' | 'Passenger'
type Props = {
  user: SignedInUser
  onLogout: () => void
  onPublicHome: () => void
  onReloadSchedules: () => void
}

const roleDetails: Record<Role, { title: string; subtitle: string; label: string }> = {
  Admin: { title: 'إدارة الشبكة', subtitle: 'إدارة بيانات المحطات والقطارات والجداول.', label: 'مدير النظام' },
  StationOfficer: { title: 'متابعة المحطة', subtitle: 'تسجيل حركة القطارات ومتابعة أحداث المحطة.', label: 'موظف محطة' },
  Passenger: { title: 'رحلاتك وحجوزاتك', subtitle: 'ابحث عن القطارات وتابع تفاصيل رحلتك.', label: 'مسافر' },
}

function getRole(roles: string[]): Role {
  return (['Admin', 'StationOfficer', 'Passenger'] as const).find((role) => roles.includes(role)) ?? 'Passenger'
}

export default function RoleWorkspace({ user, onLogout, onPublicHome, onReloadSchedules }: Props) {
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
        { id: 'overview', label: 'رحلات المحطة', icon: CalendarDays },
        { id: 'reports', label: 'سجل التقارير', icon: ClipboardList },
      ]
      : [
        { id: 'overview', label: 'البحث عن رحلة', icon: Search },
        { id: 'bookings', label: 'حجوزاتي', icon: FileText },
        { id: 'tickets', label: 'تذاكري', icon: Ticket },
        { id: 'payments', label: 'المدفوعات', icon: CreditCard },
        { id: 'notifications', label: 'الإشعارات', icon: Bell },
      ]

  const currentPage = pages.find((item) => item.id === page) ?? pages[0]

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
          <div className="workspace-breadcrumb"><span>مساحة العمل</span><ArrowLeft size={13} /><b>{currentPage.label}</b></div>
          {role === 'Admin' && <AdminContent page={page} user={user} onNavigate={setPage} onRailwayChange={onReloadSchedules} />}
          {role !== 'Admin' && <>
            <PageHeading eyebrow={details.label} title={currentPage.label} />
            <div className="workspace-dashboard">
              {role === 'StationOfficer' && (page === 'reports' ? <OfficerReports /> : <OfficerWorkspace />)}
              {role === 'Passenger' && <>
                {page === 'overview' && <JourneySearch onBookings={() => setPage('bookings')} />}
                {page === 'bookings' && <BookingHistory />}
                {page === 'tickets' && <TicketHistory />}
                {page === 'payments' && <PaymentHistory />}
                {page === 'notifications' && <NotificationHistory />}
              </>}
            </div>
          </>}
        </main>
      </div>
    </div>
  )
}

function PageHeading({ eyebrow, title, children }: { eyebrow: string; title: string; children?: React.ReactNode }) {
  return <div className="workspace-page-heading"><div><span>{eyebrow}</span><h1>{title}</h1></div>{children}</div>
}

function AdminContent({ page, user, onNavigate, onRailwayChange }: {
  page: string
  user: SignedInUser
  onNavigate: (page: string) => void
  onRailwayChange: () => void
}) {
  if (page === 'stations' || page === 'fleet' || page === 'schedules') {
    const heading = page === 'stations' ? 'المحطات المسجلة' : page === 'fleet' ? 'القطارات والمسارات' : 'الجداول والتعريفات'
    return <>
      <PageHeading eyebrow="بيانات الشبكة" title={heading} />
      <RailwayManagement key={page} section={page} onChange={onRailwayChange} />
    </>
  }
  if (page === 'staff') return <UnavailablePage title="موظفو المحطات" detail="إدارة حسابات موظفي المحطات غير متاحة حاليًا." />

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
      <ActionCard icon={<MapPin size={20} />} title="المحطات" text="إدارة المحطات المسجلة في النظام." state="فتح القسم" onClick={() => onNavigate('stations')} />
      <ActionCard icon={<TrainFront size={20} />} title="القطارات والمسارات" text="إدارة القطارات وأنواعها وخطوط السير." state="فتح القسم" onClick={() => onNavigate('fleet')} />
      <ActionCard icon={<CalendarDays size={20} />} title="الجداول والتعريفات" text="ضبط الرحلات والأسعار حسب المسار والدرجة." state="فتح القسم" onClick={() => onNavigate('schedules')} />
      <ActionCard icon={<Users size={20} />} title="موظفو المحطات" text="إدارة حسابات الموظفين والمحطات المسندة إليهم." state="بانتظار API الإدارة" onClick={() => onNavigate('staff')} disabled />
    </div>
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

import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react'
import {
  ArrowRight,
  ArrowLeftRight,
  ArrowUpLeft,
  CalendarDays,
  CircleDot,
  Clock3,
  Eye,
  EyeOff,
  Globe2,
  LogIn,
  MapPin,
  Route,
  Search,
  ShieldCheck,
  TrainFront,
  X,
} from 'lucide-react'
import { scheduleTypes, schedules, sourceUpdatedAt, stations, type Schedule } from './schedules'
import { train163Source, train163Stops, type TrainStop } from './train163Stops'
import RoleWorkspace, { type SignedInUser } from './RoleWorkspace'

type SearchMode = 'stations' | 'number'

const dateFormatter = new Intl.DateTimeFormat('ar-EG', {
  day: 'numeric',
  month: 'long',
  year: 'numeric',
  timeZone: 'UTC',
})

function getMinutes(time: string) {
  const [clock = '', meridiem = 'AM'] = time.split(' ')
  const [rawHours = '0', rawMinutes = '0'] = clock.split(':')
  let hours = Number(rawHours) % 12
  if (meridiem.toUpperCase() === 'PM') hours += 12
  return hours * 60 + Number(rawMinutes)
}

function groupRoutes(items: Schedule[]) {
  const groups = new Map<string, { origin: string; destination: string; count: number }>()
  for (const item of items) {
    const key = `${item.originStation}::${item.destinationStation}`
    const existing = groups.get(key)
    if (existing) existing.count += 1
    else groups.set(key, { origin: item.originStation, destination: item.destinationStation, count: 1 })
  }
  return [...groups.values()].sort((a, b) => b.count - a.count || a.origin.localeCompare(b.origin, 'ar'))
}

const routeGroups = groupRoutes(schedules)

function App() {
  const [mode, setMode] = useState<SearchMode>('stations')
  const [origin, setOrigin] = useState(stations.includes('القاهرة') ? 'القاهرة' : stations[0] ?? '')
  const [destination, setDestination] = useState(stations.includes('الإسكندرية') ? 'الإسكندرية' : stations[1] ?? '')
  const [trainNumber, setTrainNumber] = useState('')
  const [searchedFor, setSearchedFor] = useState<{ mode: SearchMode; origin: string; destination: string; number: string } | null>(null)
  const resultsRef = useRef<HTMLElement>(null)
  const [selectedJourney, setSelectedJourney] = useState<Schedule | null>(null)
  const previousScrollY = useRef(0)
  const [loginOpen, setLoginOpen] = useState(false)
  const loginDialogRef = useRef<HTMLDialogElement>(null)
  const [loginPending, setLoginPending] = useState(false)
  const [loginError, setLoginError] = useState('')
  const [showLoginPassword, setShowLoginPassword] = useState(false)
  const [currentUser, setCurrentUser] = useState<SignedInUser | null>(null)
  const [isSignedIn, setIsSignedIn] = useState(() => Boolean(sessionStorage.getItem('trains.accessToken')))
  const [workspaceOpen, setWorkspaceOpen] = useState(() => Boolean(sessionStorage.getItem('trains.accessToken')))
  const [authRestoring, setAuthRestoring] = useState(() => Boolean(sessionStorage.getItem('trains.accessToken')))

  useEffect(() => {
    const token = sessionStorage.getItem('trains.accessToken')
    if (!token) return

    let active = true
    const apiRoot = (import.meta.env.VITE_API_BASE_URL ?? '/api').replace(/\/$/, '')
    fetch(`${apiRoot}/auth/me`, { headers: { Authorization: `Bearer ${token}` } })
      .then(async (response) => {
        if (!response.ok) throw new Error('انتهت صلاحية جلسة الدخول.')
        return response.json() as Promise<SignedInUser>
      })
      .then((user) => { if (active) setCurrentUser(user) })
      .catch(() => {
        if (!active) return
        sessionStorage.removeItem('trains.accessToken')
        setIsSignedIn(false)
        setWorkspaceOpen(false)
      })
      .finally(() => { if (active) setAuthRestoring(false) })

    return () => { active = false }
  }, [])

  useEffect(() => {
    const dialog = loginDialogRef.current
    if (!dialog) return
    if (loginOpen && !dialog.open) dialog.showModal()
    if (!loginOpen && dialog.open) dialog.close()
  }, [loginOpen])

  const results = useMemo(() => {
    if (!searchedFor) return []
    const matches = schedules.filter((schedule) => {
      if (searchedFor.mode === 'number') return schedule.trainNumber === searchedFor.number.trim()
      return schedule.originStation === searchedFor.origin && schedule.destinationStation === searchedFor.destination
    })
    return matches.sort((a, b) => getMinutes(a.departureTime) - getMinutes(b.departureTime))
  }, [searchedFor])

  function handleSearch(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (mode === 'stations' && (!origin || !destination || origin === destination)) return
    if (mode === 'number' && !trainNumber.trim()) return
    setSearchedFor({ mode, origin, destination, number: trainNumber })
    window.setTimeout(() => resultsRef.current?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 40)
  }

  function pickRoute(nextOrigin: string, nextDestination: string) {
    setMode('stations')
    setOrigin(nextOrigin)
    setDestination(nextDestination)
    setSearchedFor({ mode: 'stations', origin: nextOrigin, destination: nextDestination, number: '' })
    window.setTimeout(() => resultsRef.current?.scrollIntoView({ behavior: 'smooth', block: 'start' }), 40)
  }

  function swapStations() {
    setOrigin(destination)
    setDestination(origin)
  }

  function openJourney(schedule: Schedule) {
    previousScrollY.current = window.scrollY
    setSelectedJourney(schedule)
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  function returnToResults() {
    setSelectedJourney(null)
    window.setTimeout(() => window.scrollTo({ top: previousScrollY.current, behavior: 'smooth' }), 40)
  }

  async function handleLogin(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setLoginPending(true)
    setLoginError('')
    const apiRoot = (import.meta.env.VITE_API_BASE_URL ?? '/api').replace(/\/$/, '')
    const form = new FormData(event.currentTarget)

    try {
      const response = await fetch(`${apiRoot}/auth/login`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          email: form.get('email'),
          password: form.get('password'),
        }),
      })

      if (response.status === 401) throw new Error('البريد الإلكتروني أو كلمة المرور غير صحيحة.')
      if (!response.ok) throw new Error('تعذر تسجيل الدخول حاليًا. حاول مرة تانية.')

      const result = await response.json() as { accessToken?: string }
      if (!result.accessToken) throw new Error('الخادم لم يرجع رمز تسجيل الدخول.')
      const meResponse = await fetch(`${apiRoot}/auth/me`, { headers: { Authorization: `Bearer ${result.accessToken}` } })
      if (!meResponse.ok) throw new Error('تم تسجيل الدخول لكن تعذر تحميل صلاحيات الحساب.')
      const user = await meResponse.json() as SignedInUser
      sessionStorage.setItem('trains.accessToken', result.accessToken)
      setCurrentUser(user)
      setIsSignedIn(true)
      setWorkspaceOpen(true)
      setLoginOpen(false)
    } catch (error) {
      setLoginError(error instanceof TypeError ? 'مش قادرين نوصل للخادم. تأكد من تشغيل الـ API.' : error instanceof Error ? error.message : 'حصلت مشكلة أثناء تسجيل الدخول.')
    } finally {
      setLoginPending(false)
    }
  }

  function handleLogout() {
    sessionStorage.removeItem('trains.accessToken')
    setCurrentUser(null)
    setIsSignedIn(false)
    setWorkspaceOpen(false)
    setSearchedFor(null)
    setSelectedJourney(null)
  }

  if (workspaceOpen && authRestoring) {
    return <div className="workspace-loading" dir="rtl"><span className="workspace-spinner" /> جارٍ استعادة جلسة الدخول…</div>
  }

  if (workspaceOpen && currentUser) {
    return <RoleWorkspace user={currentUser} onLogout={handleLogout} onPublicHome={() => setWorkspaceOpen(false)} />
  }

  return (
    <>
      <header className={`hero-shell${selectedJourney ? ' detail-shell' : ''}`}>
        <div className="page-width">
          <nav className="topbar" aria-label="التنقل الرئيسي">
            <a className="brand" href="#home" aria-label="قطارات مصر — الرئيسية">
              <span className="brand-mark"><TrainFront size={21} strokeWidth={2.1} /></span>
              <span className="brand-name">قطارات <b>مصر</b></span>
            </a>
            <div className="topbar-actions">
              <div className="public-badge"><Globe2 size={15} /><span>مواعيد متاحة للجميع</span></div>
              <button className="login-link" type="button" onClick={() => currentUser ? setWorkspaceOpen(true) : (setLoginError(''), setLoginOpen(true))}>
                <LogIn size={16} /><span>{currentUser ? 'لوحة التحكم' : isSignedIn ? 'استعادة الحساب' : 'تسجيل الدخول'}</span>
              </button>
            </div>
          </nav>

          {selectedJourney ? (
            <JourneyHero schedule={selectedJourney} />
          ) : <>
            <section id="home" className="hero-copy" aria-labelledby="page-title">
              <h1 id="page-title">مواعيد قطارات مصر<br className="desktop-break" /> في مكان واحد</h1>
              <p>اختار محطة القيام والوصول، واعرف مواعيد القطارات المتاحة في الجداول الدورية.</p>
              <div className="hero-meta">
                <span><ShieldCheck size={15} /> ابحث من غير تسجيل دخول</span>
                <span><CalendarDays size={15} /> تاريخ تحديث المصدر {dateFormatter.format(new Date(`${sourceUpdatedAt}T00:00:00Z`))}</span>
              </div>
            </section>

            <section className="search-panel" aria-label="البحث عن قطار">
            <div className="search-tabs" role="tablist" aria-label="طريقة البحث">
              <button id="stations-mode" type="button" role="tab" aria-controls="search-controls" aria-selected={mode === 'stations'} className={mode === 'stations' ? 'is-active' : ''} onClick={() => setMode('stations')}>
                بحث بالمحطة
              </button>
              <button id="number-mode" type="button" role="tab" aria-controls="search-controls" aria-selected={mode === 'number'} className={mode === 'number' ? 'is-active' : ''} onClick={() => setMode('number')}>
                رقم القطار
              </button>
            </div>

            <form id="search-controls" className="search-form" role="tabpanel" aria-labelledby={mode === 'stations' ? 'stations-mode' : 'number-mode'} onSubmit={handleSearch}>
              {mode === 'stations' ? (
                <>
                  <label className="field station-field">
                    <span className="field-icon origin-icon"><CircleDot size={17} strokeWidth={2.6} /></span>
                    <span className="sr-only">محطة القيام</span>
                    <select value={origin} onChange={(event) => setOrigin(event.target.value)} required aria-label="محطة القيام">
                      {stations.map((station) => <option key={station} value={station}>{station}</option>)}
                    </select>
                    <span className="field-hint">محطة القيام</span>
                  </label>
                  <button className="swap-button" type="button" onClick={swapStations} aria-label="تبديل محطتي القيام والوصول" title="تبديل المحطات">
                    <ArrowLeftRight size={17} />
                  </button>
                  <label className="field station-field">
                    <span className="field-icon destination-icon"><MapPin size={18} strokeWidth={2.5} /></span>
                    <span className="sr-only">محطة الوصول</span>
                    <select value={destination} onChange={(event) => setDestination(event.target.value)} required aria-label="محطة الوصول">
                      {stations.map((station) => <option key={station} value={station}>{station}</option>)}
                    </select>
                    <span className="field-hint">محطة الوصول</span>
                  </label>
                </>
              ) : (
                <label className="field train-number-field">
                  <span className="field-icon origin-icon"><TrainFront size={18} /></span>
                  <span className="sr-only">رقم القطار</span>
                  <input value={trainNumber} onChange={(event) => setTrainNumber(event.target.value)} inputMode="numeric" placeholder="اكتب رقم القطار" aria-label="رقم القطار" required />
                  <span className="field-hint">رقم القطار</span>
                </label>
              )}
              <button className="search-button" type="submit" disabled={mode === 'stations' ? !origin || !destination || origin === destination : !trainNumber.trim()}>
                <Search size={18} strokeWidth={2.4} /><span>ابحث</span>
              </button>
            </form>
            {mode === 'stations' && origin === destination && <p className="inline-hint" role="status">اختار محطتين مختلفتين للبحث.</p>}
            {schedules.length === 0 && <p className="inline-hint" role="status">لا توجد جداول قطارات متاحة حاليًا.</p>}
            </section>
          </>}
        </div>
      </header>

      {selectedJourney ? (
        <JourneyDetails schedule={selectedJourney} onBack={returnToResults} onSelect={openJourney} />
      ) : <main className="page-width main-content">
        {searchedFor && (
          <section className="results-section" ref={resultsRef} aria-live="polite" aria-labelledby="results-title" tabIndex={-1}>
            <div className="section-heading results-heading">
              <h2 id="results-title">{searchedFor.mode === 'number' ? `قطار رقم ${searchedFor.number}` : `${searchedFor.origin} إلى ${searchedFor.destination}`}</h2>
              <span className="result-count">{results.length} {results.length === 1 ? 'موعد' : 'مواعيد'}</span>
            </div>
            {results.length > 0 ? (
              <div className="result-list">
                {results.map((result, index) => <ScheduleCard key={`${result.trainNumber}-${result.trainType}-${index}`} schedule={result} onSelect={openJourney} />)}
              </div>
            ) : (
              <div className="empty-state">
                <span className="empty-icon"><Search size={22} /></span>
                <div>
                  <h3>مش لاقيين مواعيد مطابقة</h3>
                  <p>راجع رقم القطار أو جرّب محطات تانية من الجداول المتاحة.</p>
                </div>
              </div>
            )}
            <p className="schedule-note">المواعيد المعروضة جداول دورية وليست رحلات بتاريخ محدد. تأكد من الجهة الرسمية قبل السفر.</p>
          </section>
        )}

        <section className="routes-section" id="routes" aria-labelledby="routes-title">
          <div className="section-heading">
            <h2 id="routes-title">مسارات قطارات متاحة</h2>
          </div>

          <div className="route-grid" id="route-grid">
            {routeGroups.slice(0, 12).map((route) => (
              <button className="route-card" key={`${route.origin}-${route.destination}`} type="button" onClick={() => pickRoute(route.origin, route.destination)}>
                <span className="route-count"><b>{route.count}</b><small>{route.count === 1 ? 'قطار' : 'قطارات'}</small></span>
                <span className="route-detail">
                  <span className="route-stop route-origin"><i /><span>من {route.origin}</span></span>
                  <span className="route-rail" aria-hidden="true" />
                  <span className="route-stop route-destination"><i /><strong>إلى {route.destination}</strong></span>
                </span>
                <ArrowUpLeft className="route-open" size={17} aria-hidden="true" />
              </button>
            ))}
          </div>

          <div className="schedule-disclaimer"><Clock3 size={16} /><p>الأعداد بتوضح مواعيد القطارات المسجلة لكل مسار، وممكن تختلف الرحلات حسب يوم السفر.</p></div>
        </section>
      </main>}

      <dialog ref={loginDialogRef} className="login-dialog" aria-labelledby="login-title" onCancel={(event) => { event.preventDefault(); setLoginOpen(false) }} onClose={() => setLoginOpen(false)}>
        <button className="dialog-close" type="button" aria-label="إغلاق" onClick={() => setLoginOpen(false)}><X size={19} /></button>
        <div className="login-layout">
          <section className="login-panel">
            <span className="login-icon"><LogIn size={22} /></span>
            <p className="login-eyebrow">أهلاً بعودتك</p>
            <h2 id="login-title">سجّل دخولك</h2>
            <p className="login-intro">استخدم بيانات حسابك لمتابعة حجوزاتك ورحلاتك.</p>
            <form className="login-form" onSubmit={handleLogin}>
              <label htmlFor="login-email">البريد الإلكتروني</label>
              <input id="login-email" name="email" type="email" autoComplete="email" placeholder="name@example.com" required autoFocus />
              <label htmlFor="login-password">كلمة المرور</label>
              <div className="password-field">
                <input id="login-password" name="password" type={showLoginPassword ? 'text' : 'password'} autoComplete="current-password" placeholder="اكتب كلمة المرور" required />
                <button type="button" className="password-toggle" aria-label={showLoginPassword ? 'إخفاء كلمة المرور' : 'إظهار كلمة المرور'} onClick={() => setShowLoginPassword((visible) => !visible)}>
                  {showLoginPassword ? <EyeOff size={18} /> : <Eye size={18} />}
                </button>
              </div>
              {loginError && <p className="login-error" role="alert">{loginError}</p>}
              <button className="login-submit" type="submit" disabled={loginPending}>{loginPending ? 'جارٍ تسجيل الدخول…' : 'دخول إلى حسابي'}<ArrowRight size={17} /></button>
            </form>
            <p className="login-public-note"><ShieldCheck size={15} /> بياناتك تُستخدم لتسجيل الدخول الآمن إلى حسابك.</p>
          </section>
          <aside className="login-aside" aria-label="مميزات حسابك">
            <span className="login-aside-mark"><TrainFront size={27} /></span>
            <span className="login-aside-kicker">رحلتك تبدأ من هنا</span>
            <h3>كل رحلاتك<br />في مكان واحد</h3>
            <p>ادخل إلى حسابك وتابع حجوزاتك بسهولة، وخلي تفاصيل رحلتك دايمًا قريبة منك.</p>
            <div className="login-aside-route"><span /><i /><span /></div>
            <small>نوصلك لكل محطة</small>
          </aside>
        </div>
      </dialog>

      <footer className="site-footer">
        <div className="page-width footer-content">
          <a className="brand footer-brand" href="#home"><span className="brand-mark"><TrainFront size={19} /></span><span className="brand-name">قطارات <b>مصر</b></span></a>
          <p>جداول القطارات المتاحة للضيوف بدون حساب.</p>
          <a href="https://www.qetarmasr.com/p/data-source" target="_blank" rel="noreferrer">مصدر بيانات المواعيد</a>
        </div>
      </footer>
    </>
  )
}

function ScheduleCard({ schedule, onSelect }: { schedule: Schedule; onSelect: (schedule: Schedule) => void }) {
  return (
    <article className="schedule-card" role="button" tabIndex={0} onClick={() => onSelect(schedule)} onKeyDown={(event) => {
      if (event.key === 'Enter' || event.key === ' ') {
        event.preventDefault()
        onSelect(schedule)
      }
    }} aria-label={`عرض تفاصيل قطار ${schedule.trainNumber}`}>
      <div className="schedule-number"><span>قطار</span><strong>{schedule.trainNumber}</strong></div>
      <div className="schedule-main">
        <span className="schedule-type">{scheduleTypes[schedule.trainType] ?? schedule.trainType}</span>
        <div className="schedule-route">
          <div className="schedule-stop"><i className="stop-dot" /><span><small>قيام</small><strong>{schedule.originStation}</strong><time>{schedule.departureTime}</time></span></div>
          <div className="schedule-track" aria-hidden="true"><span /></div>
          <div className="schedule-stop"><i className="stop-dot stop-dot-filled" /><span><small>وصول</small><strong>{schedule.destinationStation}</strong><time>{schedule.arrivalTime}</time></span></div>
        </div>
      </div>
      <ArrowUpLeft className="schedule-open" size={17} aria-hidden="true" />
    </article>
  )
}

function JourneyHero({ schedule }: { schedule: Schedule }) {
  const duration = formatDuration(schedule)
  const stops = getStopsFor(schedule)
  const stopSummary = stops ? `${stops.length - 2} محطة توقف` : 'محطتان مسجلتان'
  return (
    <section className="journey-hero" aria-labelledby="journey-title">
      <div className="detail-breadcrumb"><span>مواعيد القطارات</span><ArrowUpLeft size={13} /><span>تفاصيل الرحلة</span></div>
      <h1 id="journey-title">قطار رقم {schedule.trainNumber}</h1>
      <div className="journey-tags"><span>{scheduleTypes[schedule.trainType] ?? schedule.trainType}</span><span>جدول دوري</span></div>
      <p className="journey-description">من {schedule.originStation} إلى {schedule.destinationStation} — القيام {schedule.departureTime}، والوصول {schedule.arrivalTime}{isOvernight(schedule) ? ' في اليوم التالي' : ''}.</p>
      <div className="journey-glance">
        <div className="glance-status"><span className="status-dot" /> الموعد حسب الجدول الدوري</div>
        <div className="glance-route">
          <div className="glance-stop"><strong>{schedule.departureTime}</strong><span>قيام {schedule.originStation}</span></div>
          <div className="glance-track"><span>{duration}</span></div>
          <div className="glance-stop"><strong>{schedule.arrivalTime}</strong><span>وصول {schedule.destinationStation}{isOvernight(schedule) ? ' · تاني يوم' : ''}</span></div>
        </div>
        <div className="glance-meta"><span><Route size={15} /> {stopSummary}</span><span><Clock3 size={15} /> مدة الرحلة {duration}</span></div>
      </div>
    </section>
  )
}

function JourneyDetails({ schedule, onBack, onSelect }: { schedule: Schedule; onBack: () => void; onSelect: (schedule: Schedule) => void }) {
  const stops = getStopsFor(schedule)
  const stopSummary = stops ? `${stops.length - 2} محطة توقف` : 'محطتان'
  const related = schedules
    .filter((item) => item.originStation === schedule.originStation && item.destinationStation === schedule.destinationStation && item.trainNumber !== schedule.trainNumber)
    .sort((a, b) => getMinutes(a.departureTime) - getMinutes(b.departureTime))
    .slice(0, 5)

  return (
    <main className="page-width journey-content">
      <div className="detail-toolbar">
        <button className="back-button" type="button" onClick={onBack}><ArrowRight size={17} /> رجوع لنتائج الرحلات</button>
        <span>الجدول المتكرر · بدون تاريخ سفر محدد</span>
      </div>

      <div className="journey-layout">
        <section className="timeline-panel" aria-labelledby="stops-title">
          <header className="timeline-heading">
            <div><h2 id="stops-title">خط سير قطار {schedule.trainNumber}</h2><p>المحطات المسجلة في جدول الرحلة</p></div>
            <span className="stops-count">{stopSummary}</span>
          </header>
          {stops ? (
            <div className="stop-list detailed-stops">
              {stops.map((stop, index) => <StopRow key={`${index}-${stop.station}`} stop={stop} index={index} total={stops.length} />)}
            </div>
          ) : (
            <div className="stop-list">
              <div className="timeline-row">
                <time>{schedule.departureTime}</time>
                <span className="stop-indicator"><i /></span>
                <div className="stop-description"><strong>{schedule.originStation}</strong><span>محطة القيام</span></div>
              </div>
              <div className="timeline-row timeline-gap">
                <span className="gap-duration">{formatDuration(schedule)}</span>
                <span className="stop-indicator"><i /></span>
                <div className="unlisted-stops"><strong>المحطات الوسيطة غير مدرجة</strong><span>الجدول المتاح يوضح محطة القيام والوصول فقط.</span></div>
              </div>
              <div className="timeline-row timeline-final">
                <time>{schedule.arrivalTime}</time>
                <span className="stop-indicator"><i /></span>
                <div className="stop-description"><strong>{schedule.destinationStation}</strong><span>محطة الوصول{isOvernight(schedule) ? ' · اليوم التالي' : ''}</span></div>
              </div>
            </div>
          )}
          <div className="timeline-note"><ShieldCheck size={16} /><p>{stops ? <>المحطات والأوقات من بيانات <a href={train163Source} target="_blank" rel="noreferrer">EgyptTrains</a>، وهو مصدر مستقل عن هيئة السكة الحديد. آخر تحديث للمصدر 18 أغسطس 2026.</> : 'المواعيد المعروضة مأخوذة من جدول دوري، وقد تختلف رحلة اليوم. تأكد من الجهة الرسمية قبل السفر.'}</p></div>
        </section>

        <aside className="journey-aside">
          <section className="journey-facts" aria-labelledby="facts-title">
            <h2 id="facts-title">تفاصيل الرحلة</h2>
            <div className="fact-row"><span>رقم القطار</span><strong>{schedule.trainNumber}</strong></div>
            <div className="fact-row"><span>نوع القطار</span><strong>{scheduleTypes[schedule.trainType] ?? schedule.trainType}</strong></div>
            <div className="fact-row"><span>محطة القيام</span><strong>{schedule.originStation} · {schedule.departureTime}</strong></div>
            <div className="fact-row"><span>محطة الوصول</span><strong>{schedule.destinationStation} · {schedule.arrivalTime}</strong></div>
            <div className="fact-row"><span>مدة الرحلة</span><strong>{formatDuration(schedule)}</strong></div>
            {stops && <div className="fact-row"><span>محطات التوقف</span><strong>{stops.length - 2} محطة</strong></div>}
          </section>

          {related.length > 0 && <section className="related-trains" aria-labelledby="related-title">
            <h2 id="related-title">قطارات أخرى على نفس المسار</h2>
            <div className="related-list">
              {related.map((item) => (
                <button className="related-train" type="button" key={`${item.trainNumber}-${item.trainType}`} onClick={() => onSelect(item)}>
                  <span className="related-number">{item.trainNumber}</span>
                  <span className="related-info"><strong>{scheduleTypes[item.trainType] ?? item.trainType}</strong><small>{item.departureTime} ← {item.arrivalTime}</small></span>
                  <ArrowUpLeft size={15} />
                </button>
              ))}
            </div>
          </section>}
        </aside>
      </div>
    </main>
  )
}

function StopRow({ stop, index, total }: { stop: TrainStop; index: number; total: number }) {
  const isFirst = index === 0
  const isLast = index === total - 1
  const detail = isFirst
    ? 'محطة القيام'
    : isLast
      ? `محطة الوصول · تاني يوم`
      : `${stop.elapsed} · ${stop.distanceKm} كم · يقف ${stop.stopMinutes} ${stop.stopMinutes === 1 ? 'دقيقة' : 'دقائق'}`

  return (
    <div className={`timeline-row detailed-stop${isLast ? ' timeline-final' : ''}`}>
      <div className="stop-time-group">
        <time>{formatArabicTime(stop.arrival ?? stop.departure ?? '')}</time>
        {stop.arrival && stop.departure && <span>قيام {formatArabicTime(stop.departure)}</span>}
      </div>
      <span className="stop-indicator"><i /></span>
      <div className="stop-description"><strong>{stop.station}</strong><span>{detail}</span></div>
    </div>
  )
}

function getStopsFor(schedule: Schedule) {
  return schedule.trainNumber === '163' && schedule.originStation === 'أسوان' && schedule.destinationStation === 'الإسكندرية'
    ? train163Stops
    : null
}

function formatArabicTime(time: string) {
  const [clock, meridiem] = time.split(' ')
  return `${clock} ${meridiem === 'AM' ? 'ص' : 'م'}`
}

function formatDuration(schedule: Schedule) {
  let total = getMinutes(schedule.arrivalTime) - getMinutes(schedule.departureTime)
  if (total < 0) total += 24 * 60
  const hours = Math.floor(total / 60)
  const minutes = total % 60
  return `${hours} ساعة${minutes ? ` و${minutes} دقيقة` : ''}`
}

function isOvernight(schedule: Schedule) {
  return getMinutes(schedule.arrivalTime) < getMinutes(schedule.departureTime)
}

export default App

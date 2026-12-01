import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react'
import {
  ArrowRight,
  ArrowLeftRight,
  ArrowUpLeft,
  CalendarDays,
  CircleDot,
  Copy,
  Clock3,
  Eye,
  EyeOff,
  Globe2,
  KeyRound,
  LogIn,
  MapPin,
  Route,
  Search,
  ShieldCheck,
  TrainFront,
  UserPlus,
  X,
} from 'lucide-react'
import { scheduleTypes, schedules, sourceUpdatedAt, stations, type Schedule } from './schedules'
import { train163Source, train163Stops, type TrainStop } from './train163Stops'
import RoleWorkspace, { type SignedInUser } from './RoleWorkspace'

type SearchMode = 'stations' | 'number'
type AuthMode = 'login' | 'register' | 'forgot' | 'reset'

const apiRoot = (import.meta.env.VITE_API_BASE_URL ?? '/api').replace(/\/$/, '')

async function getAuthError(response: Response, fallback: string) {
  let body: unknown
  try { body = await response.json() } catch { return fallback }

  if (Array.isArray(body)) {
    const errors = body as Array<{ code?: string; description?: string }>
    const descriptions = errors.map((error) => {
      switch (error.code) {
        case 'DuplicateUserName':
        case 'DuplicateEmail': return 'البريد الإلكتروني مسجل بالفعل.'
        case 'PasswordTooShort': return 'كلمة المرور يجب أن تحتوي على 6 أحرف على الأقل.'
        case 'PasswordRequiresDigit': return 'أضف رقمًا واحدًا على الأقل إلى كلمة المرور.'
        case 'PasswordRequiresLower': return 'أضف حرفًا صغيرًا واحدًا على الأقل.'
        case 'PasswordRequiresUpper': return 'أضف حرفًا كبيرًا واحدًا على الأقل.'
        case 'PasswordRequiresNonAlphanumeric': return 'أضف رمزًا مثل ! أو # إلى كلمة المرور.'
        case 'InvalidEmail': return 'صيغة البريد الإلكتروني غير صحيحة.'
        default: return error.description ?? ''
      }
    }).filter(Boolean)
    if (descriptions.length) return descriptions.join(' ')
  }

  if (body && typeof body === 'object' && 'message' in body && typeof body.message === 'string') {
    if (body.message === 'Invalid email.') return 'لم نعثر على حساب بهذا البريد الإلكتروني.'
    if (body.message === 'Invalid email or reset token.') return 'البريد الإلكتروني أو رمز الاستعادة غير صحيح.'
    return body.message
  }
  return fallback
}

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

type TrainStopsResponse = {
  sourceUrl: string
  stops: Array<{ station: string; time: string | null; note: string | null; stopsHere: boolean }>
}

type LoadedStops = { stops: TrainStop[] | null; sourceUrl: string | null; isLoading: boolean; hasError: boolean }

const trainStopRequests = new Map<string, Promise<TrainStopsResponse | null>>()

function requestTrainStops(trainNumber: string) {
  const existing = trainStopRequests.get(trainNumber)
  if (existing) return existing

  const request = fetch(`${apiRoot}/trains/${encodeURIComponent(trainNumber)}/stops`)
    .then(async (response) => {
      if (response.status === 404) return null
      if (!response.ok) throw new Error('تعذر تحميل محطات القطار.')
      return response.json() as Promise<TrainStopsResponse>
    })
    .then((result) => {
      if (!result?.stops.length) trainStopRequests.delete(trainNumber)
      return result
    })
    .catch((error: unknown) => {
      trainStopRequests.delete(trainNumber)
      throw error
    })
  trainStopRequests.set(trainNumber, request)
  return request
}

function useTrainStops(schedule: Schedule): LoadedStops & { retry: () => void } {
  const [attempt, setAttempt] = useState(0)
  const [loaded, setLoaded] = useState<LoadedStops>({ stops: null, sourceUrl: null, isLoading: true, hasError: false })

  useEffect(() => {
    let active = true
    const fallbackStops = getStopsFor(schedule)
    setLoaded({ stops: fallbackStops, sourceUrl: fallbackStops ? train163Source : null, isLoading: true, hasError: false })

    requestTrainStops(schedule.trainNumber)
      .then((result) => {
        if (!active) return
        if (result?.stops.length) {
          setLoaded({
            stops: result.stops.map((stop) => ({
              station: stop.station,
              arrival: stop.time ?? undefined,
              note: stop.note ?? undefined,
              stopsHere: stop.stopsHere,
            })),
            sourceUrl: result.sourceUrl,
            isLoading: false,
            hasError: false,
          })
        } else {
          setLoaded({ stops: fallbackStops, sourceUrl: fallbackStops ? train163Source : null, isLoading: false, hasError: false })
        }
      })
      .catch(() => {
        if (active) setLoaded({ stops: fallbackStops, sourceUrl: fallbackStops ? train163Source : null, isLoading: false, hasError: true })
      })

    return () => { active = false }
  }, [schedule.trainNumber, schedule.originStation, schedule.destinationStation, attempt])

  return { ...loaded, retry: () => setAttempt((value) => value + 1) }
}

function scheduledStopCount(stops: TrainStop[]) {
  return stops.slice(1, -1).filter((stop) => stop.stopsHere !== false).length
}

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
  const [authSuccess, setAuthSuccess] = useState('')
  const [authMode, setAuthMode] = useState<AuthMode>('login')
  const [authEmail, setAuthEmail] = useState('')
  const [resetToken, setResetToken] = useState('')
  const [tokenCopied, setTokenCopied] = useState(false)
  const [showLoginPassword, setShowLoginPassword] = useState(false)
  const [currentUser, setCurrentUser] = useState<SignedInUser | null>(null)
  const [isSignedIn, setIsSignedIn] = useState(() => Boolean(sessionStorage.getItem('trains.accessToken')))
  const [workspaceOpen, setWorkspaceOpen] = useState(() => Boolean(sessionStorage.getItem('trains.accessToken')))
  const [authRestoring, setAuthRestoring] = useState(() => Boolean(sessionStorage.getItem('trains.accessToken')))

  useEffect(() => {
    const token = sessionStorage.getItem('trains.accessToken')
    if (!token) return

    let active = true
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

  function changeAuthMode(nextMode: AuthMode) {
    setAuthMode(nextMode)
    setLoginError('')
    setAuthSuccess('')
    setShowLoginPassword(false)
    setTokenCopied(false)
  }

  async function copyResetToken() {
    try {
      await navigator.clipboard.writeText(resetToken)
      setTokenCopied(true)
    } catch {
      setLoginError('تعذر النسخ تلقائيًا. حدّد الرمز وانسخه يدويًا.')
    }
  }

  async function handleLogin(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setLoginPending(true)
    setLoginError('')
    const form = new FormData(event.currentTarget)
    const email = String(form.get('email') ?? '').trim()

    try {
      const response = await fetch(`${apiRoot}/auth/login`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          email,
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
      setAuthEmail(email)
      setIsSignedIn(true)
      setWorkspaceOpen(true)
      setLoginOpen(false)
    } catch (error) {
      setLoginError(error instanceof TypeError ? 'مش قادرين نوصل للخادم. تأكد من تشغيل الـ API.' : error instanceof Error ? error.message : 'حصلت مشكلة أثناء تسجيل الدخول.')
    } finally {
      setLoginPending(false)
    }
  }

  async function handleRegister(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setLoginPending(true)
    setLoginError('')
    setAuthSuccess('')
    const form = new FormData(event.currentTarget)
    const email = String(form.get('email') ?? '').trim()

    try {
      const response = await fetch(`${apiRoot}/auth/register`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          fullName: form.get('fullName'),
          email,
          password: form.get('password'),
        }),
      })

      if (!response.ok) throw new Error(await getAuthError(response, 'تعذر إنشاء الحساب. راجع البيانات وحاول مرة أخرى.'))
      setAuthEmail(email)
      changeAuthMode('login')
      setAuthSuccess('تم إنشاء حساب المسافر. سجّل الدخول للمتابعة.')
    } catch (error) {
      setLoginError(error instanceof TypeError ? 'تعذر الاتصال بالخادم. تأكد من تشغيل الـ API.' : error instanceof Error ? error.message : 'حدثت مشكلة أثناء إنشاء الحساب.')
    } finally {
      setLoginPending(false)
    }
  }

  async function handleForgotPassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setLoginPending(true)
    setLoginError('')
    setAuthSuccess('')
    const form = new FormData(event.currentTarget)
    const email = String(form.get('email') ?? '').trim()

    try {
      const response = await fetch(`${apiRoot}/auth/forgot-password`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email }),
      })
      if (response.status === 404) throw new Error('إعادة التعيين بالبريد غير مفعّلة في بيئة التشغيل هذه. جرّبها محليًا أو أعد إعداد خدمة البريد.')
      if (!response.ok) throw new Error(await getAuthError(response, 'تعذر إنشاء رمز الاستعادة. تأكد من البريد الإلكتروني.'))

      const result = await response.json() as { resetToken?: string }
      if (!result.resetToken) throw new Error('الخادم لم يُرجع رمز الاستعادة.')
      setAuthEmail(email)
      setResetToken(result.resetToken)
      changeAuthMode('reset')
      setAuthSuccess('تم تجهيز رمز الاستعادة المحلي. انسخه ثم أكمل تعيين كلمة المرور.')
    } catch (error) {
      setLoginError(error instanceof TypeError ? 'تعذر الاتصال بالخادم. تأكد من تشغيل الـ API.' : error instanceof Error ? error.message : 'حدثت مشكلة أثناء إنشاء رمز الاستعادة.')
    } finally {
      setLoginPending(false)
    }
  }

  async function handleResetPassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setLoginPending(true)
    setLoginError('')
    setAuthSuccess('')
    const form = new FormData(event.currentTarget)

    try {
      const response = await fetch(`${apiRoot}/auth/reset-password`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          email: String(form.get('email') ?? '').trim(),
          token: form.get('token'),
          newPassword: form.get('newPassword'),
        }),
      })
      if (response.status === 404) throw new Error('إعادة تعيين كلمة المرور متاحة للتجربة المحلية فقط حتى إعداد خدمة البريد.')
      if (!response.ok) throw new Error(await getAuthError(response, 'تعذر تغيير كلمة المرور. راجع رمز الاستعادة وحاول مرة أخرى.'))

      setResetToken('')
      changeAuthMode('login')
      setAuthSuccess('تم تغيير كلمة المرور. يمكنك تسجيل الدخول الآن.')
    } catch (error) {
      setLoginError(error instanceof TypeError ? 'تعذر الاتصال بالخادم. تأكد من تشغيل الـ API.' : error instanceof Error ? error.message : 'حدثت مشكلة أثناء تغيير كلمة المرور.')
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
              <button className="login-link" type="button" onClick={() => {
                if (currentUser) setWorkspaceOpen(true)
                else { changeAuthMode('login'); setLoginOpen(true) }
              }}>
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

      <dialog ref={loginDialogRef} className={`login-dialog login-dialog-${authMode}`} aria-labelledby="login-title" onCancel={(event) => { event.preventDefault(); setLoginOpen(false) }} onClose={() => setLoginOpen(false)}>
        <button className="dialog-close" type="button" aria-label="إغلاق" onClick={() => setLoginOpen(false)}><X size={19} /></button>
        <div className="login-layout">
          <section className="login-panel">
            <span className="login-icon">{authMode === 'register' ? <UserPlus size={22} /> : authMode === 'login' ? <LogIn size={22} /> : <KeyRound size={22} />}</span>
            <p className="login-eyebrow">{authMode === 'login' ? 'أهلاً بعودتك' : authMode === 'register' ? 'خطوة جديدة في رحلتك' : 'استعادة الوصول إلى حسابك'}</p>
            <h2 id="login-title">{authMode === 'login' ? 'سجّل دخولك' : authMode === 'register' ? 'إنشاء حساب جديد' : authMode === 'forgot' ? 'نسيت كلمة المرور؟' : 'تعيين كلمة مرور جديدة'}</h2>
            <p className="login-intro">{authMode === 'login' ? 'استخدم بيانات حسابك لمتابعة حجوزاتك ورحلاتك.' : authMode === 'register' ? 'أنشئ حساب مسافر لتتابع رحلاتك وحجوزاتك.' : authMode === 'forgot' ? 'اكتب البريد المرتبط بحسابك لبدء الاستعادة.' : 'أدخل رمز الاستعادة واختار كلمة مرور جديدة.'}</p>
            {authSuccess && <p className="login-success" role="status">{authSuccess}</p>}

            {authMode === 'login' && <form className="login-form" onSubmit={handleLogin}>
              <label htmlFor="login-email">البريد الإلكتروني</label>
              <input id="login-email" name="email" type="email" autoComplete="email" placeholder="name@example.com" value={authEmail} onChange={(event) => setAuthEmail(event.target.value)} required autoFocus />
              <label htmlFor="login-password">كلمة المرور</label>
              <div className="password-field">
                <input id="login-password" name="password" type={showLoginPassword ? 'text' : 'password'} autoComplete="current-password" placeholder="اكتب كلمة المرور" required />
                <button type="button" className="password-toggle" aria-label={showLoginPassword ? 'إخفاء كلمة المرور' : 'إظهار كلمة المرور'} onClick={() => setShowLoginPassword((visible) => !visible)}>
                  {showLoginPassword ? <EyeOff size={18} /> : <Eye size={18} />}
                </button>
              </div>
              {loginError && <p className="login-error" role="alert">{loginError}</p>}
              <button className="login-forgot-link" type="button" onClick={() => changeAuthMode('forgot')}>نسيت كلمة المرور؟</button>
              <button className="login-submit" type="submit" disabled={loginPending}>{loginPending ? 'جارٍ تسجيل الدخول…' : 'دخول إلى حسابي'}<ArrowRight size={17} /></button>
              <p className="auth-switch">ليس لديك حساب؟ <button type="button" onClick={() => changeAuthMode('register')}>أنشئ حسابًا</button></p>
            </form>}

            {authMode === 'register' && <form className="login-form" onSubmit={handleRegister}>
              <label htmlFor="register-name">الاسم بالكامل</label>
              <input id="register-name" name="fullName" type="text" autoComplete="name" placeholder="اكتب اسمك" maxLength={100} required autoFocus />
              <label htmlFor="register-email">البريد الإلكتروني</label>
              <input id="register-email" name="email" type="email" autoComplete="email" placeholder="name@example.com" value={authEmail} onChange={(event) => setAuthEmail(event.target.value)} maxLength={256} required />
              <label htmlFor="register-password">كلمة المرور</label>
              <div className="password-field">
                <input id="register-password" name="password" type={showLoginPassword ? 'text' : 'password'} autoComplete="new-password" placeholder="أنشئ كلمة مرور قوية" minLength={6} required />
                <button type="button" className="password-toggle" aria-label={showLoginPassword ? 'إخفاء كلمة المرور' : 'إظهار كلمة المرور'} onClick={() => setShowLoginPassword((visible) => !visible)}>
                  {showLoginPassword ? <EyeOff size={18} /> : <Eye size={18} />}
                </button>
              </div>
              <p className="password-hint">استخدم حرفًا كبيرًا وصغيرًا ورقمًا ورمزًا مثل !</p>
              {loginError && <p className="login-error" role="alert">{loginError}</p>}
              <button className="login-submit" type="submit" disabled={loginPending}>{loginPending ? 'جارٍ إنشاء الحساب…' : 'إنشاء حساب مسافر'}<ArrowRight size={17} /></button>
              <p className="auth-switch">لديك حساب بالفعل؟ <button type="button" onClick={() => changeAuthMode('login')}>سجّل الدخول</button></p>
            </form>}

            {authMode === 'forgot' && <form className="login-form" onSubmit={handleForgotPassword}>
              <label htmlFor="forgot-email">البريد الإلكتروني</label>
              <input id="forgot-email" name="email" type="email" autoComplete="email" placeholder="name@example.com" value={authEmail} onChange={(event) => setAuthEmail(event.target.value)} required autoFocus />
              {loginError && <p className="login-error" role="alert">{loginError}</p>}
              <button className="login-submit" type="submit" disabled={loginPending}>{loginPending ? 'جارٍ تجهيز الاستعادة…' : 'إنشاء رمز الاستعادة'}<ArrowRight size={17} /></button>
              <p className="reset-local-note"><ShieldCheck size={15} /> الاستعادة متاحة محليًا حاليًا، ولا يُرسل بريد إلكتروني.</p>
              <p className="auth-switch"><button type="button" onClick={() => changeAuthMode('login')}>العودة لتسجيل الدخول</button></p>
            </form>}

            {authMode === 'reset' && <form className="login-form" onSubmit={handleResetPassword}>
              <label htmlFor="reset-email">البريد الإلكتروني</label>
              <input id="reset-email" name="email" type="email" autoComplete="email" value={authEmail} onChange={(event) => setAuthEmail(event.target.value)} required />
              <label htmlFor="reset-token">رمز الاستعادة</label>
              <div className="reset-token-row">
                <textarea id="reset-token" className="reset-token-input" name="token" rows={3} dir="ltr" autoComplete="one-time-code" value={resetToken} onChange={(event) => setResetToken(event.target.value)} required />
                <button type="button" className="reset-token-copy" onClick={copyResetToken} disabled={!resetToken} aria-label="نسخ رمز الاستعادة">
                  <Copy size={17} /><span>{tokenCopied ? 'تم النسخ' : 'نسخ'}</span>
                </button>
              </div>
              <label htmlFor="reset-password">كلمة المرور الجديدة</label>
              <div className="password-field">
                <input id="reset-password" name="newPassword" type={showLoginPassword ? 'text' : 'password'} autoComplete="new-password" placeholder="اختر كلمة مرور قوية" minLength={6} required />
                <button type="button" className="password-toggle" aria-label={showLoginPassword ? 'إخفاء كلمة المرور' : 'إظهار كلمة المرور'} onClick={() => setShowLoginPassword((visible) => !visible)}>
                  {showLoginPassword ? <EyeOff size={18} /> : <Eye size={18} />}
                </button>
              </div>
              <p className="password-hint">استخدم حرفًا كبيرًا وصغيرًا ورقمًا ورمزًا مثل !</p>
              {loginError && <p className="login-error" role="alert">{loginError}</p>}
              <button className="login-submit" type="submit" disabled={loginPending}>{loginPending ? 'جارٍ تغيير كلمة المرور…' : 'حفظ كلمة المرور الجديدة'}<ArrowRight size={17} /></button>
              <p className="auth-switch"><button type="button" onClick={() => changeAuthMode('login')}>العودة لتسجيل الدخول</button></p>
            </form>}

            {authMode === 'login' && <p className="login-public-note"><ShieldCheck size={15} /> بياناتك تُستخدم لتسجيل الدخول الآمن إلى حسابك.</p>}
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
  const { stops, isLoading } = useTrainStops(schedule)
  const stopSummary = stops ? `${stops.length} محطة على المسار` : isLoading ? 'جارٍ تحميل المحطات' : 'تفاصيل المحطات غير متاحة'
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
  const { stops, sourceUrl, isLoading, hasError, retry } = useTrainStops(schedule)
  const stopSummary = stops ? `${stops.length} محطة` : isLoading ? 'جارٍ التحميل' : 'غير متاح'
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
          {isLoading && !stops ? (
            <div className="workspace-message journey-stops-loading" role="status"><span className="workspace-spinner" /> جارٍ تحميل محطات القطار ومواعيدها…</div>
          ) : stops ? (
            <div className="stop-list detailed-stops">
              {stops.map((stop, index) => <StopRow key={`${index}-${stop.station}`} stop={stop} index={index} total={stops.length} arrivalNextDay={isOvernight(schedule)} />)}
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
          <div className="timeline-note"><ShieldCheck size={16} /><p>{stops && sourceUrl ? <>محطات الوقوف ومواعيدها حسب الجدول المنشور لدى <a href={sourceUrl} target="_blank" rel="noreferrer">QetarMasr</a>. تظهر نقاط المرور دون توقف بوضوح، وقد تتغير مواعيد التشغيل؛ تأكد من الجهة الرسمية قبل السفر.</> : stops ? 'المحطات المعروضة من البيانات المحلية للقطار.' : isLoading ? 'جارٍ طلب تفاصيل المحطات من مصدر الجداول.' : hasError ? <>تعذر تحميل قائمة المحطات الآن. <button className="retry-stops-button" type="button" onClick={retry}>إعادة المحاولة</button> أو <a href={`https://www.qetarmasr.com/train/${encodeURIComponent(schedule.trainNumber)}`} target="_blank" rel="noreferrer">افتح صفحة القطار بالمصدر</a>.</> : <>لم تتوفر قائمة محطات مفصلة لهذا القطار. <a href={`https://www.qetarmasr.com/train/${encodeURIComponent(schedule.trainNumber)}`} target="_blank" rel="noreferrer">افتح صفحة القطار بالمصدر</a>.</>}</p></div>
        </section>

        <aside className="journey-aside">
          <section className="journey-facts" aria-labelledby="facts-title">
            <h2 id="facts-title">تفاصيل الرحلة</h2>
            <div className="fact-row"><span>رقم القطار</span><strong>{schedule.trainNumber}</strong></div>
            <div className="fact-row"><span>نوع القطار</span><strong>{scheduleTypes[schedule.trainType] ?? schedule.trainType}</strong></div>
            <div className="fact-row"><span>محطة القيام</span><strong>{schedule.originStation} · {schedule.departureTime}</strong></div>
            <div className="fact-row"><span>محطة الوصول</span><strong>{schedule.destinationStation} · {schedule.arrivalTime}</strong></div>
            <div className="fact-row"><span>مدة الرحلة</span><strong>{formatDuration(schedule)}</strong></div>
            {stops && <div className="fact-row"><span>محطات التوقف</span><strong>{scheduledStopCount(stops)} محطة</strong></div>}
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

function StopRow({ stop, index, total, arrivalNextDay }: { stop: TrainStop; index: number; total: number; arrivalNextDay: boolean }) {
  const isFirst = index === 0
  const isLast = index === total - 1
  const time = stop.arrival ?? stop.departure
  const detail = isFirst
    ? 'محطة القيام'
    : isLast
      ? `محطة الوصول${arrivalNextDay ? ' · تاني يوم' : ''}`
      : stop.stopsHere === false
        ? 'يمر القطار دون توقف'
        : stop.note ?? `${stop.elapsed} · ${stop.distanceKm} كم · يقف ${stop.stopMinutes} ${stop.stopMinutes === 1 ? 'دقيقة' : 'دقائق'}`

  return (
    <div className={`timeline-row detailed-stop${isLast ? ' timeline-final' : ''}`}>
      <div className="stop-time-group">
        {time ? <time>{formatArabicTime(time)}</time> : <span className="stop-time-missing">مرور</span>}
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
  if (meridiem === 'ص' || meridiem === 'م') return `${clock} ${meridiem}`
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

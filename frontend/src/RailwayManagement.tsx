import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react'
import { AlertCircle, ArrowLeft, ArrowRight, BadgeCheck, CalendarDays, ClipboardList, FileText, MapPin, Pencil, Plus, Route, Search, Tag, TrainFront, Trash2, X } from 'lucide-react'
import Swal from 'sweetalert2'
import 'sweetalert2/dist/sweetalert2.min.css'
import {
  displayField, managementSections, railwayRequest, resources, rowLabel,
  type Field, type Lookups, type ManagementSection, type RailwayRow, type ResourceKey,
} from './railwayAdmin'

const icons = {
  stations: MapPin, traintypes: BadgeCheck, trains: TrainFront, routes: Route, routestations: MapPin,
  schedules: CalendarDays, journeys: FileText, journeystops: ClipboardList, fares: Tag,
}
const pageSize = 15

const alert = Swal.mixin({
  target: '.workspace-admin',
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

function errorText(error: unknown) {
  if (error instanceof TypeError) return 'تعذّر الاتصال بالخادم. حاول مرة أخرى.'
  return error instanceof Error ? error.message : 'تعذّر إتمام الطلب.'
}

export default function RailwayManagement({ section, onChange }: { section: ManagementSection; onChange: () => void }) {
  const available = managementSections[section]
  const [resource, setResource] = useState(available[0])

  return <>
    {available.length > 1 && <nav className="workspace-resource-nav" aria-label="أقسام الإدارة">
      {available.map((key) => {
        const Icon = icons[key]
        return <button key={key} className={`workspace-nav-item${resource === key ? ' is-active' : ''}`}
          type="button" aria-pressed={resource === key} onClick={() => setResource(key)}>
          <Icon size={16} /><span>{resources[key].title}</span>
        </button>
      })}
    </nav>}
    <ResourcePanel key={resource} resource={resource} onChange={onChange} />
  </>
}

function ResourcePanel({ resource, onChange }: { resource: ResourceKey; onChange: () => void }) {
  const definition = resources[resource]
  const Icon = icons[resource]
  const [data, setData] = useState<{ rows: RailwayRow[]; lookups: Lookups } | null>(null)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)
  const [filter, setFilter] = useState('')
  const [page, setPage] = useState(0)
  const [busy, setBusy] = useState(false)
  const [editor, setEditor] = useState<{ row: RailwayRow | null } | null>(null)
  const editRequest = useRef<AbortController>(null)

  useEffect(() => {
    const controller = new AbortController()
    const related = new Set<ResourceKey>()
    for (const field of resources[resource].fields) {
      if (field.lookup) related.add(field.lookup)
    }
    if (related.has('journeys')) related.add('trains')

    async function getRows(key: ResourceKey): Promise<RailwayRow[]> {
      const response = await railwayRequest(key, { signal: controller.signal })
      const rows: RailwayRow[] = await response.json()
      if (!Array.isArray(rows)) throw new Error('تعذّر قراءة قائمة السجلات من الخادم.')
      return rows
    }
    Promise.all([getRows(resource), Promise.all([...related].map(async (key) => {
      const rows = await getRows(key)
      return [key, new Map(rows.map((row) => [row.id, row]))] as const
    }))]).then(([rows, entries]) => {
      if (!controller.signal.aborted) setData({ rows, lookups: Object.fromEntries(entries) })
    }).catch((reason: unknown) => {
      if (!controller.signal.aborted) setError(errorText(reason))
    })

    return () => controller.abort()
  }, [resource, attempt])

  useEffect(() => () => editRequest.current?.abort(), [])

  const columns = useMemo(() => definition.fields.filter(
    (field) => !definition.columns || definition.columns.includes(field.key),
  ), [definition])
  const filtered = useMemo(() => {
    if (!data) return []
    const term = filter.trim().toLocaleLowerCase('ar')
    if (!term) return data.rows
    return data.rows.filter((row) => String(row.id).includes(term) ||
      columns.some((field) => displayField(field, row, data.lookups).toLocaleLowerCase('ar').includes(term)))
  }, [columns, data, filter])

  const pageCount = Math.max(1, Math.ceil(filtered.length / pageSize))
  const currentPage = Math.min(page, pageCount - 1)
  const visible = filtered.slice(currentPage * pageSize, (currentPage + 1) * pageSize)

  function reload() {
    setData(null)
    setError('')
    setAttempt((value) => value + 1)
  }

  function changed() {
    reload()
    if (resource === 'stations' || resource === 'trains' || resource === 'traintypes' || resource === 'schedules') {
      onChange()
    }
  }

  async function edit(id: number) {
    const controller = new AbortController()
    editRequest.current = controller
    setBusy(true)
    try {
      const response = await railwayRequest(`${resource}/${id}`, { signal: controller.signal })
      const row: RailwayRow = await response.json()
      if (!controller.signal.aborted) setEditor({ row })
    } catch (reason) {
      if (!controller.signal.aborted) await alert.fire({ icon: 'error', iconColor: '#873347', title: 'تعذّر فتح السجل', text: errorText(reason) })
    } finally {
      if (!controller.signal.aborted) setBusy(false)
    }
  }

  async function remove(id: number) {
    setBusy(true)
    try {
      const result = await alert.fire({
        title: 'حذف السجل؟',
        text: `سيُحذف السجل رقم ${id} من ${definition.title}.`,
        icon: 'warning',
        iconColor: '#ad8850',
        showCancelButton: true,
        confirmButtonText: 'حذف',
        focusCancel: true,
        showLoaderOnConfirm: true,
        allowOutsideClick: () => !Swal.isLoading(),
        allowEscapeKey: () => !Swal.isLoading(),
        preConfirm: async () => {
          try {
            await railwayRequest(`${resource}/${id}`, { method: 'DELETE' })
            return true
          } catch (reason) {
            Swal.showValidationMessage(errorText(reason))
          }
        },
      })
      if (result.isConfirmed) {
        changed()
        await alert.fire({ icon: 'success', iconColor: '#456f60', title: 'تم حذف السجل' })
      }
    } finally {
      setBusy(false)
    }
  }

  return <section className="workspace-data-panel workspace-management">
    <header>
      <div><h2>{resource === 'stations' ? 'قائمة المحطات' : definition.title}</h2><p>بيانات مباشرة من النظام.</p></div>
      <div className="workspace-management-tools">
        <span className="workspace-count">{data ? `${data.rows.length} سجل` : '—'}</span>
        <button className="workspace-primary-button" type="button" disabled={!data || busy} onClick={() => setEditor({ row: null })}>
          <Plus size={16} /> إضافة {definition.singular}
        </button>
      </div>
    </header>
    {error ? <div className="workspace-message workspace-error">
      <AlertCircle size={18} /><span role="alert">{error}</span>
      <button className="workspace-public-link" type="button" onClick={reload}>حاول مرة أخرى</button>
    </div> : !data ? <div className="workspace-message" role="status">
      <span className="workspace-spinner" /> جارٍ تحميل البيانات…
    </div> : <>
      {data.rows.length > 0 && <div className="workspace-management-filter">
        <label className="workspace-table-search">
          <Search size={16} /><span className="sr-only">بحث في {definition.title}</span>
          <input type="search" value={filter} placeholder="بحث في السجلات" onChange={(event) => {
            setFilter(event.target.value)
            setPage(0)
          }} />
        </label>
        {busy && !editor && <span className="workspace-spinner" aria-label="جارٍ تنفيذ الطلب" role="status" />}
      </div>}
      {visible.length === 0 ? <div className="workspace-message" role="status">
        {filter ? 'لا توجد سجلات مطابقة للبحث.' : 'لا توجد سجلات حتى الآن.'}
      </div> : <div className="workspace-table-wrap" role="region" aria-label={`جدول ${definition.title}`} tabIndex={0}>
        <table className="workspace-table" aria-label={definition.title}>
          <thead><tr>{columns.map((field) => <th key={field.key} scope="col">{field.label}</th>)}
            <th scope="col">المعرّف</th><th scope="col">الإجراءات</th>
          </tr></thead>
          <tbody>{visible.map((row) => <tr key={row.id}>
            {columns.map((field, index) => <td key={field.key}>
              {index === 0 ? <span className="station-table-name"><Icon size={15} aria-hidden="true" />
                <bdi>{displayField(field, row, data.lookups)}</bdi>
              </span> : <bdi>{displayField(field, row, data.lookups)}</bdi>}
            </td>)}
            <td><code>{row.id}</code></td>
            <td><div className="workspace-table-actions">
              <button className="workspace-public-link" type="button" disabled={busy} onClick={() => void edit(row.id)}
                aria-label={`تعديل السجل ${row.id}`}><Pencil size={14} /> تعديل</button>
              <button className="workspace-logout" type="button" disabled={busy} onClick={() => void remove(row.id)}
                aria-label={`حذف السجل ${row.id}`}><Trash2 size={14} /> حذف</button>
            </div></td>
          </tr>)}</tbody>
        </table>
      </div>}
      {visible.length > 0 && columns.length >= 3 && <div className="workspace-panel-footer workspace-table-scroll-note">
        <ArrowLeft size={14} /> مرّر الجدول لعرض بقية الأعمدة والإجراءات.
      </div>}
      {pageCount > 1 && <div className="workspace-panel-footer workspace-table-pagination">
        <button className="workspace-public-link" type="button" disabled={currentPage === 0}
          onClick={() => setPage(currentPage - 1)}><ArrowRight size={14} /> السابق</button>
        <span>صفحة {currentPage + 1} من {pageCount}</span>
        <button className="workspace-public-link" type="button" disabled={currentPage === pageCount - 1}
          onClick={() => setPage(currentPage + 1)}>التالي <ArrowLeft size={14} /></button>
      </div>}
      {editor && <RecordEditor resource={resource} row={editor.row} lookups={data.lookups}
        onClose={() => setEditor(null)} onSaved={() => {
          setEditor(null)
          changed()
          void alert.fire({ icon: 'success', iconColor: '#456f60', title: 'تم حفظ البيانات' })
        }} />}
    </>}
  </section>
}

function inputValue(field: Field, row: RailwayRow | null) {
  const value = String(row?.[field.key] ?? field.defaultValue ?? '')
  if (field.type === 'datetime-local') return value.slice(0, 19)
  if (field.type === 'time') return value.slice(0, 8)
  return value
}

function requestValue(field: Field, value: string, row: RailwayRow | null) {
  if (!value && field.optional) return null
  if (field.lookup || field.type === 'number' || typeof field.choices?.[0]?.value === 'number') return Number(value)
  const stored = row?.[field.key]
  if (field.type === 'datetime-local') {
    const utc = new Date(`${value}Z`).toISOString()
    return typeof stored === 'string' && stored.slice(0, 19) === utc.slice(0, 19) ? stored : utc
  }
  if (field.type === 'time') {
    const time = value.length === 5 ? `${value}:00` : value
    return typeof stored === 'string' && stored.slice(0, 8) === time ? stored : time
  }
  return value
}

function RecordEditor({ resource, row, lookups, onClose, onSaved }: {
  resource: ResourceKey
  row: RailwayRow | null
  lookups: Lookups
  onClose: () => void
  onSaved: () => void
}) {
  const definition = resources[resource]
  const dialog = useRef<HTMLDialogElement>(null)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const Icon = row ? Pencil : Plus

  useEffect(() => {
    const element = dialog.current
    if (element && !element.open) {
      element.showModal()
      element.querySelector<HTMLElement>('input, select')?.focus()
    }
  }, [])

  function close() {
    dialog.current?.close()
    onClose()
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (saving) return
    const data = new FormData(event.currentTarget)
    setSaving(true)
    setError('')
    try {
      const body = Object.fromEntries(definition.fields.map((field) => [
        field.key, requestValue(field, String(data.get(field.key) ?? '').trim(), row),
      ]))
      const path = row ? `${resource}/${row.id}` : resource
      await railwayRequest(path, { method: row ? 'PUT' : 'POST', body: JSON.stringify(body) })
      dialog.current?.close()
      onSaved()
    } catch (reason) {
      setError(errorText(reason))
    } finally {
      setSaving(false)
    }
  }

  return <dialog ref={dialog} dir="rtl" className="login-dialog workspace-editor" aria-labelledby="railway-editor-title"
    onCancel={(event) => { event.preventDefault(); if (!saving) close() }}>
    <button className="dialog-close" type="button" onClick={close} disabled={saving} aria-label="إغلاق"><X size={19} /></button>
    <div className="workspace-editor-body">
      <span className="login-icon"><Icon size={22} /></span>
      <h2 id="railway-editor-title">{row ? 'تعديل' : 'إضافة'} {definition.singular}</h2>
      <form className="login-form workspace-editor-form" onSubmit={save}>
        {definition.fields.map((field) => {
          const value = inputValue(field, row)
          const inputId = `railway-field-${field.key}`
          const lookup = field.lookup
          const choices = lookup
            ? Array.from(lookups[lookup]?.values() ?? [], (item) => ({
              value: item.id, label: rowLabel(lookup, item, lookups),
            }))
            : field.choices
          return <div className="workspace-editor-field" key={field.key}>
            <label htmlFor={inputId}>{field.label}</label>
            {choices ? <select id={inputId} name={field.key} defaultValue={value} required={!field.optional} disabled={saving}>
              <option value="">اختر {field.label}</option>
              {value && !choices.some((choice) => String(choice.value) === value) &&
                <option value={value} disabled>{value}</option>}
              {choices.map((choice) => <option key={choice.value} value={choice.value}>{choice.label}</option>)}
            </select> : <input id={inputId} name={field.key} type={field.type ?? 'text'} defaultValue={value}
              required={!field.optional} disabled={saving} maxLength={field.maxLength}
              min={field.min} max={field.max} step={field.step}
              dir={field.type ? 'ltr' : 'auto'} />}
          </div>
        })}
        {error && <p className="login-error" role="alert">{error}</p>}
        <div className="workspace-editor-actions">
          <button className="workspace-primary-button" type="submit" disabled={saving}>{saving ? 'جارٍ الحفظ…' : 'حفظ'}</button>
          <button className="workspace-public-link" type="button" disabled={saving} onClick={close}>إلغاء</button>
        </div>
      </form>
    </div>
  </dialog>
}

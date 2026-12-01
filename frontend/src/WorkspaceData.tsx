import { useEffect, useState, type ReactNode } from 'react'
import { AlertCircle } from 'lucide-react'
import { errorText, workspaceRequest } from './workspaceApi'

type Result<T> = { path: string; attempt: number; data?: T; error?: string }

export function useWorkspaceData<T>(path: string | null) {
  const [result, setResult] = useState<Result<T> | null>(null)
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    if (path === null) return

    const controller = new AbortController()
    workspaceRequest(path, { signal: controller.signal })
      .then(async (response) => {
        const data = await response.json() as T
        if (!controller.signal.aborted) setResult({ path, attempt, data })
      })
      .catch((reason) => {
        if (!controller.signal.aborted) setResult({ path, attempt, error: errorText(reason) })
      })

    return () => controller.abort()
  }, [path, attempt])

  const current = result?.path === path && result?.attempt === attempt ? result : null
  return {
    data: current?.data,
    error: current?.error,
    reload: () => setAttempt((previous) => previous + 1),
  }
}

export function WorkspaceDataMessage({ error, retry, empty }: { error?: string; retry?: () => void; empty?: string }) {
  if (error) return <div className="workspace-message workspace-error">
    <AlertCircle size={18} aria-hidden="true" /><span role="alert">{error}</span>
    {retry && <button className="workspace-public-link" type="button" onClick={retry}>حاول مرة أخرى</button>}
  </div>

  if (empty) return <p className="workspace-message" role="status">{empty}</p>

  return <div className="workspace-message" role="status">
    <span className="workspace-spinner" aria-hidden="true" /> جارٍ تحميل البيانات…
  </div>
}

export function WorkspaceTable({ label, columns, children }: { label: string; columns: string[]; children: ReactNode }) {
  return <div className="workspace-table-wrap workspace-dashboard-table" role="region" aria-label={label} tabIndex={0}>
    <table className="workspace-table" aria-label={label}>
      <thead><tr>{columns.map((column) => <th key={column} scope="col">{column}</th>)}</tr></thead>
      <tbody>{children}</tbody>
    </table>
  </div>
}

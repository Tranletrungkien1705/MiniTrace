import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { api, fmtDateTime } from '../api'
import { Badge, Field, Flash, Pagination } from '../components/Ui'
import { Icon } from '../components/EnterprisePrimitives'
import { VinaAuditDiffDrawer, useVinaPageExport } from '../vinacore-ui/index.js'

const ACTION_BADGE = {
  CREATE: 'info',
  UPDATE: 'primary',
  DELETE: 'danger',
  APPROVE: 'success',
  SUBMIT: 'info',
  REJECT: 'danger',
  RETURN: 'warning',
  DELEGATE: 'primary',
  ESCALATE: 'danger',
  LOCK: 'dark',
  REOPEN: 'warning'
}

const CHANGE_BADGE = {
  MODIFIED: { label: 'Đã sửa', css: 'warning' },
  ADDED: { label: 'Thêm mới', css: 'success' },
  REMOVED: { label: 'Đã xóa', css: 'danger' },
  UNCHANGED: { label: 'Giữ nguyên', css: 'secondary' }
}

/**
 * FieldDiffTable — Bảng đối chiếu chi tiết từng trường thay đổi (OldValue -> NewValue).
 */
export function FieldDiffTable({ changes = [], changedOnly = false, emptyText = 'Không có thay đổi cấp trường nào.' }) {
  const rows = useMemo(
    () => (changedOnly ? changes.filter(c => (c.changeType || c.ChangeType) !== 'UNCHANGED') : changes),
    [changes, changedOnly]
  )

  if (!Array.isArray(rows) || rows.length === 0) {
    return <div className="muted center" style={{ padding: 18 }}>{emptyText}</div>
  }

  return (
    <div className="table-wrap" data-testid="field-diff-table">
      <table data-no-row-detail="true">
        <thead>
          <tr>
            <th>Trường dữ liệu</th>
            <th>Loại thay đổi</th>
            <th>Giá trị trước (OldValue)</th>
            <th>Giá trị sau (NewValue)</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((c, idx) => {
            const fieldName = c.fieldName || c.FieldName || `field_${idx}`
            const fieldLabel = c.fieldLabel || c.FieldLabel || fieldName
            const oldVal = c.oldValue ?? c.OldValue
            const newVal = c.newValue ?? c.NewValue
            const type = (c.changeType || c.ChangeType || 'MODIFIED').toUpperCase()
            const badge = CHANGE_BADGE[type] || CHANGE_BADGE.MODIFIED

            return (
              <tr key={`${fieldName}-${idx}`}>
                <td>
                  <div><b>{fieldLabel}</b></div>
                  <div className="muted mono" style={{ fontSize: 11 }}>{fieldName}</div>
                </td>
                <td><Badge text={badge.label} css={badge.css} /></td>
                <td
                  className="mono"
                  style={{
                    background: type === 'REMOVED' || type === 'MODIFIED' ? 'var(--err-bg)' : undefined,
                    color: type === 'REMOVED' || type === 'MODIFIED' ? '#991b1b' : 'var(--text-muted)',
                    overflowWrap: 'anywhere'
                  }}
                >
                  {oldVal ?? '—'}
                </td>
                <td
                  className="mono"
                  style={{
                    background: type === 'ADDED' || type === 'MODIFIED' ? 'var(--ok-bg)' : undefined,
                    color: type === 'ADDED' || type === 'MODIFIED' ? '#065f46' : 'var(--text)',
                    fontWeight: type === 'UNCHANGED' ? 400 : 700,
                    overflowWrap: 'anywhere'
                  }}
                >
                  {newVal ?? '—'}
                </td>
              </tr>
            )
          })}
        </tbody>
      </table>
    </div>
  )
}

/**
 * BeforeAfterDiff — Khối so sánh JSON Trước (BeforeJson) và Sau (AfterJson) song song, tự co 1 cột trên mobile.
 */
export function BeforeAfterDiff({ beforeJson, afterJson, beforeTitle = 'Trước thay đổi (BeforeJson)', afterTitle = 'Sau thay đổi (AfterJson)' }) {
  const pretty = (raw) => {
    if (raw === null || raw === undefined) return '{}'
    if (typeof raw === 'object') return JSON.stringify(raw, null, 2)
    try {
      return JSON.stringify(JSON.parse(raw), null, 2)
    } catch {
      return String(raw)
    }
  }

  return (
    <div className="grid-2" data-testid="before-after-diff">
      <div style={{ border: '1px solid var(--err-border)', borderRadius: 10, background: '#fff5f5', padding: 12, minWidth: 0 }}>
        <div style={{ fontSize: 12, fontWeight: 700, color: '#991b1b', marginBottom: 8 }}>{beforeTitle}</div>
        <pre
          className="mono"
          style={{
            margin: 0,
            fontSize: 11.5,
            whiteSpace: 'pre-wrap',
            wordBreak: 'break-word',
            maxHeight: 320,
            overflowY: 'auto',
            color: '#7f1d1d'
          }}
        >
          {pretty(beforeJson)}
        </pre>
      </div>
      <div style={{ border: '1px solid var(--ok-border)', borderRadius: 10, background: '#f0fdf4', padding: 12, minWidth: 0 }}>
        <div style={{ fontSize: 12, fontWeight: 700, color: '#065f46', marginBottom: 8 }}>{afterTitle}</div>
        <pre
          className="mono"
          style={{
            margin: 0,
            fontSize: 11.5,
            whiteSpace: 'pre-wrap',
            wordBreak: 'break-word',
            maxHeight: 320,
            overflowY: 'auto',
            color: '#064e3b'
          }}
        >
          {pretty(afterJson)}
        </pre>
      </div>
    </div>
  )
}

/**
 * AuditDiffViewer — Trình kiểm tra Field Diff + Before/After JSON + Mô phỏng Khôi phục Dry-Run.
 */
export function AuditDiffViewer({ diffData, restorePreview, restoreBusy, onRunRestorePreview, onOpenDrawer }) {
  const [viewTab, setViewTab] = useState('fields')
  const [changedOnly, setChangedOnly] = useState(true)

  if (!diffData || !diffData.entry) {
    return (
      <div className="card center muted" style={{ padding: 26 }}>
        Chọn một dòng trong danh sách Nhật ký Kiểm toán bên trên để soi chênh lệch cấp trường (Field Diff) và mô phỏng khôi phục.
      </div>
    )
  }

  const entry = diffData.entry
  const changes = diffData.changes || []
  const changedCount = changes.filter(c => (c.changeType || c.ChangeType) !== 'UNCHANGED').length

  return (
    <div className="card" data-testid="audit-diff-viewer">
      <div className="card-header" style={{ paddingBottom: 12, marginBottom: 12 }}>
        <div style={{ minWidth: 0 }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
            <h2 style={{ margin: 0 }}>Chi tiết Kiểm toán #{entry.id} · <span className="mono">{entry.entityKey}</span></h2>
            <Badge text={entry.action} css={ACTION_BADGE[entry.action] || 'secondary'} />
            <Badge text={entry.entityType} css="info" />
          </div>
          <div className="muted" style={{ marginTop: 3 }}>
            {entry.summary} · Thực hiện bởi <b>{entry.actor}</b> ({entry.actorRole}) lúc {fmtDateTime(entry.createdAtUtc)}
          </div>
          {entry.reason && <div className="muted" style={{ marginTop: 2 }}>Lý do: <i>{entry.reason}</i></div>}
        </div>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          {onOpenDrawer && (
            <button type="button" className="btn ghost sm" onClick={onOpenDrawer}>
              Mở Ngăn kéo Diff (VinaAuditDiffDrawer)
            </button>
          )}
          {onRunRestorePreview && (
            <button type="button" className="btn warning sm" disabled={restoreBusy} onClick={() => onRunRestorePreview(entry.id)}>
              {restoreBusy ? 'Đang mô phỏng...' : 'Xem trước Khôi phục (Dry-Run)'}
            </button>
          )}
        </div>
      </div>

      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 10, marginBottom: 12 }}>
        <div className="tabs" style={{ marginBottom: 0 }}>
          <button type="button" className={`tab-btn ${viewTab === 'fields' ? 'active' : ''}`} onClick={() => setViewTab('fields')}>
            Bảng Chênh lệch Trường ({changedCount})
          </button>
          <button type="button" className={`tab-btn ${viewTab === 'json' ? 'active' : ''}`} onClick={() => setViewTab('json')}>
            So sánh Before / After JSON
          </button>
          <button type="button" className={`tab-btn ${viewTab === 'restore' ? 'active' : ''}`} onClick={() => setViewTab('restore')}>
            Mô phỏng Khôi phục {restorePreview ? '✓' : ''}
          </button>
        </div>

        {viewTab === 'fields' && (
          <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, margin: 0, cursor: 'pointer' }}>
            <input type="checkbox" checked={changedOnly} onChange={e => setChangedOnly(e.target.checked)} />
            <span>Chỉ hiện trường thay đổi ({changedCount}/{changes.length})</span>
          </label>
        )}
      </div>

      {viewTab === 'fields' && (
        <FieldDiffTable changes={changes} changedOnly={changedOnly} />
      )}

      {viewTab === 'json' && (
        <BeforeAfterDiff beforeJson={diffData.before ?? entry.beforeJson} afterJson={diffData.after ?? entry.afterJson} />
      )}

      {viewTab === 'restore' && (
        <div>
          {!restorePreview ? (
            <div className="center muted" style={{ padding: 18 }}>
              Nhấn nút <b>"Xem trước Khôi phục (Dry-Run)"</b> để tính toán delta hoàn tác về phiên bản trước thay đổi (không ghi vào DB).
            </div>
          ) : (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div className={`flash ${restorePreview.canRestore ? 'ok' : 'warn'}`} style={{ marginBottom: 0 }}>
                <span>
                  <b>{restorePreview.canRestore ? 'Sẵn sàng hoàn tác (Dry-Run): ' : 'Cảnh báo ràng buộc: '}</b>
                  {restorePreview.message}
                </span>
              </div>
              {Array.isArray(restorePreview.warnings) && restorePreview.warnings.length > 0 && (
                <ul style={{ margin: 0, paddingLeft: 18, color: '#92400e', fontSize: 12.5 }}>
                  {restorePreview.warnings.map((w, i) => <li key={i}>{w}</li>)}
                </ul>
              )}
              <FieldDiffTable
                changes={restorePreview.revertChanges || []}
                changedOnly={true}
                emptyText="Không có trường nào thay đổi khi hoàn tác."
              />
            </div>
          )}
        </div>
      )}
    </div>
  )
}

/**
 * AuditInspectorPage — Màn hình Kiểm toán Thống nhất (/audit-trail) cho phép tra cứu, lọc,
 * soi Field Diff, xem lịch sử nhiều phiên bản bằng <VinaAuditDiffDrawer /> và chạy Dry-Run Restore Preview.
 */
export function AuditInspectorPage() {
  const [entityType, setEntityType] = useState('ALL')
  const [action, setAction] = useState('ALL')
  const [actor, setActor] = useState('')
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)

  const [items, setItems] = useState([])
  const [totalCount, setTotalCount] = useState(0)
  const [summary, setSummary] = useState(null)
  const [loading, setLoading] = useState(true)
  const [flash, setFlash] = useState(null)

  const [selectedId, setSelectedId] = useState(null)
  const [diffData, setDiffData] = useState(null)
  const [restorePreview, setRestorePreview] = useState(null)
  const [restoreBusy, setRestoreBusy] = useState(false)
  const [drawerOpen, setDrawerOpen] = useState(false)

  const loadList = useCallback(async () => {
    setLoading(true)
    try {
      const { data } = await api.auditTrail({
        entityType: entityType === 'ALL' ? '' : entityType,
        action: action === 'ALL' ? '' : action,
        actor,
        q,
        page,
        pageSize
      })
      const rows = data?.items || []
      setItems(rows)
      setTotalCount(data?.totalCount || 0)
      setSummary(data?.summary || null)
      if (rows.length > 0 && (!selectedId || !rows.some(r => r.id === selectedId))) {
        setSelectedId(rows[0].id)
      }
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }, [entityType, action, actor, q, page, pageSize, selectedId])

  useEffect(() => { loadList() }, [loadList])

  const loadDiff = useCallback(async (id) => {
    if (!id) {
      setDiffData(null)
      setRestorePreview(null)
      return
    }
    try {
      const { data } = await api.auditTrailDiff(id)
      setDiffData(data)
      setRestorePreview(null)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }, [])

  useEffect(() => { loadDiff(selectedId) }, [selectedId, loadDiff])

  const handleRestorePreview = async (entryId) => {
    setRestoreBusy(true)
    setFlash(null)
    try {
      const { data } = await api.auditTrailRestorePreview(entryId, { targetMode: 'before' })
      setRestorePreview(data)
      setFlash({ ok: data.canRestore ? true : 'warn', text: data.message })
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setRestoreBusy(false)
    }
  }

  const exportParamsRef = useRef({})
  exportParamsRef.current = {
    entityType: entityType === 'ALL' ? '' : entityType,
    action: action === 'ALL' ? '' : action,
    q
  }

  useVinaPageExport({
    onExcel: () => api.exportAuditTrailExcel(exportParamsRef.current).catch(e => setFlash({ ok: false, text: e.message })),
    onPdf: () => api.exportAuditTrailPdf(exportParamsRef.current).catch(e => setFlash({ ok: false, text: e.message }))
  }, [])

  const entityTypes = summary?.entityTypes || ['ApprovalMatrixRule', 'ApprovalInstance', 'InvBalanceApprovalPeriod', 'InvBalanceApprovalLine', 'MstPart']
  const actionOptions = summary?.actions || ['CREATE', 'UPDATE', 'DELETE', 'SUBMIT', 'APPROVE', 'REJECT', 'DELEGATE', 'ESCALATE', 'LOCK']

  return (
    <div data-testid="audit-inspector-page" data-no-row-detail="true">
      <div className="card-header-row" style={{ borderBottom: 'none', paddingBottom: 0 }}>
        <div>
          <h1>Nhật ký Kiểm toán Thống nhất &amp; Đối chiếu Trường</h1>
          <div className="muted">Theo dõi bất biến mọi thay đổi cấp trường (OldValue → NewValue), đối chiếu JSON Before/After &amp; mô phỏng khôi phục Dry-Run</div>
        </div>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          {diffData?.entry && (
            <button type="button" className="btn ghost sm" onClick={() => setDrawerOpen(true)}>
              Mở Ngăn kéo Diff
            </button>
          )}
          <button type="button" className="btn sm" onClick={loadList}>
            Làm mới dữ liệu
          </button>
        </div>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Tổng bản ghi kiểm toán</span><span className="kpi-icon"><Icon name="shield" size={16} /></span></div>
          <div className="kpi-val tnum">{summary?.total ?? totalCount}</div>
          <div className="kpi-sub"><span>Lưu trữ bất biến</span><span>{entityTypes.length} loại đối tượng</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Cập nhật dữ liệu (UPDATE)</span><span className="kpi-icon"><Icon name="wrench" size={16} /></span></div>
          <div className="kpi-val tnum">{summary?.updates ?? 0}</div>
          <div className="kpi-sub"><span>Có ảnh chụp Before/After</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Quyết định Phê duyệt &amp; Khóa</span><span className="kpi-icon"><Icon name="order" size={16} /></span></div>
          <div className="kpi-val tnum">{summary?.approvals ?? 0}</div>
          <div className="kpi-sub"><span>Approve · Delegate · Escalate · Lock</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Tổng trường dữ liệu thay đổi</span><span className="kpi-icon"><Icon name="chart" size={16} /></span></div>
          <div className="kpi-val tnum">{summary?.totalChangedFields ?? 0}</div>
          <div className="kpi-sub"><span>Theo dõi cấp trường</span></div>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 220 }}>
          <label>Loại đối tượng (EntityType)</label>
          <select value={entityType} onChange={e => { setEntityType(e.target.value); setPage(1) }}>
            <option value="ALL">Tất cả đối tượng</option>
            {entityTypes.map(t => <option key={t} value={t}>{t}</option>)}
          </select>
        </div>
        <div className="f-item" style={{ maxWidth: 180 }}>
          <label>Hành động</label>
          <select value={action} onChange={e => { setAction(e.target.value); setPage(1) }}>
            <option value="ALL">Tất cả hành động</option>
            {actionOptions.map(a => <option key={a} value={a}>{a}</option>)}
          </select>
        </div>
        <div className="f-item" style={{ maxWidth: 180 }}>
          <label>Người thực hiện</label>
          <input value={actor} onChange={e => { setActor(e.target.value); setPage(1) }} placeholder="kcs01, cfo, admin..." />
        </div>
        <div className="f-item">
          <label>Tìm kiếm Mã khóa / Tóm tắt / Lý do</label>
          <input value={q} onChange={e => { setQ(e.target.value); setPage(1) }} placeholder="MAT-VAR-HIGH, SV-VG111, kỳ đối soát..." />
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table data-no-row-detail="true">
            <thead>
              <tr>
                <th>Thời gian (UTC)</th>
                <th>Đối tượng</th>
                <th>Mã khóa</th>
                <th>Hành động</th>
                <th>Người thực hiện</th>
                <th className="right">Số trường đổi</th>
                <th>Tóm tắt thay đổi</th>
                <th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr><td colSpan={8} className="center muted" style={{ padding: 18 }}>Đang tải Nhật ký Kiểm toán…</td></tr>
              ) : items.length === 0 ? (
                <tr><td colSpan={8} className="center muted" style={{ padding: 18 }}>Không có bản ghi kiểm toán nào khớp bộ lọc.</td></tr>
              ) : items.map(it => {
                const isSel = it.id === selectedId
                return (
                  <tr
                    key={it.id}
                    className={`clickable ${isSel ? 'selected' : ''}`}
                    onClick={() => setSelectedId(it.id)}
                  >
                    <td className="mono">{fmtDateTime(it.createdAtUtc)}</td>
                    <td><Badge text={it.entityType} css="info" /></td>
                    <td className="mono"><b>{it.entityKey}</b></td>
                    <td><Badge text={it.action} css={ACTION_BADGE[it.action] || 'secondary'} /></td>
                    <td>
                      <span className="mono"><b>{it.actor}</b></span>
                      <div className="muted" style={{ fontSize: 11 }}>{it.actorRole}</div>
                    </td>
                    <td className="right tnum"><b>{it.changedFieldCount}</b></td>
                    <td>
                      <div><b>{it.summary}</b></div>
                      {it.reason && <div className="muted" style={{ fontSize: 12 }}>{it.reason}</div>}
                    </td>
                    <td className="right" onClick={e => e.stopPropagation()}>
                      <div style={{ display: 'inline-flex', gap: 5 }}>
                        <button type="button" className={`btn xs ${isSel ? '' : 'ghost'}`} onClick={() => setSelectedId(it.id)}>
                          Soi Diff
                        </button>
                        <button
                          type="button"
                          className="btn xs ghost"
                          onClick={() => { setSelectedId(it.id); setDrawerOpen(true) }}
                        >
                          Drawer
                        </button>
                      </div>
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
        <Pagination page={page} pageSize={pageSize} totalCount={totalCount} onPage={setPage} onPageSize={(ps) => { setPageSize(ps); setPage(1) }} />
      </div>

      <AuditDiffViewer
        diffData={diffData}
        restorePreview={restorePreview}
        restoreBusy={restoreBusy}
        onRunRestorePreview={handleRestorePreview}
        onOpenDrawer={() => setDrawerOpen(true)}
      />

      <VinaAuditDiffDrawer
        open={drawerOpen}
        onClose={() => setDrawerOpen(false)}
        title={diffData?.entry ? `Kiểm toán: ${diffData.entry.entityLabel || diffData.entry.entityKey}` : 'Lịch sử thay đổi'}
        subtitle={diffData?.entry ? `${diffData.entry.entityType} · ${diffData.entry.entityKey}` : ''}
        actor={diffData?.entry?.actor}
        actorRole={diffData?.entry?.actorRole}
        timestamp={diffData?.entry?.createdAtUtc}
        actionLabel={diffData?.entry?.action}
        before={diffData?.before}
        after={diffData?.after}
        entries={diffData?.history}
      />
    </div>
  )
}

export default AuditInspectorPage

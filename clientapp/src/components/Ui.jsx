import React, { useEffect, useMemo, useRef, useState } from 'react'
import { api } from '../api'
import { useVinaPageExport } from '../vinacore-ui/index.js'

export function ExportButtons({ getPayload, onError }) {
  const getPayloadRef = useRef(getPayload)
  const onErrorRef = useRef(onError)
  getPayloadRef.current = getPayload
  onErrorRef.current = onError

  useVinaPageExport({
    onExcel: () => api.exportTableExcel(getPayloadRef.current()).catch((e) => onErrorRef.current?.(e.message)),
    onPdf: () => api.exportTablePdf(getPayloadRef.current()).catch((e) => onErrorRef.current?.(e.message))
  }, [])

  return null
}

const NHAN_TRANG_THAI = {
  ACTIVE: 'Đang hoạt động',
  ACTIVATED: 'Đã kích hoạt',
  APPROVE: 'Đã duyệt',
  APPROVED: 'Đã duyệt',
  ARRIVED: 'Đã đến nơi',
  CONTAINED: 'Đã khoanh vùng',
  CURRENT: 'Hiện tại',
  DISPATCHED: 'Đã xuất đi',
  DONE: 'Hoàn thành',
  ESCALATED: 'Đã chuyển cấp trên',
  FAILED: 'Thất bại',
  IN_PROGRESS: 'Đang xử lý',
  IN_TRANSIT: 'Đang vận chuyển',
  LOCKED: 'Đã khóa',
  MATCH: 'Khớp',
  MOCK_RECALL_VERIFIED: 'Đã diễn tập thu hồi',
  NEW: 'Mới',
  OPEN: 'Đang mở',
  PAID: 'Đã thanh toán',
  PENDING: 'Chờ xử lý',
  PROCESSING: 'Đang xử lý',
  QUARANTINED: 'Đang cách ly',
  RECALLED: 'Đã thu hồi',
  RECEIVED: 'Đã nhận',
  RECONCILED: 'Đã đối soát',
  REJECTED: 'Từ chối',
  RESOLVED: 'Đã giải quyết',
  RETURNED: 'Đã trả lại',
  SEALED: 'Đã niêm phong',
  SHORTAGE: 'Thiếu hàng',
  SUBMITTED: 'Đã gửi',
  SUCCESS: 'Thành công',
  VERIFIED: 'Đã xác minh',
}

export const nhanTrangThai = (ma) => (Object.hasOwn(NHAN_TRANG_THAI, ma ?? '') ? NHAN_TRANG_THAI[ma] : ma)

export function Badge({ text, css }) {
  return <span className={`badge ${css || 'secondary'}`}>{nhanTrangThai(text)}</span>
}

export function Flash({ msg, onClose }) {
  if (!msg) return null
  const cls = msg.ok === true ? 'ok' : msg.ok === 'warn' ? 'warn' : 'err'
  return (
    <div className={`flash ${cls}`} style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10 }}>
      <span>{msg.text}</span>
      {onClose && (
        <button type="button" className="btn xs gray" onClick={onClose}>×</button>
      )}
    </div>
  )
}

export function DetailDrawer({ title, subtitle, badge, onClose, wide, children, footer }) {
  const downOnBackdrop = useRef(false)
  useEffect(() => {
    const onKey = (e) => { if (e.key === 'Escape') onClose?.() }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])

  return (
    <div
      className="drawer-bg"
      onMouseDown={(e) => { downOnBackdrop.current = e.target === e.currentTarget }}
      onClick={(e) => { if (downOnBackdrop.current && e.target === e.currentTarget) onClose?.() }}
      role="dialog"
      aria-modal="true"
      aria-label={title}
    >
      <div className={wide ? 'drawer wide' : 'drawer'} onClick={(e) => e.stopPropagation()} data-testid="detail-drawer">
        <div className="drawer-head">
          <div style={{ minWidth: 0 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              <h2>{title}</h2>
              {badge}
            </div>
            {subtitle && <div className="drawer-sub">{subtitle}</div>}
          </div>
          <button type="button" className="btn gray sm" onClick={onClose} aria-label="Đóng ngăn chi tiết">Đóng</button>
        </div>
        <div className="drawer-body">{children}</div>
        {footer && <div className="drawer-foot">{footer}</div>}
      </div>
    </div>
  )
}

export function Modal({ title, onClose, wide, xl, children, footer }) {
  const downOnBackdrop = useRef(false)
  const cls = xl ? 'modal xl' : wide ? 'modal wide' : 'modal'
  return (
    <div
      className="modal-bg"
      onMouseDown={(e) => { downOnBackdrop.current = e.target === e.currentTarget }}
      onClick={(e) => { if (downOnBackdrop.current && e.target === e.currentTarget) onClose?.() }}
    >
      <div className={cls} onClick={(e) => e.stopPropagation()}>
        <div className="card-header-row" style={{ marginBottom: 14, borderBottom: '1px solid var(--line)', paddingBottom: 10 }}>
          <h2 style={{ margin: 0 }}>{title}</h2>
          <button type="button" className="btn gray sm" onClick={onClose}>Đóng</button>
        </div>
        <div>{children}</div>
        {footer && <div style={{ marginTop: 16, paddingTop: 12, borderTop: '1px solid var(--line)', display: 'flex', justifyContent: 'flex-end', gap: 8 }}>{footer}</div>}
      </div>
    </div>
  )
}

export function Field({ label, hint, children, style }) {
  return (
    <div style={style}>
      {label && <label>{label}</label>}
      {children}
      {hint && <div className="muted" style={{ fontSize: 11.5, marginTop: 3 }}>{hint}</div>}
    </div>
  )
}

export function Pagination({ page, pageSize, totalCount, onPage, onPageSize }) {
  const totalPages = Math.max(1, Math.ceil((totalCount || 0) / (pageSize || 15)))
  return (
    <div className="pagination">
      <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
        <span className="muted">
          Trang <b>{page}</b> / <b>{totalPages}</b> · Tổng <b>{totalCount || 0}</b> bản ghi
        </span>
        {onPageSize && (
          <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, margin: 0, fontSize: 12 }}>
            <span className="muted">Dòng/trang:</span>
            <select
              value={pageSize}
              onChange={(e) => onPageSize(Number(e.target.value))}
              style={{ width: 'auto', padding: '4px 8px', fontSize: 12 }}
              aria-label="Số dòng mỗi trang"
            >
              {[15, 25, 50].map((n) => <option key={n} value={n}>{n}</option>)}
            </select>
          </label>
        )}
      </div>
      {totalPages > 1 && (
        <div style={{ display: 'flex', gap: 6 }}>
          <button type="button" className="btn gray sm" disabled={page <= 1} onClick={() => onPage(1)}>« Đầu</button>
          <button type="button" className="btn gray sm" disabled={page <= 1} onClick={() => onPage(page - 1)}>‹ Trước</button>
          <button type="button" className="btn gray sm" disabled={page >= totalPages} onClick={() => onPage(page + 1)}>Sau ›</button>
          <button type="button" className="btn gray sm" disabled={page >= totalPages} onClick={() => onPage(totalPages)}>Cuối »</button>
        </div>
      )}
    </div>
  )
}

/**
 * Popup Picker modal dùng chung để chọn khóa ngoại (Product, MstPart, MstAgent, MstInventory, MstDealer, Serial...).
 */
export function PickerModal({
  title,
  items = [],
  columns = [],
  searchPlaceholder = 'Tìm theo mã hoặc tên...',
  onSelect,
  onClose,
  multi = false,
  selectedKeys = [],
  rowKey = (item) => item.id ?? item.code
}) {
  const [q, setQ] = useState('')
  const [picked, setPicked] = useState(() => new Set(selectedKeys))

  const filtered = useMemo(() => {
    const term = q.trim().toLowerCase()
    if (!term) return items
    return items.filter((item) =>
      columns.some((c) => String(c.value ? c.value(item) : item[c.key] ?? '').toLowerCase().includes(term))
    )
  }, [items, q, columns])

  const toggle = (k) => {
    const next = new Set(picked)
    if (next.has(k)) next.delete(k)
    else next.add(k)
    setPicked(next)
  }

  return (
    <Modal title={title} onClose={onClose} wide>
      <div className="toolbar" style={{ marginBottom: 10 }}>
        <input
          autoFocus
          placeholder={searchPlaceholder}
          value={q}
          onChange={(e) => setQ(e.target.value)}
          data-testid="picker-search-input"
        />
        <span className="pill">{filtered.length} kết quả</span>
      </div>
      <div className="table-scroll" style={{ maxHeight: 380, border: '1px solid var(--line)', borderRadius: 8 }}>
        <table>
          <thead>
            <tr>
              {multi && <th style={{ width: 38 }}>Chọn</th>}
              {columns.map((c, idx) => (
                <th key={idx} className={c.align}>{c.label}</th>
              ))}
              {!multi && <th style={{ width: 90 }} className="right">Thao tác</th>}
            </tr>
          </thead>
          <tbody>
            {filtered.map((item, idx) => {
              const key = rowKey(item)
              const isPicked = picked.has(key)
              return (
                <tr
                  key={key ?? idx}
                  className={isPicked ? 'selected' : ''}
                  style={{ cursor: 'pointer' }}
                  onClick={() => (multi ? toggle(key) : onSelect(item))}
                >
                  {multi && (
                    <td>
                      <input type="checkbox" checked={isPicked} onChange={() => toggle(key)} onClick={(e) => e.stopPropagation()} />
                    </td>
                  )}
                  {columns.map((c, cIdx) => (
                    <td key={cIdx} className={`${c.mono ? 'mono' : ''} ${c.align || ''}`}>
                      {c.render ? c.render(item) : (c.value ? c.value(item) : item[c.key] ?? '—')}
                    </td>
                  ))}
                  {!multi && (
                    <td className="right">
                      <button
                        type="button"
                        className="btn xs"
                        onClick={(e) => {
                          e.stopPropagation()
                          onSelect(item)
                        }}
                      >
                        Chọn
                      </button>
                    </td>
                  )}
                </tr>
              )
            })}
            {filtered.length === 0 && (
              <tr>
                <td colSpan={columns.length + 1} className="center muted" style={{ padding: 20 }}>
                  Không có dữ liệu phù hợp.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
      {multi && (
        <div style={{ marginTop: 12, display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
          <span className="muted">Đã chọn <b>{picked.size}</b> mục</span>
          <div style={{ display: 'flex', gap: 8 }}>
            <button type="button" className="btn gray sm" onClick={onClose}>Hủy</button>
            <button
              type="button"
              className="btn sm"
              onClick={() => onSelect(items.filter((it) => picked.has(rowKey(it))))}
            >
              Xác nhận ({picked.size})
            </button>
          </div>
        </div>
      )}
    </Modal>
  )
}

export function PickerInput({ value, onChange, onOpenPicker, placeholder, testId, readOnly = false }) {
  return (
    <div className="picker-box">
      <input
        value={value || ''}
        onChange={(e) => onChange && onChange(e.target.value)}
        placeholder={placeholder}
        readOnly={readOnly}
        data-testid={testId}
      />
      <button type="button" className="btn ghost sm" onClick={onOpenPicker} title="Mở hộp thoại chọn">
        Chọn…
      </button>
    </div>
  )
}

export function usePagination(rows = [], initialSize = 15) {
  const [page, setPage] = useState(1)
  const [pageSize, setPageSizeState] = useState(initialSize)
  const setPageSize = (nextSize) => {
    setPageSizeState(nextSize)
    setPage(1)
  }
  const totalPages = Math.max(1, Math.ceil(rows.length / pageSize))
  const safePage = Math.min(page, totalPages)
  const pagedRows = useMemo(() => {
    const start = (safePage - 1) * pageSize
    return rows.slice(start, start + pageSize)
  }, [rows, safePage, pageSize])
  return { page: safePage, setPage, pageSize, setPageSize, totalCount: rows.length, pagedRows }
}

// Double-click row -> clean read-only detail modal built from the row's own header/cells (no history writes).
export const ROW_TITLE = 'Nhấp đúp để xem chi tiết'
export function openRowDetail(e) {
  if (e.target.closest('button,a,input,select,textarea,[data-no-row-detail="true"]')) return
  const tr = e.currentTarget
  if (!tr || !tr.isConnected || tr.closest('[data-no-row-detail="true"]')) return
  const ths = [...(tr.closest('table')?.querySelectorAll('thead tr:last-child th') || [])]
  const rows = [...tr.cells].map((td, i) => [ths[i]?.textContent?.trim() || `Cột ${i + 1}`, td.textContent.trim()]).filter(([, v]) => v)
  window.dispatchEvent(new CustomEvent('mt-row-detail', { detail: rows }))
}
export const ROW = { onDoubleClick: openRowDetail, title: ROW_TITLE, style: { cursor: 'pointer' } }

export function RowDetailHost() {
  const [rows, setRows] = useState(null)
  useEffect(() => {
    const h = (e) => setRows(e.detail)
    window.addEventListener('mt-row-detail', h)
    return () => window.removeEventListener('mt-row-detail', h)
  }, [])
  if (!rows) return null
  return (
    <Modal title="Chi tiết bản ghi" onClose={() => setRows(null)}>
      <div style={{ display: 'grid', gridTemplateColumns: 'minmax(120px,1fr) 2fr', gap: '8px 14px', maxHeight: '65vh', overflow: 'auto' }}>
        {rows.map(([k, v], i) => (
          <React.Fragment key={i}>
            <div className="muted">{k}</div>
            <div style={{ wordBreak: 'break-word' }}>{v}</div>
          </React.Fragment>
        ))}
      </div>
    </Modal>
  )
}

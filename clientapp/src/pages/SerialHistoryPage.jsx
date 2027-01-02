import React, { useLayoutEffect, useRef, useState } from 'react'
import { useLocation } from 'react-router-dom'
import { api } from '../api'
import { Pagination, usePagination } from '../components/Ui'
import { HISTORY_FLOWS, HISTORY_LIMIT, historyActor, historyFilters, historyReceipt, historyRoute, historyTime } from './serialHistoryModel.mjs'
import './serialHistory.css'

const initialDraft = { flowCode: '', q: '' }
let documentHold = ''
const holdListeners = new Set()
function holdDocument(reason) {
  if (documentHold) return
  documentHold = reason
  holdListeners.forEach(listener => listener())
}
if (typeof window !== 'undefined') {
  // Retain invalidation across route unmount/remount in the same document.
  window.addEventListener('vina:auth-changed', () => holdDocument('changed'))
  window.addEventListener('pagehide', () => holdDocument('changed'))
  window.addEventListener('pageshow', event => { if (event.persisted) holdDocument('changed') })
}

export default function SerialHistoryPage({ session }) {
  const location = useLocation()
  const owner = historyActor(session)
  if (!owner) return <section className="th-workspace" data-history-phase="owner-held" data-no-row-detail="true">
    <header className="th-heading"><h2>Lịch sử quét &amp; ghép tem</h2><p>Nhật ký nghiệp vụ đã ghi vào hệ thống.</p></header>
    <div className="th-state" role="alert"><h3>Chưa xác định được phiên xem lịch sử</h3><p>Tải lại trang sau khi đăng nhập để xác nhận phiên.</p></div>
  </section>
  return <HistoryLedger key={JSON.stringify([owner, location.key])} />
}
function HistoryLedger() {
  const [draft, setDraft] = useState(initialDraft)
  const draftRef = useRef(initialDraft)
  const [snapshot, setSnapshot] = useState({ phase: 'dirty' })
  const generation = useRef(0), flight = useRef(null), alive = useRef(false)
  const runningRoute = () => historyRoute(window.location.pathname, window.location.search)
  const live = () => alive.current && !documentHold && runningRoute() && document.visibilityState !== 'hidden'
  const invalidate = phase => {
    generation.current++
    flight.current?.abort()
    flight.current = null
    setSnapshot({ phase })
  }
  const change = next => {
    if (documentHold) return
    draftRef.current = next
    setDraft(next)
    invalidate('dirty')
  }
  const load = async event => {
    event?.preventDefault()
    if (!live() || flight.current) return
    const filters = historyFilters(draftRef.current)
    if (!filters) { invalidate('error'); return }
    const number = ++generation.current
    flight.current?.abort()
    const controller = new AbortController()
    flight.current = controller
    setSnapshot({ phase: 'loading', number })
    const current = () => live() && generation.current === number && flight.current === controller && !controller.signal.aborted
    try {
      const response = await api.serialMapHistory(filters, controller.signal)
      if (!current()) return
      const receipt = historyReceipt(response.data, filters)
      pager.setPage(1)
      setSnapshot(receipt ? { phase: 'ready', number, filters, receipt } : { phase: 'error' })
    } catch (error) {
      if (!current()) return
      if (error?.status === 401) holdDocument('expired')
      else setSnapshot({ phase: error?.status === 403 ? 'forbidden' : 'error' })
    } finally {
      if (flight.current === controller) flight.current = null
    }
  }
  useLayoutEffect(() => {
    alive.current = true
    const onHold = () => { draftRef.current = initialDraft; setDraft(initialDraft); invalidate('owner-held') }
    const onHidden = () => { if (document.hidden && !documentHold) invalidate('dirty') }
    holdListeners.add(onHold)
    document.addEventListener('visibilitychange', onHidden)
    if (documentHold) onHold()
    else load()
    return () => {
      alive.current = false
      generation.current++
      flight.current?.abort()
      flight.current = null
      holdListeners.delete(onHold)
      document.removeEventListener('visibilitychange', onHidden)
    }
  }, [])
  const phase = documentHold ? 'owner-held' : snapshot.phase
  const ready = phase === 'ready' && snapshot.number === generation.current
  const pager = usePagination(ready ? snapshot.receipt.items : [], 15)
  const setPage = next => { if (ready && live() && snapshot.number === generation.current) pager.setPage(next) }
  const total = ready ? snapshot.receipt.count : null
  const applied = ready ? snapshot.filters : null
  const stateText = {
    dirty: ['Chưa tra cứu bộ lọc này', 'Nhấn Tìm kiếm để lấy nhật ký phù hợp.'],
    loading: ['Đang đọc nhật ký', 'Chờ phản hồi mới. Kết quả trước đó đã được ẩn.'],
    error: ['Chưa tải được nhật ký', 'Không dùng dữ liệu cũ. Thử lại bộ lọc đang nhập.'],
    forbidden: ['Phiên không được phép xem nhật ký này', 'Kiểm tra quyền truy cập với quản trị viên.'],
    'owner-held': [documentHold === 'expired' ? 'Phiên xem đã hết hạn' : 'Phiên xem đã thay đổi', 'Tải lại trang để xác nhận phiên mới.']
  }
  const empty = ready && total === 0
  return <section className="th-workspace" data-history-phase={phase} data-no-row-detail="true" aria-busy={phase === 'loading'}>
    <header className="th-heading">
      <div><h2>Lịch sử quét &amp; ghép tem</h2><p>Đối chiếu chứng từ, kho, serial, hộp, thùng và người thao tác đã được ghi nhận.</p></div>
      <div className="th-heading-scope"><span>Chỉ đọc nhật ký</span><strong>{total === null ? '—' : total.toLocaleString('vi-VN')}</strong><span>{total === null ? 'Chưa xác minh' : 'Bản ghi nhận được'}</span></div>
    </header>
    <form className="th-filters" onSubmit={load}>
      <label>Luồng nghiệp vụ
        <select value={draft.flowCode} onChange={event => change({ ...draftRef.current, flowCode: event.target.value })} disabled={phase === 'owner-held'}>
          <option value="">Tất cả luồng ghép</option>
          {HISTORY_FLOWS.map(flow => <option key={flow} value={flow}>{flow}</option>)}
        </select>
      </label>
      <label>Mã cần đối chiếu
        <input value={draft.q} onChange={event => change({ ...draftRef.current, q: event.target.value })} placeholder="Serial, hộp, thùng, SP, đại lý, phiếu…" disabled={phase === 'owner-held'} />
      </label>
      <button type="submit" className="th-search" disabled={phase === 'owner-held' || phase === 'loading'}>Tìm kiếm</button>
    </form>
    <div className="th-scope" role="status">
      {applied ? <><b>{applied.flowCode || 'Tất cả luồng'}</b><span>{applied.q ? 'Mã lọc: ' + applied.q : 'Không lọc mã'}</span></> : <span>Chưa có kết quả cho bộ lọc hiện tại</span>}
      <span>Giới hạn tối đa {HISTORY_LIMIT} bản ghi mới theo ID; không phải tổng lịch sử.</span>
    </div>
    {!ready && <div className="th-state" role={['error','forbidden','owner-held'].includes(phase) ? 'alert' : 'status'}>
      {phase === 'loading' && <div className="th-load-track" aria-hidden="true" />}
      <h3>{stateText[phase]?.[0]}</h3><p>{stateText[phase]?.[1]}</p>
      {phase === 'error' && <button type="button" className="th-search" onClick={load}>Thử lại</button>}
    </div>}
    {empty && <div className="th-state" role="status"><h3>Không có bản ghi phù hợp</h3><p>Thử mã khác hoặc chọn tất cả luồng ghép.</p></div>}
    {ready && total > 0 && <>
      <div className="th-order"><b>Nhật ký mới trước</b><span>Thứ tự ID · Thời điểm theo dữ liệu ghi nhận</span></div>
      <div className="th-table-wrap">
        <table className="th-table" role="table">
          <thead role="rowgroup"><tr role="row"><th scope="col">Thời điểm ghi</th><th scope="col">Luồng / màn hình</th><th scope="col">Chứng từ / kho</th><th scope="col">Sản phẩm / serial</th><th scope="col">Hộp / thùng</th><th scope="col">Đại lý / người thao tác</th></tr></thead>
          <tbody role="rowgroup">{pager.pagedRows.map(row => <tr role="row" key={row.id} data-history-row={row.id}>
            <td role="cell" className="th-event-time" data-label="Thời điểm ghi"><time dateTime={row.createdAt}>{historyTime(row.createdAt)}</time><span className="th-secondary">ID {row.id}</span></td>
            <td role="cell" data-label="Luồng / màn hình"><b>{row.flowCode || '—'}</b><span className="th-secondary">{row.screenName || '—'}</span></td>
            <td role="cell" data-label="Chứng từ / kho"><b>{row.docNo || '—'}</b><span className="th-secondary">Kho: {row.invCode || '—'}</span></td>
            <td role="cell" className="th-cell-identifier" data-label="Sản phẩm / serial"><b>{row.partCode || '—'}</b><span className="th-secondary">{row.serialNo_Actual || '—'}</span></td>
            <td role="cell" data-label="Hộp / thùng"><b>Hộp: {row.boxNo || '—'}</b><span className="th-secondary">Thùng: {row.canNo || '—'}</span></td>
            <td role="cell" data-label="Đại lý / người thao tác"><b>{row.agentCode || '—'}</b><span className="th-secondary">{row.actor || '—'}</span></td>
          </tr>)}</tbody>
        </table>
      </div>
      <Pagination page={pager.page} pageSize={pager.pageSize} totalCount={total} onPage={setPage} />
    </>}
  </section>
}
/**
 * TracePages.jsx — Quản lý Đơn vị truy xuất, Sản phẩm GS1 và Tra cứu công khai QR.
 */
import QRCode from 'qrcode'
import React, { useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react'
import { useSearchParams, useParams, useNavigate, useLocation, Link } from 'react-router-dom'
import { api, fmtDate, fmtDateTime, STAGES } from '../api'
import { Badge, DetailDrawer, ExportButtons, Field, Flash, Modal, Pagination, PickerInput, PickerModal, usePagination } from '../components/Ui'
import { WorkflowStepper } from '../components/EnterprisePrimitives'
import { openVinaMediaZoom, useVinaPageExport } from '../vinacore-ui/index.js'
import { UNIT_LIMIT, unitsActor, unitsRoute, unitsQuery, unitsReceipt, unitsFiltered, unitsActionCurrent } from './traceUnitsModel.mjs'
import './traceUnits.css'

function buildProductThumbSvg(p) {
  const code = String(p?.code || 'GS1').slice(-8).toUpperCase()
  const name = String(p?.name || 'Sản phẩm')
  const lower = name.toLowerCase()
  const palette = lower.includes('sen') || lower.includes('vòi')
    ? ['#0369a1', '#e0f2fe', 'SEN VÒI']
    : lower.includes('gạch') || lower.includes('ốp') || lower.includes('lát')
      ? ['#b45309', '#fef3c7', 'GẠCH MEN']
      : lower.includes('bàn cầu') || lower.includes('chậu') || lower.includes('sứ')
        ? ['#00703c', '#ecfdf5', 'SỨ VỆ SINH']
        : lower.includes('cà phê') || lower.includes('trà') || lower.includes('thực phẩm') || lower.includes('gạo')
          ? ['#15803d', '#dcfce7', 'NÔNG SẢN']
          : ['#00703c', '#ecfdf5', 'GS1 TRACE']
  const [fg, bg, cat] = palette
  const safeCode = code.replace(/[<>&"]/g, '')
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="160" height="160" viewBox="0 0 160 160"><rect width="160" height="160" rx="18" fill="${bg}"/><rect x="12" y="12" width="136" height="136" rx="14" fill="#ffffff" stroke="${fg}" stroke-opacity="0.22" stroke-width="2"/><circle cx="80" cy="64" r="28" fill="${bg}"/><path d="M62 66l18-16 18 16v18a4 4 0 01-4 4H66a4 4 0 01-4-4V66z" fill="${fg}" fill-opacity="0.88"/><rect x="74" y="68" width="12" height="14" rx="2" fill="#ffffff"/><text x="80" y="114" text-anchor="middle" font-family="Segoe UI,Arial,sans-serif" font-size="11" font-weight="800" fill="${fg}">${cat}</text><text x="80" y="132" text-anchor="middle" font-family="Consolas,monospace" font-size="10.5" font-weight="700" fill="#334155">${safeCode}</text></svg>`
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`
}

function resolveProductImage(p, mediaFiles = [], customPhotos = {}) {
  if (p.imageUrl && String(p.imageUrl).trim()) return p.imageUrl
  if (p.imagePath && String(p.imagePath).trim()) return p.imagePath
  const codeL = String(p.code || '').toLowerCase()
  // Chỉ khớp theo mã: khớp theo từ trong tên sẽ gắn nhầm ảnh của sản phẩm khác
  const hit = codeL.length >= 4 && (mediaFiles.find((m) => String(m.fileName || '').toLowerCase().startsWith(`${codeL}-`)) || mediaFiles.find((m) => `${m.fileName || ''} ${m.title || ''}`.toLowerCase().includes(codeL)))
  if (hit?.url) return hit.url
  if (customPhotos[p.id]) return customPhotos[p.id] // ảnh bản cũ chỉ lưu trong trình duyệt này
  return buildProductThumbSvg(p)
}

const GS1_STEPS = ['Sản xuất', 'Kiểm định', 'Đóng gói', 'Nhập kho', 'Vận chuyển', 'Đại lý', 'Bày bán', 'Đã bán']

function ProductPickerModal({ products, onSelect, onClose }) {
  return (
    <PickerModal
      title="Chọn Sản phẩm truy xuất (GS1)"
      items={products}
      searchPlaceholder="Tìm theo mã GTIN, tên sản phẩm, xuất xứ..."
      rowKey={(p) => p.id}
      columns={[
        { label: 'ID', key: 'id', align: 'right' },
        { label: 'Mã GTIN', key: 'code', mono: true },
        { label: 'Tên sản phẩm', key: 'name' },
        { label: 'Xuất xứ', key: 'origin' },
        { label: 'Nhà sản xuất', key: 'manufacturer' }
      ]}
      onSelect={onSelect}
      onClose={onClose}
    />
  )
}

// Current native list receipts are document-bound; this is not a dealer grant.
let unitsDocumentHold = ''
const unitHoldListeners = new Set()
function holdUnitsDocument(reason) {
  if (unitsDocumentHold) return
  unitsDocumentHold = reason
  unitHoldListeners.forEach(listener => listener())
}
if (typeof window !== 'undefined') {
  window.addEventListener('vina:auth-changed', () => holdUnitsDocument('changed'))
  window.addEventListener('pagehide', () => holdUnitsDocument('changed'))
  window.addEventListener('pageshow', event => { if (event.persisted) holdUnitsDocument('changed') })
}

export function TraceUnitsPage({ session, currentUser }) {
  const location = useLocation(), owner = unitsActor(session, currentUser)
  if (!owner) return <section className="tu-workspace" data-units-phase="owner-held" data-no-row-detail="true">
    <header className="tu-heading"><div><span className="tu-eyebrow">Truy xuất nguồn gốc GS1</span><h1>Đơn vị &amp; lô truy xuất</h1></div></header>
    <div className="tu-state" role="alert"><h2>Chưa xác định được phiên xem</h2><p>Tải lại trang sau khi đăng nhập hoặc liên hệ quản trị viên.</p></div>
  </section>
  return <TraceUnitsLedger key={JSON.stringify([owner,location.key])} />
}

function TraceUnitsLedger() {
  const nav = useNavigate()
  const [q,setQ] = useState(''), qRef = useRef('')
  const [stageFilter,setStageFilter] = useState(''), [recallOnly,setRecallOnly] = useState(false)
  const [snapshot,setSnapshot] = useState({phase:'dirty'}), snapshotRef = useRef({phase:'dirty'})
  const generation = useRef(0), flight = useRef(null), alive = useRef(false)
  const [action,setAction] = useState(null), actionRef = useRef(null), actionNumber = useRef(0)
  const [flash,setFlash] = useState(null)
  const runningRoute = () => unitsRoute(window.location.pathname)
  const live = () => alive.current && !unitsDocumentHold && runningRoute() && !document.hidden
  const setReceipt = next => { snapshotRef.current = next; setSnapshot(next) }
  const closeAction = opening => {
    if (opening && actionRef.current !== opening) return
    actionRef.current = null; setAction(null)
  }
  const invalidate = phase => {
    generation.current++; flight.current?.abort(); flight.current = null
    closeAction(); setReceipt({phase})
  }
  const readyNow = () => live() && snapshotRef.current.phase === 'ready' && snapshotRef.current.number === generation.current
  const currentAction = opening => readyNow() && unitsActionCurrent(opening,actionRef.current,snapshotRef.current,generation.current)
  const openAction = (kind,id=null) => {
    if (!readyNow()) return
    if (id != null && !snapshotRef.current.receipt.rows.some(row=>row.id===id)) return
    if (actionRef.current?.kind===kind && actionRef.current?.id===id) return
    const opening={kind,id,token:++actionNumber.current,number:generation.current}
    actionRef.current=opening;setAction(opening)
  }
  const changeQuery = value => {
    qRef.current=value;setQ(value);setFlash(null)
    if (!unitsDocumentHold) invalidate('dirty')
  }
  const load = async (search=qRef.current) => {
    if (!live() || flight.current) return
    const wanted=unitsQuery(search)
    if (wanted===null) { invalidate('error');return }
    const number=++generation.current, controller=new AbortController()
    flight.current=controller;closeAction();setReceipt({phase:'loading',number})
    const current=()=>live() && generation.current===number && flight.current===controller && !controller.signal.aborted && unitsQuery(qRef.current)===wanted
    try {
      const [uRes,pRes]=await Promise.all([api.unitsWorkspace(wanted,controller.signal),api.unitsWorkspaceProducts(controller.signal)])
      if (!current()) return
      const receipt=unitsReceipt(uRes.data,pRes.data)
      pg.setPage(1)
      setReceipt(receipt ? {phase:'ready',number,applied:wanted,receipt} : {phase:'error'})
    } catch (error) {
      if (!current()) return
      controller.abort()
      if (error?.status===401) holdUnitsDocument('expired')
      else setReceipt({phase:error?.status===403?'forbidden':'error'})
    } finally { if (flight.current===controller) flight.current=null }
  }
  useLayoutEffect(() => {
    alive.current=true
    const held=()=>{qRef.current='';setQ('');setStageFilter('');setRecallOnly(false);setFlash(null);invalidate('owner-held')}
    const hidden=()=>{if(document.hidden&&!unitsDocumentHold){setFlash(null);invalidate('dirty')}}
    unitHoldListeners.add(held);document.addEventListener('visibilitychange',hidden)
    if (unitsDocumentHold) held();else load('')
    return ()=>{alive.current=false;generation.current++;flight.current?.abort();flight.current=null;actionRef.current=null;unitHoldListeners.delete(held);document.removeEventListener('visibilitychange',hidden)}
  },[])
  const phase=unitsDocumentHold?'owner-held':snapshot.phase
  const ready=phase==='ready' && snapshot.number===generation.current
  const rows=ready?snapshot.receipt.rows:[], products=ready?snapshot.receipt.products:[]
  const filtered=useMemo(()=>unitsFiltered(rows,stageFilter,recallOnly),[rows,stageFilter,recallOnly])
  const unitsExportRef = useRef(null)
  unitsExportRef.current = () => ({
    title: 'Danh sách Đơn vị & Lô Truy xuất Nguồn gốc',
    subtitle: `Tổng số dòng lọc: ${filtered.length}`,
    fileName: 'MiniTrace-LoTruyXuat',
    headers: ['Mã truy xuất', 'Mã GTIN', 'Tên sản phẩm', 'Số lô', 'Sự kiện', 'Chặng hiện tại', 'Thu hồi', 'Ngày tạo'],
    rows: filtered.map((u) => [
      u.code,
      u.productCode || '',
      u.product || '',
      u.lotNo || '',
      u.events ?? 0,
      u.lastStage || 'Chưa ghi',
      u.flagRecall === '1' ? 'Thu hồi' : 'Bình thường',
      fmtDate(u.createdAt)
    ])
  })

  useVinaPageExport({
    onExcel: () => api.exportTableExcel(unitsExportRef.current()).catch(e => setFlash({ ok: false, text: e.message })),
    onPdf: () => api.exportTablePdf(unitsExportRef.current()).catch(e => setFlash({ ok: false, text: e.message }))
  }, [])
  const pg=usePagination(filtered,10)
  const pageChange=next=>{if(readyNow()){closeAction();pg.setPage(next)}}
  const pageSizeChange=next=>{if(readyNow()){closeAction();pg.setPageSize(next)}}
  const changeStage=value=>{closeAction();setStageFilter(value);pg.setPage(1)}
  const changeRecall=value=>{closeAction();setRecallOnly(value);pg.setPage(1)}
  const labels={dirty:['Chưa tra cứu mã này','Nhấn Tìm kiếm để lấy dữ liệu theo mã đang nhập.'],loading:['Đang đọc danh sách','Kết quả cũ được ẩn trong khi chờ phản hồi hiện tại.'],error:['Chưa tải được danh sách','Không dùng kết quả cũ. Thử lại bộ lọc đang nhập.'],forbidden:['Phiên không được phép xem','Kiểm tra quyền truy cập với quản trị viên.'],'owner-held':[unitsDocumentHold==='expired'?'Phiên xem đã hết hạn':'Phiên xem đã thay đổi','Tải lại trang để xác nhận phiên mới.']}
  return <><section className="tu-workspace" data-units-phase={phase} data-no-row-detail="true" aria-busy={phase==='loading'}>
    <header className="tu-heading">
      <div><span className="tu-eyebrow">Truy xuất nguồn gốc GS1</span><h1>Đơn vị &amp; lô truy xuất nguồn gốc</h1><p>Đối chiếu mã truy xuất, sản phẩm, lô hàng và giai đoạn đang ghi nhận.</p></div>
      <div className="tu-count"><strong>{ready?filtered.length.toLocaleString('vi-VN'):'—'}</strong><span>{ready?'Bản ghi theo bộ lọc':'Chưa có kết quả hiện tại'}</span><span>{ready?`Trong ${rows.length.toLocaleString('vi-VN')} bản ghi nhận được`:''}</span></div>
    </header>
    <form className="tu-form" onSubmit={e=>{e.preventDefault();load(qRef.current)}}>
      <label>Mã cần đối chiếu<input value={q} onChange={e=>changeQuery(e.target.value)} placeholder="Mã QR, số lô, tên SP…" disabled={phase==='owner-held'} /></label>
      <label>Giai đoạn<select value={stageFilter} onChange={e=>changeStage(e.target.value)} disabled={phase==='owner-held'}><option value="">Tất cả giai đoạn</option>{STAGES.map(s=><option key={s.id} value={String(s.id)}>{s.text}</option>)}</select></label>
      <label className="tu-recall"><input type="checkbox" checked={recallOnly} onChange={e=>changeRecall(e.target.checked)} disabled={phase==='owner-held'} />Chỉ lô thu hồi</label>
      <button type="submit" className="tu-search" disabled={phase==='owner-held'||phase==='loading'}>Tìm kiếm</button>
    </form>
    <div className="tu-subline" role="status"><span>{ready?<><b>{snapshot.applied?`Mã đã tra: ${snapshot.applied}`:'Không lọc mã'}</b>{stageFilter?' · '+(STAGES.find(s=>String(s.id)===stageFilter)?.text||''):''}{recallOnly?' · Chỉ lô thu hồi':''}</>:<b>Chưa có kết quả cho lần tra hiện tại</b>}</span><span>Tối đa {UNIT_LIMIT} bản ghi mới theo thời điểm tạo; không phải tổng toàn bộ.</span></div>
    <Flash msg={phase==='owner-held'?null:flash} onClose={()=>setFlash(null)} />
    {!ready&&<div className="tu-state" role={['error','forbidden','owner-held'].includes(phase)?'alert':'status'}>{phase==='loading'&&<div className="tu-load" aria-hidden="true" />}<h2>{labels[phase]?.[0]}</h2><p>{labels[phase]?.[1]}</p>{phase==='error'&&<button type="button" className="tu-search" onClick={()=>load(qRef.current)}>Thử lại</button>}</div>}
    {ready&&<>
      <div className="tu-actions"><button type="button" className="tu-action" onClick={()=>openAction('batch')} data-testid="btn-open-batch-units" disabled={!products.length}>+ Sinh hàng loạt Lô/Serial</button><button type="button" className="tu-search" onClick={()=>openAction('create')} data-testid="btn-open-create-unit" disabled={!products.length}>+ Tạo đơn vị</button></div>
      {!filtered.length?<div className="tu-state" role="status"><h2>Không có đơn vị phù hợp</h2><p>Thử mã khác hoặc đổi bộ lọc giai đoạn và thu hồi.</p></div>:<>
        <div className="tu-order"><b>Đơn vị mới trước</b><span>Thứ tự theo phản hồi hiện tại từ hệ thống</span></div>
        <div className="tu-table-wrap"><table className="tu-table" role="table"><thead role="rowgroup"><tr role="row"><th scope="col">Mã truy xuất</th><th scope="col">Sản phẩm</th><th scope="col">Số lô</th><th scope="col">Sự kiện</th><th scope="col">Giai đoạn</th><th scope="col">Cảnh báo / ngày tạo</th><th scope="col">Thao tác</th></tr></thead>
          <tbody role="rowgroup">{pg.pagedRows.map(u=><tr role="row" key={u.id} className="clickable" data-units-row={u.id} onDoubleClick={()=>openAction('detail',u.id)} onClick={()=>openAction('detail',u.id)}>
            <td role="cell" data-label="Mã truy xuất"><b>{u.code}</b></td>
            <td role="cell" data-label="Sản phẩm"><b>{u.product||'—'}</b>{u.productCode&&<span className="tu-secondary">{u.productCode}</span>}</td>
            <td role="cell" data-label="Số lô">{u.lotNo||'—'}</td>
            <td role="cell" data-label="Sự kiện">{u.events}</td>
            <td role="cell" data-label="Giai đoạn">{u.lastStage?<span className="tu-stage">{u.lastStage}</span>:'—'}</td>
            <td role="cell" data-label="Cảnh báo / ngày tạo"><span className="tu-stage" data-recall={u.flagRecall==='1'}>{u.flagRecall==='1'?'Thu hồi':'Bình thường'}</span><span className="tu-secondary">{fmtDate(u.createdAt)}</span></td>
            <td role="cell" data-label="Thao tác" onClick={e=>e.stopPropagation()} onDoubleClick={e=>e.stopPropagation()}><div className="tu-row-actions"><button type="button" className="tu-action" onClick={()=>openAction('detail',u.id)}>Chi tiết</button><button type="button" className="tu-action" onClick={()=>{if(readyNow()&&snapshotRef.current.receipt.rows.some(row=>row.id===u.id))nav(`/trace?code=${encodeURIComponent(u.code)}`)}}>Xem QR</button></div></td>
          </tr>)}</tbody></table></div>
        <div className="tu-pager"><label>Số dòng mỗi trang<select aria-label="Số dòng mỗi trang" value={pg.pageSize} onChange={e=>pageSizeChange(Number(e.target.value))}>{[10,15,25,50].map(n=><option key={n} value={n}>{n}</option>)}</select></label><Pagination page={pg.page} pageSize={pg.pageSize} totalCount={pg.totalCount} onPage={pageChange} /></div>
      </>}
    </>}
  </section>
    {ready&&action?.kind==='detail'&&<UnitDetailDrawer key={action.token} id={action.id} onClose={()=>closeAction(action)} onChanged={()=>{if(currentAction(action))load(q)}} onPreviewInternal={code=>{if(currentAction(action))nav(`/trace?code=${encodeURIComponent(code)}`)}} />}
    {ready&&action?.kind==='create'&&<UnitCreateModal key={action.token} products={products} onClose={()=>closeAction(action)} onSaved={msg=>{if(!currentAction(action))return;closeAction(action);setFlash({ok:true,text:msg});load(q)}} />}
    {ready&&action?.kind==='batch'&&<BatchUnitsModal key={action.token} products={products} onClose={()=>closeAction(action)} onSaved={msg=>{if(!currentAction(action))return;closeAction(action);setFlash({ok:true,text:msg});load(q)}} />}
  </>
}
function UnitCreateModal({ products, initialProduct, onClose, onSaved }) {
  const [pickedProd, setPickedProd] = useState(() => initialProduct || products[0] || null)
  const [showPicker, setShowPicker] = useState(false)
  const [lotNo, setLotNo] = useState(`LOT-${new Date().toISOString().slice(0, 10).replace(/-/g, '')}-01`)
  const [extraEvents, setExtraEvents] = useState([])
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)

  const addLine = () => {
    const nextType = extraEvents.length === 0 ? 1 : Math.min(7, extraEvents[extraEvents.length - 1].type + 1)
    setExtraEvents([...extraEvents, { type: nextType, actor: 'Nhà máy', location: 'Hưng Yên', note: '' }])
  }

  const updateLine = (idx, patch) => {
    setExtraEvents(extraEvents.map((row, i) => (i === idx ? { ...row, ...patch } : row)))
  }

  const save = async () => {
    if (!pickedProd) { setErr('Cần chọn sản phẩm.'); return }
    setBusy(true); setErr('')
    try {
      const r = await api.createUnit({
        productId: pickedProd.id,
        lotNo,
        events: extraEvents.map((e) => ({ ...e, type: Number(e.type) }))
      })
      onSaved(`Đã tạo đơn vị truy xuất ${r.data.code} (Lô ${r.data.lotNo || lotNo}).`)
    } catch (e) {
      setErr(e.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title="Tạo đơn vị truy xuất mới" onClose={onClose} wide>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="grid-2">
        <Field label="Sản phẩm *">
          <PickerInput
            readOnly
            value={pickedProd ? `${pickedProd.code} · ${pickedProd.name}` : ''}
            placeholder="Chọn sản phẩm…"
            onOpenPicker={() => setShowPicker(true)}
            testId="unit-product-picker"
          />
        </Field>
        <Field label="Số lô sản xuất *">
          <input value={lotNo} onChange={(e) => setLotNo(e.target.value)} data-testid="unit-lotno-input" />
        </Field>
      </div>

      <div className="card-header-row" style={{ marginTop: 14 }}>
        <span className="section-t" style={{ margin: 0 }}>Chuỗi sự kiện tiếp theo (tùy chọn, sau Sản xuất)</span>
        <button type="button" className="btn ghost xs" onClick={addLine}>+ Thêm chặng</button>
      </div>
      {extraEvents.map((ev, idx) => (
        <div className="row" key={idx} style={{ marginBottom: 8, background: '#f8fafc', padding: 8, borderRadius: 8 }}>
          <Field label="Giai đoạn">
            <select value={ev.type} onChange={(e) => updateLine(idx, { type: Number(e.target.value) })}>
              {STAGES.filter((s) => s.id > 0).map((s) => (
                <option key={s.id} value={s.id}>{s.text}</option>
              ))}
            </select>
          </Field>
          <Field label="Đơn vị thực hiện">
            <input value={ev.actor} onChange={(e) => updateLine(idx, { actor: e.target.value })} />
          </Field>
          <Field label="Địa điểm">
            <input value={ev.location} onChange={(e) => updateLine(idx, { location: e.target.value })} />
          </Field>
          <Field label="Ghi chú">
            <input value={ev.note} onChange={(e) => updateLine(idx, { note: e.target.value })} />
          </Field>
          <div style={{ flex: 'none', alignSelf: 'flex-end' }}>
            <button type="button" className="btn danger xs" onClick={() => setExtraEvents(extraEvents.filter((_, i) => i !== idx))}>Xóa</button>
          </div>
        </div>
      ))}

      <div style={{ marginTop: 16, display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
        <button type="button" className="btn gray" onClick={onClose}>Hủy</button>
        <button type="button" className="btn" disabled={busy} onClick={save} data-testid="btn-save-unit">
          {busy ? 'Đang tạo…' : 'Tạo đơn vị truy xuất'}
        </button>
      </div>

      {showPicker && (
        <ProductPickerModal
          products={products}
          onSelect={(p) => { setPickedProd(p); setShowPicker(false) }}
          onClose={() => setShowPicker(false)}
        />
      )}
    </Modal>
  )
}

function BatchUnitsModal({ products, onClose, onSaved }) {
  const [pickedProd, setPickedProd] = useState(() => products[0] || null)
  const [showPicker, setShowPicker] = useState(false)
  const [lotPrefix, setLotPrefix] = useState('BATCH2026-')
  const [startNo, setStartNo] = useState(1)
  const [count, setCount] = useState(3)
  const [events, setEvents] = useState([
    { type: 1, actor: 'TT Kiểm định CL', location: 'Phòng Lab Hưng Yên', note: 'Đạt tiêu chuẩn QCVN' },
    { type: 2, actor: 'Xưởng Đóng gói', location: 'Nhà máy Hưng Yên', note: 'Đóng thùng tiêu chuẩn' }
  ])
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)

  const addLine = () => {
    const nextType = events.length === 0 ? 1 : Math.min(7, events[events.length - 1].type + 1)
    setEvents([...events, { type: nextType, actor: 'Kho trung tâm', location: 'Hưng Yên', note: '' }])
  }

  const updateLine = (idx, patch) => {
    setEvents(events.map((row, i) => (i === idx ? { ...row, ...patch } : row)))
  }

  const submit = async () => {
    if (!pickedProd) { setErr('Cần chọn sản phẩm.'); return }
    setBusy(true); setErr('')
    try {
      const r = await api.createUnitsBatch({
        productId: pickedProd.id,
        lotPrefix,
        startNo: Number(startNo),
        count: Number(count),
        events: events.map((e) => ({ ...e, type: Number(e.type) }))
      })
      onSaved(`Đã sinh hàng loạt ${r.data.count} lô/đơn vị truy xuất cho ${pickedProd.name}.`)
    } catch (e) {
      setErr(e.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title="Sinh hàng loạt Lô / Serial truy xuất" onClose={onClose} wide>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="grid-2">
        <Field label="Sản phẩm *">
          <PickerInput
            readOnly
            value={pickedProd ? `${pickedProd.code} · ${pickedProd.name}` : ''}
            placeholder="Chọn sản phẩm…"
            onOpenPicker={() => setShowPicker(true)}
            testId="batch-product-picker"
          />
        </Field>
        <Field label="Tiền tố số lô">
          <input value={lotPrefix} onChange={(e) => setLotPrefix(e.target.value)} data-testid="batch-lot-prefix" />
        </Field>
      </div>
      <div className="grid-2">
        <Field label="Số thứ tự bắt đầu">
          <input type="number" min="1" value={startNo} onChange={(e) => setStartNo(e.target.value)} />
        </Field>
        <Field label="Số lượng lô cần sinh (1..100)">
          <input type="number" min="1" max="100" value={count} onChange={(e) => setCount(e.target.value)} data-testid="batch-count" />
        </Field>
      </div>

      <div className="card-header-row" style={{ marginTop: 14 }}>
        <span className="section-t" style={{ margin: 0 }}>Chuỗi sự kiện áp dụng cho cả lô (sau Sản xuất)</span>
        <button type="button" className="btn ghost xs" onClick={addLine}>+ Thêm sự kiện</button>
      </div>
      {events.map((ev, idx) => (
        <div className="row" key={idx} style={{ marginBottom: 8, background: '#f8fafc', padding: 8, borderRadius: 8 }}>
          <Field label="Giai đoạn">
            <select value={ev.type} onChange={(e) => updateLine(idx, { type: Number(e.target.value) })}>
              {STAGES.filter((s) => s.id > 0).map((s) => <option key={s.id} value={s.id}>{s.text}</option>)}
            </select>
          </Field>
          <Field label="Đơn vị thực hiện">
            <input value={ev.actor} onChange={(e) => updateLine(idx, { actor: e.target.value })} />
          </Field>
          <Field label="Địa điểm">
            <input value={ev.location} onChange={(e) => updateLine(idx, { location: e.target.value })} />
          </Field>
          <Field label="Ghi chú">
            <input value={ev.note} onChange={(e) => updateLine(idx, { note: e.target.value })} />
          </Field>
          <div style={{ flex: 'none', alignSelf: 'flex-end' }}>
            <button type="button" className="btn danger xs" onClick={() => setEvents(events.filter((_, i) => i !== idx))}>Xóa</button>
          </div>
        </div>
      ))}

      <div style={{ marginTop: 16, display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
        <button type="button" className="btn gray" onClick={onClose}>Hủy</button>
        <button type="button" className="btn" disabled={busy} onClick={submit} data-testid="btn-submit-batch-units">
          {busy ? 'Đang sinh…' : `Sinh ${count} đơn vị`}
        </button>
      </div>

      {showPicker && (
        <ProductPickerModal
          products={products}
          onSelect={(p) => { setPickedProd(p); setShowPicker(false) }}
          onClose={() => setShowPicker(false)}
        />
      )}
    </Modal>
  )
}

function UnitDetailDrawer({ id, onClose, onChanged, onPreviewInternal }) {
  const [u, setU] = useState(null)
  const [msg, setMsg] = useState(null)
  const [lines, setLines] = useState([])
  const [selectedEvent, setSelectedEvent] = useState(null)
  const [recallReason, setRecallReason] = useState('')
  const [busy, setBusy] = useState(false)

  const load = async () => {
    const r = await api.unit(id)
    setU(r.data)
    setRecallReason(r.data.recallReason || '')
    const next = (r.data.lastStage ?? -1) + 1
    if (next < 8) {
      setLines([{ type: next, actor: 'Kho trung tâm Hưng Yên', location: 'Hưng Yên', note: '' }])
    } else {
      setLines([])
    }
  }

  useEffect(() => { load() }, [id])

  const curStage = u?.lastStage ?? -1
  const addLine = () => {
    const lastType = lines.length > 0 ? lines[lines.length - 1].type : curStage
    const next = Math.min(7, lastType + 1)
    if (next <= lastType) return
    setLines([...lines, { type: next, actor: '', location: '', note: '' }])
  }

  const updateLine = (idx, patch) => {
    setLines(lines.map((row, i) => (i === idx ? { ...row, ...patch } : row)))
  }

  const submitEvents = async () => {
    if (lines.length === 0) return
    setBusy(true); setMsg(null)
    try {
      const r = await api.addEventsBatch(id, { events: lines.map((l) => ({ ...l, type: Number(l.type) })) })
      setMsg({ ok: true, text: r.data.msg })
      await load()
      onChanged()
    } catch (e) {
      setMsg({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const toggleRecall = async (recall) => {
    setBusy(true); setMsg(null)
    try {
      const r = await api.toggleUnitRecall(id, {
        flagRecall: recall ? '1' : '0',
        recallReason: recall ? (recallReason || 'Lô đang được kiểm tra chất lượng / thu hồi.') : '',
        actor: 'admin'
      })
      setMsg({ ok: true, text: r.data.msg })
      await load()
      onChanged()
    } catch (e) {
      setMsg({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  return (
    <DetailDrawer
      title={u ? `Hành trình truy xuất — ${u.code}` : 'Chi tiết đơn vị'}
      subtitle={u ? `${u.product} · Số lô: ${u.lotNo || '—'}` : ''}
      badge={u ? (u.flagRecall === '1' ? <Badge text="Thu hồi" css="danger" /> : <Badge text={u.events.length + ' sự kiện'} css="primary" />) : null}
      onClose={onClose}
      wide
      footer={u && (
        <>
          <button type="button" className="btn ghost sm" onClick={() => onPreviewInternal(u.code)}>
            Xem trong Tra cứu nội bộ
          </button>
          <Link to={`/recalls?q=${encodeURIComponent(u.lotNo || u.code)}`} className="btn warning sm">
            Mô phỏng Thu hồi →
          </Link>
          <button type="button" className="btn sm" onClick={() => onPreviewInternal(u.code)} data-testid="btn-open-public-trace">
            Mở Cổng Công khai /trace ↗
          </button>
        </>
      )}
    >
      {!u ? <p className="muted">Đang tải…</p> : (
        <>
          <Flash msg={msg} onClose={() => setMsg(null)} />

          {u.flagRecall === '1' && (
            <div className="recall-alert">
              <div className="recall-alert-title">CẢNH BÁO THU HỒI ĐANG BẬT</div>
              <div>{u.recallReason}</div>
              {u.recalledAt && <div className="muted" style={{ fontSize: 12, marginTop: 4 }}>Cập nhật: {fmtDateTime(u.recalledAt)} · {u.recalledBy || 'admin'}</div>}
            </div>
          )}

          <dl className="dl">
            <dt>Sản phẩm</dt><dd><b>{u.product}</b> {u.productCode && <span className="muted mono">({u.productCode})</span>}</dd>
            <dt>Xuất xứ / Nhà SX</dt><dd>{u.origin || '—'} · {u.manufacturer || '—'}</dd>
            <dt>Số lô</dt><dd className="mono">{u.lotNo || '—'}</dd>
            <dt>Mã QR công khai</dt><dd className="mono">{u.code}</dd>
          </dl>

          <WorkflowStepper steps={GS1_STEPS} currentIdx={curStage >= 0 ? curStage : 0} />

          <div className="section-t">Lịch sử sự kiện chuỗi cung ứng ({u.events.length} chặng — nhấn để xem chi tiết)</div>
          <div className="table-scroll" style={{ marginBottom: 14 }}>
            <table>
              <thead>
                <tr><th>Chặng</th><th>Thời gian</th><th>Đơn vị thực hiện</th><th>Địa điểm</th></tr>
              </thead>
              <tbody>
                {u.events.map((e, i) => (
                  <tr
                    key={i}
                    className={`clickable ${selectedEvent === e ? 'selected' : ''}`}
                    onClick={() => setSelectedEvent(selectedEvent === e ? null : e)}
                  >
                    <td><Badge text={e.stageText} css={e.stage === 7 ? 'success' : 'primary'} /></td>
                    <td className="mono" style={{ fontSize: 12 }}>{fmtDateTime(e.occurredAt)}</td>
                    <td><b>{e.actor || '—'}</b></td>
                    <td>{e.location || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {selectedEvent && (
            <div className="card" style={{ background: '#f8fafc', padding: 12, marginBottom: 14 }}>
              <div style={{ fontWeight: 700, marginBottom: 4 }}>Chi tiết Sự kiện: {selectedEvent.stageText}</div>
              <div className="muted">Thời gian: {fmtDateTime(selectedEvent.occurredAt)} · Thực hiện: <b>{selectedEvent.actor || '—'}</b> · Địa điểm: <b>{selectedEvent.location || '—'}</b></div>
              <div style={{ marginTop: 4 }}>Ghi chú: {selectedEvent.note || 'Không có ghi chú bổ sung.'}</div>
            </div>
          )}

          {curStage < 7 ? (
            <div className="card" style={{ background: '#f8fafc', marginTop: 8 }}>
              <div className="card-header-row">
                <h3 style={{ margin: 0 }}>Ghi tiếp sự kiện chuỗi cung ứng</h3>
                <button type="button" className="btn ghost xs" onClick={addLine}>+ Thêm chặng kế tiếp</button>
              </div>
              {lines.map((ev, idx) => (
                <div className="row" key={idx} style={{ marginBottom: 8 }}>
                  <Field label="Giai đoạn">
                    <select value={ev.type} onChange={(e) => updateLine(idx, { type: Number(e.target.value) })}>
                      {STAGES.filter((s) => s.id > curStage).map((s) => (
                        <option key={s.id} value={s.id}>{s.text}</option>
                      ))}
                    </select>
                  </Field>
                  <Field label="Đơn vị thực hiện">
                    <input value={ev.actor} onChange={(e) => updateLine(idx, { actor: e.target.value })} placeholder="VD: Kho Hưng Yên" />
                  </Field>
                  <Field label="Địa điểm">
                    <input value={ev.location} onChange={(e) => updateLine(idx, { location: e.target.value })} placeholder="VD: Phố Nối, HY" />
                  </Field>
                  <Field label="Ghi chú">
                    <input value={ev.note} onChange={(e) => updateLine(idx, { note: e.target.value })} />
                  </Field>
                  {lines.length > 1 && (
                    <div style={{ flex: 'none', alignSelf: 'flex-end' }}>
                      <button type="button" className="btn danger xs" onClick={() => setLines(lines.filter((_, i) => i !== idx))}>×</button>
                    </div>
                  )}
                </div>
              ))}
              <div style={{ textAlign: 'right', marginTop: 8 }}>
                <button type="button" className="btn sm" disabled={busy} onClick={submitEvents} data-testid="btn-submit-unit-events">
                  {busy ? 'Đang lưu…' : `Ghi ${lines.length} sự kiện`}
                </button>
              </div>
            </div>
          ) : (
            <div className="flash ok" style={{ marginTop: 10 }}>
              Đơn vị đã hoàn tất toàn bộ chuỗi truy xuất (Đã bán tới người tiêu dùng).
            </div>
          )}

          <div className="card" style={{ background: '#fffafa', borderColor: '#fecaca', marginBottom: 0 }}>
            <h3 style={{ margin: '0 0 8px', color: '#991b1b' }}>Quản lý Thu hồi &amp; Cảnh báo sản phẩm</h3>
            <Field label="Lý do cảnh báo thu hồi (hiển thị trực tiếp cho người tiêu dùng)">
              <input value={recallReason} onChange={(e) => setRecallReason(e.target.value)} placeholder="Nhập lý do thu hồi hoặc hướng dẫn đổi trả…" />
            </Field>
            <div style={{ marginTop: 10, display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
              {u.flagRecall === '1' ? (
                <button type="button" className="btn ghost sm" disabled={busy} onClick={() => toggleRecall(false)}>Gỡ cảnh báo thu hồi</button>
              ) : (
                <button type="button" className="btn danger sm" disabled={busy} onClick={() => toggleRecall(true)} data-testid="btn-recall-unit">Phát lệnh Thu hồi</button>
              )}
            </div>
          </div>
        </>
      )}
    </DetailDrawer>
  )
}

export function TraceProductsPage() {
  const nav = useNavigate()
  const [rows, setRows] = useState([])
  const [mediaFiles, setMediaFiles] = useState([])
  const [customPhotos] = useState(() => {
    try { return JSON.parse(window.localStorage.getItem('mt_product_photos_v1') || '{}') } catch { return {} }
  })
  const [viewMode, setViewMode] = useState('table') // 'table' | 'grid'
  const [q, setQ] = useState('')
  const [showAdd, setShowAdd] = useState(false)
  const [showImport, setShowImport] = useState(false)
  const [detailProd, setDetailProd] = useState(null)
  const [createLotForProd, setCreateLotForProd] = useState(null)
  const [busy, setBusy] = useState(false)
  const [flash, setFlash] = useState(null)

  const load = async () => {
    try {
      const [pRes, mRes] = await Promise.allSettled([
        api.products(),
        api.mediaFiles({ folderCode: '' })
      ])
      if (pRes.status === 'fulfilled') setRows(pRes.value.data || [])
      else setFlash({ ok: false, text: pRes.reason?.message || 'Lỗi tải danh sách sản phẩm.' })
      if (mRes.status === 'fulfilled') setMediaFiles(mRes.value.data || [])
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  useEffect(() => { load() }, [])

  const filtered = useMemo(() => {
    const t = q.trim().toLowerCase()
    if (!t) return rows
    return rows.filter((p) =>
      [p.code, p.name, p.origin, p.manufacturer].some((v) => String(v || '').toLowerCase().includes(t))
    )
  }, [rows, q])

  const pg = usePagination(filtered, 10)

  const syncPim = async () => {
    setBusy(true); setFlash(null)
    try {
      const r = await api.importPim()
      setFlash({ ok: true, text: r.data.msg })
      load()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Sản phẩm truy xuất nguồn gốc</h1>
        <div className="sp" />
        <input style={{ maxWidth: 220 }} placeholder="Tìm GTIN, tên SP…" value={q} onChange={(e) => { setQ(e.target.value); pg.setPage(1) }} />
        <div style={{ display: 'inline-flex', border: '1px solid var(--border)', borderRadius: 8, overflow: 'hidden' }}>
          <button type="button" className={`btn xs ${viewMode === 'table' ? '' : 'ghost'}`} style={{ border: 'none', borderRadius: 0 }} onClick={() => setViewMode('table')}>Bảng</button>
          <button type="button" className={`btn xs ${viewMode === 'grid' ? '' : 'ghost'}`} style={{ border: 'none', borderRadius: 0 }} onClick={() => setViewMode('grid')}>Thẻ ảnh</button>
        </div>
        <ExportButtons
          onError={(text) => setFlash({ ok: false, text })}
          getPayload={() => ({
            title: 'Danh mục Sản phẩm Truy xuất Nguồn gốc',
            fileName: 'MiniTrace-Products',
            headers: ['ID', 'Mã GTIN', 'Tên sản phẩm', 'Xuất xứ', 'Nhà sản xuất'],
            rows: filtered.map((p) => [p.id, p.code, p.name, p.origin || '', p.manufacturer || ''])
          })}
        />
        <button type="button" className="btn ghost sm" onClick={() => setShowImport(true)}>↑ Import hàng loạt</button>
        <button type="button" className="btn gray sm" disabled={busy} onClick={syncPim}>
          {busy ? 'Đang đồng bộ…' : '⭳ Đồng bộ MiniPIM'}
        </button>
        <button type="button" className="btn sm" onClick={() => setShowAdd(true)}>+ Thêm sản phẩm</button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {viewMode === 'grid' ? (
        <div className="card">
          <div className="grid-4">
            {pg.pagedRows.map((p) => {
              const imgSrc = resolveProductImage(p, mediaFiles, customPhotos)
              return (
                <div key={p.id} className="card" style={{ marginBottom: 0, padding: 12, cursor: 'pointer', display: 'flex', flexDirection: 'column', gap: 8 }} onClick={() => setDetailProd(p)}>
                  <img
                    src={imgSrc}
                    alt={p.name}
                    data-testid="product-thumb-img"
                    style={{ width: '100%', height: 140, objectFit: 'contain', background: '#f8fafc', borderRadius: 10, border: '1px solid var(--border)' }}
                    onClick={(e) => { e.stopPropagation(); openVinaMediaZoom({ src: imgSrc, title: p.name, subtitle: `Mã GTIN: ${p.code}` }) }}
                  />
                  <div style={{ fontWeight: 700, fontSize: 13.5, lineHeight: 1.35 }}>{p.name}</div>
                  <div className="mono muted" style={{ fontSize: 11.5 }}>{p.code}</div>
                  <div className="muted" style={{ fontSize: 12 }}>{p.manufacturer || '—'} · {p.origin || '—'}</div>
                </div>
              )
            })}
            {pg.pagedRows.length === 0 && (
              <div className="muted center" style={{ gridColumn: '1 / -1', padding: 24 }}>Chưa có sản phẩm phù hợp.</div>
            )}
          </div>
          <Pagination page={pg.page} pageSize={pg.pageSize} totalCount={pg.totalCount} onPage={pg.setPage} onPageSize={pg.setPageSize} />
        </div>
      ) : (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-scroll">
            <table>
              <thead>
                <tr>
                  <th style={{ width: 72 }}>Ảnh SP</th>
                  <th>Mã GTIN</th>
                  <th>Tên sản phẩm</th>
                  <th>Xuất xứ</th>
                  <th>Nhà sản xuất</th>
                  <th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {pg.pagedRows.map((p) => {
                  const imgSrc = resolveProductImage(p, mediaFiles, customPhotos)
                  return (
                    <tr key={p.id} className="clickable" onDoubleClick={() => setDetailProd(p)} onClick={() => setDetailProd(p)}>
                      <td onClick={(e) => { e.stopPropagation(); openVinaMediaZoom({ src: imgSrc, title: p.name, subtitle: `Mã GTIN: ${p.code}` }) }}>
                        <img
                          src={imgSrc}
                          alt={p.name}
                          data-testid="product-thumb-img"
                          title="Bấm để phóng to ảnh sản phẩm"
                          style={{ width: 52, height: 52, objectFit: 'cover', borderRadius: 9, border: '1px solid var(--border)', background: '#f8fafc', display: 'block', cursor: 'zoom-in' }}
                        />
                      </td>
                      <td className="mono"><b>{p.code}</b></td>
                      <td>
                        <b>{p.name}</b>
                        <div className="muted" style={{ fontSize: 11.5 }}>ID #{p.id}</div>
                      </td>
                      <td>{p.origin || '—'}</td>
                      <td>{p.manufacturer || '—'}</td>
                      <td className="right" onClick={(e) => e.stopPropagation()}>
                        <button type="button" className="btn xs ghost" onClick={() => setDetailProd(p)}>Chi tiết &amp; Ảnh</button>
                      </td>
                    </tr>
                  )
                })}
                {pg.pagedRows.length === 0 && (
                  <tr><td colSpan={6} className="muted center" style={{ padding: 20 }}>Chưa có sản phẩm.</td></tr>
                )}
              </tbody>
            </table>
          </div>
          <Pagination page={pg.page} pageSize={pg.pageSize} totalCount={pg.totalCount} onPage={pg.setPage} onPageSize={pg.setPageSize} />
        </div>
      )}

      {detailProd && (
        <ProductDetailDrawer
          product={detailProd}
          imageSrc={resolveProductImage(detailProd, mediaFiles, customPhotos)}
          onChangePhoto={() => {
            load()
            setFlash({ ok: true, text: `Đã lưu ảnh sản phẩm "${detailProd.name}".` })
          }}
          onClose={() => setDetailProd(null)}
          onSaved={(msg) => { setDetailProd(null); setFlash({ ok: true, text: msg }); load() }}
          onCreateLot={() => { const p = detailProd; setDetailProd(null); setCreateLotForProd(p) }}
          onViewLots={() => { setDetailProd(null); nav('/units') }}
        />
      )}

      {createLotForProd && (
        <UnitCreateModal
          products={rows}
          initialProduct={createLotForProd}
          onClose={() => setCreateLotForProd(null)}
          onSaved={(msg) => { setCreateLotForProd(null); setFlash({ ok: true, text: msg }) }}
        />
      )}

      {showAdd && (
        <ProductCreateModal
          onClose={() => setShowAdd(false)}
          onSaved={() => {
            setShowAdd(false)
            setFlash({ ok: true, text: 'Đã thêm sản phẩm truy xuất.' })
            load()
          }}
        />
      )}

      {showImport && (
        <BulkImportTraceModal
          products={rows}
          onClose={() => setShowImport(false)}
          onDone={(msg) => {
            setShowImport(false)
            setFlash({ ok: true, text: msg })
            load()
          }}
        />
      )}
    </>
  )
}

function ProductDetailDrawer({ product, imageSrc, onChangePhoto, onClose, onSaved, onCreateLot, onViewLots }) {
  const [f, setF] = useState({ name: product.name || '', code: product.code || '', origin: product.origin || '', manufacturer: product.manufacturer || '' })
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)

  const handlePhotoFile = (ev) => {
    const file = ev.target.files?.[0]
    if (!file) return
    const reader = new FileReader()
    reader.onload = async () => {
      const dataUrl = typeof reader.result === 'string' ? reader.result : ''
      if (!dataUrl) return
      setErr('')
      try {
        await api.saveMediaFile({
          folderCode: 'ROOT',
          fileName: `${product.code || product.id}-${file.name}`,
          title: product.name,
          mimeType: file.type || 'image/png',
          sizeBytes: file.size,
          dataBase64: dataUrl,
        })
        onChangePhoto?.()
      } catch (err) {
        setErr(`Chưa lưu được ảnh: ${err?.message || 'máy chủ không phản hồi'}. Hãy chọn lại ảnh.`)
      }
    }
    reader.readAsDataURL(file)
  }

  const save = async () => {
    setBusy(true); setErr('')
    try {
      const r = await api.updateProduct(product.id, f)
      onSaved(r.data.msg || 'Đã cập nhật sản phẩm.')
    } catch (e) {
      setErr(e.message)
    } finally {
      setBusy(false)
    }
  }

  const remove = async () => {
    setBusy(true); setErr('')
    try {
      const r = await api.deleteProduct(product.id)
      onSaved(r.data.msg || 'Đã xóa sản phẩm.')
    } catch (e) {
      setErr(e.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <DetailDrawer
      title={product.name}
      subtitle={`Mã GTIN: ${product.code} · ID #${product.id}`}
      badge={<Badge text="Sản phẩm GS1" css="primary" />}
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn danger sm" disabled={busy} onClick={remove}>Xóa sản phẩm</button>
          <div style={{ display: 'flex', gap: 8 }}>
            <button type="button" className="btn ghost sm" onClick={onViewLots}>Danh sách Lô</button>
            <button type="button" className="btn sm" onClick={onCreateLot}>+ Tạo Lô truy xuất mới</button>
          </div>
        </>
      }
    >
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div style={{ display: 'flex', alignItems: 'center', gap: 14, padding: 12, marginBottom: 14, borderRadius: 12, border: '1px solid var(--border)', background: '#f8fafc' }}>
        <img
          src={imageSrc}
          alt={product.name}
          style={{ width: 88, height: 88, objectFit: 'cover', borderRadius: 10, border: '1px solid var(--border)', background: '#fff', cursor: 'zoom-in', flexShrink: 0 }}
          onClick={() => openVinaMediaZoom({ src: imageSrc, title: product.name, subtitle: `Mã GTIN: ${product.code}` })}
        />
        <div style={{ minWidth: 0, flex: 1 }}>
          <div style={{ fontWeight: 700, marginBottom: 4 }}>Hình ảnh đại diện sản phẩm</div>
          <div className="muted" style={{ fontSize: 12, marginBottom: 8 }}>Bấm vào ảnh để phóng to hoặc chọn ảnh mới từ máy (.png, .jpg, .webp).</div>
          <input type="file" accept="image/*" onChange={handlePhotoFile} style={{ padding: 5, fontSize: 12 }} />
        </div>
      </div>
      <div className="grid-2">
        <Field label="Tên sản phẩm *"><input value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} /></Field>
        <Field label="Mã GTIN *"><input className="mono" value={f.code} onChange={(e) => setF({ ...f, code: e.target.value })} /></Field>
        <Field label="Xuất xứ"><input value={f.origin} onChange={(e) => setF({ ...f, origin: e.target.value })} /></Field>
        <Field label="Nhà sản xuất"><input value={f.manufacturer} onChange={(e) => setF({ ...f, manufacturer: e.target.value })} /></Field>
      </div>
      <div style={{ marginTop: 14, textAlign: 'right' }}>
        <button type="button" className="btn sm" disabled={busy} onClick={save}>{busy ? 'Đang lưu…' : 'Lưu thay đổi'}</button>
      </div>
    </DetailDrawer>
  )
}

function ProductCreateModal({ onClose, onSaved }) {
  const [f, setF] = useState({ name: '', code: '', origin: '', manufacturer: '' })
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)

  const save = async () => {
    setBusy(true); setErr('')
    try {
      await api.createProduct(f)
      onSaved()
    } catch (e) {
      setErr(e.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title="Thêm sản phẩm truy xuất" onClose={onClose}>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="grid-2">
        <Field label="Tên sản phẩm *">
          <input value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} />
        </Field>
        <Field label="Mã GTIN (tự sinh nếu trống)">
          <input value={f.code} onChange={(e) => setF({ ...f, code: e.target.value })} />
        </Field>
        <Field label="Xuất xứ">
          <input value={f.origin} onChange={(e) => setF({ ...f, origin: e.target.value })} />
        </Field>
        <Field label="Nhà sản xuất">
          <input value={f.manufacturer} onChange={(e) => setF({ ...f, manufacturer: e.target.value })} />
        </Field>
      </div>
      <div style={{ marginTop: 16, textAlign: 'right' }}>
        <button type="button" className="btn" disabled={busy} onClick={save}>Lưu sản phẩm</button>
      </div>
    </Modal>
  )
}

function BulkImportTraceModal({ products, onClose, onDone }) {
  const [mode, setMode] = useState('products')
  const [raw, setRaw] = useState('893501190001,Sen tắm cây Nano V9,Hưng Yên,Viglacera\n893501190002,Chậu rửa đặt bàn V50,Hải Phòng,Viglacera')
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)

  const switchMode = (m) => {
    setMode(m)
    if (m === 'products') {
      setRaw('893501190001,Sen tắm cây Nano V9,Hưng Yên,Viglacera\n893501190002,Chậu rửa đặt bàn V50,Hải Phòng,Viglacera')
    } else {
      const firstCode = products[0]?.code || '8930001001'
      setRaw(`${firstCode},LOT-IMP-001,Đại lý Hà Nội\n${firstCode},LOT-IMP-002,Đại lý TP.HCM`)
    }
  }

  const runImport = async () => {
    const lines = raw.split(/\r?\n/).map((l) => l.trim()).filter(Boolean)
    if (lines.length === 0) { setErr('Cần nhập ít nhất 1 dòng.'); return }
    setBusy(true); setErr('')
    try {
      if (mode === 'products') {
        const rows = lines.map((l) => {
          const [code, name, origin, manufacturer] = l.split(',').map((s) => s.trim())
          return { code, name, origin, manufacturer }
        })
        const r = await api.importTraceProducts(rows)
        onDone(`Import sản phẩm: +${r.data.added} mới, bỏ qua ${r.data.skipped}.`)
      } else {
        const rows = lines.map((l) => {
          const [productCode, lotNo, dealer] = l.split(',').map((s) => s.trim())
          return { productCode, lotNo, dealer }
        })
        const r = await api.importTraceUnits(rows)
        onDone(`Import lô truy xuất: +${r.data.added} mới, bỏ qua ${r.data.skipped}.`)
      }
    } catch (e) {
      setErr(e.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title="Nhập hàng loạt Sản phẩm & Lô truy xuất" onClose={onClose} wide>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="tabs">
        <button type="button" className={`tab-btn ${mode === 'products' ? 'active' : ''}`} onClick={() => switchMode('products')}>
          1. Nhập Sản phẩm (Mã, Tên, Xuất xứ, Nhà SX)
        </button>
        <button type="button" className={`tab-btn ${mode === 'units' ? 'active' : ''}`} onClick={() => switchMode('units')}>
          2. Nhập Lô/Đơn vị (Mã SP, Số lô, Đại lý)
        </button>
      </div>
      <Field label="Dữ liệu CSV (mỗi dòng 1 bản ghi)">
        <textarea rows={6} className="mono" value={raw} onChange={(e) => setRaw(e.target.value)} />
      </Field>
      <div style={{ marginTop: 14, textAlign: 'right' }}>
        <button type="button" className="btn" disabled={busy} onClick={runImport}>
          {busy ? 'Đang nhập…' : 'Thực hiện Nhập dữ liệu'}
        </button>
      </div>
    </Modal>
  )
}

// QR ISO/IEC 18004 thật (thư viện qrcode): nền trắng, viền sạch (quiet zone) 4 module, mức sửa lỗi M.
function QrBadgeSvg({ code }) {
  const [src, setSrc] = useState('')
  useEffect(() => {
    let alive = true
    const url = `${window.location.origin}/trace?code=${encodeURIComponent(code)}`
    QRCode.toDataURL(url, { width: 168, margin: 4, errorCorrectionLevel: 'M', color: { dark: '#000000', light: '#ffffff' } })
      .then((d) => alive && setSrc(d)).catch(() => alive && setSrc(''))
    return () => { alive = false }
  }, [code])
  return src
    ? <img className="qr-img" src={src} width="168" height="168" alt={`Mã QR truy xuất ${code}`} />
    : <div className="qr-img" style={{ width: 168, height: 168 }} />
}

export function PublicTracePage({ isPublicStandalone = false }) {
  const { code: routeCode } = useParams()
  const [searchParams, setSearchParams] = useSearchParams()
  const [code, setCode] = useState(routeCode || searchParams.get('code') || '89VGC2026001')
  const [samples, setSamples] = useState([])
  const [res, setRes] = useState(null)
  const [notifs, setNotifs] = useState([])
  const [err, setErr] = useState('')
  const [promo, setPromo] = useState(null)

  const doTrace = async (target = code) => {
    const c = (target || '').trim()
    if (!c) return
    setSearchParams({ code: c }, { replace: true })
    try {
      const [tRes, nRes] = await Promise.all([api.trace(c), api.notifyForSearch(false)])
      setRes(tRes.data)
      setNotifs(nRes.data?.items || [])
      setErr('')
    } catch (e) {
      setRes(null)
      setErr(e.message)
    }
  }

  useEffect(() => {
    api.traceSamples().then((r) => setSamples(r.data || [])).catch(() => {})
    const initial = routeCode || searchParams.get('code') || '89VGC2026001'
    setCode(initial)
    doTrace(initial)
  }, [routeCode])

  const traceExportRef = useRef(null)
  traceExportRef.current = () => {
    const journey = res?.journey || []
    return {
      title: `Hồ sơ Truy xuất Nguồn gốc: ${res?.code || code}`,
      subtitle: res ? `${res.product || '—'} · Lô: ${res.lotNo || '—'} · ${journey.length} chặng` : `Mã truy vấn: ${code}`,
      fileName: `MiniTrace-TruyXuat-${(res?.code || code || 'QR').replace(/[^a-zA-Z0-9_-]/g, '_')}`,
      headers: ['Mã tra cứu', 'Sản phẩm', 'Số lô', 'Chặng (CTE)', 'Thời gian', 'Đơn vị thực hiện', 'Địa điểm', 'Ghi chú'],
      rows: journey.length > 0
        ? journey.map((j) => [res?.code || code, res?.product || '—', res?.lotNo || '—', j.stage, fmtDateTime(j.occurredAt), j.actor || '—', j.location || '—', j.note || ''])
        : [[res?.code || code, res?.product || 'Chưa có dữ liệu', res?.lotNo || '—', '—', '—', '—', '—', err || '']]
    }
  }

  useVinaPageExport({
    onExcel: () => api.exportTableExcel(traceExportRef.current()).catch(e => setErr(e.message)),
    onPdf: () => api.exportTablePdf(traceExportRef.current()).catch(e => setErr(e.message))
  }, [])

  return (
    <>
      <h1>Tra cứu nguồn gốc công khai &amp; Tem QR</h1>
      <div className="card">
        <div className="row" style={{ alignItems: 'flex-end' }}>
          <Field label="Mã truy xuất trên bao bì / Serial / Mã thùng">
            <input
              value={code}
              onChange={(e) => setCode(e.target.value)}
              onKeyDown={(e) => e.key === 'Enter' && doTrace(code)}
              placeholder="VD: 89VGC2026001"
            />
          </Field>
          <div style={{ flex: 'none' }}>
            <button type="button" className="btn" onClick={() => doTrace(code)}>Tra cứu hành trình</button>
          </div>
          {!isPublicStandalone && (
            <div style={{ flex: 'none' }}>
              <Link to={`/recalls?q=${encodeURIComponent(res?.lotNo || res?.canNo || code)}`} className="btn ghost">
                Mô phỏng Thu hồi Lô này →
              </Link>
            </div>
          )}
        </div>
        {samples.length > 0 && (
          <div style={{ marginTop: 12, display: 'flex', flexWrap: 'wrap', gap: 6, alignItems: 'center' }}>
            <span className="muted" style={{ fontSize: 12 }}>Mã mẫu thật:</span>
            {samples.map((s) => (
              <button
                key={s.code}
                type="button"
                className={`btn xs ${s.isRecall ? 'danger' : 'ghost'}`}
                onClick={() => { setCode(s.code); doTrace(s.code) }}
              >
                <span className="mono">{s.code}</span> ({s.subLabel})
              </button>
            ))}
          </div>
        )}
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      {res && (
        <>
          {res.flagRecall === '1' && (
            <div className="recall-banner" role="alert">
              <div className="recall-banner-head">
                <span className="badge danger">MỨC ĐỘ: NGHIÊM TRỌNG</span>
                <b>Cảnh báo thu hồi sản phẩm · Lô {res.lotNo || '—'}</b>
              </div>
              <div><b>Lý do:</b> {res.recallReason || 'Sản phẩm thuộc lô đang được kiểm tra thu hồi.'}</div>
              <div><b>Hướng dẫn xử lý:</b> Ngừng sử dụng, không bán lại; giữ nguyên bao bì và liên hệ đại lý/nhà sản xuất để đổi trả.</div>
            </div>
          )}

          <div className="grid-2">
            <div className="card" style={{ borderLeft: `5px solid ${res.flagRecall === '1' ? 'var(--danger)' : 'var(--success)'}` }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', gap: 16, alignItems: 'center', marginBottom: 14 }}>
                {res.imageUrl && <img className="trace-hero-img" src={res.imageUrl} alt={res.product || 'Ảnh sản phẩm'} onError={(e) => { e.currentTarget.style.display = 'none' }} />}
                <div style={{ flex: 1, minWidth: 0 }}>
                  <span className={`badge ${res.flagRecall === '1' ? 'danger' : 'success'}`} style={{ marginBottom: 6 }}>
                    {res.flagRecall === '1' ? '! Đang áp dụng cảnh báo thu hồi' : '✓ Xác thực nguồn gốc hợp lệ'}
                  </span>
                  <h2 style={{ margin: 0, fontSize: 20 }}>{res.product}</h2>
                  <div className="muted mono" style={{ marginTop: 3 }}>{res.code}</div>
                </div>
                <QrBadgeSvg code={res.code} />
              </div>

              <dl className="dl" style={{ marginBottom: 14 }}>
                <dt>Mã GTIN</dt><dd className="mono">{res.gtin || '—'}</dd>
                <dt>Xuất xứ</dt><dd>{res.origin || '—'}</dd>
                <dt>Nhà sản xuất</dt><dd>{res.manufacturer || '—'}</dd>
                <dt>Số lô</dt><dd className="mono">{res.lotNo || '—'}</dd>
                {res.serialNo && <><dt>Serial tem</dt><dd className="mono">{res.serialNo}</dd></>}
                {res.boxNo && <><dt>Mã hộp</dt><dd className="mono">{res.boxNo}</dd></>}
                {res.canNo && <><dt>Mã thùng</dt><dd className="mono">{res.canNo}</dd></>}
                {res.palletSscc && <><dt>Pallet SSCC-18</dt><dd className="mono">{isPublicStandalone ? res.palletSscc : <Link to={`/pallets`}>{res.palletSscc}</Link>}</dd></>}
              </dl>
              {res.videoUrl && (
                <div style={{ marginBottom: 14 }}>
                  <div className="muted" style={{ fontSize: 11.5, fontWeight: 700, marginBottom: 6 }}>VIDEO GIỚI THIỆU &amp; HƯỚNG DẪN SẢN PHẨM</div>
                  <video src={res.videoUrl} controls preload="metadata" style={{ width: '100%', maxHeight: 240, borderRadius: 10, background: '#0f172a' }} />
                </div>
              )}

              <WorkflowStepper
                steps={GS1_STEPS}
                currentIdx={res.lastStageIndex ?? Math.max(0, Math.min(7, (res.journey?.length || 1) - 1))}
              />

              {res.custodyVerification && (
                <div className="card" style={{ padding: '12px 14px', background: '#f8fafc', marginBottom: 14 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap', marginBottom: 8 }}>
                    <b style={{ fontSize: 13 }}>Xác thực chuỗi vận chuyển</b>
                    <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                      <Badge
                        text={`${res.custodyVerification.verifiedCount}/${res.custodyVerification.totalStages} chặng (${res.custodyVerification.completionPct}%)`}
                        css={res.custodyVerification.verifiedCount === 8 ? 'success' : res.custodyVerification.hasGap ? 'warning' : 'info'}
                      />
                      <Badge
                        text={({
                          FULL_8_STAGE_VERIFIED: 'Hoàn tất đủ 8 chặng',
                          IN_PROGRESS: 'Đang lưu thông',
                          PARTIAL: 'Đang lưu thông',
                          GAP_DETECTED: 'Thiếu chặng vận chuyển',
                          OUT_OF_ORDER: 'Sai thứ tự thời gian',
                          RECALLED: 'Đang thu hồi'
                        })[res.custodyVerification.integrityStatus] || 'Đang lưu thông'}
                        css={res.custodyVerification.integrityStatus === 'FULL_8_STAGE_VERIFIED' ? 'success' : res.custodyVerification.isMonotonic ? 'primary' : 'danger'}
                      />
                    </div>
                  </div>
                  <div className="muted mono" style={{ fontSize: 11.5, marginBottom: 8 }}>
                    Mã kiểm chứng toàn vẹn: <b>{res.custodyVerification.chainDigestSha256}</b>
                    {res.custodyVerification.missingStages?.length > 0 && ` · Chưa ghi nhận: ${res.custodyVerification.missingStages.join(', ')}`}
                  </div>
                  <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))', gap: 6 }}>
                    {(res.custodyVerification.stages || []).map((st) => (
                      <div key={st.stageIndex} style={{ padding: '6px 8px', borderRadius: 7, background: st.verified ? '#ecfdf5' : '#fff', border: `1px solid ${st.verified ? '#a7f3d0' : '#e2e8f0'}`, fontSize: 11.5 }}>
                        <div style={{ fontWeight: 700, color: st.verified ? '#065f46' : '#64748b' }}>
                          {st.stageIndex + 1}. {st.stageName}
                        </div>
                        <div className="muted mono" style={{ fontSize: 10.5 }}>
                          {st.verified ? `✓ ${st.occurredAt} · #${st.proofHash}` : 'Chưa phát sinh'}
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              <div className="section-t">Hành trình chuỗi cung ứng ({res.journey?.length || 0} chặng)</div>
              <ol className="trace-tl">
                {(res.journey || []).map((e, i) => {
                  const last = i === res.journey.length - 1
                  return (
                    <li key={i} className="trace-tl-item">
                      <span className={`trace-tl-icon ${last ? 'ok' : ''}`}>{last ? '✓' : i + 1}</span>
                      <div className="trace-tl-body">
                        <b>{e.stage}</b> <span className="muted" style={{ fontSize: 12 }}>{fmtDateTime(e.occurredAt)}</span>
                        <div className="muted" style={{ fontSize: 13 }}>
                          {e.actor || '—'} · {e.location || '—'}{e.note ? ` — ${e.note}` : ''}
                        </div>
                      </div>
                    </li>
                  )
                })}
              </ol>
            </div>

            <div className="card">
              <h2>Thông báo khuyến mãi khi quét tem</h2>
              <p className="muted" style={{ marginTop: 0 }}>Các chương trình ưu đãi chính hãng đang áp dụng cho người tiêu dùng.</p>
              {notifs.map((n) => (
                <button key={n.id} type="button" className="promo-card" onClick={() => setPromo(n)}>
                  <span style={{ display: 'flex', justifyContent: 'space-between', gap: 8 }}>
                    <b className="mono">{n.notiFSNo}</b>
                    <span className="pill">{n.effDateStart} → {n.effDateEnd}</span>
                  </span>
                  <span style={{ display: 'block', marginTop: 6, fontWeight: 600 }}>{n.notifyDesc}</span>
                  <span style={{ display: 'block', marginTop: 6, fontSize: 12, color: 'var(--brand)', fontWeight: 700 }}>Xem chi tiết chương trình →</span>
                </button>
              ))}
              {notifs.length === 0 && <p className="muted">Không có chương trình khuyến mãi đang hoạt động.</p>}
            </div>
          </div>
        </>
      )}
      {promo && (
        <Modal
          title={`Chương trình khuyến mãi ${promo.notiFSNo || ''}`}
          onClose={() => setPromo(null)}
          footer={<a className="btn" href={`/khuyen-mai?q=${encodeURIComponent(promo.notiFSNo || '')}`} onClick={() => setPromo(null)}>Tham gia ngay</a>}
        >
          <dl className="dl">
            <dt>Tên chương trình</dt><dd><b>{promo.notifyDesc || '—'}</b></dd>
            <dt>Mã chương trình</dt><dd className="mono">{promo.notiFSNo || '—'}</dd>
            <dt>Thời hạn</dt><dd>{promo.effDateStart} → {promo.effDateEnd}</dd>
            <dt>Giá trị ưu đãi</dt><dd>{promo.remark || promo.notifyDesc || '—'}</dd>
            <dt>Thể lệ</dt><dd>Áp dụng cho sản phẩm chính hãng đã xác thực tem QR{res?.lotNo ? ` (lô ${res.lotNo})` : ''}, mỗi mã tem tham gia một lần trong thời hạn chương trình.</dd>
          </dl>
        </Modal>
      )}
    </>
  )
}

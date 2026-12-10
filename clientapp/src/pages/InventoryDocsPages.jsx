import React, { useEffect, useMemo, useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { api, fmtNum } from '../api'
import { Badge, DetailDrawer, ExportButtons, Field, Flash, Modal, Pagination, PickerInput, PickerModal, usePagination, ROW, openRowDetail } from '../components/Ui'

const statusCss = (s) => (s === 'APPROVE' ? 'success' : s === 'PENDING' ? 'warning' : s === 'CANCEL' ? 'danger' : 'secondary')

export function InvInFGPage() {
  const nav = useNavigate()
  const [searchParams, setSearchParams] = useSearchParams()
  const urlTab = searchParams.get('tab') === 'import' ? 'import' : 'list'
  const [tab, setTab] = useState(urlTab) // 'list' | 'import'
  const [rows, setRows] = useState([])
  const [parts, setParts] = useState([])
  const [invs, setInvs] = useState([])
  const [dealers, setDealers] = useState([])
  const [filters, setFilters] = useState({ status: '', docNo: '', partCode: '', fromDate: '', toDate: '' })
  const [showCreate, setShowCreate] = useState(false)
  const [detailDoc, setDetailDoc] = useState(null)
  const [flash, setFlash] = useState(null)

  // Import state
  const [rawCsv, setRawCsv] = useState('PartCode,Qty,ProductionDate\nSV-VG111,10,2026-04-01\nSV-VG514,5,2026-04-01')
  const [importRows, setImportRows] = useState([])
  const [importInv, setImportInv] = useState('HUNGYEN')

  const load = async (f = filters) => {
    try {
      const [docsRes, pRes, iRes, dRes] = await Promise.all([
        api.listInvInFG(f),
        api.listMstParts({ pageSize: 200 }),
        api.mstInventories(),
        api.listMstDealers({ pageSize: 200 })
      ])
      setRows(docsRes.data || [])
      setParts(pRes.data?.items || [])
      setInvs(iRes.data || [])
      setDealers(dRes.data?.items || [])
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  useEffect(() => { load(filters) }, [])
  useEffect(() => { setTab(urlTab) }, [urlTab])

  const switchTab = (t) => {
    setTab(t)
    setSearchParams(t === 'import' ? { tab: 'import' } : {})
  }

  const filteredOutRows = useMemo(() => {
    const t = q.trim().toLowerCase()
    if (!t) return rows
    return rows.filter((h) => [h.iF_InvOutFGNo, h.invCode, h.dlCode, h.pmType, h.remark].some((v) => String(v || '').toLowerCase().includes(t)))
  }, [rows, q])

  const pg = usePagination(filteredOutRows, 10)

  const openDetail = async (docNo) => {
    try {
      const r = await api.getInvInFG(docNo)
      setDetailDoc(r.data)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const doApprove = async (docNo) => {
    try {
      const r = await api.approveInvInFG(docNo)
      setFlash({ ok: true, text: r.data.msg })
      setDetailDoc(null)
      load(filters)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const doDelete = async (docNo) => {
    try {
      const r = await api.deleteInvInFG(docNo)
      setFlash({ ok: true, text: r.data.msg })
      setDetailDoc(null)
      load(filters)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const previewImport = async () => {
    try {
      const r = await api.previewInvInFGImport(rawCsv)
      setImportRows(r.data?.rows || [])
      setFlash({ ok: true, text: r.data?.msg })
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const commitImport = async () => {
    const valid = importRows.filter((r) => r.isValid)
    if (valid.length === 0) { setFlash({ ok: false, text: 'Không có dòng hợp lệ.' }); return }
    try {
      const r = await api.createInvInFG({
        invCode: importInv,
        formInType: 'MANUAL',
        iF_InvInFGStatus: 'PENDING',
        remark: 'Import từ CSV/Excel SPA',
        details: valid.map((v) => ({ partCode: v.partCode, qty: v.qty, productionDate: v.productionDate }))
      })
      setFlash({ ok: true, text: `Đã tạo phiếu nhập PENDING ${r.data.iF_InvInFGNo} (${valid.length} dòng).` })
      setImportRows([])
      setTab('list')
      load(filters)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const handleExcelFileUpload = async (ev) => {
    const file = ev.target.files?.[0]
    if (!file) return
    try {
      const r = await api.importInvInFGExcelFile(file, importInv, `Import file ${file.name}`, false)
      setFlash({ ok: true, text: r.data.msg })
      switchTab('list')
      load(filters)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      ev.target.value = ''
    }
  }

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Phiếu nhập kho thành phẩm</h1>
        <div className="sp" />
        <ExportButtons
          onError={(text) => setFlash({ ok: false, text })}
          getPayload={() => ({
            title: 'Danh sách Phiếu nhập kho Thành phẩm FG',
            fileName: 'MiniTrace-InvInFG',
            headers: ['Số phiếu', 'Hình thức', 'Kho nhập', 'Đơn vị', 'Nhóm VL', 'Ngày tạo', 'Trạng thái', 'Ghi chú'],
            rows: rows.map((h) => [h.iF_InvInFGNo, h.formInType, h.invCode, h.dlCode, h.pmType, h.createDTimeSv, h.iF_InvInFGStatus, h.remark || ''])
          })}
        />
        <button type="button" className="btn sm" onClick={() => setShowCreate(true)} data-testid="btn-open-create-in">
          + Lập phiếu nhập mới
        </button>
      </div>

      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'list' ? 'active' : ''}`} onClick={() => switchTab('list')}>
          Danh sách phiếu nhập ({rows.length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'import' ? 'active' : ''}`} onClick={() => switchTab('import')}>
          Import CSV / Excel chi tiết
        </button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {tab === 'list' ? (
        <>
          <div className="card">
            <div className="grid-4">
              <Field label="Số phiếu">
                <input value={filters.docNo} onChange={(e) => setFilters({ ...filters, docNo: e.target.value })} placeholder="VD: IN2026..." />
              </Field>
              <Field label="Mã sản phẩm">
                <input value={filters.partCode} onChange={(e) => setFilters({ ...filters, partCode: e.target.value })} placeholder="VD: SV-VG111" />
              </Field>
              <Field label="Trạng thái">
                <select value={filters.status} onChange={(e) => setFilters({ ...filters, status: e.target.value })}>
                  <option value="">Tất cả</option>
                  <option value="PENDING">PENDING (Chờ duyệt)</option>
                  <option value="APPROVE">APPROVE (Đã duyệt)</option>
                  <option value="CANCEL">CANCEL (Hủy)</option>
                </select>
              </Field>
              <div style={{ display: 'flex', gap: 8, alignItems: 'flex-end' }}>
                <button type="button" className="btn sm" onClick={() => load(filters)}>Lọc</button>
                <button type="button" className="btn gray sm" onClick={() => { const e = { status: '', docNo: '', partCode: '', fromDate: '', toDate: '' }; setFilters(e); load(e) }}>Đặt lại</button>
              </div>
            </div>
          </div>

          <div className="card" style={{ padding: 0 }}>
            <div className="table-scroll">
              <table>
                <thead>
                  <tr>
                    <th>Số phiếu</th>
                    <th>Hình thức</th>
                    <th>Kho nhập</th>
                    <th>Đơn vị</th>
                    <th>Nhóm VL</th>
                    <th>Thời gian tạo</th>
                    <th>Trạng thái</th>
                    <th>Ghi chú</th>
                    <th className="right">Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {pg.pagedRows.map((h) => (
                    <tr key={h.id} className="clickable" onClick={() => openDetail(h.iF_InvInFGNo)} onDoubleClick={() => openDetail(h.iF_InvInFGNo)} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                      <td className="mono"><b>{h.iF_InvInFGNo}</b></td>
                      <td>{h.formInType}</td>
                      <td className="mono">{h.invCode}</td>
                      <td className="mono">{h.dlCode}</td>
                      <td>{h.pmType}</td>
                      <td style={{ fontSize: 12.5 }}>{h.createDTimeSv}</td>
                      <td><Badge text={h.iF_InvInFGStatus} css={statusCss(h.iF_InvInFGStatus)} /></td>
                      <td>{h.remark || '—'}</td>
                      <td className="right" onClick={(e) => e.stopPropagation()}>
                        <button type="button" className="btn xs ghost" onClick={() => openDetail(h.iF_InvInFGNo)} style={{ marginRight: 4 }}>Chi tiết</button>
                        {h.iF_InvInFGStatus === 'PENDING' && (
                          <button type="button" className="btn xs success" onClick={() => doApprove(h.iF_InvInFGNo)}>Duyệt</button>
                        )}
                      </td>
                    </tr>
                  ))}
                  {pg.pagedRows.length === 0 && (
                    <tr><td colSpan={9} className="muted center" style={{ padding: 20 }}>Chưa có phiếu nhập kho.</td></tr>
                  )}
                </tbody>
              </table>
            </div>
            <Pagination page={pg.page} pageSize={pg.pageSize} totalCount={pg.totalCount} onPage={pg.setPage} />
          </div>
        </>
      ) : (
        <div className="card">
          <h2>Import chi tiết phiếu nhập kho TP (PartCode, Qty, ProductionDate)</h2>
          <Field label="Chọn trực tiếp tệp .xlsx / .csv / .tsv (tạo phiếu PENDING ngay)" style={{ marginBottom: 10 }}>
            <input type="file" accept=".xlsx,.csv,.tsv,.txt" onChange={handleExcelFileUpload} />
          </Field>
          <Field label="Hoặc dán dữ liệu CSV / TSV">
            <textarea rows={5} className="mono" value={rawCsv} onChange={(e) => setRawCsv(e.target.value)} />
          </Field>
          <div className="row" style={{ marginTop: 10, alignItems: 'flex-end' }}>
            <Field label="Kho nhận nhập">
              <select value={importInv} onChange={(e) => setImportInv(e.target.value)}>
                {invs.map((i) => <option key={i.invCode} value={i.invCode}>{i.invCode} — {i.invName}</option>)}
              </select>
            </Field>
            <div style={{ flex: 'none', display: 'flex', gap: 8 }}>
              <button type="button" className="btn ghost" onClick={previewImport}>1. Kiểm tra dữ liệu CSV</button>
              <button type="button" className="btn success" disabled={importRows.filter((r) => r.isValid).length === 0} onClick={commitImport}>
                2. Tạo phiếu nhập PENDING
              </button>
            </div>
          </div>

          {importRows.length > 0 && (
            <div className="table-scroll" style={{ marginTop: 14 }}>
              <table>
                <thead><tr><th>#</th><th>PartCode</th><th>Tên SP</th><th className="right">SL</th><th>Ngày SX</th><th>Trạng thái</th></tr></thead>
                <tbody>
                  {importRows.map((r) => (
                    <tr key={r.idx} {...ROW}>
                      <td>{r.idx + 1}</td>
                      <td className="mono">{r.partCode}</td>
                      <td>{r.partName || '—'}</td>
                      <td className="right">{fmtNum(r.qty)}</td>
                      <td>{r.productionDate}</td>
                      <td>
                        <Badge text={r.isValid ? 'Hợp lệ' : 'Lỗi'} css={r.isValid ? 'success' : 'danger'} />{' '}
                        {r.errorMessage && <span className="muted">{r.errorMessage}</span>}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      )}

      {showCreate && (
        <InFGCreateModal
          parts={parts}
          invs={invs}
          dealers={dealers}
          onClose={() => setShowCreate(false)}
          onSaved={(msg) => { setShowCreate(false); setFlash({ ok: true, text: msg }); load(filters) }}
        />
      )}

      {detailDoc && (
        <InFGDetailDrawer
          doc={detailDoc}
          parts={parts}
          invs={invs}
          onClose={() => setDetailDoc(null)}
          onApprove={() => doApprove(detailDoc.iF_InvInFGNo)}
          onDelete={() => doDelete(detailDoc.iF_InvInFGNo)}
          onUpdated={async () => { await openDetail(detailDoc.iF_InvInFGNo); load(filters) }}
          onGoOutFG={() => { setDetailDoc(null); nav('/inv-out') }}
          onGoSerial={() => { setDetailDoc(null); nav('/serial-balance') }}
        />
      )}
    </>
  )
}

function InFGCreateModal({ parts: initParts, invs: initInvs, dealers: initDealers, onClose, onSaved }) {
  const today = new Date().toISOString().slice(0, 10)
  const [parts, setParts] = useState(initParts)
  const [invs, setInvs] = useState(initInvs)
  const [dealers, setDealers] = useState(initDealers)
  const [invCode, setInvCode] = useState(initInvs[0]?.invCode || 'HUNGYEN')
  const [dlCode, setDlCode] = useState(initDealers[0]?.dlCode || 'HUNGYEN')
  const [status, setStatus] = useState('PENDING')
  const [remark, setRemark] = useState('')
  const [lines, setLines] = useState([{ partCode: initParts[0]?.partCode || 'SV-VG111', qty: 5, productionDate: today }])
  const [pickerIdx, setPickerIdx] = useState(null) // number | 'inv' | 'dl'
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => { setParts(initParts) }, [initParts])
  useEffect(() => { setInvs(initInvs) }, [initInvs])
  useEffect(() => { setDealers(initDealers) }, [initDealers])
  useEffect(() => {
    if (initParts.length === 0) api.listMstParts({ pageSize: 200 }).then((r) => setParts(r.data?.items || [])).catch(() => {})
    if (initInvs.length === 0) api.mstInventories().then((r) => setInvs(r.data || [])).catch(() => {})
    if (initDealers.length === 0) api.listMstDealers({ pageSize: 200 }).then((r) => setDealers(r.data?.items || [])).catch(() => {})
  }, [])

  const addLine = () => setLines([...lines, { partCode: '', qty: 1, productionDate: today }])
  const updLine = (idx, patch) => setLines(lines.map((r, i) => (i === idx ? { ...r, ...patch } : r)))

  const save = async () => {
    if (lines.length === 0 || lines.some((l) => !l.partCode || Number(l.qty) <= 0)) {
      setErr('Mỗi dòng chi tiết cần Mã sản phẩm và Số lượng > 0.')
      return
    }
    setBusy(true); setErr('')
    try {
      const r = await api.createInvInFG({
        invCode,
        dlCode,
        formInType: 'MANUAL',
        iF_InvInFGStatus: status,
        remark,
        createBySv: 'admin',
        details: lines.map((l) => ({ partCode: l.partCode, qty: Number(l.qty), productionDate: l.productionDate }))
      })
      onSaved(`Đã tạo phiếu nhập ${r.data.iF_InvInFGNo} (${r.data.iF_InvInFGStatus}).`)
    } catch (e) {
      setErr(e.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title="Lập phiếu nhập kho thành phẩm" onClose={onClose} wide>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="grid-3">
        <Field label="Kho nhập (Popup Picker) *">
          <PickerInput value={invCode} onChange={setInvCode} onOpenPicker={() => setPickerIdx('inv')} />
        </Field>
        <Field label="Đơn vị (Popup Picker)">
          <PickerInput value={dlCode} onChange={setDlCode} onOpenPicker={() => setPickerIdx('dl')} />
        </Field>
        <Field label="Trạng thái khởi tạo">
          <select value={status} onChange={(e) => setStatus(e.target.value)}>
            <option value="PENDING">PENDING (Chờ duyệt)</option>
            <option value="APPROVE">APPROVE (Duyệt &amp; Cộng tồn ngay)</option>
          </select>
        </Field>
      </div>
      <Field label="Ghi chú">
        <input value={remark} onChange={(e) => setRemark(e.target.value)} placeholder="Ghi chú phiếu nhập…" />
      </Field>

      <div className="card-header-row" style={{ marginTop: 14 }}>
        <span className="section-t" style={{ margin: 0 }}>Danh sách sản phẩm nhập ({lines.length} dòng)</span>
        <button type="button" className="btn ghost xs" onClick={addLine}>+ Thêm dòng sản phẩm</button>
      </div>
      {lines.map((l, idx) => (
        <div className="row" key={idx} style={{ marginBottom: 8, background: '#f8fafc', padding: 8, borderRadius: 8 }}>
          <Field label="Mã SP (Popup Picker) *" style={{ flex: 2 }}>
            <PickerInput
              value={l.partCode}
              onChange={(v) => updLine(idx, { partCode: v })}
              onOpenPicker={() => setPickerIdx(idx)}
              placeholder="Chọn mã SP…"
              testId={`in-line-part-${idx}`}
            />
          </Field>
          <Field label="Số lượng *">
            <input type="number" min="1" value={l.qty} onChange={(e) => updLine(idx, { qty: e.target.value })} />
          </Field>
          <Field label="Ngày SX">
            <input type="date" value={l.productionDate} onChange={(e) => updLine(idx, { productionDate: e.target.value })} />
          </Field>
          {lines.length > 1 && (
            <div style={{ flex: 'none', alignSelf: 'flex-end' }}>
              <button type="button" className="btn danger xs" onClick={() => setLines(lines.filter((_, i) => i !== idx))}>Xóa</button>
            </div>
          )}
        </div>
      ))}

      <div style={{ marginTop: 14, display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
        <button type="button" className="btn gray" onClick={onClose}>Hủy</button>
        <button type="button" className="btn" disabled={busy} onClick={save} data-testid="btn-save-inv-in">Lưu phiếu nhập</button>
      </div>

      {typeof pickerIdx === 'number' && (
        <PickerModal
          title="Chọn Sản phẩm (Mst_Part)"
          items={parts}
          rowKey={(p) => p.partCode}
          columns={[
            { label: 'Mã SP', key: 'partCode', mono: true },
            { label: 'Tên sản phẩm', key: 'partName' },
            { label: 'Nhóm', key: 'pmType' }
          ]}
          onSelect={(p) => { updLine(pickerIdx, { partCode: p.partCode }); setPickerIdx(null) }}
          onClose={() => setPickerIdx(null)}
        />
      )}
      {pickerIdx === 'inv' && (
        <PickerModal
          title="Chọn Kho hàng (Mst_Inventory)"
          items={invs}
          rowKey={(i) => i.invCode}
          columns={[{ label: 'Mã kho', key: 'invCode', mono: true }, { label: 'Tên kho', key: 'invName' }]}
          onSelect={(i) => { setInvCode(i.invCode); setPickerIdx(null) }}
          onClose={() => setPickerIdx(null)}
        />
      )}
      {pickerIdx === 'dl' && (
        <PickerModal
          title="Chọn Đơn vị (Mst_Dealer)"
          items={dealers}
          rowKey={(d) => d.dlCode}
          columns={[{ label: 'Mã ĐV', key: 'dlCode', mono: true }, { label: 'Tên đơn vị', key: 'dlName' }]}
          onSelect={(d) => { setDlCode(d.dlCode); setPickerIdx(null) }}
          onClose={() => setPickerIdx(null)}
        />
      )}
    </Modal>
  )
}

function InFGDetailDrawer({ doc, invs, onClose, onApprove, onDelete, onUpdated, onGoOutFG, onGoSerial }) {
  const isPending = doc.iF_InvInFGStatus === 'PENDING'
  const [remark, setRemark] = useState(doc.remark || '')
  const [invCode, setInvCode] = useState(doc.invCode || '')
  const [details, setDetails] = useState(doc.details || [])
  const [msg, setMsg] = useState(null)
  const [busy, setBusy] = useState(false)

  const saveEdit = async () => {
    try {
      const r = await api.updateInvInFG(doc.iF_InvInFGNo, {
        remark,
        invCode,
        actor: 'admin',
        details: details.map((d) => ({ partCode: d.partCode, qty: Number(d.qty), productionDate: d.productionDate }))
      })
      setMsg({ ok: true, text: r.data.msg || 'Đã cập nhật.' })
      onUpdated()
    } catch (e) {
      setMsg({ ok: false, text: e.message })
    }
  }

  const syncToTrace = async () => {
    const first = details[0]
    if (!first) return
    setBusy(true)
    try {
      const r = await api.extWhEvent({
        product: first.partName || first.partCode,
        lotNo: doc.iF_InvInFGNo,
        stage: 3,
        location: `Kho ${invCode}`,
        note: `Đồng bộ từ phiếu nhập kho ${doc.iF_InvInFGNo}`
      })
      setMsg({ ok: true, text: `Đã ghi nhận sự kiện Nhập kho lên chuỗi Trace (Mã tra cứu: ${r.data.code}).` })
    } catch (e) {
      setMsg({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  return (
    <DetailDrawer
      title={`Phiếu nhập kho ${doc.iF_InvInFGNo}`}
      subtitle={`Kho: ${doc.invCode} · Hình thức: ${doc.formInType}`}
      badge={<Badge text={doc.iF_InvInFGStatus} css={statusCss(doc.iF_InvInFGStatus)} />}
      onClose={onClose}
      wide
      footer={
        <>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn ghost sm" onClick={onGoSerial}>Xem Tồn kho Serial</button>
            <button type="button" className="btn ghost sm" disabled={busy} onClick={syncToTrace}>Ghi chuỗi Trace</button>
            <button type="button" className="btn sm" onClick={onGoOutFG}>Lập phiếu Xuất kho TP →</button>
          </div>
          {isPending && (
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
              <button type="button" className="btn danger sm" onClick={onDelete}>Xóa phiếu</button>
              <button type="button" className="btn ghost sm" onClick={saveEdit}>Lưu sửa</button>
              <button type="button" className="btn success sm" onClick={onApprove} data-testid="btn-approve-in">Duyệt phiếu</button>
            </div>
          )}
        </>
      }
    >
      <Flash msg={msg} onClose={() => setMsg(null)} />
      <dl className="dl" style={{ marginBottom: 12 }}>
        <dt>Trạng thái</dt><dd><Badge text={doc.iF_InvInFGStatus} css={statusCss(doc.iF_InvInFGStatus)} /></dd>
        <dt>Kho nhập</dt>
        <dd>
          {isPending ? (
            <select value={invCode} onChange={(e) => setInvCode(e.target.value)} style={{ maxWidth: 240 }}>
              {invs.map((i) => <option key={i.invCode} value={i.invCode}>{i.invCode} — {i.invName}</option>)}
            </select>
          ) : doc.invCode}
        </dd>
        <dt>Người tạo / Duyệt</dt><dd>{doc.createBySv || '—'} / {doc.apprBy || '—'}</dd>
        <dt>Ghi chú</dt>
        <dd>{isPending ? <input value={remark} onChange={(e) => setRemark(e.target.value)} /> : (doc.remark || '—')}</dd>
      </dl>

      <div className="section-t">Chi tiết dòng hàng</div>
      <div className="table-scroll">
        <table>
          <thead><tr><th>Mã SP</th><th>Tên SP</th><th className="right">Số lượng</th><th>Ngày SX</th></tr></thead>
          <tbody>
            {details.map((d, idx) => (
              <tr key={idx} {...ROW}>
                <td className="mono">{d.partCode}</td>
                <td>{d.partName}</td>
                <td className="right">
                  {isPending ? (
                    <input
                      type="number"
                      min="1"
                      style={{ width: 90, textAlign: 'right' }}
                      value={d.qty}
                      onChange={(e) => setDetails(details.map((x, i) => (i === idx ? { ...x, qty: e.target.value } : x)))}
                    />
                  ) : fmtNum(d.qty)}
                </td>
                <td>{d.productionDate || '—'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </DetailDrawer>
  )
}

export function InvOutFGPage() {
  const nav = useNavigate()
  const [rows, setRows] = useState([])
  const [q, setQ] = useState('')
  const [statusFilter, setStatusFilter] = useState('')
  const [parts, setParts] = useState([])
  const [agents, setAgents] = useState([])
  const [invs, setInvs] = useState([])
  const [availSerials, setAvailSerials] = useState([])
  const [createMode, setCreateMode] = useState(null) // null | 'noserial' | 'serial'
  const [detailDoc, setDetailDoc] = useState(null)
  const [flash, setFlash] = useState(null)

  const load = async (st = statusFilter) => {
    try {
      const [oRes, pRes, aRes, iRes, sRes] = await Promise.all([
        api.listInvOutFG({ status: st }),
        api.listMstParts({ pageSize: 200 }),
        api.mstAgents(),
        api.mstInventories(),
        api.serialBalances({})
      ])
      setRows(oRes.data || [])
      setParts(pRes.data?.items || [])
      setAgents(aRes.data || [])
      setInvs(iRes.data || [])
      setAvailSerials((sRes.data || []).filter((x) => x.flagSales !== '1'))
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  useEffect(() => { load('') }, [])

  const filteredOutRows = useMemo(() => {
    const t = q.trim().toLowerCase()
    if (!t) return rows
    return rows.filter((h) => [h.iF_InvOutFGNo, h.invCode, h.dlCode, h.pmType, h.remark].some((v) => String(v || '').toLowerCase().includes(t)))
  }, [rows, q])

  const pg = usePagination(filteredOutRows, 10)

  const openDetail = async (docNo) => {
    try {
      const r = await api.getInvOutFG(docNo)
      setDetailDoc(r.data)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const doApprove = async (docNo) => {
    try {
      const r = await api.approveInvOutFG(docNo)
      setFlash({ ok: true, text: r.data.msg })
      setDetailDoc(null)
      load(statusFilter)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const doDelete = async (docNo) => {
    try {
      const r = await api.deleteInvOutFG(docNo)
      setFlash({ ok: true, text: r.data.msg })
      setDetailDoc(null)
      load(statusFilter)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Phiếu xuất kho thành phẩm</h1>
        <div className="sp" />
        <input style={{ maxWidth: 200 }} placeholder="Tìm số phiếu, kho, ghi chú…" value={q} onChange={(e) => setQ(e.target.value)} />
        <select
          style={{ maxWidth: 190 }}
          value={statusFilter}
          onChange={(e) => { setStatusFilter(e.target.value); load(e.target.value) }}
        >
          <option value="">Tất cả trạng thái</option>
          <option value="PENDING">PENDING (Chờ duyệt)</option>
          <option value="APPROVE">APPROVE (Đã duyệt)</option>
        </select>
        <ExportButtons
          onError={(text) => setFlash({ ok: false, text })}
          getPayload={() => ({
            title: 'Danh sách Phiếu xuất kho Thành phẩm FG',
            fileName: 'MiniTrace-InvOutFG',
            headers: ['Số phiếu', 'Hình thức', 'Kho xuất', 'Đơn vị', 'Nhóm VL', 'Ngày tạo', 'Trạng thái', 'Ghi chú'],
            rows: filteredOutRows.map((h) => [h.iF_InvOutFGNo, h.formOutType, h.invCode, h.dlCode, h.pmType, h.createDTimeSv, h.iF_InvOutFGStatus, h.remark || ''])
          })}
        />
        <button type="button" className="btn ghost sm" onClick={() => setCreateMode('noserial')}>+ Xuất Không mã vạch (PENDING)</button>
        <button type="button" className="btn sm" onClick={() => setCreateMode('serial')}>+ Xuất theo Serial → Đại lý</button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="card" style={{ padding: 0 }}>
        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th>Số phiếu</th>
                <th>Hình thức</th>
                <th>Kho xuất</th>
                <th>Đơn vị</th>
                <th>Nhóm VL</th>
                <th>Ngày tạo</th>
                <th>Trạng thái</th>
                <th>Ghi chú</th>
                <th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {pg.pagedRows.map((h) => (
                <tr key={h.id} className="clickable" onClick={() => openDetail(h.iF_InvOutFGNo)} onDoubleClick={() => openDetail(h.iF_InvOutFGNo)} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                  <td className="mono"><b>{h.iF_InvOutFGNo}</b></td>
                  <td>{h.formOutType}</td>
                  <td className="mono">{h.invCode}</td>
                  <td className="mono">{h.dlCode}</td>
                  <td>{h.pmType}</td>
                  <td style={{ fontSize: 12.5 }}>{h.createDTimeSv}</td>
                  <td><Badge text={h.iF_InvOutFGStatus} css={statusCss(h.iF_InvOutFGStatus)} /></td>
                  <td>{h.remark || '—'}</td>
                  <td className="right" onClick={(e) => e.stopPropagation()}>
                    <button type="button" className="btn xs ghost" onClick={() => openDetail(h.iF_InvOutFGNo)} style={{ marginRight: 4 }}>Chi tiết</button>
                    {h.iF_InvOutFGStatus === 'PENDING' && (
                      <button type="button" className="btn xs success" onClick={() => doApprove(h.iF_InvOutFGNo)}>Duyệt</button>
                    )}
                  </td>
                </tr>
              ))}
              {pg.pagedRows.length === 0 && (
                <tr><td colSpan={9} className="muted center" style={{ padding: 20 }}>Chưa có phiếu xuất kho.</td></tr>
              )}
            </tbody>
          </table>
        </div>
        <Pagination page={pg.page} pageSize={pg.pageSize} totalCount={pg.totalCount} onPage={pg.setPage} />
      </div>

      {createMode === 'noserial' && (
        <OutFGNoSerialModal
          parts={parts}
          invs={invs}
          onClose={() => setCreateMode(null)}
          onSaved={(msg) => { setCreateMode(null); setFlash({ ok: true, text: msg }); load(statusFilter) }}
        />
      )}

      {createMode === 'serial' && (
        <OutFGSerialModal
          parts={parts}
          agents={agents}
          invs={invs}
          availSerials={availSerials}
          onClose={() => setCreateMode(null)}
          onSaved={(msg) => { setCreateMode(null); setFlash({ ok: true, text: msg }); load(statusFilter) }}
        />
      )}

      {detailDoc && (
        <OutFGDetailDrawer
          doc={detailDoc}
          invs={invs}
          onClose={() => setDetailDoc(null)}
          onApprove={() => doApprove(detailDoc.iF_InvOutFGNo)}
          onDelete={() => doDelete(detailDoc.iF_InvOutFGNo)}
          onUpdated={async () => { await openDetail(detailDoc.iF_InvOutFGNo); load(statusFilter) }}
          onGoSerial={() => { setDetailDoc(null); nav('/serial-balance') }}
          onGoReports={() => { setDetailDoc(null); nav('/reports') }}
        />
      )}
    </>
  )
}

function OutFGNoSerialModal({ parts, invs, onClose, onSaved }) {
  const [invCode, setInvCode] = useState(invs[0]?.invCode || 'HUNGYEN')
  const [remark, setRemark] = useState('')
  const [lines, setLines] = useState([{ partCode: parts[0]?.partCode || 'SU-C108', qty: 2 }])
  const [pickerIdx, setPickerIdx] = useState(null)
  const [err, setErr] = useState('')

  const save = async () => {
    try {
      const r = await api.createInvOutFGNoSerial({
        invCode,
        formOutType: 'KHONGMAVACH',
        remark,
        actor: 'admin',
        details: lines.map((l) => ({ partCode: l.partCode, qty: Number(l.qty) }))
      })
      onSaved(`Đã tạo phiếu xuất Không mã vạch ${r.data.iF_InvOutFGNo} (PENDING).`)
    } catch (e) {
      setErr(e.message)
    }
  }

  return (
    <Modal title="Lập phiếu xuất kho Không mã vạch (PENDING)" onClose={onClose} wide>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="grid-2">
        <Field label="Kho xuất">
          <select value={invCode} onChange={(e) => setInvCode(e.target.value)}>
            {invs.map((i) => <option key={i.invCode} value={i.invCode}>{i.invCode} — {i.invName}</option>)}
          </select>
        </Field>
        <Field label="Ghi chú"><input value={remark} onChange={(e) => setRemark(e.target.value)} /></Field>
      </div>
      <div className="card-header-row" style={{ marginTop: 12 }}>
        <span className="section-t" style={{ margin: 0 }}>Dòng sản phẩm xuất</span>
        <button type="button" className="btn ghost xs" onClick={() => setLines([...lines, { partCode: '', qty: 1 }])}>+ Thêm dòng</button>
      </div>
      {lines.map((l, idx) => (
        <div className="row" key={idx} style={{ marginBottom: 8 }}>
          <Field label="Mã SP (Popup Picker)" style={{ flex: 2 }}>
            <PickerInput value={l.partCode} onChange={(v) => setLines(lines.map((r, i) => (i === idx ? { ...r, partCode: v } : r)))} onOpenPicker={() => setPickerIdx(idx)} />
          </Field>
          <Field label="Số lượng"><input type="number" min="1" value={l.qty} onChange={(e) => setLines(lines.map((r, i) => (i === idx ? { ...r, qty: e.target.value } : r)))} /></Field>
          {lines.length > 1 && <div style={{ flex: 'none', alignSelf: 'flex-end' }}><button type="button" className="btn danger xs" onClick={() => setLines(lines.filter((_, i) => i !== idx))}>Xóa</button></div>}
        </div>
      ))}
      <div style={{ marginTop: 14, textAlign: 'right' }}>
        <button type="button" className="btn" onClick={save}>Lưu phiếu xuất PENDING</button>
      </div>
      {pickerIdx !== null && (
        <PickerModal
          title="Chọn Sản phẩm"
          items={parts}
          rowKey={(p) => p.partCode}
          columns={[{ label: 'Mã SP', key: 'partCode', mono: true }, { label: 'Tên SP', key: 'partName' }]}
          onSelect={(p) => { setLines(lines.map((r, i) => (i === pickerIdx ? { ...r, partCode: p.partCode } : r))); setPickerIdx(null) }}
          onClose={() => setPickerIdx(null)}
        />
      )}
    </Modal>
  )
}

function OutFGSerialModal({ parts, agents, invs, availSerials, onClose, onSaved }) {
  const [partCode, setPartCode] = useState(parts[0]?.partCode || 'SV-VG111')
  const [agentCode, setAgentCode] = useState(agents[0]?.agentCode || 'DL-HN01')
  const [invCode, setInvCode] = useState(invs[0]?.invCode || 'HUNGYEN')
  const [serialText, setSerialText] = useState('')
  const [remark, setRemark] = useState('')
  const [picker, setPicker] = useState(null) // 'part' | 'agent' | 'serials'
  const [err, setErr] = useState('')

  const save = async () => {
    const serialNos = serialText.split(/\r?\n/).map((s) => s.trim()).filter(Boolean)
    try {
      const r = await api.createInvOutFGSerial({ partCode, agentCode, invCode, remark, serialNos, createBySv: 'admin' })
      onSaved(`Đã xuất kho ${r.data.iF_InvOutFGNo} (${r.data.serialCount} serial → ${agentCode}).`)
    } catch (e) {
      setErr(e.message)
    }
  }

  return (
    <Modal title="Xuất kho theo Serial cho Đại lý (APPROVE)" onClose={onClose} wide>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="grid-3">
        <Field label="Mã SP (Popup Picker) *">
          <PickerInput value={partCode} onChange={setPartCode} onOpenPicker={() => setPicker('part')} />
        </Field>
        <Field label="Đại lý nhận (Popup Picker) *">
          <PickerInput value={agentCode} onChange={setAgentCode} onOpenPicker={() => setPicker('agent')} />
        </Field>
        <Field label="Kho xuất">
          <select value={invCode} onChange={(e) => setInvCode(e.target.value)}>
            {invs.map((i) => <option key={i.invCode} value={i.invCode}>{i.invCode}</option>)}
          </select>
        </Field>
      </div>
      <Field label="Ghi chú"><input value={remark} onChange={(e) => setRemark(e.target.value)} /></Field>
      <div className="card-header-row" style={{ marginTop: 10 }}>
        <label style={{ margin: 0 }}>Danh sách Serial xuất (mỗi dòng 1 serial)</label>
        <button type="button" className="btn ghost xs" onClick={() => setPicker('serials')}>Chọn Serial từ tồn kho…</button>
      </div>
      <textarea rows={4} className="mono" value={serialText} onChange={(e) => setSerialText(e.target.value)} placeholder="Chọn từ Popup Serial tồn kho hoặc dán mã..." />
      <div style={{ marginTop: 14, textAlign: 'right' }}>
        <button type="button" className="btn" onClick={save}>Lưu &amp; Xuất kho Serial</button>
      </div>

      {picker === 'part' && (
        <PickerModal
          title="Chọn Sản phẩm"
          items={parts}
          rowKey={(p) => p.partCode}
          columns={[{ label: 'Mã SP', key: 'partCode', mono: true }, { label: 'Tên SP', key: 'partName' }]}
          onSelect={(p) => { setPartCode(p.partCode); setPicker(null) }}
          onClose={() => setPicker(null)}
        />
      )}
      {picker === 'agent' && (
        <PickerModal
          title="Chọn Đại lý"
          items={agents}
          rowKey={(a) => a.agentCode}
          columns={[{ label: 'Mã ĐL', key: 'agentCode', mono: true }, { label: 'Tên ĐL', key: 'agentName' }]}
          onSelect={(a) => { setAgentCode(a.agentCode); setPicker(null) }}
          onClose={() => setPicker(null)}
        />
      )}
      {picker === 'serials' && (
        <PickerModal
          title="Chọn Serial tồn kho chưa bán"
          items={availSerials}
          multi
          rowKey={(s) => s.serialNo_Actual}
          columns={[
            { label: 'Serial', key: 'serialNo_Actual', mono: true },
            { label: 'Mã SP', key: 'partCode', mono: true },
            { label: 'Kho', key: 'invCode', mono: true },
            { label: 'Thùng', key: 'canNo', mono: true }
          ]}
          onSelect={(picked) => {
            setSerialText(picked.map((x) => x.serialNo_Actual).join('\n'))
            if (picked[0]?.partCode) setPartCode(picked[0].partCode)
            setPicker(null)
          }}
          onClose={() => setPicker(null)}
        />
      )}
    </Modal>
  )
}

function OutFGDetailDrawer({ doc, invs, onClose, onApprove, onDelete, onUpdated, onGoSerial, onGoReports }) {
  const isPending = doc.iF_InvOutFGStatus === 'PENDING'
  const [remark, setRemark] = useState(doc.remark || '')
  const [invCode, setInvCode] = useState(doc.invCode || '')
  const [details, setDetails] = useState(doc.details || [])
  const [msg, setMsg] = useState(null)

  const saveEdit = async () => {
    try {
      const r = await api.updateInvOutFG(doc.iF_InvOutFGNo, {
        remark,
        invCode,
        actor: 'admin',
        details: details.map((d) => ({ partCode: d.partCode, qty: Number(d.qty) }))
      })
      setMsg({ ok: true, text: r.data.msg || 'Đã cập nhật.' })
      onUpdated()
    } catch (e) {
      setMsg({ ok: false, text: e.message })
    }
  }

  return (
    <DetailDrawer
      title={`Phiếu xuất kho ${doc.iF_InvOutFGNo}`}
      subtitle={`Kho: ${doc.invCode} · Hình thức: ${doc.formOutType}`}
      badge={<Badge text={doc.iF_InvOutFGStatus} css={statusCss(doc.iF_InvOutFGStatus)} />}
      onClose={onClose}
      wide
      footer={
        <>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn ghost sm" onClick={onGoSerial}>Xem Tồn kho Serial</button>
            <button type="button" className="btn ghost sm" onClick={onGoReports}>Xem Báo cáo XNT →</button>
          </div>
          {isPending && (
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
              <button type="button" className="btn danger sm" onClick={onDelete}>Xóa phiếu</button>
              <button type="button" className="btn ghost sm" onClick={saveEdit}>Lưu sửa</button>
              <button type="button" className="btn success sm" onClick={onApprove} data-testid="btn-approve-out">Duyệt &amp; Trừ tồn kho</button>
            </div>
          )}
        </>
      }
    >
      <Flash msg={msg} onClose={() => setMsg(null)} />
      <dl className="dl" style={{ marginBottom: 12 }}>
        <dt>Trạng thái</dt><dd><Badge text={doc.iF_InvOutFGStatus} css={statusCss(doc.iF_InvOutFGStatus)} /></dd>
        <dt>Hình thức</dt><dd>{doc.formOutType}</dd>
        <dt>Kho xuất</dt>
        <dd>
          {isPending ? (
            <select value={invCode} onChange={(e) => setInvCode(e.target.value)} style={{ maxWidth: 240 }}>
              {invs.map((i) => <option key={i.invCode} value={i.invCode}>{i.invCode} — {i.invName}</option>)}
            </select>
          ) : doc.invCode}
        </dd>
        <dt>Ghi chú</dt>
        <dd>{isPending ? <input value={remark} onChange={(e) => setRemark(e.target.value)} /> : (doc.remark || '—')}</dd>
      </dl>

      <div className="table-scroll">
        <table>
          <thead><tr><th>Mã SP</th><th>Tên SP</th><th className="right">Số lượng</th><th>Trạng thái</th></tr></thead>
          <tbody>
            {details.map((d, idx) => (
              <tr key={idx} {...ROW}>
                <td className="mono">{d.partCode}</td>
                <td>{d.partName}</td>
                <td className="right">
                  {isPending ? (
                    <input
                      type="number"
                      min="1"
                      style={{ width: 90, textAlign: 'right' }}
                      value={d.qty}
                      onChange={(e) => setDetails(details.map((x, i) => (i === idx ? { ...x, qty: e.target.value } : x)))}
                    />
                  ) : fmtNum(d.qty)}
                </td>
                <td>{d.statusDtl || '—'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </DetailDrawer>
  )
}

import React, { useEffect, useMemo, useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { api, fmtNum } from '../api'
import { Badge, ExportButtons, Field, Flash, Pagination, usePagination, ROW } from '../components/Ui'

const statusCss = (s) => (s === 'APPROVE' ? 'success' : s === 'PENDING' ? 'warning' : s === 'CANCEL' ? 'danger' : 'secondary')

export function InvInFGPage() {
  const nav = useNavigate()
  const [searchParams, setSearchParams] = useSearchParams()
  const urlTab = searchParams.get('tab') === 'import' ? 'import' : 'list'
  const [tab, setTab] = useState(urlTab) // 'list' | 'import'
  const [rows, setRows] = useState([])
  const [invs, setInvs] = useState([])
  const [filters, setFilters] = useState({ status: '', docNo: '', partCode: '', fromDate: '', toDate: '' })
  const [flash, setFlash] = useState(null)

  // Import state
  const [rawCsv, setRawCsv] = useState('PartCode,Qty,ProductionDate\nSV-VG111,10,2026-04-01\nSV-VG514,5,2026-04-01')
  const [importRows, setImportRows] = useState([])
  const [importInv, setImportInv] = useState('HUNGYEN')

  const load = async (f = filters) => {
    try {
      const [docsRes, iRes] = await Promise.all([
        api.listInvInFG(f),
        api.mstInventories()
      ])
      setRows(docsRes.data || [])
      setInvs(iRes.data || [])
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

  const pg = usePagination(rows, 15)

  const doApprove = async (docNo) => {
    try {
      const r = await api.approveInvInFG(docNo)
      setFlash({ ok: true, text: r.data.msg })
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
        <button type="button" className="btn sm" onClick={() => nav('/inv-in-fg/new')} data-testid="btn-open-create-in">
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

          <div className="card" style={{ padding: 0 }} data-no-row-detail="true">
            <div className="table-scroll">
              <table data-no-row-detail="true">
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
                    <tr
                      key={h.id}
                      className="clickable"
                      onClick={() => nav(`/inv-in-fg/${encodeURIComponent(h.iF_InvInFGNo)}`)}
                      onDoubleClick={() => nav(`/inv-in-fg/${encodeURIComponent(h.iF_InvInFGNo)}`)}
                      title="Nhấp để mở chi tiết phiếu nhập kho toàn trang"
                      style={{ cursor: 'pointer' }}
                    >
                      <td className="mono"><b>{h.iF_InvInFGNo}</b></td>
                      <td>{h.formInType}</td>
                      <td className="mono">{h.invCode}</td>
                      <td className="mono">{h.dlCode}</td>
                      <td>{h.pmType}</td>
                      <td style={{ fontSize: 12.5 }}>{h.createDTimeSv}</td>
                      <td><Badge text={h.iF_InvInFGStatus} css={statusCss(h.iF_InvInFGStatus)} /></td>
                      <td>{h.remark || '—'}</td>
                      <td className="right" onClick={(e) => e.stopPropagation()}>
                        <button type="button" className="btn xs ghost" onClick={() => nav(`/inv-in-fg/${encodeURIComponent(h.iF_InvInFGNo)}`)} style={{ marginRight: 4 }}>Chi tiết</button>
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
            <Pagination page={pg.page} pageSize={pg.pageSize} totalCount={pg.totalCount} onPage={pg.setPage} onPageSize={pg.setPageSize} />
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
                {invs.length > 0
                  ? invs.map((i) => <option key={i.invCode} value={i.invCode}>{i.invCode} — {i.invName}</option>)
                  : <option value={importInv || 'HUNGYEN'}>{importInv || 'HUNGYEN'}</option>}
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
    </>
  )
}

export function InvOutFGPage() {
  const nav = useNavigate()
  const [rows, setRows] = useState([])
  const [q, setQ] = useState('')
  const [statusFilter, setStatusFilter] = useState('')
  const [flash, setFlash] = useState(null)

  const load = async (st = statusFilter) => {
    try {
      const oRes = await api.listInvOutFG({ status: st })
      setRows(oRes.data || [])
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

  const pg = usePagination(filteredOutRows, 15)

  const doApprove = async (docNo) => {
    try {
      const r = await api.approveInvOutFG(docNo)
      setFlash({ ok: true, text: r.data.msg })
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
        <button type="button" className="btn ghost sm" onClick={() => nav('/inv-out-fg/new?type=noserial')}>+ Xuất Không mã vạch (PENDING)</button>
        <button type="button" className="btn sm" onClick={() => nav('/inv-out-fg/new')}>+ Xuất theo Serial → Đại lý</button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="card" style={{ padding: 0 }} data-no-row-detail="true">
        <div className="table-scroll">
          <table data-no-row-detail="true">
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
                <tr
                  key={h.id}
                  className="clickable"
                  onClick={() => nav(`/inv-out-fg/${encodeURIComponent(h.iF_InvOutFGNo)}`)}
                  onDoubleClick={() => nav(`/inv-out-fg/${encodeURIComponent(h.iF_InvOutFGNo)}`)}
                  title="Nhấp để mở chi tiết phiếu xuất kho toàn trang"
                  style={{ cursor: 'pointer' }}
                >
                  <td className="mono"><b>{h.iF_InvOutFGNo}</b></td>
                  <td>{h.formOutType}</td>
                  <td className="mono">{h.invCode}</td>
                  <td className="mono">{h.dlCode}</td>
                  <td>{h.pmType}</td>
                  <td style={{ fontSize: 12.5 }}>{h.createDTimeSv}</td>
                  <td><Badge text={h.iF_InvOutFGStatus} css={statusCss(h.iF_InvOutFGStatus)} /></td>
                  <td>{h.remark || '—'}</td>
                  <td className="right" onClick={(e) => e.stopPropagation()}>
                    <button type="button" className="btn xs ghost" onClick={() => nav(`/inv-out-fg/${encodeURIComponent(h.iF_InvOutFGNo)}`)} style={{ marginRight: 4 }}>Chi tiết</button>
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
        <Pagination page={pg.page} pageSize={pg.pageSize} totalCount={pg.totalCount} onPage={pg.setPage} onPageSize={pg.setPageSize} />
      </div>
    </>
  )
}

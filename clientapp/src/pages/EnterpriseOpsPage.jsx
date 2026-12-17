import React, { useCallback, useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, fmtDateTime, fmtNum } from '../api'
import { Badge, Field, Flash, Modal, Pagination } from '../components/Ui'
import { Icon } from '../components/EnterprisePrimitives'
import { useVinaPageExport } from '../vinacore-ui/index.js'

export default function EnterpriseOpsPage({ initialTab = 'verified' }) {
  const navigate = useNavigate()
  const [tab, setTab] = useState(initialTab)
  const [flash, setFlash] = useState(null)
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)

  // VerifiedID
  const [vidData, setVidData] = useState({ items: [], totalCount: 0, summary: null })
  const [scanForm, setScanForm] = useState({ idNo: '', pin: '', latitude: '21.0285', longitude: '105.8542' })
  const [scanResult, setScanResult] = useState(null)
  const [vidModal, setVidModal] = useState(null)

  // MapIDInBox
  const [boxData, setBoxData] = useState({ items: [], totalCount: 0, summary: null })
  const [boxHistory, setBoxHistory] = useState([])
  const [boxAddForm, setBoxAddForm] = useState({ boxNo: '', idNosText: '', invCode: 'HUNGYEN', productCode: 'SV-VG111' })
  const [boxMergeForm, setBoxMergeForm] = useState({ sourceBoxNo: '', targetBoxNo: '' })

  // ELTS & QueSync
  const [eltsStatus, setEltsStatus] = useState(null)
  const [eltsLogs, setEltsLogs] = useState({ items: [], totalCount: 0 })
  const [queList, setQueList] = useState({ items: [], totalCount: 0, summary: null })
  const [queForm, setQueForm] = useState({ queueType: 'EVENT', refKey: '', payloadJson: '' })

  // MstNNT
  const [nntData, setNntData] = useState({ items: [], totalCount: 0 })
  const [nntModal, setNntModal] = useState(null)

  // OSInos
  const [packages, setPackages] = useState([])
  const [licenses, setLicenses] = useState([])
  const [orders, setOrders] = useState([])
  const [orderForm, setOrderForm] = useState({ packageCode: 'INBRAND.PRO', mst: '0100109206', qty: 1, remark: '' })

  // ReportServer
  const [rsTab, setRsTab] = useState('invoices')
  const [rsRows, setRsRows] = useState([])
  const [rsBal, setRsBal] = useState({ rows: [], totalBalanceQty: 0, totalSerialCount: 0 })
  const [rsSummary, setRsSummary] = useState(null)

  useEffect(() => { setTab(initialTab); setPage(1); setQ('') }, [initialTab])

  const loadTab = useCallback(async () => {
    try {
      if (tab === 'verified') {
        const { data } = await api.verifiedIds({ q, page, pageSize })
        setVidData(data)
      } else if (tab === 'mapbox') {
        const [{ data: b }, { data: h }] = await Promise.all([
          api.mapIdInBoxList({ boxNo: q, page, pageSize }),
          api.mapBoxHistory({ page: 1, pageSize: 15 })
        ])
        setBoxData(b)
        setBoxHistory(h.items || [])
      } else if (tab === 'sync') {
        const [{ data: st }, { data: el }, { data: ql }] = await Promise.all([
          api.eltsStatus(),
          api.eltsLogs({ page: 1, pageSize: 15 }),
          api.queSyncList({ page, pageSize })
        ])
        setEltsStatus(st)
        setEltsLogs(el)
        setQueList(ql)
      } else if (tab === 'nnt') {
        const { data } = await api.mstNntList({ q, page, pageSize })
        setNntData(data)
      } else if (tab === 'osinos') {
        const [{ data: p }, { data: l }, { data: o }] = await Promise.all([
          api.osInosPackages(),
          api.osInosLicenses(),
          api.osInosOrders()
        ])
        setPackages(p || [])
        setLicenses(l || [])
        setOrders(o || [])
      } else if (tab === 'reportserver') {
        const [{ data: inv }, { data: bal }, { data: sum }] = await Promise.all([
          api.reportServerInvoices({ page, pageSize }),
          api.reportServerBalanceSerial({}),
          api.reportServerSummary()
        ])
        setRsRows(inv.items || [])
        setRsBal(bal || { rows: [] })
        setRsSummary(sum || null)
      }
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }, [tab, q, page, pageSize])

  useEffect(() => { loadTab() }, [loadTab])

  const handleScanCheck = async (e) => {
    e.preventDefault()
    try {
      const { data } = await api.scanCheckVerifiedId(scanForm)
      setScanResult(data)
      await loadTab()
    } catch (err) { setFlash({ ok: false, text: err.message }) }
  }

  const exportRef = useRef(null)
  exportRef.current = () => {
    if (tab === 'verified') {
      return {
        title: 'Danh sách Tem VerifiedID & Trạng thái Xác thực',
        subtitle: `Tổng số bản ghi: ${vidData.totalCount}`,
        fileName: 'MiniTrace-VerifiedID',
        headers: ['IDNo', 'PIN', 'Mã SP', 'Số lô', 'Kho', 'Mã hộp', 'Mã thùng', 'Lượt quét', 'Thu hồi', 'Khóa'],
        rows: (vidData.items || []).map(v => [v.idNo, v.pin, v.productCode, v.productionLotNo || '', v.invCode, v.boxNo || '', v.canNo || '', v.scanCount ?? 0, v.flagRecall === '1' ? 'Thu hồi' : 'Không', v.flagBlock === '1' ? 'Khóa' : 'Không'])
      }
    }
    if (tab === 'mapbox') {
      return {
        title: 'Danh sách Đóng gói Tem ID vào Hộp',
        subtitle: `Tổng số bản ghi: ${boxData.totalCount}`,
        fileName: 'MiniTrace-MapIDInBox',
        headers: ['BoxNo', 'IDNo', 'Kho', 'Mã SP', 'Hộp tham chiếu', 'Ngày ghép'],
        rows: (boxData.items || []).map(m => [m.boxNo, m.idNo, m.invCode, m.productCode, m.refBoxNo || '', fmtDateTime(m.dTimeCreate)])
      }
    }
    if (tab === 'sync') {
      return {
        title: 'Hàng đợi Đồng bộ QueSync & Chỉ mục ELTS',
        subtitle: `Hàng đợi: ${queList.totalCount} · Lịch sử ELTS: ${eltsLogs.totalCount}`,
        fileName: 'MiniTrace-QueSync-ELTS',
        headers: ['QueueNo', 'Loại', 'RefKey', 'Trạng thái', 'Retry', 'Thời gian tạo'],
        rows: (queList.items || []).map(it => [it.queueNo, it.queueType, it.refKey, it.status, it.retryCount ?? 0, fmtDateTime(it.createdAtUtc)])
      }
    }
    if (tab === 'nnt') {
      return {
        title: 'Danh mục Người nộp thuế',
        subtitle: `Tổng số doanh nghiệp: ${nntData.totalCount}`,
        fileName: 'MiniTrace-MstNNT',
        headers: ['MST', 'Tên Doanh nghiệp / NNT', 'GLN', 'Đại diện PL', 'Trạng thái ĐK'],
        rows: (nntData.items || []).map(n => [n.mst, n.nntFullName, n.gln || '', n.presentBy || '', n.registerStatus])
      }
    }
    if (tab === 'osinos') {
      return {
        title: 'Danh sách Đơn hàng & Bản quyền OSInos',
        subtitle: `${licenses.length} license · ${orders.length} đơn gia hạn`,
        fileName: 'MiniTrace-OSInos',
        headers: ['Mã đơn', 'Gói cước', 'MST', 'Tổng tiền (VNĐ)', 'Trạng thái'],
        rows: (orders || []).map(o => [o.orderNo, o.packageCode, o.mst || '', o.totalAmount ?? 0, o.status])
      }
    }
    if (rsTab === 'balance') {
      return {
        title: 'ReportServer — Tổng hợp Tồn Kho & Serial',
        subtitle: `${(rsBal.rows || []).length} dòng tồn kho`,
        fileName: 'MiniTrace-ReportServer-TonKho',
        headers: ['Kho', 'Mã SP', 'Tổng OK', 'Khả dụng OK', 'Tổng NG'],
        rows: (rsBal.rows || []).map(b => [b.invCode, b.partCode, b.qtyTotalOK, b.qtyAvailOK, b.qtyTotalNG])
      }
    }
    return {
      title: 'ReportServer — Báo cáo Chứng từ & Hóa đơn',
      subtitle: `${rsRows.length} chứng từ`,
      fileName: 'MiniTrace-ReportServer-ChungTu',
      headers: ['Số chứng từ', 'Loại', 'Đối tượng', 'Kho / Gói', 'Trạng thái', 'Ngày phát sinh', 'Ghi chú'],
      rows: (rsRows || []).map(r => [r.invoiceNo, r.sourceType, r.refCode, r.invCode, r.status, r.issuedAt, r.remark || ''])
    }
  }

  useVinaPageExport({
    onExcel: () => api.exportTableExcel(exportRef.current()).catch(e => setFlash({ ok: false, text: e.message })),
    onPdf: () => api.exportTablePdf(exportRef.current()).catch(e => setFlash({ ok: false, text: e.message }))
  }, [])

  return (
    <div data-no-row-detail="true">
      <div className="card-header-row" style={{ borderBottom: 'none', paddingBottom: 0 }}>
        <div>
          <h1>Đồng bộ ELTS &amp; Đóng thùng · Trung tâm InBrand</h1>
          <div className="muted">Xác thực tem · Đóng thùng & ghép mã · Đồng bộ chỉ mục tìm kiếm · Người nộp thuế · Tổng hợp báo cáo</div>
        </div>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'verified' ? 'active' : ''}`} onClick={() => { setTab('verified'); setPage(1) }}>Tem VerifiedID</button>
        <button type="button" className={`tab-btn ${tab === 'mapbox' ? 'active' : ''}`} onClick={() => { setTab('mapbox'); setPage(1) }}>Đóng thùng</button>
        <button type="button" className={`tab-btn ${tab === 'sync' ? 'active' : ''}`} onClick={() => { setTab('sync'); setPage(1) }}>Đồng bộ ELTS &amp; QueSync</button>
        <button type="button" className={`tab-btn ${tab === 'nnt' ? 'active' : ''}`} onClick={() => { setTab('nnt'); setPage(1) }}>Người nộp thuế</button>
        <button type="button" className={`tab-btn ${tab === 'osinos' ? 'active' : ''}`} onClick={() => { setTab('osinos'); setPage(1) }}>Bản quyền OSInos</button>
        <button type="button" className={`tab-btn ${tab === 'reportserver' ? 'active' : ''}`} onClick={() => { setTab('reportserver'); setPage(1) }}>ReportServer Summary</button>
      </div>

      {tab === 'verified' && (
        <div>
          {vidData.summary && (
            <div className="kpi-grid">
              <div className="kpi"><div className="kpi-label">Tổng Tem VerifiedID</div><div className="kpi-val">{fmtNum(vidData.summary.total)}</div></div>
              <div className="kpi"><div className="kpi-label">Đã đóng Hộp</div><div className="kpi-val">{fmtNum(vidData.summary.boxed)}</div></div>
              <div className="kpi"><div className="kpi-label">Đã bán / Kích hoạt</div><div className="kpi-val">{fmtNum(vidData.summary.sold)}</div></div>
              <div className="kpi"><div className="kpi-label">Thu hồi / Khóa</div><div className="kpi-val" style={{ color: 'var(--warn)' }}>{fmtNum((vidData.summary.recalled || 0) + (vidData.summary.blocked || 0))}</div></div>
            </div>
          )}

          <div className="card">
            <div className="card-header">
              <h3 className="card-title">Quét Kiểm tra Trạng thái Tem VerifiedID + GPS</h3>
              <button type="button" className="btn sm" onClick={() => setVidModal({ idNo: '', pin: '', productCode: 'SV-VG111', productionLotNo: 'LOT-2026-06', invCode: 'HUNGYEN' })}>+ Cấp phát Tem VerifiedID</button>
            </div>
            <form onSubmit={handleScanCheck} className="filter-bar" style={{ marginBottom: 0 }}>
              <div className="f-item"><label>Mã định danh tem *</label><input required value={scanForm.idNo} onChange={e => setScanForm({ ...scanForm, idNo: e.target.value })} placeholder="VD: VGC20260001" /></div>
              <div className="f-item"><label>Mã PIN (tùy chọn)</label><input value={scanForm.pin} onChange={e => setScanForm({ ...scanForm, pin: e.target.value })} placeholder="PIN100000" /></div>
              <div className="f-item" style={{ maxWidth: 130 }}><label>Vĩ độ</label><input value={scanForm.latitude} onChange={e => setScanForm({ ...scanForm, latitude: e.target.value })} /></div>
              <div className="f-item" style={{ maxWidth: 130 }}><label>Kinh độ</label><input value={scanForm.longitude} onChange={e => setScanForm({ ...scanForm, longitude: e.target.value })} /></div>
              <button type="submit" className="btn sm">Kiểm tra Scan</button>
            </form>
            {scanResult && (
              <div className={`flash ${scanResult.valid ? 'ok' : 'err'}`} style={{ marginTop: 12, marginBottom: 0 }}>
                <span><b>[{scanResult.verdict}]</b> {scanResult.message}</span>
              </div>
            )}
          </div>

          <div className="filter-bar">
            <div className="f-item"><label>Tìm tem VerifiedID</label><input value={q} onChange={e => { setQ(e.target.value); setPage(1) }} placeholder="IDNo, PIN, Mã SP, Số lô, Mã hộp..." /></div>
          </div>
          <div className="card" style={{ padding: 0 }}>
            <div className="table-wrap">
              <table data-no-row-detail="true">
                <thead><tr><th>IDNo</th><th>PIN</th><th>Sản phẩm</th><th>Số lô</th><th>Kho / Hộp / Thùng</th><th className="right">Lần quét</th><th>Trạng thái</th><th className="right">Thao tác</th></tr></thead>
                <tbody>
                  {vidData.items.map(v => {
                    const detailPath = `/enterprise-ops/verified/${encodeURIComponent(v.idNo)}`
                    return (
                      <tr
                        key={v.id}
                        className="clickable"
                        onClick={() => navigate(detailPath)}
                        onDoubleClick={() => navigate(detailPath)}
                        title="Nhấp để mở chi tiết Tem VerifiedID toàn trang"
                      >
                        <td className="mono"><b>{v.idNo}</b></td>
                        <td className="mono">{v.pin}</td>
                        <td><div className="mono">{v.productCode}</div><div className="muted">{v.productName}</div></td>
                        <td className="mono">{v.productionLotNo || '—'}</td>
                        <td className="mono">{v.invCode} / {v.boxNo || '—'} / {v.canNo || '—'}</td>
                        <td className="right tnum">{v.scanCount}</td>
                        <td>
                          <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
                            {v.flagRecall === '1' && <Badge text="THU HỒI" css="danger" />}
                            {v.flagBlock === '1' && <Badge text="KHÓA" css="dark" />}
                            {v.flagRecall !== '1' && v.flagBlock !== '1' && <Badge text={v.flagSales === '1' ? 'ĐÃ BÁN' : 'HIỆU LỰC'} css={v.flagSales === '1' ? 'info' : 'success'} />}
                          </div>
                        </td>
                        <td className="right" onClick={(e) => e.stopPropagation()}>
                          <div style={{ display: 'inline-flex', gap: 5 }}>
                            <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                            <button type="button" className="btn xs danger" onClick={() => api.toggleVerifiedIdRecall(v.idNo, { flag: v.flagRecall !== '1', actor: 'admin' }).then(r => { setFlash({ ok: true, text: r.data.message }); loadTab() })}>
                              {v.flagRecall === '1' ? 'Gỡ thu hồi' : 'Thu hồi'}
                            </button>
                            <button type="button" className="btn xs warning" onClick={() => api.toggleVerifiedIdBlock(v.idNo, { flag: v.flagBlock !== '1', actor: 'admin' }).then(r => { setFlash({ ok: true, text: r.data.message }); loadTab() })}>
                              {v.flagBlock === '1' ? 'Mở khóa' : 'Khóa tem'}
                            </button>
                          </div>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
            <Pagination page={page} pageSize={pageSize} totalCount={vidData.totalCount} onPage={setPage} onPageSize={(ps) => { setPageSize(ps); setPage(1) }} />
          </div>
        </div>
      )}

      {tab === 'mapbox' && (
        <div>
          <div className="grid-2" style={{ marginBottom: 16 }}>
            <div className="card">
              <h3 className="card-title" style={{ marginBottom: 10 }}>Đóng gói Tem ID vào Hộp (Add)</h3>
              <div className="form-grid">
                <Field label="Mã hộp"><input value={boxAddForm.boxNo} onChange={e => setBoxAddForm({ ...boxAddForm, boxNo: e.target.value })} placeholder="BOX-2026-NEW" /></Field>
                <Field label="Mã SP"><input value={boxAddForm.productCode} onChange={e => setBoxAddForm({ ...boxAddForm, productCode: e.target.value })} /></Field>
                <Field label="Danh sách IDNo (phân cách dấu phẩy / dòng)" style={{ gridColumn: '1 / -1' }}>
                  <textarea rows={2} value={boxAddForm.idNosText} onChange={e => setBoxAddForm({ ...boxAddForm, idNosText: e.target.value })} placeholder="ID-001, ID-002" />
                </Field>
                <button type="button" className="btn sm" onClick={() => {
                  const idNos = boxAddForm.idNosText.split(/[\s,;]+/).filter(Boolean)
                  api.addToBox({ ...boxAddForm, idNos, actor: 'kcs01' })
                    .then(r => { setFlash({ ok: true, text: r.data.message }); loadTab() })
                    .catch(e => setFlash({ ok: false, text: e.message }))
                }}>Ghép vào Hộp</button>
              </div>
            </div>
            <div className="card">
              <h3 className="card-title" style={{ marginBottom: 10 }}>Gộp Hộp (Merge Boxes)</h3>
              <div className="form-grid">
                <Field label="Hộp nguồn (Source)"><input value={boxMergeForm.sourceBoxNo} onChange={e => setBoxMergeForm({ ...boxMergeForm, sourceBoxNo: e.target.value })} /></Field>
                <Field label="Hộp đích (Target)"><input value={boxMergeForm.targetBoxNo} onChange={e => setBoxMergeForm({ ...boxMergeForm, targetBoxNo: e.target.value })} /></Field>
                <button type="button" className="btn sm warning" onClick={() => {
                  api.mergeBoxes({ ...boxMergeForm, actor: 'kcs01' })
                    .then(r => { setFlash({ ok: true, text: r.data.message }); loadTab() })
                    .catch(e => setFlash({ ok: false, text: e.message }))
                }}>Thực hiện Gộp Hộp</button>
              </div>
            </div>
          </div>

          <div className="card" style={{ padding: 0 }}>
            <div className="table-wrap">
              <table data-no-row-detail="true">
                <thead><tr><th>BoxNo</th><th>IDNo</th><th>Kho</th><th>Mã SP</th><th>Hộp tham chiếu</th><th>Ngày ghép</th><th className="right">Thao tác</th></tr></thead>
                <tbody>
                  {boxData.items.map(m => {
                    const detailPath = `/enterprise-ops/mapbox/${encodeURIComponent(m.boxNo)}`
                    return (
                      <tr
                        key={m.id}
                        className="clickable"
                        onClick={() => navigate(detailPath)}
                        onDoubleClick={() => navigate(detailPath)}
                        title="Nhấp để mở chi tiết Hộp (MapIDInBox) toàn trang"
                      >
                        <td className="mono"><b>{m.boxNo}</b></td>
                        <td className="mono">{m.idNo}</td>
                        <td className="mono">{m.invCode}</td>
                        <td className="mono">{m.productCode}</td>
                        <td className="mono">{m.refBoxNo || '—'}</td>
                        <td>{fmtDateTime(m.dTimeCreate)}</td>
                        <td className="right" onClick={(e) => e.stopPropagation()}>
                          <div style={{ display: 'inline-flex', gap: 5 }}>
                            <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                            <button type="button" className="btn xs danger" onClick={() => api.restoreBox({ boxNo: m.boxNo, idNo: m.idNo, actor: 'kcs01' }).then(r => { setFlash({ ok: true, text: r.data.message }); loadTab() })}>Tháo hộp</button>
                          </div>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
            <Pagination page={page} pageSize={pageSize} totalCount={boxData.totalCount} onPage={setPage} onPageSize={(ps) => { setPageSize(ps); setPage(1) }} />
          </div>

          {boxHistory.length > 0 && (
            <div className="card" style={{ padding: 0 }}>
              <div className="card-header" style={{ padding: '12px 16px', margin: 0 }}><h3 className="card-title">Lịch sử thao tác Hộp</h3></div>
              <div className="table-wrap">
                <table data-no-row-detail="true">
                  <thead><tr><th>Hành động</th><th>Hộp</th><th>Đích</th><th>IDNo</th><th>Người thao tác</th><th>Ghi chú</th><th>Thời gian</th><th className="right">Chi tiết</th></tr></thead>
                  <tbody>
                    {boxHistory.map(h => {
                      const detailPath = `/enterprise-ops/mapbox/${encodeURIComponent(h.boxNo)}`
                      return (
                        <tr
                          key={h.id}
                          className="clickable"
                          onClick={() => navigate(detailPath)}
                          onDoubleClick={() => navigate(detailPath)}
                        >
                          <td><Badge text={h.actionType} css={h.actionType === 'RESTORE' ? 'danger' : h.actionType === 'MERGE' ? 'warning' : 'success'} /></td>
                          <td className="mono">{h.boxNo}</td><td className="mono">{h.targetBoxNo || '—'}</td><td className="mono">{h.idNo}</td><td>{h.actor}</td><td className="muted">{h.note}</td><td>{fmtDateTime(h.createdAtUtc)}</td>
                          <td className="right" onClick={(e) => e.stopPropagation()}>
                            <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                          </td>
                        </tr>
                      )
                    })}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </div>
      )}

      {tab === 'sync' && (
        <div>
          {eltsStatus && (
            <div className="kpi-grid">
              <div className="kpi"><div className="kpi-label">VerifiedID Indexed</div><div className="kpi-val">{fmtNum(eltsStatus.verifiedCount)}</div></div>
              <div className="kpi"><div className="kpi-label">TraceEvents Indexed</div><div className="kpi-val">{fmtNum(eltsStatus.eventCount)}</div></div>
              <div className="kpi"><div className="kpi-label">MapIDInBox Active</div><div className="kpi-val">{fmtNum(eltsStatus.boxCount)}</div></div>
              <div className="kpi"><div className="kpi-label">Hàng đợi Pending</div><div className="kpi-val" style={{ color: 'var(--warn)' }}>{fmtNum(queList.summary?.pending || 0)}</div></div>
            </div>
          )}

          <div className="card">
            <div className="card-header">
              <h3 className="card-title">Đồng bộ Chỉ mục Tìm kiếm &amp; Hàng đợi QueSync</h3>
              <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                {['VERIFIED_ID', 'NNT', 'BOX', 'EVENT', 'SNAPSHOT'].map(st => (
                  <button key={st} type="button" className="btn xs ghost" onClick={() => api.triggerEltsSync({ syncType: st, actor: 'admin' }).then(r => { setFlash({ ok: true, text: r.data.message }); loadTab() })}>
                    Đồng bộ {st}
                  </button>
                ))}
                <button type="button" className="btn xs success" onClick={() => api.processQueSync().then(r => { setFlash({ ok: true, text: `Đã xử lý ${r.data.processedCount} mục hàng đợi QueSync.` }); loadTab() })}>
                  Chạy Xử lý Hàng đợi QueSync
                </button>
              </div>
            </div>

            <div className="filter-bar">
              <div className="f-item" style={{ maxWidth: 160 }}>
                <label>Loại hàng đợi</label>
                <select value={queForm.queueType} onChange={e => setQueForm({ ...queForm, queueType: e.target.value })}>
                  <option value="EVENT">EVENT</option><option value="NNT">NNT</option><option value="VERIFIED_ID_IN_OUT">VERIFIED_ID_IN_OUT</option><option value="BOX">BOX</option>
                </select>
              </div>
              <div className="f-item"><label>RefKey</label><input value={queForm.refKey} onChange={e => setQueForm({ ...queForm, refKey: e.target.value })} placeholder="0100109206 / LOT-..." /></div>
              <button type="button" className="btn sm" onClick={() => api.enqueueSync(queForm).then(r => { setFlash({ ok: true, text: r.data.message }); setQueForm({ ...queForm, refKey: '' }); loadTab() }).catch(e => setFlash({ ok: false, text: e.message }))}>
                Đẩy vào QueSync
              </button>
            </div>

            <div className="table-wrap">
              <table data-no-row-detail="true">
                <thead><tr><th>QueueNo</th><th>Loại</th><th>RefKey</th><th>Trạng thái</th><th>Retry</th><th>Thời gian tạo</th><th className="right">Thao tác</th></tr></thead>
                <tbody>
                  {queList.items.map(it => {
                    const detailPath = `/enterprise-ops/que/${encodeURIComponent(it.queueNo || String(it.id))}`
                    return (
                      <tr
                        key={it.id}
                        className="clickable"
                        onClick={() => navigate(detailPath)}
                        onDoubleClick={() => navigate(detailPath)}
                        title="Nhấp để mở chi tiết Hàng đợi QueSync toàn trang"
                      >
                        <td className="mono"><b>{it.queueNo}</b></td>
                        <td><Badge text={it.queueType} css="info" /></td>
                        <td className="mono">{it.refKey}</td>
                        <td><Badge text={it.status} css={it.status === 'DONE' ? 'success' : it.status === 'FAILED' ? 'danger' : 'warning'} /></td>
                        <td>{it.retryCount}</td>
                        <td>{fmtDateTime(it.createdAtUtc)}</td>
                        <td className="right" onClick={(e) => e.stopPropagation()}>
                          <div style={{ display: 'inline-flex', gap: 5 }}>
                            <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                            <button type="button" className="btn xs ghost" onClick={() => api.retryQueSync(it.id).then(r => { setFlash({ ok: true, text: r.data.message }); loadTab() })}>Chạy lại</button>
                          </div>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          </div>

          <div className="card" style={{ padding: 0 }}>
            <div className="card-header" style={{ padding: '12px 16px', margin: 0 }}><h3 className="card-title">Lịch sử Đồng bộ ELTS ({eltsLogs.totalCount})</h3></div>
            <div className="table-wrap">
              <table data-no-row-detail="true">
                <thead><tr><th>Mã Batch</th><th>Loại</th><th>Bảng đích</th><th className="right">Bản ghi</th><th>Trạng thái</th><th>Người kích hoạt</th><th>Thời gian</th><th className="right">Chi tiết</th></tr></thead>
                <tbody>
                  {eltsLogs.items.map(l => {
                    const detailPath = `/enterprise-ops/elts/${encodeURIComponent(l.syncBatchNo || String(l.id))}`
                    return (
                      <tr
                        key={l.id}
                        className="clickable"
                        onClick={() => navigate(detailPath)}
                        onDoubleClick={() => navigate(detailPath)}
                        title="Nhấp để mở chi tiết Batch ELTS toàn trang"
                      >
                        <td className="mono"><b>{l.syncBatchNo}</b></td><td><Badge text={l.syncType} css="primary" /></td><td className="mono">{l.targetEntity}</td><td className="right tnum">{fmtNum(l.successCount)}</td><td><Badge text={l.status} css="success" /></td><td>{l.triggeredBy}</td><td>{fmtDateTime(l.syncedAtUtc)}</td>
                        <td className="right" onClick={(e) => e.stopPropagation()}>
                          <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {tab === 'nnt' && (
        <div>
          <div className="filter-bar">
            <div className="f-item"><label>Tìm theo MST / Tên NNT / GLN</label><input value={q} onChange={e => { setQ(e.target.value); setPage(1) }} /></div>
            <button type="button" className="btn sm" onClick={() => setNntModal({ mst: '', nntFullName: '', networkID: '4221896000', dlCode: 'HUNGYEN', nntAddress: '', presentBy: '', gln: '', bizType: 'PRODUCTION', dealerType: 'MANUFACTURER' })}>+ Thêm NNT</button>
          </div>
          <div className="card" style={{ padding: 0 }}>
            <div className="table-wrap">
              <table data-no-row-detail="true">
                <thead><tr><th>MST</th><th>Tên Doanh nghiệp / NNT</th><th>GLN</th><th>Đại diện PL</th><th>Trạng thái ĐK</th><th className="right">Thao tác</th></tr></thead>
                <tbody>
                  {nntData.items.map(n => {
                    const detailPath = `/enterprise-ops/nnt/${encodeURIComponent(n.mst)}`
                    return (
                      <tr
                        key={n.id}
                        className="clickable"
                        onClick={() => navigate(detailPath)}
                        onDoubleClick={() => navigate(detailPath)}
                        title="Nhấp để mở chi tiết Hồ sơ Người nộp thuế toàn trang"
                      >
                        <td className="mono"><b>{n.mst}</b></td>
                        <td><div><b>{n.nntFullName}</b></div><div className="muted">{n.nntAddress || '—'}</div></td>
                        <td className="mono">{n.gln || '—'}</td>
                        <td>{n.presentBy || '—'}</td>
                        <td><Badge text={n.registerStatus} css={n.registerStatus === 'APPROVED' ? 'success' : 'warning'} /></td>
                        <td className="right" onClick={(e) => e.stopPropagation()}>
                          <div style={{ display: 'inline-flex', gap: 5 }}>
                            <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                            <button type="button" className="btn xs ghost" onClick={() => setNntModal({ ...n, isEdit: true })}>Sửa</button>
                            <button type="button" className="btn xs info" onClick={() => api.enqueueMstNntSync(n.mst).then(r => setFlash({ ok: true, text: r.data.message }))}>QueSync</button>
                          </div>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
            <Pagination page={page} pageSize={pageSize} totalCount={nntData.totalCount} onPage={setPage} onPageSize={(ps) => { setPageSize(ps); setPage(1) }} />
          </div>
        </div>
      )}

      {tab === 'osinos' && (
        <div>
          <div className="kpi-grid">
            {packages.map(pkg => (
              <div key={pkg.id} className="kpi">
                <div className="kpi-top"><span className="kpi-label">{pkg.packageCode}</span><Badge text={pkg.licenseType} css="primary" /></div>
                <div className="kpi-val">{fmtNum(pkg.price)} đ</div>
                <div className="kpi-sub"><span>{pkg.name}</span><span>Quota: <b>{fmtNum(pkg.stampQuota)}</b></span></div>
              </div>
            ))}
          </div>

          <div className="card">
            <h3 className="card-title" style={{ marginBottom: 10 }}>Đặt mua &amp; Kích hoạt Gói cước Bản quyền OSInos</h3>
            <div className="filter-bar" style={{ marginBottom: 0 }}>
              <div className="f-item">
                <label>Chọn Gói</label>
                <select value={orderForm.packageCode} onChange={e => setOrderForm({ ...orderForm, packageCode: e.target.value })}>
                  {packages.length > 0
                    ? packages.map(p => <option key={p.packageCode} value={p.packageCode}>{p.packageCode} — {p.name}</option>)
                    : <option value={orderForm.packageCode || 'INBRAND.PRO'}>{orderForm.packageCode || 'INBRAND.PRO'}</option>}
                </select>
              </div>
              <div className="f-item"><label>MST</label><input value={orderForm.mst} onChange={e => setOrderForm({ ...orderForm, mst: e.target.value })} /></div>
              <div className="f-item" style={{ maxWidth: 90 }}><label>SL</label><input type="number" min="1" value={orderForm.qty} onChange={e => setOrderForm({ ...orderForm, qty: Number(e.target.value) })} /></div>
              <button type="button" className="btn sm" onClick={() => api.createOsInosOrder(orderForm).then(r => { setFlash({ ok: true, text: r.data.message }); loadTab() }).catch(e => setFlash({ ok: false, text: e.message }))}>Tạo đơn gia hạn</button>
            </div>
          </div>

          <div className="grid-2">
            <div className="card" style={{ padding: 0 }}>
              <div className="card-header" style={{ padding: '12px 16px', margin: 0 }}><h3 className="card-title">License đang hoạt động</h3></div>
              <div className="table-wrap">
                <table data-no-row-detail="true">
                  <thead><tr><th>LicenseKey</th><th>MST</th><th className="right">Quota / Đã dùng</th><th>Trạng thái</th><th className="right">Chi tiết</th></tr></thead>
                  <tbody>
                    {licenses.map(l => {
                      const detailPath = `/enterprise-ops/license/${encodeURIComponent(l.licenseKey)}`
                      return (
                        <tr
                          key={l.id}
                          className="clickable"
                          onClick={() => navigate(detailPath)}
                          onDoubleClick={() => navigate(detailPath)}
                        >
                          <td className="mono"><b>{l.licenseKey}</b></td>
                          <td className="mono">{l.mst}</td>
                          <td className="right tnum"><b>{fmtNum(l.totalQuota)}</b> / {fmtNum(l.usedQuota)}</td>
                          <td><Badge text={l.status} css="success" /></td>
                          <td className="right" onClick={(e) => e.stopPropagation()}>
                            <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                          </td>
                        </tr>
                      )
                    })}
                  </tbody>
                </table>
              </div>
            </div>
            <div className="card" style={{ padding: 0 }}>
              <div className="card-header" style={{ padding: '12px 16px', margin: 0 }}><h3 className="card-title">Đơn hàng Bản quyền OSInos</h3></div>
              <div className="table-wrap">
                <table data-no-row-detail="true">
                  <thead><tr><th>Mã đơn</th><th>Gói</th><th className="right">Tổng tiền</th><th>Trạng thái</th><th className="right">Thao tác</th></tr></thead>
                  <tbody>
                    {orders.map(o => {
                      const detailPath = `/enterprise-ops/order/${encodeURIComponent(o.orderNo)}`
                      return (
                        <tr
                          key={o.id}
                          className="clickable"
                          onClick={() => navigate(detailPath)}
                          onDoubleClick={() => navigate(detailPath)}
                        >
                          <td className="mono"><b>{o.orderNo}</b></td>
                          <td className="mono">{o.packageCode}</td>
                          <td className="right tnum">{fmtNum(o.totalAmount)} đ</td>
                          <td><Badge text={o.status} css={o.status === 'ACTIVATED' ? 'success' : 'warning'} /></td>
                          <td className="right" onClick={(e) => e.stopPropagation()}>
                            <div style={{ display: 'inline-flex', gap: 5 }}>
                              <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                              <button type="button" className="btn xs success" disabled={o.status === 'ACTIVATED'} onClick={() => api.activateOsInosOrder(o.orderNo).then(r => { setFlash({ ok: true, text: r.data.message }); loadTab() })}>Kích hoạt</button>
                            </div>
                          </td>
                        </tr>
                      )
                    })}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        </div>
      )}

      {tab === 'reportserver' && (
        <div>
          <div className="tabs">
            <button type="button" className={`tab-btn ${rsTab === 'invoices' ? 'active' : ''}`} onClick={() => setRsTab('invoices')}>Báo cáo Chứng từ / Hóa đơn</button>
            <button type="button" className={`tab-btn ${rsTab === 'balance' ? 'active' : ''}`} onClick={() => setRsTab('balance')}>Tổng hợp Tồn Kho &amp; Serial</button>
          </div>
          {rsTab === 'invoices' ? (
            <div className="card" style={{ padding: 0 }}>
              <div className="table-wrap">
                <table data-no-row-detail="true">
                  <thead><tr><th>Số chứng từ</th><th>Loại</th><th>Đối tượng</th><th>Kho / Gói</th><th>Trạng thái</th><th>Ngày phát sinh</th><th>Ghi chú</th><th className="right">Chi tiết</th></tr></thead>
                  <tbody>
                    {rsRows.map((r, i) => {
                      const detailPath = `/enterprise-ops/invoice/${encodeURIComponent(r.invoiceNo)}`
                      return (
                        <tr
                          key={i}
                          className="clickable"
                          onClick={() => navigate(detailPath)}
                          onDoubleClick={() => navigate(detailPath)}
                        >
                          <td className="mono"><b>{r.invoiceNo}</b></td>
                          <td><Badge text={r.sourceType} css="info" /></td>
                          <td className="mono">{r.refCode}</td>
                          <td className="mono">{r.invCode}</td>
                          <td><Badge text={r.status} css="success" /></td>
                          <td>{r.issuedAt}</td>
                          <td className="muted">{r.remark}</td>
                          <td className="right" onClick={(e) => e.stopPropagation()}>
                            <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                          </td>
                        </tr>
                      )
                    })}
                  </tbody>
                </table>
              </div>
            </div>
          ) : (
            <div className="card" style={{ padding: 0 }}>
              <div className="table-wrap">
                <table data-no-row-detail="true">
                  <thead><tr><th>Kho</th><th>Mã SP</th><th className="right">Tổng OK</th><th className="right">Khả dụng</th><th className="right">Tổng NG</th><th className="right">Chi tiết</th></tr></thead>
                  <tbody>
                    {(rsBal.rows || []).map((b, i) => {
                      const detailPath = `/enterprise-ops/balance/${encodeURIComponent(`${b.invCode}::${b.partCode}`)}`
                      return (
                        <tr
                          key={i}
                          className="clickable"
                          onClick={() => navigate(detailPath)}
                          onDoubleClick={() => navigate(detailPath)}
                        >
                          <td className="mono">{b.invCode}</td>
                          <td className="mono"><b>{b.partCode}</b></td>
                          <td className="right tnum">{fmtNum(b.qtyTotalOK)}</td>
                          <td className="right tnum">{fmtNum(b.qtyAvailOK)}</td>
                          <td className="right tnum">{fmtNum(b.qtyTotalNG)}</td>
                          <td className="right" onClick={(e) => e.stopPropagation()}>
                            <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                          </td>
                        </tr>
                      )
                    })}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </div>
      )}

      {vidModal && (
        <Modal title="Cấp phát Tem VerifiedID mới" onClose={() => setVidModal(null)}>
          <form onSubmit={(e) => {
            e.preventDefault()
            api.saveVerifiedId(vidModal).then(r => { setVidModal(null); setFlash({ ok: true, text: r.data.message }); loadTab() }).catch(err => setFlash({ ok: false, text: err.message }))
          }} className="form-grid">
            <Field label="IDNo *"><input required value={vidModal.idNo} onChange={e => setVidModal({ ...vidModal, idNo: e.target.value })} placeholder="VGC20269991" /></Field>
            <Field label="PIN"><input value={vidModal.pin} onChange={e => setVidModal({ ...vidModal, pin: e.target.value })} placeholder="Tự sinh nếu để trống" /></Field>
            <Field label="Mã SP *"><input required value={vidModal.productCode} onChange={e => setVidModal({ ...vidModal, productCode: e.target.value })} /></Field>
            <Field label="Số lô SX"><input value={vidModal.productionLotNo} onChange={e => setVidModal({ ...vidModal, productionLotNo: e.target.value })} /></Field>
            <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
              <button type="button" className="btn gray" onClick={() => setVidModal(null)}>Hủy</button>
              <button type="submit" className="btn">Lưu Tem</button>
            </div>
          </form>
        </Modal>
      )}

      {nntModal && (
        <Modal title={nntModal.isEdit ? `Cập nhật NNT ${nntModal.mst}` : 'Thêm Người nộp thuế'} onClose={() => setNntModal(null)} wide>
          <form onSubmit={(e) => {
            e.preventDefault()
            const p = nntModal.isEdit ? api.updateMstNnt(nntModal.mst, nntModal) : api.createMstNnt(nntModal)
            p.then(r => { setNntModal(null); setFlash({ ok: true, text: r.data.message }); loadTab() }).catch(err => setFlash({ ok: false, text: err.message }))
          }} className="form-grid">
            <Field label="Mã số thuế (MST) *"><input required disabled={nntModal.isEdit} value={nntModal.mst} onChange={e => setNntModal({ ...nntModal, mst: e.target.value })} /></Field>
            <Field label="Tên đầy đủ NNT *"><input required value={nntModal.nntFullName} onChange={e => setNntModal({ ...nntModal, nntFullName: e.target.value })} /></Field>
            <Field label="GLN"><input value={nntModal.gln || ''} onChange={e => setNntModal({ ...nntModal, gln: e.target.value })} /></Field>
            <Field label="Người đại diện PL"><input value={nntModal.presentBy || ''} onChange={e => setNntModal({ ...nntModal, presentBy: e.target.value })} /></Field>
            <Field label="Địa chỉ" style={{ gridColumn: '1 / -1' }}><input value={nntModal.nntAddress || ''} onChange={e => setNntModal({ ...nntModal, nntAddress: e.target.value })} /></Field>
            <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
              <button type="button" className="btn gray" onClick={() => setNntModal(null)}>Hủy</button>
              <button type="submit" className="btn">Lưu NNT</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  )
}

import React, { useEffect, useMemo, useRef, useState } from 'react'
import { useNavigate, useSearchParams, Link } from 'react-router-dom'
import { api, downloadCsv, fmtNum } from '../api'
import { Badge, DetailDrawer, Field, Flash, Modal, Pagination, PickerInput, PickerModal, usePagination, ROW, openRowDetail } from '../components/Ui'
import { EnterpriseBarChart } from '../components/EnterprisePrimitives'
import { useVinaPageExport } from '../vinacore-ui/index.js'

export default function ReportsPage() {
  const nav = useNavigate()
  const [searchParams, setSearchParams] = useSearchParams()
  const urlTab = searchParams.get('tab') || 'bal'
  const [tab, setTab] = useState(urlTab) // 'bi' | 'bal' | 'month' | 'in' | 'out' | 'tx'
  const [q, setQ] = useState('')
  const [parts, setParts] = useState([])
  const [invs, setInvs] = useState([])
  const [agents, setAgents] = useState([])
  const [picker, setPicker] = useState(null) // 'part' | 'inv' | 'agent'
  const [drawerRow, setDrawerRow] = useState(null)
  const [flash, setFlash] = useState(null)

  // Filters
  const curMonth = new Date().toISOString().slice(0, 7)
  const [partCode, setPartCode] = useState('')
  const [invCode, setInvCode] = useState('')
  const [agentCode, setAgentCode] = useState('')
  const [fromDate, setFromDate] = useState('')
  const [toDate, setToDate] = useState('')
  const [fmonth, setFmonth] = useState(curMonth)
  const [tmonth, setTmonth] = useState(curMonth)

  // Data
  const [balData, setBalData] = useState({ count: 0, totalQtyPlanTotal: 0, items: [] })
  const [monthData, setMonthData] = useState({ count: 0, totalTonDau: 0, totalSLNhap: 0, totalSLXuat: 0, totalTonCuoi: 0, items: [] })
  const [inData, setInData] = useState({ count: 0, totalQtyIn: 0, items: [] })
  const [outData, setOutData] = useState({ count: 0, totalQtyOut: 0, items: [] })
  const [txRows, setTxRows] = useState([])
  const [biData, setBiData] = useState(null)
  const [showUpsertMonth, setShowUpsertMonth] = useState(false)

  const loadLookups = async () => {
    try {
      const [pRes, iRes, aRes] = await Promise.all([api.listMstParts({ pageSize: 200 }), api.mstInventories(), api.mstAgents()])
      setParts(pRes.data?.items || [])
      setInvs(iRes.data || [])
      setAgents(aRes.data || [])
    } catch (e) {
      setFlash({ ok: false, text: `Không nạp được danh mục lọc: ${e.message}` })
    }
  }

  const runReport = async (activeTab = tab, keepFlash = false) => {
    try {
      if (activeTab === 'bi') {
        const r = await api.traceabilityBi()
        setBiData(r.data)
      } else if (activeTab === 'bal') {
        const r = await api.rptInvBalanceSerial({ partCode, invCode })
        setBalData(r.data)
      } else if (activeTab === 'month') {
        const r = await api.rptInvBalanceMonth({ fmonth, tmonth })
        setMonthData(r.data)
      } else if (activeTab === 'in') {
        const r = await api.rptInvInFGSum({ partCode, fromDate, toDate })
        setInData(r.data)
      } else if (activeTab === 'out') {
        const r = await api.rptInvOutFGSum({ partCode, agentCode, fromDate, toDate })
        setOutData(r.data)
      } else if (activeTab === 'tx') {
        const r = await api.invTransactions({ invCode, partCode })
        setTxRows(r.data || [])
      }
      if (!keepFlash) setFlash(null)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  useEffect(() => {
    loadLookups()
  }, [])

  useEffect(() => {
    const nextTab = ['bi', 'bal', 'month', 'in', 'out', 'tx'].includes(urlTab) ? urlTab : 'bal'
    setTab(nextTab)
    runReport(nextTab)
  }, [urlTab])

  const switchTab = (t) => {
    setTab(t)
    setSearchParams({ tab: t })
  }

  const buildCurrentExportPayload = () => {
    if (tab === 'bi') {
      return {
        title: 'Báo cáo BI Chuỗi cung ứng GS1 theo Sản phẩm',
        fileName: 'BaoCaoBI_ChuoiCungUng_GS1',
        headers: ['Mã SP', 'Tên SP', 'Nhóm', 'Tổng Serial', 'Hộp', 'Thùng', 'Pallet SSCC', 'Đã xuất', 'Thu hồi', 'BH PIN'],
        rows: (biData?.topParts || []).map((p) => [p.partCode, p.partName, p.pmType, p.totalSerials, p.boxedCount, p.cartonedCount, p.palletedCount, p.dispatchedCount, p.recalledCount, p.warrantyCount])
      }
    }
    if (tab === 'bal') {
      return {
        title: 'Báo cáo Tồn kho hiện tại',
        fileName: 'BaoCaoTonKhoHienTai',
        headers: ['Kho', 'Tên kho', 'Mã SP', 'Tên SP', 'OK khả dụng', 'Tồn kế hoạch'],
        rows: balData.items.map((r) => [r.invCode, r.invName, r.partCode, r.partName, r.qtyAvailOK, r.qtyPlanTotal])
      }
    }
    if (tab === 'month') {
      return {
        title: 'Báo cáo XNT theo tháng',
        fileName: 'BaoCaoXNTTheoThang',
        headers: ['Kho', 'Mã SP', 'Tên SP', 'Tồn đầu', 'Nhập', 'Xuất', 'Tồn cuối'],
        rows: monthData.items.map((r) => [r.invCode, r.partCode, r.partName, r.totalQtyInvBegin, r.totalQtyIn, r.totalQtyOut, r.totalQtyInvEnd])
      }
    }
    if (tab === 'in') {
      return {
        title: 'Báo cáo Nhập kho tổng hợp',
        fileName: 'BaoCaoNhapKhoTongHop',
        headers: ['Kho', 'Đơn vị', 'Mã SP', 'Tên SP', 'Tổng nhập'],
        rows: inData.items.map((r) => [r.invCode, r.dlCode, r.partCode, r.partName, r.totalQtyIn])
      }
    }
    if (tab === 'out') {
      return {
        title: 'Báo cáo Xuất kho tổng hợp',
        fileName: 'BaoCaoXuatKhoTongHop',
        headers: ['Kho', 'Mã ĐL', 'Tên ĐL', 'Mã SP', 'Tên SP', 'Tổng xuất'],
        rows: outData.items.map((r) => [r.invCode, r.agentCode, r.agentName, r.partCode, r.partName, r.totalQtyOut])
      }
    }
    return {
      title: 'Sổ cái phát sinh kho',
      fileName: 'SoCaiPhatSinhKho',
      headers: ['STT', 'Kho', 'Mã SP', 'Nghiệp vụ', 'Chứng từ', 'Biến động OK', 'Biến động Plan', 'Thời gian'],
      rows: txRows.map((t) => [t.autoId, t.invCode, t.partCode, t.functionName, t.refCode00, t.qtyChTotalOK, t.qtyPlanChTotal, t.createDTimeSv])
    }
  }

  const exportCurrent = () => {
    const p = buildCurrentExportPayload()
    downloadCsv(`${p.fileName}.csv`, p.headers, p.rows)
  }

  const filterByQ = (rows) => {
    const term = q.trim().toLowerCase()
    if (!term) return rows
    return rows.filter((r) => Object.values(r).some((v) => String(v ?? '').toLowerCase().includes(term)))
  }

  const balRows = useMemo(() => filterByQ(balData.items || []), [balData.items, q])
  const monthRows = useMemo(() => filterByQ(monthData.items || []), [monthData.items, q])
  const inRows = useMemo(() => filterByQ(inData.items || []), [inData.items, q])
  const outRows = useMemo(() => filterByQ(outData.items || []), [outData.items, q])
  const txFiltered = useMemo(() => filterByQ(txRows), [txRows, q])

  const pgBal = usePagination(balRows, 15)
  const pgMonth = usePagination(monthRows, 15)
  const pgIn = usePagination(inRows, 15)
  const pgOut = usePagination(outRows, 15)
  const pgTx = usePagination(txFiltered, 15)
  const pgBiParts = usePagination(filterByQ(biData?.topParts || []), 15)

  const reportExportRef = useRef(null)
  reportExportRef.current = { tab, payload: buildCurrentExportPayload() }

  useVinaPageExport({
    onExcel: () => {
      const cur = reportExportRef.current
      return (cur.tab === 'bi' ? api.exportTraceabilityBiExcel() : api.exportTableExcel(cur.payload))
        .catch(e => setFlash({ ok: false, text: e.message }))
    },
    onPdf: () => {
      const cur = reportExportRef.current
      return (cur.tab === 'bi' ? api.exportTraceabilityBiPdf() : api.exportTablePdf(cur.payload))
        .catch(e => setFlash({ ok: false, text: e.message }))
    }
  }, [])

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Báo cáo Tồn kho · Nhập–Xuất–Tồn · Phân tích Chuỗi cung ứng</h1>
        <div className="sp" />
        <button type="button" className="btn ghost sm" onClick={exportCurrent}>⭳ Xuất CSV</button>
        <button type="button" className="btn sm" onClick={() => runReport(tab)}>Xem báo cáo</button>
      </div>

      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'bi' ? 'active' : ''}`} onClick={() => switchTab('bi')}>0. Phân tích Chuỗi cung ứng</button>
        <button type="button" className={`tab-btn ${tab === 'bal' ? 'active' : ''}`} onClick={() => switchTab('bal')}>1. Tồn kho hiện tại</button>
        <button type="button" className={`tab-btn ${tab === 'month' ? 'active' : ''}`} onClick={() => switchTab('month')}>2. XNT theo tháng</button>
        <button type="button" className={`tab-btn ${tab === 'in' ? 'active' : ''}`} onClick={() => switchTab('in')}>3. Nhập kho tổng hợp</button>
        <button type="button" className={`tab-btn ${tab === 'out' ? 'active' : ''}`} onClick={() => switchTab('out')}>4. Xuất kho tổng hợp</button>
        <button type="button" className={`tab-btn ${tab === 'tx' ? 'active' : ''}`} onClick={() => switchTab('tx')}>5. Sổ cái phát sinh</button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="card">
        <div className="grid-4">
          <Field label="Tìm nhanh">
            <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Mã SP, tên SP, kho, đại lý…" />
          </Field>
          {(tab === 'bal' || tab === 'in' || tab === 'out' || tab === 'tx') && (
            <Field label="Mã sản phẩm">
              <PickerInput value={partCode} onChange={setPartCode} onOpenPicker={() => setPicker('part')} placeholder="Tất cả SP" />
            </Field>
          )}
          {(tab === 'bal' || tab === 'tx') && (
            <Field label="Mã kho">
              <PickerInput value={invCode} onChange={setInvCode} onOpenPicker={() => setPicker('inv')} placeholder="Tất cả kho" />
            </Field>
          )}
          {tab === 'out' && (
            <Field label="Đại lý">
              <PickerInput value={agentCode} onChange={setAgentCode} onOpenPicker={() => setPicker('agent')} placeholder="Tất cả ĐL" />
            </Field>
          )}
          {(tab === 'in' || tab === 'out') && (
            <>
              <Field label="Từ ngày"><input type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} /></Field>
              <Field label="Đến ngày"><input type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} /></Field>
            </>
          )}
          {tab === 'month' && (
            <>
              <Field label="Từ tháng (yyyy-MM)"><input type="month" value={fmonth} onChange={(e) => setFmonth(e.target.value)} /></Field>
              <Field label="Đến tháng (yyyy-MM)"><input type="month" value={tmonth} onChange={(e) => setTmonth(e.target.value)} /></Field>
              <div style={{ display: 'flex', alignItems: 'flex-end' }}>
                <button type="button" className="btn ghost sm" onClick={() => setShowUpsertMonth(true)}>+ Chốt tồn kho tháng</button>
              </div>
            </>
          )}
        </div>
      </div>

      {tab === 'bi' && biData && (
        <>
          <div className="grid kpis" style={{ marginBottom: 14 }}>
            <div className="kpi">
              <div className="l">Đủ 8/8 chặng chuỗi vận chuyển</div>
              <div className="v" style={{ color: 'var(--brand)' }}>{biData.epcisFullChainRatePct}%</div>
              <div className="sub">{biData.completedSoldUnits}/{biData.totalTraceUnits} lô hoàn tất chuỗi · {biData.totalEvents} sự kiện</div>
            </div>
            <div className="kpi">
              <div className="l">Tỷ lệ Đóng gói Box / Carton / Pallet</div>
              <div className="v">{biData.boxCoveragePct}% / {biData.cartonCoveragePct}% / {biData.palletCoveragePct}%</div>
              <div className="sub">{biData.totalSerials} serial · {biData.totalPallets} Pallet SSCC-18</div>
            </div>
            <div className="kpi">
              <div className="l">Xuất đại lý &amp; Kích hoạt BH PIN</div>
              <div className="v" style={{ color: 'var(--ok)' }}>{biData.dispatchedSerials} / {biData.totalWarrantyActivations}</div>
              <div className="sub">Đã bán &amp; bảo hành điện tử</div>
            </div>
            <div className="kpi">
              <div className="l">Cảnh báo Thu hồi &amp; NG</div>
              <div className="v" style={{ color: (biData.recalledUnits + biData.recalledSerials) > 0 ? 'var(--err)' : 'var(--ok)' }}>
                {biData.recalledUnits} lô · {biData.recalledSerials} tem
              </div>
              <div className="sub"><Link to="/recalls">Mở Mô phỏng Thu hồi →</Link></div>
            </div>
          </div>

          <div className="card">
            <div className="card-header">
              <h2 className="card-title">Phễu Hoàn thành Chuỗi Truy xuất 8 Chặng</h2>
            </div>
            <EnterpriseBarChart
              items={(biData.stageFunnel || []).map((s) => ({
                label: s.stageName,
                value: s.unitCount,
                color: '#065f46'
              }))}
            />
          </div>

          <div className="card" style={{ padding: 0 }}>
            <div className="card-header" style={{ padding: '14px 18px', marginBottom: 0 }}>
              <h2 className="card-title">Hiệu suất Truy xuất &amp; Phân cấp Đóng gói theo Sản phẩm ({pgBiParts.totalCount})</h2>
            </div>
            <div className="table-scroll">
              <table>
                <thead><tr><th>Mã SP</th><th>Tên sản phẩm</th><th>Nhóm</th><th className="right">Tổng Serial</th><th className="right">Hộp</th><th className="right">Thùng</th><th className="right">Pallet</th><th className="right">Đã xuất</th><th className="right">Thu hồi</th><th className="right">BH PIN</th></tr></thead>
                <tbody>
                  {pgBiParts.pagedRows.map((p) => (
                    <tr key={p.partCode} {...ROW}>
                      <td className="mono"><b>{p.partCode}</b></td>
                      <td>{p.partName}</td>
                      <td>{p.pmType}</td>
                      <td className="right tnum">{p.totalSerials}</td>
                      <td className="right tnum">{p.boxedCount}</td>
                      <td className="right tnum">{p.cartonedCount}</td>
                      <td className="right tnum">{p.palletedCount}</td>
                      <td className="right tnum">{p.dispatchedCount}</td>
                      <td className="right tnum" style={{ color: p.recalledCount > 0 ? 'var(--err)' : 'inherit' }}>{p.recalledCount}</td>
                      <td className="right tnum">{p.warrantyCount}</td>
                    </tr>
                  ))}
                  {pgBiParts.pagedRows.length === 0 && <tr><td colSpan={10} className="muted center" style={{ padding: 20 }}>Chưa có dữ liệu BI.</td></tr>}
                </tbody>
              </table>
            </div>
            <Pagination page={pgBiParts.page} pageSize={pgBiParts.pageSize} totalCount={pgBiParts.totalCount} onPage={pgBiParts.setPage} onPageSize={pgBiParts.setPageSize} />
          </div>
        </>
      )}

      {tab === 'bal' && (
        <>
          <div className="grid kpis" style={{ marginBottom: 14 }}>
            <div className="kpi"><div className="v">{fmtNum(balData.count)}</div><div className="l">Dòng tồn kho</div></div>
            <div className="kpi"><div className="v" style={{ color: 'var(--brand)' }}>{fmtNum(balData.totalQtyPlanTotal)}</div><div className="l">Tổng tồn kế hoạch</div></div>
          </div>
          <div className="card" style={{ padding: 0 }}>
            <div className="table-scroll">
              <table>
                <thead><tr><th>Kho</th><th>Tên kho</th><th>Mã SP</th><th>Tên SP</th><th>Loại</th><th className="right">Tổng OK</th><th className="right">Khả dụng OK</th><th className="right">Tồn kế hoạch</th></tr></thead>
                <tbody>
                  {pgBal.pagedRows.map((r, i) => (
                    <tr key={i} className="clickable" onClick={() => setDrawerRow({ kind: 'bal', item: r })} onDoubleClick={() => setDrawerRow({ kind: 'bal', item: r })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                      <td className="mono">{r.invCode}</td><td>{r.invName}</td><td className="mono"><b>{r.partCode}</b></td><td>{r.partName}</td><td>{r.partType}</td>
                      <td className="right">{fmtNum(r.qtyTotalOK)}</td><td className="right">{fmtNum(r.qtyAvailOK)}</td><td className="right"><b>{fmtNum(r.qtyPlanTotal)}</b></td>
                    </tr>
                  ))}
                  {pgBal.pagedRows.length === 0 && <tr><td colSpan={8} className="muted center" style={{ padding: 20 }}>Không có dữ liệu.</td></tr>}
                </tbody>
              </table>
            </div>
            <Pagination page={pgBal.page} pageSize={pgBal.pageSize} totalCount={pgBal.totalCount} onPage={pgBal.setPage} onPageSize={pgBal.setPageSize} />
          </div>
        </>
      )}

      {tab === 'month' && (
        <>
          <div className="grid kpis" style={{ marginBottom: 14 }}>
            <div className="kpi"><div className="v">{fmtNum(monthData.totalTonDau)}</div><div className="l">Tổng tồn đầu kỳ</div></div>
            <div className="kpi"><div className="v" style={{ color: 'var(--success)' }}>{fmtNum(monthData.totalSLNhap)}</div><div className="l">Tổng SL nhập</div></div>
            <div className="kpi"><div className="v" style={{ color: 'var(--warning)' }}>{fmtNum(monthData.totalSLXuat)}</div><div className="l">Tổng SL xuất</div></div>
            <div className="kpi"><div className="v" style={{ color: 'var(--brand)' }}>{fmtNum(monthData.totalTonCuoi)}</div><div className="l">Tổng tồn cuối kỳ</div></div>
          </div>
          <div className="card" style={{ padding: 0 }}>
            <div className="table-scroll">
              <table>
                <thead><tr><th>Kho</th><th>Mã SP</th><th>Tên SP</th><th>Nhóm</th><th className="right">Tồn đầu</th><th className="right">Nhập</th><th className="right">Xuất</th><th className="right">Tồn cuối</th></tr></thead>
                <tbody>
                  {pgMonth.pagedRows.map((r, i) => (
                    <tr key={i} className="clickable" onClick={() => setDrawerRow({ kind: 'month', item: r })} onDoubleClick={() => setDrawerRow({ kind: 'month', item: r })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                      <td className="mono">{r.invCode}</td><td className="mono"><b>{r.partCode}</b></td><td>{r.partName}</td><td>{r.partTypeName}</td>
                      <td className="right">{fmtNum(r.totalQtyInvBegin)}</td><td className="right">{fmtNum(r.totalQtyIn)}</td>
                      <td className="right">{fmtNum(r.totalQtyOut)}</td><td className="right"><b>{fmtNum(r.totalQtyInvEnd)}</b></td>
                    </tr>
                  ))}
                  {pgMonth.pagedRows.length === 0 && <tr><td colSpan={8} className="muted center" style={{ padding: 20 }}>Không có dữ liệu kỳ này.</td></tr>}
                </tbody>
              </table>
            </div>
            <Pagination page={pgMonth.page} pageSize={pgMonth.pageSize} totalCount={pgMonth.totalCount} onPage={pgMonth.setPage} onPageSize={pgMonth.setPageSize} />
          </div>
        </>
      )}

      {tab === 'in' && (
        <div className="card" style={{ padding: 0 }}>
          <div style={{ padding: '12px 16px', borderBottom: '1px solid var(--line)', display: 'flex', justifyContent: 'space-between' }}>
            <b>Tổng hợp nhập kho ({inRows.length} dòng)</b>
            <span className="pill">Tổng SL nhập: <b>{fmtNum(inData.totalQtyIn)}</b></span>
          </div>
          <div className="table-scroll">
            <table>
              <thead><tr><th>Kho</th><th>Đơn vị</th><th>Mã SP</th><th>Tên SP</th><th className="right">Tổng SL nhập</th></tr></thead>
              <tbody>
                {pgIn.pagedRows.map((r, i) => (
                  <tr key={i} className="clickable" onClick={() => setDrawerRow({ kind: 'in', item: r })} onDoubleClick={() => setDrawerRow({ kind: 'in', item: r })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                    <td className="mono">{r.invCode}</td><td className="mono">{r.dlCode}</td><td className="mono"><b>{r.partCode}</b></td><td>{r.partName}</td><td className="right"><b>{fmtNum(r.totalQtyIn)}</b></td>
                  </tr>
                ))}
                {pgIn.pagedRows.length === 0 && <tr><td colSpan={5} className="muted center" style={{ padding: 20 }}>Không có dữ liệu.</td></tr>}
              </tbody>
            </table>
          </div>
          <Pagination page={pgIn.page} pageSize={pgIn.pageSize} totalCount={pgIn.totalCount} onPage={pgIn.setPage} onPageSize={pgIn.setPageSize} />
        </div>
      )}

      {tab === 'out' && (
        <div className="card" style={{ padding: 0 }}>
          <div style={{ padding: '12px 16px', borderBottom: '1px solid var(--line)', display: 'flex', justifyContent: 'space-between' }}>
            <b>Tổng hợp xuất kho ({outRows.length} dòng)</b>
            <span className="pill">Tổng SL xuất: <b>{fmtNum(outData.totalQtyOut)}</b></span>
          </div>
          <div className="table-scroll">
            <table>
              <thead><tr><th>Kho</th><th>Mã ĐL</th><th>Tên đại lý</th><th>Mã SP</th><th>Tên SP</th><th className="right">Tổng SL xuất</th></tr></thead>
              <tbody>
                {pgOut.pagedRows.map((r, i) => (
                  <tr key={i} className="clickable" onClick={() => setDrawerRow({ kind: 'out', item: r })} onDoubleClick={() => setDrawerRow({ kind: 'out', item: r })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                    <td className="mono">{r.invCode}</td><td className="mono">{r.agentCode}</td><td>{r.agentName}</td><td className="mono"><b>{r.partCode}</b></td><td>{r.partName}</td><td className="right"><b>{fmtNum(r.totalQtyOut)}</b></td>
                  </tr>
                ))}
                {pgOut.pagedRows.length === 0 && <tr><td colSpan={6} className="muted center" style={{ padding: 20 }}>Không có dữ liệu.</td></tr>}
              </tbody>
            </table>
          </div>
          <Pagination page={pgOut.page} pageSize={pgOut.pageSize} totalCount={pgOut.totalCount} onPage={pgOut.setPage} onPageSize={pgOut.setPageSize} />
        </div>
      )}

      {tab === 'tx' && (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-scroll">
            <table>
              <thead><tr><th>STT</th><th>Kho</th><th>Mã SP</th><th className="right">Δ OK</th><th className="right">Δ Plan</th><th>Nghiệp vụ</th><th>Chứng từ</th><th>Thời gian</th></tr></thead>
              <tbody>
                {pgTx.pagedRows.map((t) => (
                  <tr key={t.id} className="clickable" onClick={() => setDrawerRow({ kind: 'tx', item: t })} onDoubleClick={() => setDrawerRow({ kind: 'tx', item: t })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                    <td className="mono">{t.autoId}</td><td className="mono">{t.invCode}</td><td className="mono"><b>{t.partCode}</b></td>
                    <td className="right" style={{ color: t.qtyChTotalOK >= 0 ? 'var(--success)' : 'var(--danger)' }}>{t.qtyChTotalOK > 0 ? `+${t.qtyChTotalOK}` : t.qtyChTotalOK}</td>
                    <td className="right">{t.qtyPlanChTotal > 0 ? `+${t.qtyPlanChTotal}` : t.qtyPlanChTotal}</td>
                    <td className="mono" style={{ fontSize: 12 }}>{t.functionName}</td>
                    <td className="mono">{t.refCode00 || '—'}</td>
                    <td style={{ fontSize: 12 }}>{t.createDTimeSv}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pagination page={pgTx.page} pageSize={pgTx.pageSize} totalCount={pgTx.totalCount} onPage={pgTx.setPage} onPageSize={pgTx.setPageSize} />
        </div>
      )}

      {drawerRow && (
        <DetailDrawer
          title={`Chi tiết Báo cáo · ${drawerRow.item.partCode}`}
          subtitle={drawerRow.item.partName || `Kho ${drawerRow.item.invCode}`}
          badge={<Badge text={drawerRow.kind === 'tx' ? 'Sổ cái' : 'Tổng hợp'} css="primary" />}
          onClose={() => setDrawerRow(null)}
          footer={
            <>
              <button type="button" className="btn ghost sm" onClick={() => { setDrawerRow(null); nav('/serial-balance') }}>
                Xem Tồn kho Serial →
              </button>
              <button type="button" className="btn sm" onClick={() => { setPartCode(drawerRow.item.partCode || ''); setDrawerRow(null); switchTab('tx') }}>
                Lọc Sổ cái SP này
              </button>
            </>
          }
        >
          {drawerRow.kind === 'bal' && (
            <dl className="dl">
              <dt>Kho hàng</dt><dd className="mono">{drawerRow.item.invCode} · {drawerRow.item.invName}</dd>
              <dt>Sản phẩm</dt><dd><b className="mono">{drawerRow.item.partCode}</b> — {drawerRow.item.partName}</dd>
              <dt>Loại</dt><dd>{drawerRow.item.partType}</dd>
              <dt>Tổng tồn OK</dt><dd><b>{fmtNum(drawerRow.item.qtyTotalOK)}</b></dd>
              <dt>Khả dụng OK</dt><dd><b>{fmtNum(drawerRow.item.qtyAvailOK)}</b></dd>
              <dt>Tồn kế hoạch</dt><dd><b>{fmtNum(drawerRow.item.qtyPlanTotal)}</b></dd>
            </dl>
          )}
          {drawerRow.kind === 'month' && (
            <dl className="dl">
              <dt>Kho hàng</dt><dd className="mono">{drawerRow.item.invCode}</dd>
              <dt>Sản phẩm</dt><dd><b className="mono">{drawerRow.item.partCode}</b> — {drawerRow.item.partName}</dd>
              <dt>Nhóm</dt><dd>{drawerRow.item.partTypeName}</dd>
              <dt>Tồn đầu kỳ</dt><dd>{fmtNum(drawerRow.item.totalQtyInvBegin)}</dd>
              <dt>Tổng nhập trong kỳ</dt><dd style={{ color: 'var(--success)' }}>+{fmtNum(drawerRow.item.totalQtyIn)}</dd>
              <dt>Tổng xuất trong kỳ</dt><dd style={{ color: 'var(--warning)' }}>-{fmtNum(drawerRow.item.totalQtyOut)}</dd>
              <dt>Tồn cuối kỳ</dt><dd><b>{fmtNum(drawerRow.item.totalQtyInvEnd)}</b></dd>
            </dl>
          )}
          {drawerRow.kind === 'in' && (
            <dl className="dl">
              <dt>Kho nhập</dt><dd className="mono">{drawerRow.item.invCode}</dd>
              <dt>Đơn vị</dt><dd className="mono">{drawerRow.item.dlCode}</dd>
              <dt>Sản phẩm</dt><dd><b className="mono">{drawerRow.item.partCode}</b> — {drawerRow.item.partName}</dd>
              <dt>Tổng SL nhập</dt><dd><b>{fmtNum(drawerRow.item.totalQtyIn)}</b></dd>
            </dl>
          )}
          {drawerRow.kind === 'out' && (
            <dl className="dl">
              <dt>Kho xuất</dt><dd className="mono">{drawerRow.item.invCode}</dd>
              <dt>Đại lý nhận</dt><dd className="mono">{drawerRow.item.agentCode} — {drawerRow.item.agentName}</dd>
              <dt>Sản phẩm</dt><dd><b className="mono">{drawerRow.item.partCode}</b> — {drawerRow.item.partName}</dd>
              <dt>Tổng SL xuất</dt><dd><b>{fmtNum(drawerRow.item.totalQtyOut)}</b></dd>
            </dl>
          )}
          {drawerRow.kind === 'tx' && (
            <dl className="dl">
              <dt>Số thứ tự</dt><dd className="mono">{drawerRow.item.autoId}</dd>
              <dt>Kho</dt><dd className="mono">{drawerRow.item.invCode}</dd>
              <dt>Mã sản phẩm</dt><dd className="mono"><b>{drawerRow.item.partCode}</b></dd>
              <dt>Biến động OK</dt><dd>{drawerRow.item.qtyChTotalOK}</dd>
              <dt>Biến động Kế hoạch</dt><dd>{drawerRow.item.qtyPlanChTotal}</dd>
              <dt>Nghiệp vụ</dt><dd className="mono">{drawerRow.item.functionName}</dd>
              <dt>Chứng từ tham chiếu</dt><dd className="mono">{drawerRow.item.refCode00 || '—'}</dd>
              <dt>Thời gian ghi sổ</dt><dd>{drawerRow.item.createDTimeSv}</dd>
            </dl>
          )}
        </DetailDrawer>
      )}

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
      {picker === 'inv' && (
        <PickerModal
          title="Chọn Kho"
          items={invs}
          rowKey={(i) => i.invCode}
          columns={[{ label: 'Mã kho', key: 'invCode', mono: true }, { label: 'Tên kho', key: 'invName' }]}
          onSelect={(i) => { setInvCode(i.invCode); setPicker(null) }}
          onClose={() => setPicker(null)}
        />
      )}
      {picker === 'agent' && (
        <PickerModal
          title="Chọn Đại lý"
          items={agents}
          rowKey={(a) => a.agentCode}
          columns={[{ label: 'Mã ĐL', key: 'agentCode', mono: true }, { label: 'Tên đại lý', key: 'agentName' }]}
          onSelect={(a) => { setAgentCode(a.agentCode); setPicker(null) }}
          onClose={() => setPicker(null)}
        />
      )}

      {showUpsertMonth && (
        <UpsertBalanceMonthModal
          parts={parts}
          invs={invs}
          defaultMonth={fmonth}
          onClose={() => setShowUpsertMonth(false)}
          onSaved={(msg) => { setShowUpsertMonth(false); setFlash({ ok: true, text: msg }); runReport('month', true) }}
        />
      )}
    </>
  )
}

function UpsertBalanceMonthModal({ parts, invs, defaultMonth, onClose, onSaved }) {
  const [f, setF] = useState({
    invBalMonth: defaultMonth,
    invCode: invs[0]?.invCode || 'HUNGYEN',
    partCode: parts[0]?.partCode || 'SV-VG111',
    qtyInvBegin: 50,
    qtyIn: 20,
    qtyOut: 10,
    remark: 'Chốt tồn tháng'
  })
  const [err, setErr] = useState('')

  const save = async () => {
    try {
      const r = await api.upsertBalanceMonth({
        ...f,
        qtyInvBegin: Number(f.qtyInvBegin),
        qtyIn: Number(f.qtyIn),
        qtyOut: Number(f.qtyOut),
        lUBy: 'admin'
      })
      onSaved(`Đã chốt tồn tháng ${r.data.invBalMonth} cho ${r.data.partCode} (cuối kỳ: ${r.data.qtyInvEnd}).`)
    } catch (e) {
      setErr(e.message)
    }
  }

  return (
    <Modal title="Ghi / Chốt tồn kho tháng" onClose={onClose}>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="grid-2">
        <Field label="Tháng chốt"><input type="month" value={f.invBalMonth} onChange={(e) => setF({ ...f, invBalMonth: e.target.value })} /></Field>
        <Field label="Kho hàng">
          <select value={f.invCode} onChange={(e) => setF({ ...f, invCode: e.target.value })}>
            {invs.length > 0
              ? invs.map((i) => <option key={i.invCode} value={i.invCode}>{i.invCode}</option>)
              : <option value={f.invCode || 'HUNGYEN'}>{f.invCode || 'HUNGYEN'}</option>}
          </select>
        </Field>
        <Field label="Mã sản phẩm">
          <select value={f.partCode} onChange={(e) => setF({ ...f, partCode: e.target.value })}>
            {parts.length > 0
              ? parts.map((p) => <option key={p.partCode} value={p.partCode}>{p.partCode} — {p.partName}</option>)
              : <option value={f.partCode || ''}>{f.partCode || 'Chưa có sản phẩm'}</option>}
          </select>
        </Field>
        <Field label="Tồn đầu kỳ"><input type="number" value={f.qtyInvBegin} onChange={(e) => setF({ ...f, qtyInvBegin: e.target.value })} /></Field>
        <Field label="SL Nhập"><input type="number" value={f.qtyIn} onChange={(e) => setF({ ...f, qtyIn: e.target.value })} /></Field>
        <Field label="SL Xuất"><input type="number" value={f.qtyOut} onChange={(e) => setF({ ...f, qtyOut: e.target.value })} /></Field>
      </div>
      <Field label="Ghi chú"><input value={f.remark} onChange={(e) => setF({ ...f, remark: e.target.value })} /></Field>
      <div style={{ marginTop: 14, textAlign: 'right' }}>
        <button type="button" className="btn" onClick={save}>Lưu chốt tồn tháng</button>
      </div>
    </Modal>
  )
}

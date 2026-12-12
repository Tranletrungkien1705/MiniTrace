import React, { useCallback, useEffect, useRef, useState } from 'react'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { api, fmtDateTime, fmtNum } from '../api'
import { Badge, Field, Flash, Modal, Pagination, ROW } from '../components/Ui'
import { Icon } from '../components/EnterprisePrimitives'
import { useVinaPageExport } from '../vinacore-ui/index.js'

const STATUS_BADGE = {
  APPROVED: 'success',
  VERIFIED: 'success',
  RECEIVED: 'success',
  CLOSED: 'success',
  CONTAINED: 'info',
  ARRIVED: 'info',
  IN_TRANSIT: 'warning',
  SUBMITTED: 'warning',
  PENDING: 'warning',
  OPEN: 'warning',
  REJECTED: 'danger',
  SUSPENDED: 'danger',
  DRAFT: 'secondary'
}

export default function SupplierPortalPage() {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const qTab = searchParams.get('tab')
  const [tab, setTab] = useState(() => (['suppliers', 'lots', 'asns', 'recalls', 'invbal'].includes(qTab) ? qTab : 'suppliers'))
  const [flash, setFlash] = useState(null)
  const [pendingBal, setPendingBal] = useState({ periods: [], items: [], pendingPeriodCount: 0, pendingLineCount: 0 })

  useEffect(() => {
    if (qTab && ['suppliers', 'lots', 'asns', 'recalls', 'invbal'].includes(qTab)) {
      setTab(qTab)
    }
  }, [qTab])
  const [summary, setSummary] = useState(null)
  const [q, setQ] = useState('')
  const [statusFilter, setStatusFilter] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [rows, setRows] = useState([])
  const [totalCount, setTotalCount] = useState(0)
  const [loading, setLoading] = useState(false)

  // Modal state
  const [supModal, setSupModal] = useState(null)
  const [lotModal, setLotModal] = useState(null)
  const [asnModal, setAsnModal] = useState(null)
  const [recallModal, setRecallModal] = useState(null)
  const [respondModal, setRespondModal] = useState(null)

  const loadSummary = useCallback(async () => {
    try {
      const { data } = await api.supplierSummary()
      setSummary(data)
    } catch { /* ignore initial */ }
  }, [])

  const loadData = useCallback(async () => {
    setLoading(true)
    try {
      if (tab === 'invbal') {
        const { data } = await api.apprInvBalPending()
        setPendingBal(data || { periods: [], items: [], pendingPeriodCount: 0, pendingLineCount: 0 })
        setRows(data?.items || [])
        setTotalCount((data?.items || []).length)
        return
      }
      const params = { q, status: statusFilter, page, pageSize }
      const fn =
        tab === 'suppliers' ? api.suppliers :
        tab === 'lots' ? api.supplierLots :
        tab === 'asns' ? api.supplierAsns :
        api.supplierRecalls
      const { data } = await fn(params)
      setRows(data.items || [])
      setTotalCount(data.totalCount || 0)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }, [tab, q, statusFilter, page, pageSize])

  useEffect(() => { loadSummary() }, [loadSummary])
  useEffect(() => { loadData() }, [loadData])

  const switchTab = (next) => {
    setTab(next)
    setQ('')
    setStatusFilter('')
    setPage(1)
  }

  const refreshAll = async (msg) => {
    if (msg) setFlash(msg)
    await Promise.all([loadSummary(), loadData()])
  }

  const handleSaveSupplier = async (e) => {
    e.preventDefault()
    try {
      const { data } = supModal.isEdit
        ? await api.updateSupplier(supModal.supCode, supModal)
        : await api.createSupplier(supModal)
      setSupModal(null)
      await refreshAll({ ok: true, text: data.message })
    } catch (err) { setFlash({ ok: false, text: err.message }) }
  }

  const handleSaveLot = async (e) => {
    e.preventDefault()
    try {
      const { data } = await api.submitSupplierLot({ ...lotModal, quantity: Number(lotModal.quantity) || 1 })
      setLotModal(null)
      await refreshAll({ ok: true, text: data.message })
    } catch (err) { setFlash({ ok: false, text: err.message }) }
  }

  const handleSaveAsn = async (e) => {
    e.preventDefault()
    try {
      const { data } = await api.createSupplierAsn({ ...asnModal, shippedQty: Number(asnModal.shippedQty) || 0 })
      setAsnModal(null)
      await refreshAll({ ok: true, text: data.message })
    } catch (err) { setFlash({ ok: false, text: err.message }) }
  }

  const handleSaveRecall = async (e) => {
    e.preventDefault()
    try {
      const { data } = await api.createSupplierRecall({
        ...recallModal,
        affectedQty: Number(recallModal.affectedQty) || 0,
        quarantinedQty: Number(recallModal.quarantinedQty) || 0
      })
      setRecallModal(null)
      await refreshAll({ ok: true, text: data.message })
    } catch (err) { setFlash({ ok: false, text: err.message }) }
  }

  const handleRespondRecall = async (e) => {
    e.preventDefault()
    try {
      const { data } = await api.respondSupplierRecall(respondModal.id, {
        quarantinedQty: Number(respondModal.quarantinedQty) || 0,
        correctiveAction: respondModal.correctiveAction,
        evidenceDoc: respondModal.evidenceDoc,
        status: respondModal.status,
        respondedBy: respondModal.respondedBy
      })
      setRespondModal(null)
      await refreshAll({ ok: true, text: data.message })
    } catch (err) { setFlash({ ok: false, text: err.message }) }
  }

  const supExportRef = useRef(null)
  supExportRef.current = () => {
    if (tab === 'lots') {
      return {
        title: 'Cổng NCC — Danh sách Khai báo Lô & CoA/CoO',
        subtitle: `Tổng số dòng: ${totalCount}`,
        fileName: 'MiniTrace-NCC-LoCoA',
        headers: ['Mã HS', 'Mã NCC', 'Mã SP', 'Số lô', 'Số lượng', 'CoA', 'Trạng thái'],
        rows: rows.map(l => [l.submissionNo, l.supCode, l.partCode, l.lotNo, l.quantity, l.coaRefNo || l.coaFileName || '', l.approvalStatus])
      }
    }
    if (tab === 'asns') {
      return {
        title: 'Cổng NCC — Vận đơn Giao hàng ASN Tracking',
        subtitle: `Tổng số dòng: ${totalCount}`,
        fileName: 'MiniTrace-NCC-ASN',
        headers: ['Số ASN', 'Mã NCC', 'Mã HS Lô', 'Kho đích', 'SL Giao', 'SL Nhận', 'Dự kiến đến', 'Trạng thái'],
        rows: rows.map(a => [a.asnNo, a.supCode, a.submissionNo, a.invCode, a.shippedQty, a.receivedQty, a.expectedArrival || '', a.status])
      }
    }
    if (tab === 'recalls') {
      return {
        title: 'Cổng NCC — Phản hồi Thu hồi Lô',
        subtitle: `Tổng số dòng: ${totalCount}`,
        fileName: 'MiniTrace-NCC-ThuHoi',
        headers: ['Mã phản hồi', 'Lệnh thu hồi', 'Mã NCC', 'Số lô', 'Ảnh hưởng', 'Cách ly', 'Trạng thái'],
        rows: rows.map(r => [r.responseNo, r.recallRefNo, r.supCode, r.lotNo, r.affectedQty, r.quarantinedQty, r.status])
      }
    }
    return {
      title: 'Cổng NCC — Danh sách Nhà cung cấp & Onboarding',
      subtitle: `Tổng số NCC: ${totalCount}`,
      fileName: 'MiniTrace-NCC-Suppliers',
      headers: ['Mã NCC', 'Tên Nhà cung cấp', 'Loại', 'MST', 'Chứng chỉ ISO', 'Trạng thái'],
      rows: rows.map(s => [s.supCode, s.supName, s.supType, s.taxCode || '', s.certIso || '', s.onboardingStatus])
    }
  }

  useVinaPageExport({
    onExcel: () => api.exportTableExcel(supExportRef.current()).catch(e => setFlash({ ok: false, text: e.message })),
    onPdf: () => api.exportTablePdf(supExportRef.current()).catch(e => setFlash({ ok: false, text: e.message }))
  }, [])

  return (
    <div>
      <div className="card-header-row" style={{ borderBottom: 'none', paddingBottom: 0 }}>
        <div>
          <h1>Cổng Nhà cung cấp &amp; Duyệt Tồn kho (bizSupplier.web · ApprInvBal)</h1>
          <div className="muted">Quản trị Onboarding Nhà cung cấp · Khai báo Lô &amp; CoA/CoO · Đơn giao hàng ASN · Phản hồi Thu hồi &amp; Duyệt đối soát tồn kho tem/lô</div>
        </div>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <button
            type="button"
            className="btn sm"
            onClick={() => {
              if (tab === 'suppliers') setSupModal({ supCode: '', supType: 'MATERIAL', supName: '', taxCode: '', address: '', contactName: '', contactPhone: '', contactEmail: '', certIso: 'ISO 9001:2015', remark: '' })
              else if (tab === 'lots') setLotModal({ supCode: 'NCC-DONGTHAP', partCode: 'SV-VG111', lotNo: '', productionDate: '2026-06-20', expiryDate: '2031-06-20', quantity: 500, unitCode: 'CAI', coaFileName: '', coaRefNo: '', cooFileName: '', cooOriginCountry: 'Việt Nam', remark: '' })
              else if (tab === 'asns') setAsnModal({ supCode: 'NCC-DONGTHAP', submissionNo: 'LOTSUB-2026-001', invCode: 'HUNGYEN', carrierName: '', vehiclePlate: '', trackingNo: '', expectedArrival: '2026-06-25', shippedQty: 200, remark: '' })
              else setRecallModal({ recallRefNo: 'THU-2026-001', supCode: 'NCC-MENVIET', lotNo: '', partCode: 'SU-V199', affectedQty: 10, quarantinedQty: 0, correctiveAction: '', evidenceDoc: '', status: 'OPEN' })
            }}
          >
            + {tab === 'suppliers' ? 'Thêm NCC' : tab === 'lots' ? 'Khai báo Lô & CoA' : tab === 'asns' ? 'Tạo Vận đơn ASN' : 'Tạo Lệnh Thu hồi NCC'}
          </button>
        </div>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {summary && (
        <div className="kpi-grid">
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Nhà cung cấp</span><span className="kpi-icon"><Icon name="building" size={16} /></span></div>
            <div className="kpi-val">{fmtNum(summary.totalSuppliers)}</div>
            <div className="kpi-sub"><span>Đã duyệt: <b>{summary.approvedSuppliers}</b></span><span className="delta-up">Chờ duyệt: {summary.pendingSuppliers}</span></div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Hồ sơ Lô &amp; CoA/CoO</span><span className="kpi-icon"><Icon name="layers" size={16} /></span></div>
            <div className="kpi-val">{fmtNum(summary.totalLots)}</div>
            <div className="kpi-sub"><span>Đạt CoA/CoO: <b>{summary.verifiedLots}</b></span><span>Chờ KCS: {summary.pendingLots}</span></div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Vận đơn ASN đang giao</span><span className="kpi-icon"><Icon name="car" size={16} /></span></div>
            <div className="kpi-val">{fmtNum(summary.inTransitAsns)}</div>
            <div className="kpi-sub"><span>Tổng vận đơn: <b>{summary.totalAsns}</b></span><span>Đồng bộ TraceUnit</span></div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Phản hồi Thu hồi mở</span><span className="kpi-icon"><Icon name="shield" size={16} /></span></div>
            <div className="kpi-val" style={{ color: summary.openRecalls > 0 ? 'var(--warn)' : 'var(--ok)' }}>{fmtNum(summary.openRecalls)}</div>
            <div className="kpi-sub"><span>Cảnh báo NCC cần xử lý</span></div>
          </div>
        </div>
      )}

      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'suppliers' ? 'active' : ''}`} onClick={() => switchTab('suppliers')}>1. Nhà cung cấp &amp; Onboarding</button>
        <button type="button" className={`tab-btn ${tab === 'lots' ? 'active' : ''}`} onClick={() => switchTab('lots')}>2. Khai báo Lô &amp; CoA/CoO</button>
        <button type="button" className={`tab-btn ${tab === 'asns' ? 'active' : ''}`} onClick={() => switchTab('asns')}>3. Đơn hàng &amp; Giao hàng ASN</button>
        <button type="button" className={`tab-btn ${tab === 'recalls' ? 'active' : ''}`} onClick={() => switchTab('recalls')}>4. Phản hồi Thu hồi Lô</button>
        <button type="button" className={`tab-btn ${tab === 'invbal' ? 'active' : ''}`} onClick={() => switchTab('invbal')}>5. Duyệt Tồn kho</button>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Tìm kiếm</label>
          <input value={q} onChange={(e) => { setQ(e.target.value); setPage(1) }} placeholder="Mã NCC, số lô, mã vận đơn, mã SP..." />
        </div>
        <div className="f-item" style={{ maxWidth: 210 }}>
          <label>Trạng thái</label>
          <select value={statusFilter} onChange={(e) => { setStatusFilter(e.target.value); setPage(1) }}>
            <option value="">— Tất cả —</option>
            {tab === 'suppliers' && <>
              <option value="APPROVED">APPROVED (Đã duyệt)</option>
              <option value="SUBMITTED">SUBMITTED (Chờ duyệt)</option>
              <option value="SUSPENDED">SUSPENDED (Tạm ngưng)</option>
            </>}
            {tab === 'lots' && <>
              <option value="PENDING">PENDING (Chờ kiểm)</option>
              <option value="VERIFIED">VERIFIED (Đạt CoA/CoO)</option>
              <option value="REJECTED">REJECTED (Từ chối)</option>
            </>}
            {tab === 'asns' && <>
              <option value="IN_TRANSIT">IN_TRANSIT (Đang vận chuyển)</option>
              <option value="ARRIVED">ARRIVED (Đã đến cổng)</option>
              <option value="RECEIVED">RECEIVED (Đã nhập kho)</option>
            </>}
            {tab === 'recalls' && <>
              <option value="OPEN">OPEN (Mở)</option>
              <option value="CONTAINED">CONTAINED (Đã cách ly)</option>
              <option value="CLOSED">CLOSED (Hoàn tất)</option>
            </>}
          </select>
        </div>
        <button type="button" className="btn ghost sm" onClick={() => { setQ(''); setStatusFilter(''); setPage(1) }}>Xóa lọc</button>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          {tab === 'suppliers' && (
            <table>
              <thead>
                <tr>
                  <th>Mã NCC</th><th>Tên Nhà cung cấp</th><th>Loại</th><th>Mã số thuế</th><th>Chứng chỉ ISO</th><th>Liên hệ</th><th>Trạng thái</th><th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((s) => (
                  <tr key={s.id} {...ROW}>
                    <td className="mono"><b>{s.supCode}</b></td>
                    <td><div><b>{s.supName}</b></div><div className="muted">{s.address || '—'}</div></td>
                    <td><Badge text={s.supType} css="secondary" /></td>
                    <td className="mono">{s.taxCode || '—'}</td>
                    <td>{s.certIso || '—'}</td>
                    <td><div>{s.contactName || '—'}</div><div className="muted">{s.contactPhone || s.contactEmail || ''}</div></td>
                    <td><Badge text={s.onboardingStatus} css={STATUS_BADGE[s.onboardingStatus]} /></td>
                    <td className="right">
                      <div style={{ display: 'inline-flex', gap: 6 }}>
                        <button type="button" className="btn xs ghost" onClick={() => setSupModal({ ...s, isEdit: true })}>Sửa</button>
                        {s.onboardingStatus !== 'APPROVED' ? (
                          <button type="button" className="btn xs success" onClick={() => api.approveSupplier(s.supCode, false).then(r => refreshAll({ ok: true, text: r.data.message })).catch(e => setFlash({ ok: false, text: e.message }))}>Duyệt</button>
                        ) : (
                          <button type="button" className="btn xs warning" onClick={() => api.approveSupplier(s.supCode, true).then(r => refreshAll({ ok: true, text: r.data.message })).catch(e => setFlash({ ok: false, text: e.message }))}>Ngưng</button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
                {rows.length === 0 && !loading && <tr><td colSpan={8} className="center muted">Chưa có nhà cung cấp nào.</td></tr>}
              </tbody>
            </table>
          )}

          {tab === 'lots' && (
            <table data-no-row-detail="true">
              <thead>
                <tr>
                  <th>Mã hồ sơ</th><th>Nhà cung cấp</th><th>Sản phẩm</th><th>Số lô</th><th className="right">Số lượng</th><th>CoA / CoO</th><th>Trạng thái</th><th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((l) => (
                  <tr
                    key={l.id}
                    className="clickable"
                    onClick={() => navigate(`/supplier-portal/lots/${l.id}`)}
                    onDoubleClick={() => navigate(`/supplier-portal/lots/${l.id}`)}
                    title="Nhấp để mở hồ sơ Lô & CoA/CoO toàn trang"
                    style={{ cursor: 'pointer' }}
                  >
                    <td className="mono"><b>{l.submissionNo}</b></td>
                    <td><div className="mono">{l.supCode}</div><div className="muted">{l.supName}</div></td>
                    <td><div className="mono">{l.partCode}</div><div className="muted">{l.partName}</div></td>
                    <td className="mono"><b>{l.lotNo}</b><div className="muted">SX: {l.productionDate}</div></td>
                    <td className="right tnum"><b>{fmtNum(l.quantity)}</b> {l.unitCode}</td>
                    <td><div>CoA: {l.coaFileName || '—'} ({l.coaRefNo || '—'})</div><div className="muted">CoO: {l.cooFileName || '—'} · {l.cooOriginCountry || ''}</div></td>
                    <td><Badge text={l.approvalStatus} css={STATUS_BADGE[l.approvalStatus]} /></td>
                    <td className="right" onClick={(e) => e.stopPropagation()}>
                      <div style={{ display: 'inline-flex', gap: 6 }}>
                        <button type="button" className="btn xs ghost" onClick={() => navigate(`/supplier-portal/lots/${l.id}`)}>Chi tiết</button>
                        <button type="button" className="btn xs success" disabled={l.approvalStatus === 'VERIFIED'} onClick={() => api.verifySupplierLot(l.id, { approve: true, actor: 'kcs01' }).then(r => refreshAll({ ok: true, text: r.data.message })).catch(e => setFlash({ ok: false, text: e.message }))}>Duyệt CoA</button>
                        <button type="button" className="btn xs danger" disabled={l.approvalStatus === 'REJECTED'} onClick={() => api.verifySupplierLot(l.id, { approve: false, actor: 'kcs01', remark: 'Không đạt kiểm tra CoA/CoO' }).then(r => refreshAll({ ok: true, text: r.data.message })).catch(e => setFlash({ ok: false, text: e.message }))}>Từ chối</button>
                      </div>
                    </td>
                  </tr>
                ))}
                {rows.length === 0 && !loading && <tr><td colSpan={8} className="center muted">Chưa có hồ sơ lô khai báo.</td></tr>}
              </tbody>
            </table>
          )}

          {tab === 'asns' && (
            <table data-no-row-detail="true">
              <thead>
                <tr>
                  <th>Số ASN</th><th>NCC / Hồ sơ Lô</th><th>Kho đích</th><th>Vận chuyển / BKS</th><th className="right">SL Giao / Nhận</th><th>Dự kiến đến</th><th>Trạng thái</th><th className="right">Cập nhật chặng</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((a) => (
                  <tr
                    key={a.id}
                    className="clickable"
                    onClick={() => navigate(`/supplier-portal/asn/${a.id}`)}
                    onDoubleClick={() => navigate(`/supplier-portal/asn/${a.id}`)}
                    title="Nhấp để mở chi tiết vận đơn ASN toàn trang"
                    style={{ cursor: 'pointer' }}
                  >
                    <td className="mono"><b>{a.asnNo}</b></td>
                    <td><div className="mono">{a.supCode}</div><div className="muted">{a.submissionNo}</div></td>
                    <td className="mono">{a.invCode}</td>
                    <td><div>{a.carrierName || '—'} · {a.vehiclePlate || '—'}</div><div className="muted">Tracking: {a.trackingNo || '—'}</div></td>
                    <td className="right tnum"><b>{fmtNum(a.shippedQty)}</b> / {fmtNum(a.receivedQty)}</td>
                    <td>{a.expectedArrival || '—'}</td>
                    <td><Badge text={a.status} css={STATUS_BADGE[a.status]} /></td>
                    <td className="right" onClick={(e) => e.stopPropagation()}>
                      <div style={{ display: 'inline-flex', gap: 6 }}>
                        <button type="button" className="btn xs ghost" onClick={() => navigate(`/supplier-portal/asn/${a.id}`)}>Chi tiết</button>
                        <button type="button" className="btn xs ghost" disabled={a.status === 'ARRIVED' || a.status === 'RECEIVED'} onClick={() => api.updateSupplierAsnStatus(a.id, { status: 'ARRIVED', actor: 'gate' }).then(r => refreshAll({ ok: true, text: r.data.message })).catch(e => setFlash({ ok: false, text: e.message }))}>Đã đến</button>
                        <button type="button" className="btn xs success" disabled={a.status === 'RECEIVED'} onClick={() => api.updateSupplierAsnStatus(a.id, { status: 'RECEIVED', receivedQty: a.shippedQty, actor: 'wh-admin' }).then(r => refreshAll({ ok: true, text: r.data.message })).catch(e => setFlash({ ok: false, text: e.message }))}>Đã nhận kho</button>
                      </div>
                    </td>
                  </tr>
                ))}
                {rows.length === 0 && !loading && <tr><td colSpan={8} className="center muted">Chưa có vận đơn ASN.</td></tr>}
              </tbody>
            </table>
          )}

          {tab === 'recalls' && (
            <table data-no-row-detail="true">
              <thead>
                <tr>
                  <th>Mã phản hồi</th><th>Lệnh thu hồi</th><th>NCC / Lô</th><th className="right">SL Ảnh hưởng / Cách ly</th><th>Biện pháp khắc phục</th><th>Trạng thái</th><th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((r) => (
                  <tr
                    key={r.id}
                    className="clickable"
                    onClick={() => navigate(`/supplier-portal/recalls/${r.id}`)}
                    onDoubleClick={() => navigate(`/supplier-portal/recalls/${r.id}`)}
                    title="Nhấp để mở chi tiết phản hồi thu hồi NCC toàn trang"
                    style={{ cursor: 'pointer' }}
                  >
                    <td className="mono"><b>{r.responseNo}</b></td>
                    <td className="mono">{r.recallRefNo}</td>
                    <td><div className="mono">{r.supCode} · {r.partCode}</div><div className="muted">Lô: {r.lotNo}</div></td>
                    <td className="right tnum">{fmtNum(r.affectedQty)} / <b>{fmtNum(r.quarantinedQty)}</b></td>
                    <td><div>{r.correctiveAction}</div><div className="muted">Chứng từ: {r.evidenceDoc || '—'} · {fmtDateTime(r.respondedAtUtc)}</div></td>
                    <td><Badge text={r.status} css={STATUS_BADGE[r.status]} /></td>
                    <td className="right" onClick={(e) => e.stopPropagation()}>
                      <div style={{ display: 'inline-flex', gap: 6 }}>
                        <button type="button" className="btn xs ghost" onClick={() => navigate(`/supplier-portal/recalls/${r.id}`)}>Chi tiết</button>
                        <button type="button" className="btn xs primary" onClick={() => setRespondModal({ ...r })}>Phản hồi / Cách ly</button>
                      </div>
                    </td>
                  </tr>
                ))}
                {rows.length === 0 && !loading && <tr><td colSpan={7} className="center muted">Chưa có yêu cầu phản hồi thu hồi nào.</td></tr>}
              </tbody>
            </table>
          )}

          {tab === 'invbal' && (
            <table data-no-row-detail="true">
              <thead>
                <tr>
                  <th>Kỳ đối soát</th><th>Kho</th><th>Mã SP</th><th className="right">Tồn sổ</th><th className="right">Quét Serial</th><th className="right">Chênh lệch</th><th>Đánh giá</th><th className="right">Phê duyệt / Từ chối</th>
                </tr>
              </thead>
              <tbody>
                {(pendingBal.items || []).map((l) => {
                  const detailPath = `/inv-bal-approval/${l.id}?period=${encodeURIComponent(l.periodCode)}`
                  return (
                    <tr
                      key={l.id}
                      className="clickable"
                      onClick={() => navigate(detailPath)}
                      onDoubleClick={() => navigate(detailPath)}
                      title="Nhấp để mở chi tiết Đối soát Tồn kho toàn trang"
                      style={{ cursor: 'pointer' }}
                    >
                      <td className="mono"><b>{l.periodCode}</b></td>
                      <td className="mono">{l.invCode}</td>
                      <td><div className="mono">{l.partCode}</div><div className="muted">{l.partName}</div></td>
                      <td className="right tnum">{fmtNum(l.systemEndQty)}</td>
                      <td className="right tnum">{fmtNum(l.scannedSerialQty)}</td>
                      <td className="right tnum" style={{ color: Math.abs(l.varianceQty) > 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 700 }}>{fmtNum(l.varianceQty)}</td>
                      <td><Badge text={l.resolved ? 'APPROVED' : l.varianceStatus} css={l.resolved ? 'success' : 'warning'} /></td>
                      <td className="right" onClick={(e) => e.stopPropagation()}>
                        <div style={{ display: 'inline-flex', gap: 6 }}>
                          <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                          <button type="button" className="btn xs success" onClick={() => api.apprInvBalApprove(l.id, { actor: 'admin', note: 'Duyệt tồn kho từ Cổng NCC' }, 'line').then(r => refreshAll({ ok: true, text: r.data.message })).catch(e => setFlash({ ok: false, text: e.message }))}>Duyệt</button>
                          <button type="button" className="btn xs danger" onClick={() => api.apprInvBalReject(l.id, { actor: 'admin', reason: 'Yêu cầu kiểm kê lại' }, 'line').then(r => refreshAll({ ok: true, text: r.data.message })).catch(e => setFlash({ ok: false, text: e.message }))}>Từ chối</button>
                        </div>
                      </td>
                    </tr>
                  )
                })}
                {(pendingBal.items || []).length === 0 && !loading && <tr><td colSpan={8} className="center muted">Không có dòng tồn kho chờ duyệt.</td></tr>}
              </tbody>
            </table>
          )}
        </div>
        <Pagination page={page} pageSize={pageSize} totalCount={totalCount} onPage={setPage} onPageSize={(ps) => { setPageSize(ps); setPage(1) }} />
      </div>

      {supModal && (
        <Modal title={supModal.isEdit ? `Cập nhật NCC ${supModal.supCode}` : 'Tiếp nhận Nhà cung cấp mới'} onClose={() => setSupModal(null)} wide>
          <form onSubmit={handleSaveSupplier} className="form-grid">
            <Field label="Mã NCC *"><input required disabled={supModal.isEdit} value={supModal.supCode} onChange={e => setSupModal({ ...supModal, supCode: e.target.value })} placeholder="NCC-ABC" /></Field>
            <Field label="Tên Nhà cung cấp *"><input required value={supModal.supName} onChange={e => setSupModal({ ...supModal, supName: e.target.value })} /></Field>
            <Field label="Phân loại">
              <select value={supModal.supType} onChange={e => setSupModal({ ...supModal, supType: e.target.value })}>
                <option value="MATERIAL">MATERIAL (Nguyên vật liệu)</option>
                <option value="PACKAGING">PACKAGING (Bao bì / Tem)</option>
                <option value="OEM">OEM (Gia công thành phẩm)</option>
                <option value="LOGISTICS">LOGISTICS (Vận tải)</option>
              </select>
            </Field>
            <Field label="Mã số thuế"><input value={supModal.taxCode || ''} onChange={e => setSupModal({ ...supModal, taxCode: e.target.value })} /></Field>
            <Field label="Chứng chỉ chất lượng (ISO/FSC)"><input value={supModal.certIso || ''} onChange={e => setSupModal({ ...supModal, certIso: e.target.value })} /></Field>
            <Field label="Người liên hệ"><input value={supModal.contactName || ''} onChange={e => setSupModal({ ...supModal, contactName: e.target.value })} /></Field>
            <Field label="Điện thoại"><input value={supModal.contactPhone || ''} onChange={e => setSupModal({ ...supModal, contactPhone: e.target.value })} /></Field>
            <Field label="Email"><input value={supModal.contactEmail || ''} onChange={e => setSupModal({ ...supModal, contactEmail: e.target.value })} /></Field>
            <Field label="Địa chỉ" style={{ gridColumn: '1 / -1' }}><input value={supModal.address || ''} onChange={e => setSupModal({ ...supModal, address: e.target.value })} /></Field>
            <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 8 }}>
              <button type="button" className="btn gray" onClick={() => setSupModal(null)}>Hủy</button>
              <button type="submit" className="btn">Lưu hồ sơ NCC</button>
            </div>
          </form>
        </Modal>
      )}

      {lotModal && (
        <Modal title="Khai báo Lô hàng & Chứng từ CoA / CoO" onClose={() => setLotModal(null)} wide>
          <form onSubmit={handleSaveLot} className="form-grid">
            <Field label="Mã NCC *"><input required value={lotModal.supCode} onChange={e => setLotModal({ ...lotModal, supCode: e.target.value })} /></Field>
            <Field label="Mã Sản phẩm *"><input required value={lotModal.partCode} onChange={e => setLotModal({ ...lotModal, partCode: e.target.value })} /></Field>
            <Field label="Số lô SX *"><input required value={lotModal.lotNo} onChange={e => setLotModal({ ...lotModal, lotNo: e.target.value })} placeholder="LOT-2026-06" /></Field>
            <Field label="Ngày SX"><input value={lotModal.productionDate} onChange={e => setLotModal({ ...lotModal, productionDate: e.target.value })} /></Field>
            <Field label="Số lượng"><input type="number" min="1" value={lotModal.quantity} onChange={e => setLotModal({ ...lotModal, quantity: e.target.value })} /></Field>
            <Field label="ĐVT"><input value={lotModal.unitCode} onChange={e => setLotModal({ ...lotModal, unitCode: e.target.value })} /></Field>
            <Field label="File chứng nhận CoA"><input value={lotModal.coaFileName} onChange={e => setLotModal({ ...lotModal, coaFileName: e.target.value })} placeholder="CoA-Batch-01.pdf" /></Field>
            <Field label="Số tham chiếu CoA"><input value={lotModal.coaRefNo} onChange={e => setLotModal({ ...lotModal, coaRefNo: e.target.value })} /></Field>
            <Field label="File xuất xứ CoO"><input value={lotModal.cooFileName} onChange={e => setLotModal({ ...lotModal, cooFileName: e.target.value })} placeholder="CoO-VN.pdf" /></Field>
            <Field label="Quốc gia / Vùng xuất xứ"><input value={lotModal.cooOriginCountry} onChange={e => setLotModal({ ...lotModal, cooOriginCountry: e.target.value })} /></Field>
            <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 8 }}>
              <button type="button" className="btn gray" onClick={() => setLotModal(null)}>Hủy</button>
              <button type="submit" className="btn">Nộp hồ sơ Lô</button>
            </div>
          </form>
        </Modal>
      )}

      {asnModal && (
        <Modal title="Phát hành Vận đơn Giao hàng trước (ASN)" onClose={() => setAsnModal(null)} wide>
          <form onSubmit={handleSaveAsn} className="form-grid">
            <Field label="Mã NCC *"><input required value={asnModal.supCode} onChange={e => setAsnModal({ ...asnModal, supCode: e.target.value })} /></Field>
            <Field label="Mã hồ sơ Lô *"><input required value={asnModal.submissionNo} onChange={e => setAsnModal({ ...asnModal, submissionNo: e.target.value })} /></Field>
            <Field label="Kho nhận"><input value={asnModal.invCode} onChange={e => setAsnModal({ ...asnModal, invCode: e.target.value })} /></Field>
            <Field label="Đơn vị vận tải"><input value={asnModal.carrierName} onChange={e => setAsnModal({ ...asnModal, carrierName: e.target.value })} /></Field>
            <Field label="Biển số xe"><input value={asnModal.vehiclePlate} onChange={e => setAsnModal({ ...asnModal, vehiclePlate: e.target.value })} /></Field>
            <Field label="Mã vận đơn Tracking"><input value={asnModal.trackingNo} onChange={e => setAsnModal({ ...asnModal, trackingNo: e.target.value })} /></Field>
            <Field label="SL xuất giao"><input type="number" min="1" value={asnModal.shippedQty} onChange={e => setAsnModal({ ...asnModal, shippedQty: e.target.value })} /></Field>
            <Field label="Ngày dự kiến đến"><input value={asnModal.expectedArrival} onChange={e => setAsnModal({ ...asnModal, expectedArrival: e.target.value })} /></Field>
            <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 8 }}>
              <button type="button" className="btn gray" onClick={() => setAsnModal(null)}>Hủy</button>
              <button type="submit" className="btn">Phát hành ASN</button>
            </div>
          </form>
        </Modal>
      )}

      {recallModal && (
        <Modal title="Gửi Yêu cầu Thu hồi tới Nhà cung cấp" onClose={() => setRecallModal(null)}>
          <form onSubmit={handleSaveRecall} className="form-grid">
            <Field label="Mã lệnh thu hồi *"><input required value={recallModal.recallRefNo} onChange={e => setRecallModal({ ...recallModal, recallRefNo: e.target.value })} /></Field>
            <Field label="Mã NCC *"><input required value={recallModal.supCode} onChange={e => setRecallModal({ ...recallModal, supCode: e.target.value })} /></Field>
            <Field label="Số lô thu hồi *"><input required value={recallModal.lotNo} onChange={e => setRecallModal({ ...recallModal, lotNo: e.target.value })} /></Field>
            <Field label="Mã SP"><input value={recallModal.partCode} onChange={e => setRecallModal({ ...recallModal, partCode: e.target.value })} /></Field>
            <Field label="SL ảnh hưởng"><input type="number" min="0" value={recallModal.affectedQty} onChange={e => setRecallModal({ ...recallModal, affectedQty: e.target.value })} /></Field>
            <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 8 }}>
              <button type="button" className="btn gray" onClick={() => setRecallModal(null)}>Hủy</button>
              <button type="submit" className="btn">Gửi yêu cầu</button>
            </div>
          </form>
        </Modal>
      )}

      {respondModal && (
        <Modal title={`Phản hồi Thu hồi ${respondModal.responseNo}`} onClose={() => setRespondModal(null)}>
          <form onSubmit={handleRespondRecall} className="form-grid">
            <Field label="SL đã cách ly"><input type="number" min="0" value={respondModal.quarantinedQty} onChange={e => setRespondModal({ ...respondModal, quarantinedQty: e.target.value })} /></Field>
            <Field label="Trạng thái">
              <select value={respondModal.status} onChange={e => setRespondModal({ ...respondModal, status: e.target.value })}>
                <option value="ACKNOWLEDGED">ACKNOWLEDGED (Đã tiếp nhận)</option>
                <option value="CONTAINED">CONTAINED (Đã cách ly xong)</option>
                <option value="CLOSED">CLOSED (Hoàn tất thu hồi)</option>
              </select>
            </Field>
            <Field label="Chứng từ biên bản"><input value={respondModal.evidenceDoc || ''} onChange={e => setRespondModal({ ...respondModal, evidenceDoc: e.target.value })} /></Field>
            <Field label="Người phản hồi"><input value={respondModal.respondedBy || ''} onChange={e => setRespondModal({ ...respondModal, respondedBy: e.target.value })} /></Field>
            <Field label="Hành động khắc phục" style={{ gridColumn: '1 / -1' }}>
              <textarea rows={3} value={respondModal.correctiveAction || ''} onChange={e => setRespondModal({ ...respondModal, correctiveAction: e.target.value })} />
            </Field>
            <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 8 }}>
              <button type="button" className="btn gray" onClick={() => setRespondModal(null)}>Đóng</button>
              <button type="submit" className="btn success">Ghi nhận Phản hồi</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  )
}

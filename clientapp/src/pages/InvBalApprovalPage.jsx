import React, { useCallback, useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, fmtDateTime, fmtNum } from '../api'
import { Badge, Field, Flash, Modal, Pagination } from '../components/Ui'
import { Icon } from '../components/EnterprisePrimitives'
import { useVinaPageExport } from '../vinacore-ui/index.js'

const PERIOD_BADGE = {
  LOCKED: 'dark',
  APPROVED: 'success',
  RECONCILED: 'info',
  OPEN: 'warning',
  REJECTED: 'danger'
}

const VAR_BADGE = {
  MATCH: 'success',
  SURPLUS: 'warning',
  SHORTAGE: 'danger'
}

export default function InvBalApprovalPage() {
  const navigate = useNavigate()
  const [periods, setPeriods] = useState([])
  const [periodCode, setPeriodCode] = useState('')
  const [invCode, setInvCode] = useState('ALL')
  const [onlyVariance, setOnlyVariance] = useState(false)
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [lines, setLines] = useState([])
  const [header, setHeader] = useState(null)
  const [totalCount, setTotalCount] = useState(0)
  const [logs, setLogs] = useState([])
  const [tab, setTab] = useState('lines')
  const [flash, setFlash] = useState(null)
  const [resolveModal, setResolveModal] = useState(null)

  const loadPeriods = useCallback(async () => {
    const { data } = await api.approvalPeriods()
    setPeriods(data || [])
    if (!periodCode && data?.length > 0) setPeriodCode(data[0].periodCode)
  }, [periodCode])

  const loadDetails = useCallback(async () => {
    if (!periodCode) return
    try {
      const [{ data: lineData }, { data: logData }] = await Promise.all([
        api.approvalLines({ periodCode, invCode, onlyVariance: onlyVariance ? 'true' : 'false', q, page, pageSize }),
        api.approvalLogs(periodCode)
      ])
      setLines(lineData.items || [])
      setTotalCount(lineData.totalCount || 0)
      setHeader(lineData.summary || null)
      setLogs(logData || [])
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }, [periodCode, invCode, onlyVariance, q, page, pageSize])

  useEffect(() => { loadPeriods().catch(() => {}) }, [loadPeriods])
  useEffect(() => { loadDetails() }, [loadDetails])

  const runAction = async (fn, body) => {
    try {
      const { data } = await fn({ periodCode, invCode, actor: 'admin', ...body })
      setFlash({ ok: true, text: data.message })
      await Promise.all([loadPeriods(), loadDetails()])
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const handleResolveSubmit = async (e) => {
    e.preventDefault()
    try {
      const { data } = await api.resolveApprovalLine(resolveModal.id, {
        resolved: resolveModal.resolved,
        adjustmentNote: resolveModal.adjustmentNote
      })
      setResolveModal(null)
      setFlash({ ok: true, text: data.message })
      await loadDetails()
    } catch (err) {
      setFlash({ ok: false, text: err.message })
    }
  }

  const isLocked = header?.status === 'LOCKED'

  const approvalExportRef = useRef(null)
  approvalExportRef.current = { tab, periodCode, logs }

  useVinaPageExport({
    onExcel: () => {
      const cur = approvalExportRef.current
      if (cur.tab === 'logs') {
        return api.exportTableExcel({
          title: `Nhật ký Thực thi Job ApprInvBal (${cur.periodCode || 'Hiện tại'})`,
          subtitle: `${cur.logs.length} sự kiện`,
          fileName: `MiniTrace-ApprInvBal-Logs-${cur.periodCode || 'cur'}`,
          headers: ['Thời gian (UTC)', 'Hành động', 'Người thực hiện', 'Tóm tắt kết quả', 'Chi tiết'],
          rows: cur.logs.map(lg => [fmtDateTime(lg.createdAtUtc), lg.actionType, lg.actor, lg.summary, lg.detailText || ''])
        }).catch(e => setFlash({ ok: false, text: e.message }))
      }
      return api.exportApprovalExcel(cur.periodCode).catch(e => setFlash({ ok: false, text: e.message }))
    },
    onPdf: () => {
      const cur = approvalExportRef.current
      if (cur.tab === 'logs') {
        return api.exportTablePdf({
          title: `Nhật ký Thực thi Job ApprInvBal (${cur.periodCode || 'Hiện tại'})`,
          subtitle: `${cur.logs.length} sự kiện`,
          fileName: `MiniTrace-ApprInvBal-Logs-${cur.periodCode || 'cur'}`,
          headers: ['Thời gian (UTC)', 'Hành động', 'Người thực hiện', 'Tóm tắt kết quả', 'Chi tiết'],
          rows: cur.logs.map(lg => [fmtDateTime(lg.createdAtUtc), lg.actionType, lg.actor, lg.summary, lg.detailText || ''])
        }).catch(e => setFlash({ ok: false, text: e.message }))
      }
      return api.exportApprovalPdf(cur.periodCode).catch(e => setFlash({ ok: false, text: e.message }))
    }
  }, [])

  return (
    <div data-no-row-detail="true">
      <div className="card-header-row" style={{ borderBottom: 'none', paddingBottom: 0 }}>
        <div>
          <h1>Phê duyệt &amp; Chốt Tồn kho Định kỳ (ApprInvBal.Console)</h1>
          <div className="muted">Đối soát tự động Sổ tồn kho vs Tem Serial thực tế quét · Giải trình chênh lệch · Chốt InvBalanceMonthDtl &amp; Khóa kỳ</div>
        </div>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          {periodCode && (
            <button type="button" className="btn ghost sm" onClick={() => navigate(`/inv-bal-approval/${encodeURIComponent(periodCode)}`)}>
              Mở Phiếu Chốt kỳ →
            </button>
          )}
          <button type="button" className="btn sm" disabled={isLocked} onClick={() => runAction(api.reconcile ? api.reconcile : api.runReconciliation)}>
            Chạy Đối soát Engine
          </button>
          <button type="button" className="btn success sm" disabled={isLocked} onClick={() => runAction(api.approvePeriod)}>
            Phê duyệt Chốt kỳ
          </button>
          <button type="button" className="btn warning sm" disabled={isLocked || header?.status !== 'APPROVED'} onClick={() => runAction(api.lockPeriod)}>
            Khóa cứng (LOCK)
          </button>
          {header?.status === 'APPROVED' && (
            <button type="button" className="btn gray sm" onClick={() => runAction(api.reopenPeriod, { note: 'Mở lại kiểm kê bổ sung' })}>
              Mở lại kỳ
            </button>
          )}
        </div>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Kỳ chốt tồn kho</span><span className="kpi-icon"><Icon name="dashboard" size={16} /></span></div>
          <div className="kpi-val">{header?.periodCode || periodCode || '—'}</div>
          <div className="kpi-sub"><span>Trạng thái:</span><Badge text={header?.status || 'CHƯA CHẠY'} css={PERIOD_BADGE[header?.status]} /></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Tổng tồn Sổ sách</span><span className="kpi-icon"><Icon name="warehouse" size={16} /></span></div>
          <div className="kpi-val">{fmtNum(header?.systemTotalQty)}</div>
          <div className="kpi-sub"><span>Từ Inv_InventoryBalance</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Serial thực tế quét khả dụng</span><span className="kpi-icon"><Icon name="qr" size={16} /></span></div>
          <div className="kpi-val">{fmtNum(header?.scannedTotalQty)}</div>
          <div className="kpi-sub"><span>Loại trừ Đã bán / NG / Thu hồi</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Chênh lệch (Quét - Sổ)</span><span className="kpi-icon"><Icon name="chart" size={16} /></span></div>
          <div className="kpi-val" style={{ color: Math.abs(header?.varianceQty || 0) > 0 ? 'var(--err)' : 'var(--ok)' }}>
            {(header?.varianceQty || 0) > 0 ? `+${fmtNum(header?.varianceQty)}` : fmtNum(header?.varianceQty)}
          </div>
          <div className="kpi-sub"><span>Khớp: <b>{header?.matchedLines || 0}</b></span><span className="delta-down">Lệch: {header?.varianceLines || 0}</span></div>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 200 }}>
          <label>Kỳ đối soát (yyyy-MM-01)</label>
          <input value={periodCode} onChange={(e) => { setPeriodCode(e.target.value); setPage(1) }} placeholder="2026-12-01" />
        </div>
        <div className="f-item" style={{ maxWidth: 180 }}>
          <label>Kho</label>
          <select value={invCode} onChange={(e) => { setInvCode(e.target.value); setPage(1) }}>
            <option value="ALL">Tất cả kho</option>
            <option value="HUNGYEN">HUNGYEN</option>
            <option value="TIENSON">TIENSON</option>
            <option value="THUYNGUYEN">THUYNGUYEN</option>
          </select>
        </div>
        <div className="f-item">
          <label>Tìm Mã / Tên SP</label>
          <input value={q} onChange={(e) => { setQ(e.target.value); setPage(1) }} placeholder="SV-VG111, Sen vòi..." />
        </div>
        <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, margin: '0 8px', cursor: 'pointer' }}>
          <input type="checkbox" checked={onlyVariance} onChange={(e) => { setOnlyVariance(e.target.checked); setPage(1) }} />
          <span>Chỉ hiện dòng chênh lệch</span>
        </label>
        {periods.length > 0 && (
          <div className="f-item" style={{ maxWidth: 220 }}>
            <label>Chọn nhanh kỳ đã có</label>
            <select value={periodCode} onChange={(e) => { setPeriodCode(e.target.value); setPage(1) }}>
              {periods.map(p => <option key={p.id} value={p.periodCode}>{p.periodCode} ({p.status})</option>)}
            </select>
          </div>
        )}
      </div>

      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'lines' ? 'active' : ''}`} onClick={() => setTab('lines')}>Bảng Đối soát Chi tiết ({totalCount})</button>
        <button type="button" className={`tab-btn ${tab === 'logs' ? 'active' : ''}`} onClick={() => setTab('logs')}>Nhật ký Thực thi Job ({logs.length})</button>
      </div>

      {tab === 'lines' ? (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table data-no-row-detail="true">
              <thead>
                <tr>
                  <th>Kho</th><th>Mã SP</th><th>Tên sản phẩm</th><th className="right">Tồn đầu</th><th className="right">Nhập</th><th className="right">Xuất</th><th className="right">Tồn sổ</th><th className="right">Quét Serial</th><th className="right">Chênh lệch</th><th>Đánh giá</th><th>Giải trình</th><th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {lines.map((l) => {
                  const detailPath = `/inv-bal-approval/${l.id}?period=${encodeURIComponent(l.periodCode || periodCode)}`
                  return (
                    <tr
                      key={l.id}
                      className="clickable"
                      onClick={() => navigate(detailPath)}
                      onDoubleClick={() => navigate(detailPath)}
                      title="Nhấp để mở Phiếu Đối soát & Maker-Checker toàn trang"
                    >
                      <td className="mono">{l.invCode}</td>
                      <td className="mono"><b>{l.partCode}</b></td>
                      <td>{l.partName}</td>
                      <td className="right tnum">{fmtNum(l.beginQty)}</td>
                      <td className="right tnum">{fmtNum(l.inQty)}</td>
                      <td className="right tnum">{fmtNum(l.outQty)}</td>
                      <td className="right tnum"><b>{fmtNum(l.systemEndQty)}</b></td>
                      <td className="right tnum"><b>{fmtNum(l.scannedSerialQty)}</b></td>
                      <td className="right tnum" style={{ color: Math.abs(l.varianceQty) > 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 700 }}>
                        {l.varianceQty > 0 ? `+${fmtNum(l.varianceQty)}` : fmtNum(l.varianceQty)}
                      </td>
                      <td><Badge text={l.varianceStatus} css={VAR_BADGE[l.varianceStatus]} /></td>
                      <td>
                        <div>{l.adjustmentNote || '—'}</div>
                        <div className="muted">{l.resolved ? 'Đã xác nhận' : 'Cần xử lý'}</div>
                      </td>
                      <td className="right" onClick={(e) => e.stopPropagation()}>
                        <div style={{ display: 'inline-flex', gap: 5 }}>
                          <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                          <button type="button" className="btn xs ghost" disabled={isLocked} onClick={() => setResolveModal({ ...l })}>Giải trình</button>
                        </div>
                      </td>
                    </tr>
                  )
                })}
                {lines.length === 0 && <tr><td colSpan={12} className="center muted">Chưa có dòng đối soát cho kỳ này. Nhấn "Chạy Đối soát Engine".</td></tr>}
              </tbody>
            </table>
          </div>
          <Pagination page={page} pageSize={pageSize} totalCount={totalCount} onPage={setPage} onPageSize={(ps) => { setPageSize(ps); setPage(1) }} />
        </div>
      ) : (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-wrap">
            <table data-no-row-detail="true">
              <thead>
                <tr><th>Thời gian (UTC)</th><th>Hành động</th><th>Người thực hiện</th><th>Tóm tắt kết quả</th><th>Chi tiết</th><th className="right">Phiếu kỳ</th></tr>
              </thead>
              <tbody>
                {logs.map((lg) => {
                  const detailPath = `/inv-bal-approval/${encodeURIComponent(lg.periodCode || periodCode)}`
                  return (
                    <tr
                      key={lg.id}
                      className="clickable"
                      onClick={() => navigate(detailPath)}
                      onDoubleClick={() => navigate(detailPath)}
                      title="Nhấp để mở Phiếu Chốt kỳ toàn trang"
                    >
                      <td className="mono">{fmtDateTime(lg.createdAtUtc)}</td>
                      <td><Badge text={lg.actionType} css={lg.actionType === 'LOCK' ? 'dark' : lg.actionType === 'APPROVE' ? 'success' : lg.actionType === 'REJECT' ? 'danger' : 'info'} /></td>
                      <td className="mono">{lg.actor}</td>
                      <td><b>{lg.summary}</b></td>
                      <td className="muted">{lg.detailText || '—'}</td>
                      <td className="right" onClick={(e) => e.stopPropagation()}>
                        <button type="button" className="btn xs ghost" onClick={() => navigate(detailPath)}>Chi tiết</button>
                      </td>
                    </tr>
                  )
                })}
                {logs.length === 0 && <tr><td colSpan={6} className="center muted">Chưa có nhật ký thực thi.</td></tr>}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {resolveModal && (
        <Modal title={`Giải trình Chênh lệch ${resolveModal.invCode} / ${resolveModal.partCode}`} onClose={() => setResolveModal(null)}>
          <form onSubmit={handleResolveSubmit} className="form-grid">
            <Field label="Ghi chú giải trình / Điều chỉnh" style={{ gridColumn: '1 / -1' }}>
              <textarea rows={3} value={resolveModal.adjustmentNote || ''} onChange={e => setResolveModal({ ...resolveModal, adjustmentNote: e.target.value })} />
            </Field>
            <label style={{ display: 'inline-flex', alignItems: 'center', gap: 8, gridColumn: '1 / -1' }}>
              <input type="checkbox" checked={Boolean(resolveModal.resolved)} onChange={e => setResolveModal({ ...resolveModal, resolved: e.target.checked })} />
              <span>Đánh dấu đã giải trình &amp; chấp thuận số liệu</span>
            </label>
            <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 8 }}>
              <button type="button" className="btn gray" onClick={() => setResolveModal(null)}>Hủy</button>
              <button type="submit" className="btn">Lưu Giải trình</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  )
}

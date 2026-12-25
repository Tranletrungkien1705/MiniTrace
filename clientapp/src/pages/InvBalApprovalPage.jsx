import React, { useCallback, useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, fmtDateTime, fmtNum } from '../api'
import { Badge, nhanTrangThai, Field, Flash, Modal, Pagination } from '../components/Ui'
import { Icon } from '../components/EnterprisePrimitives'
import {
  ApprovalChainBuilder,
  ApprovalMatrixPage,
  ApprovalProgressStepper,
  ApprovalStepTimeline,
  DelegateApproverModal,
  formatSlaRemaining
} from '../components/ApprovalMatrixComponents'
import { useVinaPageExport } from '../vinacore-ui/index.js'

export {
  ApprovalMatrixPage,
  ApprovalChainBuilder,
  ApprovalStepTimeline,
  ApprovalProgressStepper,
  DelegateApproverModal
}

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

const INSTANCE_BADGE = {
  PENDING: 'warning',
  IN_PROGRESS: 'info',
  APPROVED: 'success',
  REJECTED: 'danger',
  RETURNED: 'warning',
  ESCALATED: 'danger'
}

export default function InvBalApprovalPage({ initialTab = 'lines' }) {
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
  const [tab, setTab] = useState(initialTab)
  const [flash, setFlash] = useState(null)
  const [resolveModal, setResolveModal] = useState(null)

  // Multi-step Approval Inbox state
  const [inboxScope, setInboxScope] = useState('all')
  const [inboxActor, setInboxActor] = useState('')
  const [inboxPage, setInboxPage] = useState(1)
  const [inboxData, setInboxData] = useState({ items: [], totalCount: 0, summary: {} })
  const [delegateTarget, setDelegateTarget] = useState(null)
  const [timelineInstance, setTimelineInstance] = useState(null)
  const [submitModal, setSubmitModal] = useState(null)

  useEffect(() => { setTab(initialTab) }, [initialTab])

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

  const loadInbox = useCallback(async () => {
    try {
      const { data } = await api.approvalInbox({
        scope: inboxScope,
        actor: inboxActor,
        page: inboxPage,
        pageSize: 15
      })
      setInboxData(data || { items: [], totalCount: 0, summary: {} })
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }, [inboxScope, inboxActor, inboxPage])

  useEffect(() => { loadPeriods().catch(() => {}) }, [loadPeriods])
  useEffect(() => { loadDetails() }, [loadDetails])
  useEffect(() => { loadInbox() }, [loadInbox])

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

  const handleInboxDecide = async (inst, decision) => {
    try {
      const { data } = await api.decideApproval(inst.id, {
        decision,
        actor: inboxActor || inst.currentApprover || 'admin',
        comment: `${decision} bởi ${inboxActor || inst.currentApprover || 'admin'} tại Hộp thư Phê duyệt`
      })
      setFlash({ ok: true, text: data?.message || `Đã ${decision} hồ sơ ${inst.instanceCode}` })
      await Promise.all([loadInbox(), loadPeriods(), loadDetails()])
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const handleEscalateOverdue = async () => {
    try {
      const { data } = await api.escalateOverdueApprovals({ actor: 'sla-monitor' })
      setFlash({ ok: true, text: data?.message || 'Đã kiểm tra leo thang SLA.' })
      await loadInbox()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const handleSubmitApproval = async (e) => {
    e.preventDefault()
    if (!submitModal) return
    try {
      const { data } = await api.submitForApproval({
        docType: submitModal.docType,
        docRefId: submitModal.docRefId,
        docTitle: submitModal.docTitle,
        invCode: submitModal.invCode,
        amountOrVariance: Number(submitModal.amountOrVariance) || 0,
        submittedBy: submitModal.submittedBy || 'maker01',
        note: submitModal.note
      })
      setSubmitModal(null)
      setFlash({ ok: true, text: data?.message || 'Đã trình duyệt hồ sơ theo Ma trận N-cấp.' })
      setTab('inbox')
      await loadInbox()
    } catch (err) {
      setFlash({ ok: false, text: err.message })
    }
  }

  const isLocked = header?.status === 'LOCKED'
  const inboxSummary = inboxData?.summary || {}

  const approvalExportRef = useRef(null)
  approvalExportRef.current = { tab, periodCode, logs }

  useVinaPageExport({
    onExcel: () => {
      const cur = approvalExportRef.current
      if (cur.tab === 'matrix') {
        return api.exportApprovalMatrixExcel().catch(e => setFlash({ ok: false, text: e.message }))
      }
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
      if (cur.tab === 'matrix') {
        return api.exportApprovalMatrixPdf().catch(e => setFlash({ ok: false, text: e.message }))
      }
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
          <h1>Phê duyệt &amp; Chốt Tồn kho Định kỳ (ApprInvBal · Ma trận N-cấp)</h1>
          <div className="muted">Đối soát tự động Sổ tồn kho vs Tem Serial · Ma trận Phê duyệt theo ngưỡng &amp; SLA · Ủy quyền &amp; Leo thang quá hạn</div>
        </div>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          {periodCode && (
            <button type="button" className="btn ghost sm" onClick={() => navigate(`/inv-bal-approval/${encodeURIComponent(periodCode)}`)}>
              Mở Phiếu Chốt kỳ →
            </button>
          )}
          <button
            type="button"
            className="btn ghost sm"
            onClick={() => setSubmitModal({
              docType: 'INV_BAL_PERIOD',
              docRefId: periodCode || new Date().toISOString().slice(0, 7) + '-01',
              docTitle: `Trình duyệt Chốt tồn kỳ ${periodCode || 'hiện tại'} (${invCode})`,
              invCode: invCode || 'ALL',
              amountOrVariance: Math.abs(header?.varianceQty || 25),
              submittedBy: 'maker01',
              note: 'Trình duyệt tự động theo Ma trận N-cấp'
            })}
          >
            Trình duyệt Ma trận N-cấp
          </button>
          <button type="button" className="btn sm" disabled={isLocked} onClick={() => runAction(api.runReconciliation)}>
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
          <div className="kpi-top"><span className="kpi-label">Hộp thư Phê duyệt N-cấp</span><span className="kpi-icon"><Icon name="shield" size={16} /></span></div>
          <div className="kpi-val">{inboxSummary.allActiveCount ?? 0} đang chờ</div>
          <div className="kpi-sub">
            <span>Quá hạn SLA: <b style={{ color: (inboxSummary.overdueCount || 0) > 0 ? 'var(--err)' : 'var(--ok)' }}>{inboxSummary.overdueCount ?? 0}</b></span>
            <span>Ủy quyền: <b>{inboxSummary.delegatedCount ?? 0}</b></span>
          </div>
        </div>
      </div>

      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'lines' ? 'active' : ''}`} onClick={() => setTab('lines')}>
          Bảng Đối soát Chi tiết ({totalCount})
        </button>
        <button type="button" className={`tab-btn ${tab === 'inbox' ? 'active' : ''}`} onClick={() => setTab('inbox')}>
          Hộp thư Phê duyệt ({inboxSummary.allActiveCount ?? 0})
        </button>
        <button type="button" className={`tab-btn ${tab === 'matrix' ? 'active' : ''}`} onClick={() => setTab('matrix')}>
          Ma trận Phê duyệt (N-cấp)
        </button>
        <button type="button" className={`tab-btn ${tab === 'logs' ? 'active' : ''}`} onClick={() => setTab('logs')}>
          Nhật ký Thực thi Job ({logs.length})
        </button>
      </div>

      {tab === 'lines' && (
        <>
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
                  {periods.map(p => <option key={p.id} value={p.periodCode}>{p.periodCode} ({nhanTrangThai(p.status)})</option>)}
                </select>
              </div>
            )}
          </div>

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
        </>
      )}

      {tab === 'inbox' && (
        <div data-testid="approval-inbox-tab">
          <div className="filter-bar">
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', alignItems: 'center' }}>
              {[
                { key: 'all', label: `Tất cả (${inboxSummary.totalCount ?? 0})` },
                { key: 'pending_me', label: `Chờ tôi duyệt (${inboxSummary.pendingMeCount ?? 0})` },
                { key: 'delegated', label: `Đã ủy quyền (${inboxSummary.delegatedCount ?? 0})` },
                { key: 'overdue', label: `Quá hạn SLA (${inboxSummary.overdueCount ?? 0})` }
              ].map(sc => (
                <button
                  key={sc.key}
                  type="button"
                  className={`btn sm ${inboxScope === sc.key ? '' : 'ghost'}`}
                  onClick={() => { setInboxScope(sc.key); setInboxPage(1) }}
                >
                  {sc.label}
                </button>
              ))}
            </div>
            <div className="f-item" style={{ maxWidth: 190 }}>
              <label>Lọc người duyệt</label>
              <input value={inboxActor} onChange={e => { setInboxActor(e.target.value); setInboxPage(1) }} placeholder="kcs01, chief-acc, admin..." />
            </div>
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginLeft: 'auto' }}>
              <button type="button" className="btn warning sm" onClick={handleEscalateOverdue}>
                ⚡ Leo thang quá hạn (SLA)
              </button>
            </div>
          </div>

          <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            {(inboxData.items || []).map(inst => {
              const isDone = inst.status === 'APPROVED' || inst.status === 'REJECTED'
              const slaText = formatSlaRemaining(inst.slaRemainingMinutes, inst.isOverdue, inst.status)
              return (
                <div key={inst.id} className="card" style={{ marginBottom: 0 }}>
                  <div className="card-header" style={{ marginBottom: 8, paddingBottom: 10 }}>
                    <div style={{ minWidth: 0 }}>
                      <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                        <span className="mono"><b>{inst.instanceCode}</b></span>
                        <Badge text={inst.status} css={INSTANCE_BADGE[inst.status] || 'secondary'} />
                        <Badge text={inst.ruleCode} css="info" />
                        <Badge text={`Chênh lệch/SL: ${fmtNum(inst.amountOrVariance)}`} css="secondary" />
                        <Badge text={slaText} css={inst.isOverdue ? 'danger' : 'primary'} />
                      </div>
                      <h3 style={{ margin: '6px 0 2px' }}>{inst.docTitle}</h3>
                      <div className="muted" style={{ fontSize: 12 }}>
                        Trình duyệt bởi <b>{inst.submittedBy}</b> lúc {fmtDateTime(inst.SubmittedAtUtc || inst.submittedAtUtc)}
                        {' · '}Người duyệt hiện tại: <span className="mono"><b>{inst.currentApprover}</b></span> ({inst.currentApproverRole})
                        {inst.delegatedFrom && <> · Ủy quyền từ <b>{inst.delegatedFrom}</b> → <b>{inst.delegatedTo}</b></>}
                      </div>
                    </div>

                    <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                      {!isDone && (
                        <>
                          <button type="button" className="btn success xs" onClick={() => handleInboxDecide(inst, 'Approve')}>✓ Duyệt bước</button>
                          <button type="button" className="btn warning xs" onClick={() => handleInboxDecide(inst, 'Return')}>↩ Trả lại</button>
                          <button type="button" className="btn danger xs" onClick={() => handleInboxDecide(inst, 'Reject')}>✕ Từ chối</button>
                          <button type="button" className="btn ghost xs" onClick={() => setDelegateTarget(inst)}>Ủy quyền</button>
                        </>
                      )}
                      <button type="button" className="btn ghost xs" onClick={() => setTimelineInstance(inst)}>
                        Lịch sử ({(inst.decisionLogs || []).length})
                      </button>
                    </div>
                  </div>

                  <ApprovalProgressStepper steps={inst.steps} currentStep={inst.currentStep} compact={true} />
                </div>
              )
            })}
            {(inboxData.items || []).length === 0 && (
              <div className="card center muted" style={{ padding: 24 }}>
                Không có hồ sơ nào trong phạm vi lọc hiện tại.
              </div>
            )}
          </div>
          {(inboxData.totalCount || 0) > 15 && (
            <Pagination page={inboxPage} pageSize={15} totalCount={inboxData.totalCount} onPage={setInboxPage} />
          )}
        </div>
      )}

      {tab === 'matrix' && (
        <ApprovalMatrixPage onRuleChanged={() => loadInbox()} />
      )}

      {tab === 'logs' && (
        <div className="card" style={{ padding: 0 }}>
          <div className="card-header" style={{ padding: '12px 16px', margin: 0 }}>
            <h3 className="card-title">Nhật ký Thực thi Job ApprInvBal</h3>
            <button type="button" className="btn ghost sm" onClick={() => navigate('/audit-trail')}>
              Mở Kiểm toán Field Diff (/audit-trail) →
            </button>
          </div>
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

      {submitModal && (
        <Modal title="Trình duyệt Hồ sơ theo Ma trận N-cấp" onClose={() => setSubmitModal(null)}>
          <form onSubmit={handleSubmitApproval} className="form-grid">
            <Field label="Loại chứng từ">
              <select value={submitModal.docType} onChange={e => setSubmitModal({ ...submitModal, docType: e.target.value })}>
                <option value="INV_BAL_PERIOD">INV_BAL_PERIOD (Chốt tồn kỳ)</option>
                <option value="INV_BAL_LINE">INV_BAL_LINE (Giải trình SKU)</option>
                <option value="INV_OUT_FG">INV_OUT_FG (Xuất kho TP)</option>
              </select>
            </Field>
            <Field label="Mã chứng từ / Kỳ">
              <input required value={submitModal.docRefId} onChange={e => setSubmitModal({ ...submitModal, docRefId: e.target.value })} />
            </Field>
            <Field label="Kho">
              <input value={submitModal.invCode} onChange={e => setSubmitModal({ ...submitModal, invCode: e.target.value })} />
            </Field>
            <Field label="Giá trị / Số lượng chênh lệch (khớp ngưỡng)">
              <input type="number" step="0.01" value={submitModal.amountOrVariance} onChange={e => setSubmitModal({ ...submitModal, amountOrVariance: e.target.value })} />
            </Field>
            <Field label="Tiêu đề hồ sơ" style={{ gridColumn: '1 / -1' }}>
              <input required value={submitModal.docTitle} onChange={e => setSubmitModal({ ...submitModal, docTitle: e.target.value })} />
            </Field>
            <Field label="Ghi chú trình duyệt" style={{ gridColumn: '1 / -1' }}>
              <textarea rows={2} value={submitModal.note} onChange={e => setSubmitModal({ ...submitModal, note: e.target.value })} />
            </Field>
            <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
              <button type="button" className="btn gray sm" onClick={() => setSubmitModal(null)}>Hủy</button>
              <button type="submit" className="btn sm">Gửi Trình duyệt</button>
            </div>
          </form>
        </Modal>
      )}

      {timelineInstance && (
        <Modal wide title={`Dòng thời gian Phê duyệt · ${timelineInstance.instanceCode}`} onClose={() => setTimelineInstance(null)}>
          <ApprovalProgressStepper steps={timelineInstance.steps} currentStep={timelineInstance.currentStep} />
          <ApprovalStepTimeline logs={timelineInstance.decisionLogs || []} steps={timelineInstance.steps || []} />
        </Modal>
      )}

      <DelegateApproverModal
        open={Boolean(delegateTarget)}
        instance={delegateTarget}
        currentActor={inboxActor || delegateTarget?.currentApprover || 'admin'}
        onClose={() => setDelegateTarget(null)}
        onSubmitted={async (data) => {
          setFlash({ ok: true, text: data?.message || 'Đã ủy quyền phê duyệt thành công.' })
          await loadInbox()
        }}
      />
    </div>
  )
}

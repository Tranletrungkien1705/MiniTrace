import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { api, fmtDateTime, fmtNum } from '../api'
import { Badge, nhanTrangThai, ExportButtons, Field, Flash } from '../components/Ui'
import { Icon, WorkflowStepper } from '../components/EnterprisePrimitives'
import {
  ApprovalChainBuilder,
  ApprovalMatrixPage,
  ApprovalProgressStepper,
  ApprovalStepTimeline,
  DelegateApproverModal
} from '../components/ApprovalMatrixComponents'
import { VinaAuditDiffDrawer } from '../vinacore-ui/index.js'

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

const PERIOD_STEPS = [
  'Khởi tạo kỳ (OPEN)',
  'Đối soát Engine (RECONCILED)',
  'Checker Phê duyệt (APPROVED)',
  'Khóa sổ cứng (LOCKED)'
]

function stepIndexForStatus(status) {
  if (status === 'LOCKED') return 3
  if (status === 'APPROVED') return 2
  if (status === 'RECONCILED') return 1
  return 0
}

export default function InvBalApprovalDetailPage() {
  const { id } = useParams()
  const [searchParams] = useSearchParams()
  const navigate = useNavigate()

  const decodedId = useMemo(() => {
    try {
      return decodeURIComponent(id || '')
    } catch {
      return id || ''
    }
  }, [id])
  const periodQuery = searchParams.get('period') || ''

  const [periods, setPeriods] = useState([])
  const [periodCode, setPeriodCode] = useState('')
  const [header, setHeader] = useState(null)
  const [allLines, setAllLines] = useState([])
  const [logs, setLogs] = useState([])
  const [selectedLineId, setSelectedLineId] = useState(null)

  const [relatedSerials, setRelatedSerials] = useState([])
  const [relatedVids, setRelatedVids] = useState([])

  // Local filters & tab inside detail workspace
  const [tab, setTab] = useState('lines') // lines | workflow | audit
  const [invFilter, setInvFilter] = useState('ALL')
  const [onlyVariance, setOnlyVariance] = useState(false)
  const [q, setQ] = useState('')

  // Maker-Checker action inputs
  const [actor, setActor] = useState('checker01')
  const [lineNote, setLineNote] = useState('')
  const [lineResolved, setLineResolved] = useState(true)
  const [periodNote, setPeriodNote] = useState('')

  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [flash, setFlash] = useState(null)

  // Multi-step Matrix Instance & Field Diff Drawer
  const [matrixInstance, setMatrixInstance] = useState(null)
  const [delegateOpen, setDelegateOpen] = useState(false)
  const [auditDrawerOpen, setAuditDrawerOpen] = useState(false)
  const [auditEntries, setAuditEntries] = useState([])

  const loadWorkspace = useCallback(async () => {
    setLoading(true)
    try {
      const { data: periodList } = await api.approvalPeriods()
      const pList = periodList || []
      setPeriods(pList)

      let targetPeriod = ''
      let focusLineId = null

      const looksLikePeriodCode = /^\d{4}-\d{2}-\d{2}$/.test(decodedId)
      if (looksLikePeriodCode) {
        targetPeriod = decodedId
      } else if (periodQuery) {
        targetPeriod = periodQuery
        const num = Number(decodedId)
        if (!Number.isNaN(num) && num > 0) focusLineId = num
      } else {
        const num = Number(decodedId)
        // Try matching pending lines or lines across available periods
        if (!Number.isNaN(num) && num > 0) {
          const pendingRes = await api.apprInvBalPending().catch(() => ({ data: { items: [], periods: [] } }))
          const hitPendingLine = (pendingRes.data?.items || []).find(l => l.id === num)
          if (hitPendingLine) {
            targetPeriod = hitPendingLine.periodCode
            focusLineId = hitPendingLine.id
          } else {
            // Check lines in each period (up to 6 most recent)
            for (const p of pList.slice(0, 6)) {
              const lRes = await api.approvalLines({ periodCode: p.periodCode, invCode: 'ALL', onlyVariance: 'false', page: 1, pageSize: 200 }).catch(() => ({ data: { items: [] } }))
              const hit = (lRes.data?.items || []).find(l => l.id === num)
              if (hit) {
                targetPeriod = p.periodCode
                focusLineId = hit.id
                break
              }
            }
            if (!targetPeriod) {
              const hitPeriod = pList.find(p => p.id === num)
              if (hitPeriod) targetPeriod = hitPeriod.periodCode
            }
          }
        }
        if (!targetPeriod) {
          const exact = pList.find(p => p.periodCode === decodedId)
          targetPeriod = exact ? exact.periodCode : (pList[0]?.periodCode || decodedId)
        }
      }

      setPeriodCode(targetPeriod)
      if (!targetPeriod) {
        setHeader(null)
        setAllLines([])
        setLogs([])
        return
      }

      const [{ data: lineData }, { data: logData }] = await Promise.all([
        api.approvalLines({ periodCode: targetPeriod, invCode: 'ALL', onlyVariance: 'false', page: 1, pageSize: 200 }),
        api.approvalLogs(targetPeriod)
      ])
      const fetchedLines = lineData?.items || []
      setAllLines(fetchedLines)
      setHeader(lineData?.summary || pList.find(p => p.periodCode === targetPeriod) || null)
      setLogs(logData || [])

      // Tải hồ sơ Ma trận N-cấp gắn với kỳ đối soát này (nếu có)
      const inboxRes = await api.approvalInbox({ scope: 'all', docType: 'INV_BAL_PERIOD', page: 1, pageSize: 50 }).catch(() => ({ data: { items: [] } }))
      const matchedInst = (inboxRes.data?.items || []).find(it => it.docRefId === targetPeriod) || null
      setMatrixInstance(matchedInst)

      if (focusLineId) {
        const match = fetchedLines.find(l => l.id === focusLineId)
        setSelectedLineId(match ? match.id : (fetchedLines[0]?.id ?? null))
      } else {
        setSelectedLineId(prev => (prev && fetchedLines.some(l => l.id === prev) ? prev : (fetchedLines.find(l => l.varianceStatus !== 'MATCH')?.id ?? fetchedLines[0]?.id ?? null)))
      }
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }, [decodedId, periodQuery])

  useEffect(() => { loadWorkspace() }, [loadWorkspace])

  const focusedLine = useMemo(
    () => allLines.find(l => l.id === selectedLineId) || null,
    [allLines, selectedLineId]
  )

  useEffect(() => {
    if (!focusedLine) {
      setRelatedSerials([])
      setRelatedVids([])
      return
    }
    setLineNote(focusedLine.adjustmentNote || '')
    setLineResolved(Boolean(focusedLine.resolved))
    let alive = true
    Promise.all([
      api.serialBalances({ invCode: focusedLine.invCode, partCode: focusedLine.partCode }).catch(() => ({ data: [] })),
      api.verifiedIds({ invCode: focusedLine.invCode, partCode: focusedLine.partCode, page: 1, pageSize: 25 }).catch(() => ({ data: { items: [] } }))
    ]).then(([sRes, vRes]) => {
      if (!alive) return
      setRelatedSerials(Array.isArray(sRes.data) ? sRes.data : (sRes.data?.items || []))
      setRelatedVids(vRes.data?.items || [])
    })
    return () => { alive = false }
  }, [focusedLine])

  const invOptions = useMemo(() => {
    const set = new Set(['HUNGYEN', 'TIENSON', 'THUYNGUYEN'])
    allLines.forEach(l => { if (l.invCode) set.add(l.invCode) })
    return Array.from(set)
  }, [allLines])

  const filteredLines = useMemo(() => {
    const term = q.trim().toLowerCase()
    return allLines.filter(l => {
      if (invFilter !== 'ALL' && l.invCode !== invFilter) return false
      if (onlyVariance && l.varianceStatus === 'MATCH') return false
      if (term && !`${l.partCode} ${l.partName} ${l.invCode} ${l.adjustmentNote || ''}`.toLowerCase().includes(term)) return false
      return true
    })
  }, [allLines, invFilter, onlyVariance, q])

  const totals = useMemo(() => {
    return filteredLines.reduce((acc, l) => ({
      beginQty: acc.beginQty + (Number(l.beginQty) || 0),
      inQty: acc.inQty + (Number(l.inQty) || 0),
      outQty: acc.outQty + (Number(l.outQty) || 0),
      systemEndQty: acc.systemEndQty + (Number(l.systemEndQty) || 0),
      scannedSerialQty: acc.scannedSerialQty + (Number(l.scannedSerialQty) || 0),
      varianceQty: acc.varianceQty + (Number(l.varianceQty) || 0)
    }), { beginQty: 0, inQty: 0, outQty: 0, systemEndQty: 0, scannedSerialQty: 0, varianceQty: 0 })
  }, [filteredLines])

  const varianceStats = useMemo(() => {
    const surplus = allLines.filter(l => l.varianceStatus === 'SURPLUS').length
    const shortage = allLines.filter(l => l.varianceStatus === 'SHORTAGE').length
    const matched = allLines.filter(l => l.varianceStatus === 'MATCH').length
    const resolved = allLines.filter(l => l.resolved).length
    const unresolved = allLines.length - resolved
    return { surplus, shortage, matched, resolved, unresolved }
  }, [allLines])

  const isLocked = header?.status === 'LOCKED'

  const runPeriodAction = async (fn, extra = {}) => {
    if (!periodCode) return
    setBusy(true)
    setFlash(null)
    try {
      const { data } = await fn({ periodCode, invCode: invFilter, actor: actor || 'admin', note: periodNote || undefined, ...extra })
      setFlash({ ok: true, text: data?.message || 'Đã cập nhật trạng thái kỳ đối soát.' })
      await loadWorkspace()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const handleRejectPeriod = async () => {
    if (!header?.id) return
    setBusy(true)
    setFlash(null)
    try {
      const { data } = await api.apprInvBalReject(header.id, {
        actor: actor || 'checker01',
        reason: periodNote || 'Từ chối phê duyệt — yêu cầu kiểm kê đối soát lại'
      })
      setFlash({ ok: true, text: data?.message || 'Đã từ chối kỳ phê duyệt.' })
      await loadWorkspace()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const handleLineDecision = async (kind) => {
    if (!focusedLine) return
    setBusy(true)
    setFlash(null)
    try {
      let res
      if (kind === 'approve') {
        res = await api.apprInvBalApprove(focusedLine.id, {
          actor: actor || 'checker01',
          note: lineNote || `Checker (${actor || 'checker01'}) phê duyệt giải trình chênh lệch`
        }, 'line')
      } else if (kind === 'reject') {
        res = await api.apprInvBalReject(focusedLine.id, {
          actor: actor || 'checker01',
          reason: lineNote || 'Từ chối giải trình — yêu cầu kiểm kê lại tem Serial'
        }, 'line')
      } else {
        res = await api.resolveApprovalLine(focusedLine.id, {
          resolved: lineResolved,
          adjustmentNote: lineNote
        })
      }
      setFlash({ ok: true, text: res.data?.message || 'Đã cập nhật dòng đối soát.' })
      await loadWorkspace()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const openAuditDiffDrawer = async () => {
    if (!periodCode) return
    try {
      const { data } = await api.auditTrail({ entityKey: periodCode, page: 1, pageSize: 20 })
      const entries = (data?.items || []).map(h => {
        let b = {}
        let a = {}
        try { b = JSON.parse(h.beforeJson || '{}') } catch { b = {} }
        try { a = JSON.parse(h.afterJson || '{}') } catch { a = {} }
        return {
          id: h.id,
          actionLabel: h.action,
          actor: h.actor,
          actorRole: h.actorRole,
          timestamp: h.createdAtUtc,
          note: h.reason || h.summary,
          before: b,
          after: a
        }
      })
      setAuditEntries(entries)
      setAuditDrawerOpen(true)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const handleMatrixSubmit = async () => {
    if (!periodCode) return
    setBusy(true)
    try {
      const { data } = await api.submitForApproval({
        docType: 'INV_BAL_PERIOD',
        docRefId: periodCode,
        docTitle: `Chốt tồn kho định kỳ ${periodCode}`,
        invCode: header?.invCode || 'ALL',
        amountOrVariance: Math.abs(header?.varianceQty ?? totals.varianceQty ?? 0),
        submittedBy: actor || 'maker01',
        note: periodNote || 'Trình duyệt từ Phiếu Đối soát Chi tiết'
      })
      setFlash({ ok: true, text: data?.message || 'Đã trình duyệt Ma trận N-cấp.' })
      await loadWorkspace()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const handleMatrixDecision = async (decision) => {
    if (!matrixInstance) return
    setBusy(true)
    try {
      const { data } = await api.decideApproval(matrixInstance.id, {
        decision,
        actor: actor || matrixInstance.currentApprover || 'checker01',
        comment: periodNote || `${decision} từ Phiếu Đối soát Chi tiết`
      })
      setFlash({ ok: true, text: data?.message || `Đã ${decision} hồ sơ ma trận.` })
      await loadWorkspace()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const exportPayload = useCallback(() => ({
    title: `Phiếu Đối soát & Phê duyệt Tồn kho Kỳ ${periodCode || decodedId}`,
    subtitle: `Trạng thái: ${header?.status || '—'} · Sổ kho: ${fmtNum(header?.systemTotalQty)} · Quét Serial: ${fmtNum(header?.scannedTotalQty)} · Chênh lệch: ${fmtNum(header?.varianceQty)}`,
    fileName: `MiniTrace-ApprInvBal-${periodCode || decodedId}`,
    headers: ['Kho', 'Mã SP', 'Tên sản phẩm', 'Tồn đầu', 'Nhập', 'Xuất', 'Tồn sổ', 'Quét Serial', 'Chênh lệch', 'Đánh giá', 'Xử lý', 'Giải trình'],
    rows: filteredLines.map(l => [
      l.invCode,
      l.partCode,
      l.partName,
      l.beginQty,
      l.inQty,
      l.outQty,
      l.systemEndQty,
      l.scannedSerialQty,
      l.varianceQty,
      l.varianceStatus,
      l.resolved ? 'Đã xác nhận' : 'Chờ xử lý',
      l.adjustmentNote || ''
    ])
  }), [periodCode, decodedId, header, filteredLines])

  return (
    <div data-testid="inv-bal-approval-detail-page" data-no-row-detail="true">
      <ExportButtons
        onError={(text) => setFlash({ ok: false, text })}
        getPayload={exportPayload}
      />

      {/* Top Workspace Header */}
      <div className="card" style={{ padding: '14px 18px', marginBottom: 14 }}>
        <div className="toolbar" style={{ marginBottom: 0, gap: 10 }}>
          <button type="button" className="btn ghost sm" onClick={() => navigate('/inv-bal-approval')}>
            ← Phê duyệt Chốt tồn kho
          </button>
          <div style={{ minWidth: 0, flex: '1 1 260px' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              <h1 style={{ margin: 0, fontSize: 19 }}>
                Phiếu Đối soát &amp; Chốt tồn Kỳ <span className="mono">{periodCode || decodedId}</span>
              </h1>
              {header?.status && <Badge text={header.status} css={PERIOD_BADGE[header.status] || 'secondary'} />}
              {focusedLine && <Badge text={`SKU: ${focusedLine.invCode} / ${focusedLine.partCode}`} css="primary" />}
            </div>
            <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>
              Không gian phê duyệt Maker-Checker toàn trang · Phân tích chênh lệch Sổ kho vs Tem Serial · Nhật ký kiểm toán ApprInvBal
            </div>
          </div>

          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            {periods.length > 0 && (
              <select
                value={periodCode}
                onChange={e => navigate(`/inv-bal-approval/${encodeURIComponent(e.target.value)}`)}
                style={{ width: 'auto', minWidth: 170 }}
                aria-label="Chuyển kỳ chốt tồn"
              >
                {periods.map(p => (
                  <option key={p.id} value={p.periodCode}>{p.periodCode} ({nhanTrangThai(p.status)})</option>
                ))}
              </select>
            )}
            <button type="button" className="btn sm" disabled={busy || isLocked} onClick={() => runPeriodAction(api.runReconciliation)}>
              Chạy Đối soát
            </button>
            <button type="button" className="btn success sm" disabled={busy || isLocked} onClick={() => runPeriodAction(api.approvePeriod)}>
              Phê duyệt Kỳ
            </button>
            <button type="button" className="btn warning sm" disabled={busy || isLocked || header?.status !== 'APPROVED'} onClick={() => runPeriodAction(api.lockPeriod)}>
              Khóa cứng (LOCK)
            </button>
          </div>
        </div>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {loading ? (
        <div className="card muted center" style={{ padding: 28 }}>Đang tải hồ sơ đối soát tồn kho định kỳ…</div>
      ) : !header && allLines.length === 0 ? (
        <div className="card center" style={{ padding: 28 }}>
          <div className="muted">Không tìm thấy kỳ hoặc dòng đối soát #{decodedId}.</div>
          <button type="button" className="btn sm" style={{ marginTop: 12 }} onClick={() => navigate('/inv-bal-approval')}>
            Quay lại danh sách Chốt tồn kho
          </button>
        </div>
      ) : (
        <>
          {/* Maker-Checker Stepper & Multi-step Matrix Progress */}
          <div className="card" style={{ padding: '12px 18px', marginBottom: 14 }}>
            <WorkflowStepper steps={PERIOD_STEPS} currentIdx={stepIndexForStatus(header?.status)} />
            {matrixInstance ? (
              <div style={{ marginTop: 10, paddingTop: 10, borderTop: '1px solid var(--border)' }}>
                <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 8 }}>
                  <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                    <Badge text={`Ma trận: ${matrixInstance.ruleCode}`} css="info" />
                    <span className="mono"><b>{matrixInstance.instanceCode}</b></span>
                    <Badge text={matrixInstance.status} css={PERIOD_BADGE[matrixInstance.status] || 'primary'} />
                    <span className="muted" style={{ fontSize: 12 }}>Người duyệt hiện tại: <b className="mono">{matrixInstance.currentApprover}</b></span>
                  </div>
                  <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                    {matrixInstance.status !== 'APPROVED' && matrixInstance.status !== 'REJECTED' && (
                      <>
                        <button type="button" className="btn success xs" disabled={busy} onClick={() => handleMatrixDecision('Approve')}>✓ Duyệt bước</button>
                        <button type="button" className="btn warning xs" disabled={busy} onClick={() => handleMatrixDecision('Return')}>↩ Trả lại</button>
                        <button type="button" className="btn ghost xs" disabled={busy} onClick={() => setDelegateOpen(true)}>Ủy quyền</button>
                      </>
                    )}
                    <button type="button" className="btn ghost xs" onClick={openAuditDiffDrawer}>Soi Field Diff Audit</button>
                  </div>
                </div>
                <ApprovalProgressStepper steps={matrixInstance.steps} currentStep={matrixInstance.currentStep} compact={true} />
              </div>
            ) : (
              <div style={{ marginTop: 8, display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 8 }}>
                <span className="muted" style={{ fontSize: 12 }}>Kỳ {periodCode} chưa khởi tạo luồng Ma trận Phê duyệt N-cấp.</span>
                <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                  <button type="button" className="btn ghost xs" disabled={busy || isLocked} onClick={handleMatrixSubmit}>
                    + Trình duyệt Ma trận N-cấp
                  </button>
                  <button type="button" className="btn ghost xs" onClick={openAuditDiffDrawer}>
                    Soi Field Diff Audit
                  </button>
                </div>
              </div>
            )}
            {header?.status === 'REJECTED' && (
              <div className="flash err" style={{ marginTop: 8, marginBottom: 0 }}>
                <span><b>Kỳ đã bị Checker từ chối:</b> {header.note || 'Cần kiểm kê và chạy đối soát lại trước khi phê duyệt.'}</span>
              </div>
            )}
          </div>

          {/* 4 KPI Summary Cards */}
          <div className="kpi-grid" style={{ marginBottom: 14 }}>
            <div className="kpi">
              <div className="kpi-top"><span className="kpi-label">Tổng tồn Sổ sách</span><span className="kpi-icon"><Icon name="warehouse" size={16} /></span></div>
              <div className="kpi-val tnum">{fmtNum(header?.systemTotalQty ?? totals.systemEndQty)}</div>
              <div className="kpi-sub"><span>Số dòng SKU: <b>{allLines.length}</b></span><span>Kho: {header?.invCode || 'ALL'}</span></div>
            </div>
            <div className="kpi">
              <div className="kpi-top"><span className="kpi-label">Serial thực tế quét khả dụng</span><span className="kpi-icon"><Icon name="qr" size={16} /></span></div>
              <div className="kpi-val tnum">{fmtNum(header?.scannedTotalQty ?? totals.scannedSerialQty)}</div>
              <div className="kpi-sub"><span>Đã loại trừ Đã bán / NG / Thu hồi</span></div>
            </div>
            <div className="kpi">
              <div className="kpi-top"><span className="kpi-label">Tổng Chênh lệch (Quét − Sổ)</span><span className="kpi-icon"><Icon name="chart" size={16} /></span></div>
              <div className="kpi-val tnum" style={{ color: Math.abs(header?.varianceQty ?? totals.varianceQty) > 0 ? 'var(--err)' : 'var(--ok)' }}>
                {(header?.varianceQty ?? totals.varianceQty) > 0
                  ? `+${fmtNum(header?.varianceQty ?? totals.varianceQty)}`
                  : fmtNum(header?.varianceQty ?? totals.varianceQty)}
              </div>
              <div className="kpi-sub">
                <span>Thừa: <b>{varianceStats.surplus}</b> · Thiếu: <b style={{ color: 'var(--err)' }}>{varianceStats.shortage}</b></span>
                <span>Khớp: <b style={{ color: 'var(--ok)' }}>{varianceStats.matched}</b></span>
              </div>
            </div>
            <div className="kpi">
              <div className="kpi-top"><span className="kpi-label">Tiến độ Giải trình &amp; Duyệt</span><span className="kpi-icon"><Icon name="shield" size={16} /></span></div>
              <div className="kpi-val tnum">{varianceStats.resolved} / {allLines.length}</div>
              <div className="kpi-sub">
                <span>Chờ xử lý: <b style={{ color: varianceStats.unresolved > 0 ? 'var(--warn)' : 'var(--ok)' }}>{varianceStats.unresolved}</b></span>
                <span>Log: <b>{logs.length}</b></span>
              </div>
            </div>
          </div>

          {/* Focused Line Variance Analysis + Maker-Checker Decision Workspace */}
          {focusedLine && (
            <div className="grid-2" style={{ marginBottom: 14 }}>
              <div className="card" style={{ marginBottom: 0 }}>
                <div className="card-header" style={{ paddingBottom: 10, marginBottom: 12 }}>
                  <h2 style={{ margin: 0 }}>Phân tích Chênh lệch SKU · <span className="mono">{focusedLine.partCode}</span></h2>
                  <Badge text={focusedLine.varianceStatus} css={VAR_BADGE[focusedLine.varianceStatus]} />
                </div>
                <dl className="dl" style={{ marginBottom: 10 }}>
                  <dt>Kho / Sản phẩm</dt><dd><span className="mono"><b>{focusedLine.invCode}</b> · {focusedLine.partCode}</span> — {focusedLine.partName}</dd>
                  <dt>Cân đối XNT sổ sách</dt>
                  <dd className="tnum">
                    Đầu kỳ <b>{fmtNum(focusedLine.beginQty)}</b> + Nhập <b style={{ color: 'var(--ok)' }}>{fmtNum(focusedLine.inQty)}</b> − Xuất <b style={{ color: 'var(--warn)' }}>{fmtNum(focusedLine.outQty)}</b> = Tồn sổ <b>{fmtNum(focusedLine.systemEndQty)}</b>
                  </dd>
                  <dt>Serial quét thực tế</dt><dd className="tnum"><b>{fmtNum(focusedLine.scannedSerialQty)}</b> tem khả dụng</dd>
                  <dt>Chênh lệch tuyệt đối</dt>
                  <dd className="tnum" style={{ color: Math.abs(focusedLine.varianceQty) > 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 700 }}>
                    {focusedLine.varianceQty > 0 ? `+${fmtNum(focusedLine.varianceQty)}` : fmtNum(focusedLine.varianceQty)}
                    {focusedLine.systemEndQty > 0
                      ? ` (${((focusedLine.varianceQty / focusedLine.systemEndQty) * 100).toFixed(1)}%)`
                      : ''}
                  </dd>
                  <dt>Trạng thái giải trình</dt>
                  <dd>
                    <Badge text={focusedLine.resolved ? 'ĐÃ XÁC NHẬN / CHẤP THUẬN' : 'CẦN GIẢI TRÌNH & DUYỆT'} css={focusedLine.resolved ? 'success' : 'warning'} />
                  </dd>
                  <dt>Dữ liệu Serial &amp; Tem</dt>
                  <dd>
                    <span>{relatedSerials.length} serial trong kho · {relatedVids.length} tem VerifiedID · </span>
                    <Link to={`/enterprise-ops/balance/${encodeURIComponent(`${focusedLine.invCode}::${focusedLine.partCode}`)}`}>
                      Soi chi tiết Serial/Tem →
                    </Link>
                  </dd>
                </dl>
                {relatedVids.length > 0 && (
                  <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 6 }}>
                    {relatedVids.slice(0, 8).map(v => (
                      <Link
                        key={v.id}
                        to={`/enterprise-ops/verified/${encodeURIComponent(v.idNo)}`}
                        className="badge secondary mono"
                        title={`Mở chi tiết tem ${v.idNo}`}
                      >
                        {v.idNo}
                      </Link>
                    ))}
                  </div>
                )}
              </div>

              <div className="card" style={{ marginBottom: 0, background: 'var(--brand-soft)', borderColor: 'var(--brand-border)' }}>
                <h2 style={{ marginBottom: 10 }}>Phê duyệt Maker-Checker cho Dòng #{focusedLine.id}</h2>
                <div className="form-grid">
                  <Field label="Người xử lý / Checker">
                    <input value={actor} onChange={e => setActor(e.target.value)} disabled={isLocked} placeholder="VD: checker01" />
                  </Field>
                  <Field label="Tùy chọn giải trình">
                    <label style={{ display: 'inline-flex', alignItems: 'center', gap: 8, marginTop: 8, cursor: 'pointer' }}>
                      <input type="checkbox" checked={lineResolved} disabled={isLocked} onChange={e => setLineResolved(e.target.checked)} />
                      <span>Đánh dấu đã giải trình khớp số</span>
                    </label>
                  </Field>
                  <Field label="Ghi chú giải trình / Lý do duyệt hoặc từ chối" style={{ gridColumn: '1 / -1' }}>
                    <textarea
                      rows={3}
                      value={lineNote}
                      disabled={isLocked}
                      onChange={e => setLineNote(e.target.value)}
                      placeholder="Nhập kết luận kiểm kê, nguyên nhân chênh lệch hoặc yêu cầu đếm lại…"
                    />
                  </Field>
                </div>
                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginTop: 12 }}>
                  <button type="button" className="btn success sm" disabled={busy || isLocked} onClick={() => handleLineDecision('approve')}>
                    ✓ Checker Phê duyệt dòng
                  </button>
                  <button type="button" className="btn danger sm" disabled={busy || isLocked} onClick={() => handleLineDecision('reject')}>
                    ✕ Từ chối &amp; Yêu cầu kiểm kê lại
                  </button>
                  <button type="button" className="btn ghost sm" disabled={busy || isLocked} onClick={() => handleLineDecision('resolve')}>
                    Lưu giải trình Maker
                  </button>
                </div>
              </div>
            </div>
          )}

          {/* Workspace Tabs */}
          <div className="tabs">
            <button type="button" className={`tab-btn ${tab === 'lines' ? 'active' : ''}`} onClick={() => setTab('lines')}>
              1. Bảng Dòng hàng Đối soát ({filteredLines.length}/{allLines.length})
            </button>
            <button type="button" className={`tab-btn ${tab === 'workflow' ? 'active' : ''}`} onClick={() => setTab('workflow')}>
              2. Phê duyệt Kỳ Maker-Checker &amp; Khóa sổ
            </button>
            <button type="button" className={`tab-btn ${tab === 'audit' ? 'active' : ''}`} onClick={() => setTab('audit')}>
              3. Nhật ký Kiểm toán Audit Log ({logs.length})
            </button>
          </div>

          {tab === 'lines' && (
            <>
              <div className="filter-bar">
                <div className="f-item" style={{ maxWidth: 180 }}>
                  <label>Kho</label>
                  <select value={invFilter} onChange={e => setInvFilter(e.target.value)}>
                    <option value="ALL">Tất cả kho</option>
                    {invOptions.map(c => <option key={c} value={c}>{c}</option>)}
                  </select>
                </div>
                <div className="f-item">
                  <label>Lọc Mã SP / Tên sản phẩm / Ghi chú</label>
                  <input value={q} onChange={e => setQ(e.target.value)} placeholder="SV-VG111, Sen vòi..." />
                </div>
                <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, margin: '0 8px', cursor: 'pointer' }}>
                  <input type="checkbox" checked={onlyVariance} onChange={e => setOnlyVariance(e.target.checked)} />
                  <span>Chỉ hiện dòng chênh lệch</span>
                </label>
              </div>

              <div className="card" style={{ padding: 0 }}>
                <div className="table-wrap">
                  <table data-no-row-detail="true">
                    <thead>
                      <tr>
                        <th>Kho</th>
                        <th>Mã SP</th>
                        <th>Tên sản phẩm</th>
                        <th className="right">Tồn đầu</th>
                        <th className="right">Nhập</th>
                        <th className="right">Xuất</th>
                        <th className="right">Tồn sổ</th>
                        <th className="right">Quét Serial</th>
                        <th className="right">Chênh lệch</th>
                        <th>Đánh giá</th>
                        <th>Giải trình</th>
                        <th className="right">Xử lý</th>
                      </tr>
                    </thead>
                    <tbody>
                      {filteredLines.map(l => {
                        const isSelected = l.id === selectedLineId
                        return (
                          <tr
                            key={l.id}
                            className={`clickable ${isSelected ? 'selected' : ''}`}
                            onClick={() => {
                              setSelectedLineId(l.id)
                              navigate(`/inv-bal-approval/${l.id}?period=${encodeURIComponent(periodCode)}`, { replace: true })
                            }}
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
                            <td className="right" onClick={e => e.stopPropagation()}>
                              <button
                                type="button"
                                className={`btn xs ${isSelected ? '' : 'ghost'}`}
                                onClick={() => {
                                  setSelectedLineId(l.id)
                                  navigate(`/inv-bal-approval/${l.id}?period=${encodeURIComponent(periodCode)}`, { replace: true })
                                }}
                              >
                                {isSelected ? 'Đang chọn' : 'Xem & Duyệt'}
                              </button>
                            </td>
                          </tr>
                        )
                      })}
                      {filteredLines.length === 0 && (
                        <tr><td colSpan={12} className="center muted" style={{ padding: 18 }}>Không có dòng SKU nào khớp điều kiện lọc.</td></tr>
                      )}
                    </tbody>
                    {filteredLines.length > 0 && (
                      <tfoot>
                        <tr style={{ background: '#f8fafc', fontWeight: 700 }}>
                          <td colSpan={3}>Tổng cộng ({filteredLines.length} dòng)</td>
                          <td className="right tnum">{fmtNum(totals.beginQty)}</td>
                          <td className="right tnum">{fmtNum(totals.inQty)}</td>
                          <td className="right tnum">{fmtNum(totals.outQty)}</td>
                          <td className="right tnum">{fmtNum(totals.systemEndQty)}</td>
                          <td className="right tnum">{fmtNum(totals.scannedSerialQty)}</td>
                          <td className="right tnum" style={{ color: Math.abs(totals.varianceQty) > 0 ? 'var(--err)' : 'var(--ok)' }}>
                            {totals.varianceQty > 0 ? `+${fmtNum(totals.varianceQty)}` : fmtNum(totals.varianceQty)}
                          </td>
                          <td colSpan={3} />
                        </tr>
                      </tfoot>
                    )}
                  </table>
                </div>
              </div>
            </>
          )}

          {tab === 'workflow' && (
            <div className="grid-2">
              <div className="card">
                <h2 style={{ marginBottom: 12 }}>Thông tin Biên bản Chốt kỳ {periodCode}</h2>
                <dl className="dl" style={{ marginBottom: 0 }}>
                  <dt>Kỳ chốt tồn</dt><dd className="mono"><b>{header?.periodCode || periodCode}</b></dd>
                  <dt>Phạm vi kho</dt><dd className="mono">{header?.invCode || 'ALL'}</dd>
                  <dt>Trạng thái hiện tại</dt><dd><Badge text={header?.status || 'CHƯA CHẠY'} css={PERIOD_BADGE[header?.status]} /></dd>
                  <dt>Chạy đối soát gần nhất</dt><dd>{fmtDateTime(header?.lastRunAtUtc)}</dd>
                  <dt>Người phê duyệt (Checker)</dt><dd>{header?.approvedBy || 'Chưa phê duyệt'} · {fmtDateTime(header?.approvedAtUtc)}</dd>
                  <dt>Người khóa sổ cứng</dt><dd>{header?.lockedBy || 'Chưa khóa'} · {fmtDateTime(header?.lockedAtUtc)}</dd>
                  <dt>Ghi chú biên bản</dt><dd>{header?.note || '—'}</dd>
                </dl>
              </div>

              <div className="card" style={{ background: 'var(--brand-soft)', borderColor: 'var(--brand-border)' }}>
                <h2 style={{ marginBottom: 12 }}>Bảng điều khiển Maker-Checker Toàn kỳ</h2>
                <Field label="Tài khoản thực hiện (Maker / Checker)">
                  <input value={actor} onChange={e => setActor(e.target.value)} disabled={isLocked} />
                </Field>
                <Field label="Ghi chú phê duyệt / Lý do từ chối / Mở lại kỳ" style={{ marginTop: 10 }}>
                  <textarea rows={3} value={periodNote} disabled={isLocked} onChange={e => setPeriodNote(e.target.value)} placeholder="Ghi chú biên bản chốt tồn kho tháng…" />
                </Field>
                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginTop: 14 }}>
                  <button type="button" className="btn sm" disabled={busy || isLocked} onClick={() => runPeriodAction(api.runReconciliation)}>
                    1. Chạy Đối soát Engine
                  </button>
                  <button type="button" className="btn success sm" disabled={busy || isLocked} onClick={() => runPeriodAction(api.approvePeriod)}>
                    2. Phê duyệt Chốt kỳ (APPROVE)
                  </button>
                  {header?.id && (
                    <button type="button" className="btn danger sm" disabled={busy || isLocked} onClick={handleRejectPeriod}>
                      ✕ Từ chối Kỳ (REJECT)
                    </button>
                  )}
                  <button type="button" className="btn warning sm" disabled={busy || isLocked || header?.status !== 'APPROVED'} onClick={() => runPeriodAction(api.lockPeriod)}>
                    3. Khóa sổ cứng (LOCK)
                  </button>
                  {header?.status === 'APPROVED' && (
                    <button type="button" className="btn gray sm" disabled={busy} onClick={() => runPeriodAction(api.reopenPeriod, { note: periodNote || 'Mở lại kiểm kê bổ sung' })}>
                      ↺ Mở lại kỳ (REOPEN)
                    </button>
                  )}
                </div>
              </div>

              {matrixInstance && (
                <div className="card" style={{ gridColumn: '1 / -1' }}>
                  <h3 style={{ marginBottom: 10 }}>Lịch sử Chuỗi Ma trận Phê duyệt · <span className="mono">{matrixInstance.instanceCode}</span></h3>
                  <ApprovalStepTimeline logs={matrixInstance.decisionLogs || []} steps={matrixInstance.steps || []} />
                </div>
              )}
            </div>
          )}

          {tab === 'audit' && (
            <div className="grid-2">
              <div className="card">
                <div className="card-header" style={{ paddingBottom: 8, marginBottom: 12 }}>
                  <h3 style={{ margin: 0 }}>Dòng thời gian Kiểm toán ({logs.length})</h3>
                  <div style={{ display: 'flex', gap: 6 }}>
                    <button type="button" className="btn ghost xs" onClick={openAuditDiffDrawer}>Soi Field Diff Drawer</button>
                    <button type="button" className="btn ghost xs" onClick={() => navigate('/audit-trail')}>Mở Audit Inspector →</button>
                  </div>
                </div>
                <div className="timeline">
                  {logs.map(lg => (
                    <div key={lg.id} className="timeline-item">
                      <div className={`timeline-dot ${lg.actionType === 'APPROVE' || lg.actionType === 'LOCK' ? 'ok' : ''}`} />
                      <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                        <Badge text={lg.actionType} css={lg.actionType === 'LOCK' ? 'dark' : lg.actionType === 'APPROVE' ? 'success' : lg.actionType === 'REJECT' ? 'danger' : 'info'} />
                        <b>{lg.summary}</b>
                      </div>
                      <div className="muted" style={{ marginTop: 2 }}>
                        {lg.actor} · {fmtDateTime(lg.createdAtUtc)}
                      </div>
                      {lg.detailText && <div className="muted" style={{ marginTop: 2 }}>{lg.detailText}</div>}
                    </div>
                  ))}
                  {logs.length === 0 && <div className="muted">Chưa có sự kiện kiểm toán cho kỳ này.</div>}
                </div>
              </div>

              <div className="card" style={{ padding: 0 }}>
                <div className="card-header" style={{ padding: '12px 16px', margin: 0 }}>
                  <h3 className="card-title">Bảng Nhật ký Audit Log</h3>
                </div>
                <div className="table-wrap">
                  <table data-no-row-detail="true">
                    <thead>
                      <tr><th>Thời gian</th><th>Hành động</th><th>Người thực hiện</th><th>Tóm tắt</th></tr>
                    </thead>
                    <tbody>
                      {logs.map(lg => (
                        <tr key={lg.id}>
                          <td className="mono">{fmtDateTime(lg.createdAtUtc)}</td>
                          <td><Badge text={lg.actionType} css={lg.actionType === 'LOCK' ? 'dark' : lg.actionType === 'APPROVE' ? 'success' : lg.actionType === 'REJECT' ? 'danger' : 'info'} /></td>
                          <td className="mono">{lg.actor}</td>
                          <td><div><b>{lg.summary}</b></div><div className="muted">{lg.detailText || '—'}</div></td>
                        </tr>
                      ))}
                      {logs.length === 0 && <tr><td colSpan={4} className="center muted" style={{ padding: 16 }}>Chưa có dữ liệu nhật ký.</td></tr>}
                    </tbody>
                  </table>
                </div>
              </div>
            </div>
          )}
        </>
      )}

      <DelegateApproverModal
        open={delegateOpen}
        instance={matrixInstance}
        currentActor={actor || matrixInstance?.currentApprover || 'checker01'}
        onClose={() => setDelegateOpen(false)}
        onSubmitted={async (data) => {
          setFlash({ ok: true, text: data?.message || 'Đã ủy quyền phê duyệt.' })
          await loadWorkspace()
        }}
      />

      <VinaAuditDiffDrawer
        open={auditDrawerOpen}
        onClose={() => setAuditDrawerOpen(false)}
        title={`Kiểm toán Trường dữ liệu · Kỳ ${periodCode}`}
        subtitle="Theo dõi thay đổi Before/After từ Unified Entity Audit Trail"
        entries={auditEntries.length > 0 ? auditEntries : null}
        before={auditEntries[0]?.before || null}
        after={auditEntries[0]?.after || { periodCode, status: header?.status || 'RECONCILED', varianceQty: header?.varianceQty ?? 0 }}
        actor={auditEntries[0]?.actor || header?.approvedBy || 'system'}
        actionLabel={auditEntries[0]?.actionLabel || header?.status || 'SNAPSHOT'}
        timestamp={auditEntries[0]?.timestamp || header?.lastRunAtUtc}
      />
    </div>
  )
}

import React, { useCallback, useEffect, useState } from 'react'
import { api, fmtDateTime, fmtNum } from '../api'
import { Badge, Field, Flash, Modal } from './Ui'
import { Icon } from './EnterprisePrimitives'

const APPROVER_SUGGESTIONS = ['kcs01', 'kcs02', 'maker01', 'checker01', 'chief-acc', 'cfo', 'ceo', 'admin']

const STEP_STATUS_META = {
  APPROVED: { label: 'Đã duyệt', css: 'success', dot: '✓' },
  CURRENT: { label: 'Đang chờ duyệt', css: 'primary', dot: '●' },
  PENDING: { label: 'Chờ tới lượt', css: 'secondary', dot: '○' },
  REJECTED: { label: 'Từ chối', css: 'danger', dot: '✕' },
  RETURNED: { label: 'Trả lại', css: 'warning', dot: '↩' },
  ESCALATED: { label: 'Quá hạn · Leo thang', css: 'danger', dot: '⚡' },
  SKIPPED: { label: 'Bỏ qua', css: 'dark', dot: '—' }
}

const DECISION_BADGE = {
  SUBMIT: { label: 'TRÌNH DUYỆT', css: 'info' },
  APPROVE: { label: 'PHÊ DUYỆT', css: 'success' },
  REJECT: { label: 'TỪ CHỐI', css: 'danger' },
  RETURN: { label: 'TRẢ LẠI', css: 'warning' },
  DELEGATE: { label: 'ỦY QUYỀN', css: 'primary' },
  ESCALATE: { label: 'LEO THANG SLA', css: 'danger' }
}

export function formatSlaRemaining(minutes, isOverdue, status) {
  if (status === 'APPROVED' || status === 'REJECTED') return 'Đã hoàn tất'
  if (minutes === undefined || minutes === null) return '—'
  if (isOverdue || minutes <= 0) {
    const absH = Math.floor(Math.abs(minutes) / 60)
    const absM = Math.abs(minutes) % 60
    return absH > 0 ? `Quá hạn ${absH}g ${absM}p` : `Quá hạn ${absM}p`
  }
  const h = Math.floor(minutes / 60)
  const m = minutes % 60
  return h > 0 ? `Còn ${h}g ${m}p` : `Còn ${m}p`
}

/**
 * ApprovalProgressStepper — Hiển thị tiến trình phê duyệt N-cấp trực quan (hỗ trợ ủy quyền & leo thang SLA).
 */
export function ApprovalProgressStepper({ steps = [], currentStep = 1, compact = false }) {
  if (!Array.isArray(steps) || steps.length === 0) {
    return <div className="muted" style={{ fontSize: 12 }}>Chưa có chuỗi bước duyệt.</div>
  }

  return (
    <div
      className="stepper"
      style={{
        margin: compact ? '6px 0' : '10px 0 14px',
        gridTemplateColumns: compact
          ? `repeat(auto-fit, minmax(min(145px, 100%), 1fr))`
          : `repeat(auto-fit, minmax(min(185px, 100%), 1fr))`
      }}
      data-testid="approval-progress-stepper"
    >
      {steps.map((s, idx) => {
        const level = s.level ?? idx + 1
        const st = s.status || (level < currentStep ? 'APPROVED' : level === currentStep ? 'CURRENT' : 'PENDING')
        const meta = STEP_STATUS_META[st] || STEP_STATUS_META.PENDING
        const nodeCls = st === 'APPROVED' ? 'done' : (st === 'CURRENT' || st === 'ESCALATED' ? 'active' : '')
        const effApprover = s.escalatedTo || s.delegatedTo || s.approverCode || '—'

        return (
          <div
            key={level}
            className={`step-node ${nodeCls}`}
            style={{
              flexDirection: 'column',
              alignItems: 'flex-start',
              gap: 4,
              padding: compact ? '7px 9px' : '10px 12px',
              borderColor: st === 'REJECTED' || st === 'ESCALATED' ? 'var(--err-border)' : undefined,
              background: st === 'REJECTED' || st === 'ESCALATED' ? 'var(--err-bg)' : undefined
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', width: '100%', gap: 6 }}>
              <div style={{ display: 'flex', alignItems: 'center', gap: 7, minWidth: 0 }}>
                <div
                  className="step-dot"
                  style={{
                    width: 22,
                    height: 22,
                    fontSize: 11,
                    background: st === 'REJECTED' || st === 'ESCALATED' ? 'var(--err)' : st === 'RETURNED' ? 'var(--warn)' : undefined,
                    color: st === 'REJECTED' || st === 'ESCALATED' || st === 'RETURNED' ? '#fff' : undefined
                  }}
                >
                  {st === 'APPROVED' ? '✓' : st === 'REJECTED' ? '✕' : st === 'ESCALATED' ? '!' : level}
                </div>
                <span style={{ fontSize: 12, fontWeight: 700, color: 'var(--text)', overflowWrap: 'anywhere' }}>
                  Cấp {level}: {s.stepName || `Bước ${level}`}
                </span>
              </div>
            </div>

            <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap', fontSize: 11.5 }}>
              <span className="mono" style={{ fontWeight: 600, color: 'var(--brand)' }}>{effApprover}</span>
              {s.approverRole && <span className="muted">({s.approverRole})</span>}
              {s.slaHours ? <span className="pill" style={{ padding: '1px 6px', fontSize: 10.5 }}>SLA {s.slaHours}h</span> : null}
            </div>

            <div style={{ display: 'flex', alignItems: 'center', gap: 5, flexWrap: 'wrap' }}>
              <Badge text={meta.label} css={meta.css} />
              {s.delegatedTo && (
                <span className="muted" style={{ fontSize: 11 }}>Ủy quyền từ {s.approverCode}</span>
              )}
              {s.escalatedTo && (
                <span style={{ fontSize: 11, color: 'var(--err)', fontWeight: 600 }}>Leo thang → {s.escalatedTo}</span>
              )}
            </div>

            {s.decidedBy && (
              <div className="muted" style={{ fontSize: 11 }}>
                {s.decidedBy} · {fmtDateTime(s.decidedAtUtc)}
              </div>
            )}
          </div>
        )
      })}
    </div>
  )
}

/**
 * ApprovalStepTimeline — Dòng thời gian chi tiết mọi quyết định Submit / Approve / Reject / Return / Delegate / Escalate.
 */
export function ApprovalStepTimeline({ logs = [], steps = [] }) {
  return (
    <div data-testid="approval-step-timeline">
      {logs.length === 0 ? (
        <div className="muted" style={{ padding: '8px 0' }}>Chưa có nhật ký quyết định cho hồ sơ này.</div>
      ) : (
        <div className="timeline">
          {logs.map((lg, idx) => {
            const meta = DECISION_BADGE[lg.decision] || { label: lg.decision, css: 'secondary' }
            const isOk = lg.decision === 'APPROVE'
            return (
              <div key={lg.id || idx} className="timeline-item">
                <div className={`timeline-dot ${isOk ? 'ok' : ''}`} />
                <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                  <Badge text={meta.label} css={meta.css} />
                  <b>Bước {lg.stepOrder}: {lg.stepName}</b>
                </div>
                <div className="muted" style={{ marginTop: 2, fontSize: 12 }}>
                  Thực hiện: <span className="mono"><b>{lg.actor}</b></span>
                  {lg.targetActor ? <> → Chuyển tới: <span className="mono"><b>{lg.targetActor}</b></span></> : null}
                  {' · '}
                  {fmtDateTime(lg.createdAtUtc)}
                </div>
                {lg.comment && (
                  <div style={{ marginTop: 3, fontSize: 12.5, color: 'var(--text-secondary)' }}>
                    {lg.comment}
                  </div>
                )}
              </div>
            )
          })}
        </div>
      )}
      {steps.length > 0 && (
        <div style={{ marginTop: 12, paddingTop: 10, borderTop: '1px solid var(--border)', fontSize: 12 }}>
          <span className="muted">Tổng hợp chuỗi {steps.length} cấp: </span>
          {steps.map((s, i) => (
            <span key={s.level || i} className="mono">
              {i > 0 ? ' → ' : ''}
              <b>{s.escalatedTo || s.delegatedTo || s.approverCode}</b>
            </span>
          ))}
        </div>
      )}
    </div>
  )
}

/**
 * DelegateApproverModal — Hộp thoại ủy quyền bước phê duyệt hiện tại sang người duyệt thay thế.
 */
export function DelegateApproverModal({ open, instance, currentActor = 'admin', onClose, onSubmitted }) {
  const [targetApprover, setTargetApprover] = useState('')
  const [note, setNote] = useState('')
  const [busy, setBusy] = useState(false)
  const [err, setErr] = useState('')

  useEffect(() => {
    if (open) {
      const fallback = APPROVER_SUGGESTIONS.find(u => u !== instance?.currentApprover) || 'chief-acc'
      setTargetApprover(fallback)
      setNote('')
      setErr('')
    }
  }, [open, instance])

  if (!open || !instance) return null

  const handleSubmit = async (e) => {
    e.preventDefault()
    if (!targetApprover.trim()) {
      setErr('Vui lòng nhập hoặc chọn người nhận ủy quyền.')
      return
    }
    setBusy(true)
    setErr('')
    try {
      const { data } = await api.decideApproval(instance.id, {
        decision: 'Delegate',
        actor: currentActor || instance.currentApprover || 'admin',
        targetApprover: targetApprover.trim(),
        comment: note.trim() || `Ủy quyền bước ${instance.currentStep} sang ${targetApprover.trim()}`
      })
      onSubmitted?.(data)
      onClose?.()
    } catch (e2) {
      setErr(e2.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title={`Ủy quyền Phê duyệt · ${instance.instanceCode}`} onClose={onClose}>
      <form onSubmit={handleSubmit} className="form-grid" data-testid="delegate-approver-modal">
        <div style={{ gridColumn: '1 / -1', background: '#f8fafc', border: '1px solid var(--border)', borderRadius: 8, padding: '10px 12px' }}>
          <div style={{ fontSize: 12.5 }}><b>{instance.docTitle}</b></div>
          <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>
            Bước {instance.currentStep}/{instance.totalSteps}: {instance.currentStepName} · Người duyệt hiện tại: <span className="mono"><b>{instance.currentApprover}</b></span>
          </div>
        </div>

        {err && <div className="flash err" style={{ gridColumn: '1 / -1', marginBottom: 0 }}>{err}</div>}

        <Field label="Người nhận ủy quyền" style={{ gridColumn: '1 / -1' }}>
          <input
            value={targetApprover}
            onChange={(e) => setTargetApprover(e.target.value)}
            placeholder="VD: chief-acc, cfo, checker01..."
          />
          <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 6 }}>
            {APPROVER_SUGGESTIONS.filter(u => u !== instance.currentApprover).map(u => (
              <button
                key={u}
                type="button"
                className={`btn xs ${targetApprover === u ? '' : 'ghost'}`}
                onClick={() => setTargetApprover(u)}
              >
                {u}
              </button>
            ))}
          </div>
        </Field>

        <Field label="Lý do ủy quyền" style={{ gridColumn: '1 / -1' }}>
          <textarea
            rows={3}
            value={note}
            onChange={(e) => setNote(e.target.value)}
            placeholder="VD: Đi công tác / kiểm kê kho chi nhánh, bàn giao duyệt tạm thời..."
          />
        </Field>

        <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 6 }}>
          <button type="button" className="btn gray sm" onClick={onClose}>Hủy</button>
          <button type="submit" className="btn sm" disabled={busy}>
            {busy ? 'Đang lưu...' : 'Xác nhận Ủy quyền'}
          </button>
        </div>
      </form>
    </Modal>
  )
}

/**
 * ApprovalChainBuilder — Trình thiết kế chuỗi N bước phê duyệt (người duyệt, vai trò, SLA, cấp leo thang).
 */
export function ApprovalChainBuilder({ steps = [], onChange }) {
  const safeSteps = Array.isArray(steps) && steps.length > 0
    ? steps
    : [{ level: 1, stepName: 'Kiểm tra KCS', approverRole: 'KCS_LEAD', approverCode: 'kcs01', backupApproverCode: '', slaHours: 8, escalateToCode: 'chief-acc' }]

  const updateAt = (idx, patch) => {
    const next = safeSteps.map((s, i) => (i === idx ? { ...s, ...patch, level: i + 1 } : { ...s, level: i + 1 }))
    onChange?.(next)
  }

  const addStep = () => {
    const idx = safeSteps.length + 1
    const next = [
      ...safeSteps,
      {
        level: idx,
        stepName: idx === 2 ? 'Kế toán trưởng thẩm định' : idx === 3 ? 'CFO phê duyệt cuối' : `Cấp duyệt ${idx}`,
        approverRole: idx === 2 ? 'CHIEF_ACC' : idx === 3 ? 'CFO' : 'CHECKER',
        approverCode: idx === 2 ? 'chief-acc' : idx === 3 ? 'cfo' : 'checker01',
        backupApproverCode: 'admin',
        slaHours: idx >= 3 ? 24 : 12,
        escalateToCode: idx >= 3 ? 'ceo' : 'cfo'
      }
    ].map((s, i) => ({ ...s, level: i + 1 }))
    onChange?.(next)
  }

  const removeAt = (idx) => {
    if (safeSteps.length <= 1) return
    const next = safeSteps.filter((_, i) => i !== idx).map((s, i) => ({ ...s, level: i + 1 }))
    onChange?.(next)
  }

  const moveAt = (idx, dir) => {
    const target = idx + dir
    if (target < 0 || target >= safeSteps.length) return
    const copy = [...safeSteps]
    const tmp = copy[idx]
    copy[idx] = copy[target]
    copy[target] = tmp
    onChange?.(copy.map((s, i) => ({ ...s, level: i + 1 })))
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }} data-testid="approval-chain-builder">
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 8 }}>
        <span style={{ fontSize: 12.5, fontWeight: 700, color: 'var(--text)' }}>
          Chuỗi phê duyệt cấu hình ({safeSteps.length} cấp · Tổng SLA {safeSteps.reduce((acc, s) => acc + (Number(s.slaHours) || 0), 0)} giờ)
        </span>
        <button type="button" className="btn xs ghost" onClick={addStep}>+ Thêm cấp duyệt</button>
      </div>

      {safeSteps.map((s, idx) => (
        <div
          key={idx}
          style={{
            border: '1px solid var(--border)',
            borderRadius: 10,
            padding: '10px 12px',
            background: '#f8fafc',
            display: 'flex',
            flexDirection: 'column',
            gap: 8
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8, flexWrap: 'wrap' }}>
            <Badge text={`Cấp ${idx + 1}`} css="primary" />
            <div style={{ display: 'flex', gap: 4 }}>
              <button type="button" className="btn xs gray" disabled={idx === 0} onClick={() => moveAt(idx, -1)} title="Đưa lên">↑</button>
              <button type="button" className="btn xs gray" disabled={idx === safeSteps.length - 1} onClick={() => moveAt(idx, 1)} title="Đưa xuống">↓</button>
              <button type="button" className="btn xs danger" disabled={safeSteps.length <= 1} onClick={() => removeAt(idx)}>Xóa</button>
            </div>
          </div>

          <div className="form-grid" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))', gap: 8 }}>
            <Field label="Tên bước">
              <input value={s.stepName || ''} onChange={e => updateAt(idx, { stepName: e.target.value })} placeholder="VD: KCS xác nhận" />
            </Field>
            <Field label="Vai trò duyệt">
              <input value={s.approverRole || ''} onChange={e => updateAt(idx, { approverRole: e.target.value })} placeholder="KCS_LEAD / CHIEF_ACC / CFO" />
            </Field>
            <Field label="Người duyệt chính">
              <input value={s.approverCode || ''} onChange={e => updateAt(idx, { approverCode: e.target.value })} placeholder="kcs01 / chief-acc / cfo" />
            </Field>
            <Field label="SLA (giờ)">
              <input type="number" min={1} max={720} value={s.slaHours ?? 24} onChange={e => updateAt(idx, { slaHours: Number(e.target.value) || 24 })} />
            </Field>
            <Field label="Leo thang quá hạn tới">
              <input value={s.escalateToCode || ''} onChange={e => updateAt(idx, { escalateToCode: e.target.value })} placeholder="cfo / ceo" />
            </Field>
          </div>
        </div>
      ))}
    </div>
  )
}

/**
 * ApprovalMatrixPage — Cấu hình Ma trận Phê duyệt N-cấp theo ngưỡng chênh lệch, SLA & đối tượng kho.
 */
export function ApprovalMatrixPage({ onRuleChanged }) {
  const [rules, setRules] = useState([])
  const [docTypeFilter, setDocTypeFilter] = useState('ALL')
  const [loading, setLoading] = useState(true)
  const [flash, setFlash] = useState(null)
  const [editing, setEditing] = useState(null)
  const [saving, setSaving] = useState(false)

  const loadRules = useCallback(async () => {
    setLoading(true)
    try {
      const { data } = await api.approvalMatrixRules({ docType: docTypeFilter === 'ALL' ? '' : docTypeFilter })
      setRules(Array.isArray(data) ? data : [])
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }, [docTypeFilter])

  useEffect(() => { loadRules() }, [loadRules])

  const openNewModal = () => {
    setEditing({
      id: null,
      ruleCode: '',
      ruleName: '',
      docType: 'INV_BAL_PERIOD',
      invCode: 'ALL',
      minThreshold: 0,
      maxThreshold: '',
      priority: 15,
      autoApproveBelowMin: false,
      isActive: true,
      description: '',
      steps: [
        { level: 1, stepName: 'KCS kiểm tra thực tế', approverRole: 'KCS_LEAD', approverCode: 'kcs01', slaHours: 8, escalateToCode: 'chief-acc' },
        { level: 2, stepName: 'Kế toán trưởng duyệt', approverRole: 'CHIEF_ACC', approverCode: 'chief-acc', slaHours: 24, escalateToCode: 'cfo' }
      ]
    })
  }

  const openEditModal = (r) => {
    setEditing({
      id: r.id,
      ruleCode: r.ruleCode,
      ruleName: r.ruleName,
      docType: r.docType,
      invCode: r.invCode,
      minThreshold: r.minThreshold ?? 0,
      maxThreshold: r.maxThreshold ?? '',
      priority: r.priority ?? 10,
      autoApproveBelowMin: Boolean(r.autoApproveBelowMin),
      isActive: Boolean(r.isActive),
      description: r.description || '',
      steps: (r.steps && r.steps.length > 0)
        ? r.steps.map(s => ({ ...s }))
        : [{ level: 1, stepName: 'Kiểm tra & Duyệt', approverRole: 'CHECKER', approverCode: 'checker01', slaHours: 24, escalateToCode: 'cfo' }]
    })
  }

  const handleSave = async (e) => {
    e.preventDefault()
    if (!editing) return
    setSaving(true)
    setFlash(null)
    try {
      const payload = {
        ruleCode: editing.ruleCode || undefined,
        ruleName: editing.ruleName,
        docType: editing.docType,
        invCode: editing.invCode || 'ALL',
        minThreshold: Number(editing.minThreshold) || 0,
        maxThreshold: editing.maxThreshold === '' || editing.maxThreshold === null ? null : Number(editing.maxThreshold),
        priority: Number(editing.priority) || 10,
        autoApproveBelowMin: Boolean(editing.autoApproveBelowMin),
        isActive: Boolean(editing.isActive),
        description: editing.description,
        steps: editing.steps
      }
      const res = editing.id
        ? await api.updateApprovalMatrixRule(editing.id, payload)
        : await api.createApprovalMatrixRule(payload)
      setFlash({ ok: true, text: res.data?.message || 'Đã lưu quy tắc ma trận phê duyệt.' })
      setEditing(null)
      await loadRules()
      onRuleChanged?.()
    } catch (e2) {
      setFlash({ ok: false, text: e2.message })
    } finally {
      setSaving(false)
    }
  }

  const handleDelete = async (rule) => {
    try {
      const { data } = await api.deleteApprovalMatrixRule(rule.id)
      setFlash({ ok: true, text: data?.message || `Đã xóa ${rule.ruleCode}` })
      await loadRules()
      onRuleChanged?.()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  return (
    <div data-testid="approval-matrix-page">
      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 240 }}>
          <label>Loại chứng từ áp dụng</label>
          <select value={docTypeFilter} onChange={(e) => setDocTypeFilter(e.target.value)}>
            <option value="ALL">Tất cả loại chứng từ</option>
            <option value="INV_BAL_PERIOD">Chốt tồn kho định kỳ (INV_BAL_PERIOD)</option>
            <option value="INV_BAL_LINE">Giải trình dòng SKU (INV_BAL_LINE)</option>
            <option value="INV_OUT_FG">Xuất kho thành phẩm (INV_OUT_FG)</option>
            <option value="RECALL_CAMPAIGN">Chiến dịch thu hồi (RECALL_CAMPAIGN)</option>
          </select>
        </div>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginLeft: 'auto' }}>
          <button type="button" className="btn ghost sm" onClick={() => api.exportApprovalMatrixExcel().catch(e => setFlash({ ok: false, text: e.message }))}>
            <Icon name="order" size={14} /> Xuất Ma trận (.xlsx)
          </button>
          <button type="button" className="btn sm" onClick={openNewModal}>
            + Thêm Quy tắc Ma trận
          </button>
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table data-no-row-detail="true">
            <thead>
              <tr>
                <th>Mã quy tắc</th>
                <th>Tên quy tắc &amp; Mô tả</th>
                <th>Loại CT / Kho</th>
                <th className="right">Ngưỡng (Chênh lệch / SL)</th>
                <th>Chuỗi N-cấp &amp; SLA</th>
                <th>Trạng thái</th>
                <th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr><td colSpan={7} className="center muted" style={{ padding: 18 }}>Đang tải Ma trận Phê duyệt…</td></tr>
              ) : rules.length === 0 ? (
                <tr><td colSpan={7} className="center muted" style={{ padding: 18 }}>Chưa có quy tắc ma trận nào.</td></tr>
              ) : rules.map((r) => (
                <tr key={r.id}>
                  <td className="mono">
                    <b>{r.ruleCode}</b>
                    <div className="muted" style={{ fontSize: 11 }}>Ưu tiên #{r.priority}</div>
                  </td>
                  <td>
                    <div><b>{r.ruleName}</b></div>
                    <div className="muted" style={{ fontSize: 12 }}>{r.description || '—'}</div>
                  </td>
                  <td>
                    <Badge text={r.docType} css="info" />
                    <div className="mono muted" style={{ fontSize: 11.5, marginTop: 3 }}>Kho: {r.invCode}</div>
                  </td>
                  <td className="right tnum mono">
                    <b>{fmtNum(r.minThreshold)}</b> → <b>{r.maxThreshold === null || r.maxThreshold === undefined ? '∞' : fmtNum(r.maxThreshold)}</b>
                  </td>
                  <td>
                    <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap', alignItems: 'center' }}>
                      {(r.steps || []).map((s, idx) => (
                        <React.Fragment key={s.level || idx}>
                          {idx > 0 && <span className="muted">→</span>}
                          <span className="badge primary" title={`${s.stepName} · SLA ${s.slaHours}h · Leo thang: ${s.escalateToCode || '—'}`}>
                            {s.level}.{s.approverCode} ({s.slaHours}h)
                          </span>
                        </React.Fragment>
                      ))}
                    </div>
                  </td>
                  <td>
                    <Badge text={r.isActive ? 'HOẠT ĐỘNG' : 'TẠM NGƯNG'} css={r.isActive ? 'success' : 'secondary'} />
                  </td>
                  <td className="right">
                    <div style={{ display: 'inline-flex', gap: 5 }}>
                      <button type="button" className="btn xs ghost" onClick={() => openEditModal(r)}>Sửa chuỗi</button>
                      <button type="button" className="btn xs danger" onClick={() => handleDelete(r)}>Xóa</button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {editing && (
        <Modal
          wide
          title={editing.id ? `Chỉnh sửa Ma trận ${editing.ruleCode}` : 'Tạo Quy tắc Ma trận Phê duyệt N-cấp'}
          onClose={() => setEditing(null)}
        >
          <form onSubmit={handleSave} className="form-grid">
            <Field label="Mã quy tắc">
              <input
                value={editing.ruleCode}
                disabled={Boolean(editing.id)}
                onChange={e => setEditing({ ...editing, ruleCode: e.target.value })}
                placeholder="VD: MAT-VAR-CRITICAL"
              />
            </Field>
            <Field label="Tên quy tắc" style={{ gridColumn: 'span 2' }}>
              <input
                required
                value={editing.ruleName}
                onChange={e => setEditing({ ...editing, ruleName: e.target.value })}
                placeholder="VD: Phê duyệt chênh lệch kho trọng yếu"
              />
            </Field>
            <Field label="Loại chứng từ">
              <select value={editing.docType} onChange={e => setEditing({ ...editing, docType: e.target.value })}>
                <option value="INV_BAL_PERIOD">INV_BAL_PERIOD (Chốt tồn kỳ)</option>
                <option value="INV_BAL_LINE">INV_BAL_LINE (Giải trình SKU)</option>
                <option value="INV_OUT_FG">INV_OUT_FG (Xuất kho TP)</option>
                <option value="RECALL_CAMPAIGN">RECALL_CAMPAIGN (Thu hồi)</option>
                <option value="ALL">ALL (Mọi chứng từ)</option>
              </select>
            </Field>
            <Field label="Kho áp dụng">
              <input value={editing.invCode} onChange={e => setEditing({ ...editing, invCode: e.target.value })} placeholder="ALL hoặc HUNGYEN" />
            </Field>
            <Field label="Ngưỡng tối thiểu">
              <input type="number" step="0.01" value={editing.minThreshold} onChange={e => setEditing({ ...editing, minThreshold: e.target.value })} />
            </Field>
            <Field label="Ngưỡng tối đa (trống = ∞)">
              <input type="number" step="0.01" value={editing.maxThreshold} onChange={e => setEditing({ ...editing, maxThreshold: e.target.value })} placeholder="Không giới hạn" />
            </Field>
            <Field label="Độ ưu tiên (nhỏ chạy trước)">
              <input type="number" value={editing.priority} onChange={e => setEditing({ ...editing, priority: e.target.value })} />
            </Field>
            <Field label="Trạng thái kích hoạt">
              <label style={{ display: 'inline-flex', alignItems: 'center', gap: 8, marginTop: 8 }}>
                <input type="checkbox" checked={editing.isActive} onChange={e => setEditing({ ...editing, isActive: e.target.checked })} />
                <span>Đang áp dụng quy tắc này</span>
              </label>
            </Field>
            <Field label="Mô tả nghiệp vụ" style={{ gridColumn: '1 / -1' }}>
              <input value={editing.description} onChange={e => setEditing({ ...editing, description: e.target.value })} placeholder="Mô tả điều kiện kích hoạt ma trận..." />
            </Field>

            <div style={{ gridColumn: '1 / -1', marginTop: 4 }}>
              <ApprovalChainBuilder steps={editing.steps} onChange={(steps) => setEditing({ ...editing, steps })} />
            </div>

            <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 8 }}>
              <button type="button" className="btn gray sm" onClick={() => setEditing(null)}>Hủy</button>
              <button type="submit" className="btn sm" disabled={saving}>
                {saving ? 'Đang lưu...' : 'Lưu Quy tắc Ma trận'}
              </button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  )
}

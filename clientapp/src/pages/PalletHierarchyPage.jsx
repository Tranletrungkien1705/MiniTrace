import React, { useEffect, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, fmtDateTime } from '../api'
import { Badge, ExportButtons, Field, Flash, Modal, Pagination, usePagination } from '../components/Ui'

const STATUS_CSS = {
  OPEN: 'info',
  SEALED: 'primary',
  DISPATCHED: 'success',
  RECALLED: 'danger'
}

export default function PalletHierarchyPage() {
  const navigate = useNavigate()
  const [pallets, setPallets] = useState([])
  const [serials, setSerials] = useState([])
  const [agents, setAgents] = useState([])
  const [invs, setInvs] = useState([])
  const [q, setQ] = useState('')
  const [loading, setLoading] = useState(true)
  const [flash, setFlash] = useState(null)
  const [showPackModal, setShowPackModal] = useState(false)

  const loadAll = async (search = q) => {
    setLoading(true)
    try {
      const [pRes, sRes, aRes, iRes] = await Promise.all([
        api.pallets(search),
        api.serialBalances({}),
        api.mstAgents(),
        api.mstInventories()
      ])
      setPallets(pRes.data || [])
      setSerials(sRes.data || [])
      setAgents(aRes.data || [])
      setInvs(iRes.data || [])
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => { loadAll('') }, [])

  const pg = usePagination(pallets, 15)

  const stats = useMemo(() => ({
    total: pallets.length,
    sealed: pallets.filter((p) => p.status === 'SEALED').length,
    dispatched: pallets.filter((p) => p.status === 'DISPATCHED').length,
    recalled: pallets.filter((p) => p.status === 'RECALLED').length,
    totalCartons: pallets.reduce((s, p) => s + (p.cartonCount || 0), 0),
    totalSerials: pallets.reduce((s, p) => s + (p.serialCount || 0), 0)
  }), [pallets])

  return (
    <>
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Phân cấp Đóng gói Pallet SSCC-18</h1>
          <div className="muted">Quản lý cây đóng gói Serial → Hộp (Box) → Thùng (Carton) → Pallet SSCC-18</div>
        </div>
        <div className="sp" />
        <input
          style={{ maxWidth: 230 }}
          placeholder="Tìm SSCC, kho, đại lý…"
          value={q}
          onChange={(e) => setQ(e.target.value)}
          onKeyDown={(e) => e.key === 'Enter' && loadAll(q)}
        />
        <button type="button" className="btn ghost sm" onClick={() => loadAll(q)}>Tìm</button>
        <ExportButtons
          onError={(text) => setFlash({ ok: false, text })}
          getPayload={() => ({
            title: 'Danh sách Pallet SSCC-18',
            fileName: 'MiniTrace-Pallets-SSCC18',
            headers: ['Mã SSCC-18', 'Kho', 'Đại lý', 'Số thùng', 'Số Serial', 'Trạng thái', 'Vị trí', 'Niêm phong'],
            rows: pallets.map((p) => [p.palletSSCC, p.invCode, p.agentCode || '—', p.cartonCount, p.serialCount, p.status, p.location || '—', p.sealedAt || '—'])
          })}
        />
        <button type="button" className="btn sm" onClick={() => setShowPackModal(true)} data-testid="btn-pack-pallet">
          + Đóng Pallet SSCC
        </button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi">
          <div className="l">Tổng Pallet SSCC-18</div>
          <div className="v">{stats.total}</div>
          <div className="sub">{stats.totalCartons} thùng · {stats.totalSerials} serial</div>
        </div>
        <div className="kpi">
          <div className="l">Đang niêm phong</div>
          <div className="v" style={{ color: 'var(--brand)' }}>{stats.sealed}</div>
          <div className="sub">Sẵn sàng xuất kho</div>
        </div>
        <div className="kpi">
          <div className="l">Đã xuất đại lý</div>
          <div className="v" style={{ color: 'var(--ok)' }}>{stats.dispatched}</div>
          <div className="sub">Theo phiếu xuất FG</div>
        </div>
        <div className="kpi">
          <div className="l">Đang cảnh báo thu hồi</div>
          <div className="v" style={{ color: stats.recalled > 0 ? 'var(--err)' : 'var(--muted)' }}>{stats.recalled}</div>
          <div className="sub">Cấm luân chuyển kho</div>
        </div>
      </div>

      <div className="card" style={{ padding: 0 }} data-no-row-detail="true">
        <div className="table-scroll">
          <table data-no-row-detail="true">
            <thead>
              <tr>
                <th>Mã Pallet SSCC-18</th>
                <th>Kho</th>
                <th>Đại lý</th>
                <th className="right">Số thùng</th>
                <th className="right">Số Serial</th>
                <th>Trạng thái</th>
                <th>Vị trí / Ghi chú</th>
                <th>Cập nhật</th>
                <th className="right">Cây đóng gói</th>
              </tr>
            </thead>
            <tbody>
              {loading && (
                <tr><td colSpan={9} className="muted center" style={{ padding: 20 }}>Đang tải danh sách Pallet SSCC-18…</td></tr>
              )}
              {!loading && pg.pagedRows.map((p) => (
                <tr
                  key={p.id}
                  className="clickable"
                  onClick={() => navigate(`/pallets/${encodeURIComponent(p.palletSSCC)}`)}
                  onDoubleClick={() => navigate(`/pallets/${encodeURIComponent(p.palletSSCC)}`)}
                  title="Nhấp để mở chi tiết cây phân cấp Pallet & QR SSCC-18 toàn trang"
                  style={{ cursor: 'pointer' }}
                >
                  <td className="mono"><b>{p.palletSSCC}</b></td>
                  <td className="mono">{p.invCode}</td>
                  <td className="mono">{p.agentCode || '—'}</td>
                  <td className="right tnum"><b>{p.cartonCount}</b></td>
                  <td className="right tnum"><b>{p.serialCount}</b></td>
                  <td><Badge text={p.status} css={STATUS_CSS[p.status] || 'secondary'} /></td>
                  <td>
                    <div>{p.location || '—'}</div>
                    {p.remark && <div className="muted" style={{ fontSize: 11.5 }}>{p.remark}</div>}
                  </td>
                  <td className="muted" style={{ fontSize: 12 }}>{fmtDateTime(p.updatedAt)}</td>
                  <td className="right" onClick={(e) => e.stopPropagation()}>
                    <button type="button" className="btn xs ghost" onClick={() => navigate(`/pallets/${encodeURIComponent(p.palletSSCC)}`)}>Xem cây &amp; QR →</button>
                  </td>
                </tr>
              ))}
              {!loading && pg.pagedRows.length === 0 && (
                <tr><td colSpan={9} className="muted center" style={{ padding: 20 }}>Chưa có Pallet SSCC nào.</td></tr>
              )}
            </tbody>
          </table>
        </div>
        <Pagination page={pg.page} pageSize={pg.pageSize} totalCount={pg.totalCount} onPage={pg.setPage} onPageSize={pg.setPageSize} />
      </div>

      {showPackModal && (
        <PackPalletModal
          serials={serials}
          invs={invs}
          agents={agents}
          onClose={() => setShowPackModal(false)}
          onSaved={(msg, sscc) => {
            setShowPackModal(false)
            setFlash({ ok: true, text: msg })
            loadAll(q)
            if (sscc) navigate(`/pallets/${encodeURIComponent(sscc)}`)
          }}
        />
      )}
    </>
  )
}

function PackPalletModal({ serials, invs, agents, onClose, onSaved }) {
  const unpackedCartons = useMemo(() => {
    const map = new Map()
    for (const s of serials) {
      if (!s.canNo || s.palletSSCC || s.flagRecall === '1' || s.flagNG === '1') continue
      if (!map.has(s.canNo)) map.set(s.canNo, { canNo: s.canNo, invCode: s.invCode, count: 0, partCode: s.partCode })
      map.get(s.canNo).count++
    }
    return Array.from(map.values())
  }, [serials])

  const [selectedCans, setSelectedCans] = useState([])
  const [manualCanText, setManualCanText] = useState('')
  const [palletSSCC, setPalletSSCC] = useState('')
  const [invCode, setInvCode] = useState(invs[0]?.invCode || 'HUNGYEN')
  const [agentCode, setAgentCode] = useState('')
  const [location, setLocation] = useState('Kho Trung tâm Hưng Yên')
  const [remark, setRemark] = useState('')
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)

  const toggleCan = (canNo) => {
    setSelectedCans((prev) => prev.includes(canNo) ? prev.filter((x) => x !== canNo) : [...prev, canNo])
  }

  const submit = async () => {
    const extraCans = manualCanText.split(/[\r\n,]+/).map((x) => x.trim()).filter(Boolean)
    const canNos = Array.from(new Set([...selectedCans, ...extraCans]))
    if (canNos.length === 0) {
      setErr('Chọn ít nhất 1 mã thùng để đóng Pallet SSCC-18.')
      return
    }
    setBusy(true); setErr('')
    try {
      const r = await api.packPallet({
        palletSSCC: palletSSCC.trim() || null,
        invCode,
        agentCode: agentCode || null,
        location,
        remark: remark || null,
        canNos,
        seal: true,
        actor: 'admin'
      })
      onSaved(r.data.msg, r.data.pallet?.palletSSCC)
    } catch (e) {
      setErr(e.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title="Đóng gói Thùng → Pallet GS1 SSCC-18" onClose={onClose} wide>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="grid-2">
        <Field label="Mã SSCC-18 (để trống = tự sinh chuẩn GS1)">
          <input className="mono" value={palletSSCC} onChange={(e) => setPalletSSCC(e.target.value)} placeholder="VD: 008935011100000047" />
        </Field>
        <Field label="Kho thực hiện">
          <select value={invCode} onChange={(e) => setInvCode(e.target.value)}>
            {invs.length > 0
              ? invs.map((i) => <option key={i.invCode} value={i.invCode}>{i.invCode} — {i.invName}</option>)
              : <option value={invCode || 'HUNGYEN'}>{invCode || 'HUNGYEN'}</option>}
          </select>
        </Field>
        <Field label="Đại lý dự kiến (tùy chọn)">
          <select value={agentCode} onChange={(e) => setAgentCode(e.target.value)}>
            <option value="">Lưu kho chờ xuất</option>
            {agents.map((a) => <option key={a.agentCode} value={a.agentCode}>{a.agentCode} — {a.agentName}</option>)}
          </select>
        </Field>
        <Field label="Vị trí đóng gói">
          <input value={location} onChange={(e) => setLocation(e.target.value)} />
        </Field>
      </div>

      <Field label={`Thùng chưa gán Pallet (${unpackedCartons.length})`}>
        <div style={{ maxHeight: 160, overflowY: 'auto', border: '1px solid var(--border)', borderRadius: 8, padding: 8, background: '#f8fafc' }}>
          {unpackedCartons.map((c) => (
            <label key={c.canNo} style={{ display: 'flex', alignItems: 'center', gap: 8, padding: '4px 6px', margin: 0, cursor: 'pointer' }}>
              <input type="checkbox" checked={selectedCans.includes(c.canNo)} onChange={() => toggleCan(c.canNo)} />
              <span className="mono"><b>{c.canNo}</b></span>
              <span className="muted">({c.partCode} · {c.invCode} · {c.count} serial)</span>
            </label>
          ))}
          {unpackedCartons.length === 0 && <div className="muted" style={{ fontSize: 12 }}>Tất cả thùng mẫu đã có Pallet — nhập mã thùng thủ công bên dưới.</div>}
        </div>
      </Field>

      <Field label="Hoặc nhập thêm mã thùng (cách nhau dấu phẩy/xuống dòng)">
        <textarea rows={2} className="mono" value={manualCanText} onChange={(e) => setManualCanText(e.target.value)} placeholder="VD: THU-2026-0002" />
      </Field>
      <Field label="Ghi chú">
        <input value={remark} onChange={(e) => setRemark(e.target.value)} placeholder="Ghi chú niêm phong Pallet" />
      </Field>

      <div style={{ marginTop: 14, display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
        <button type="button" className="btn gray" onClick={onClose}>Hủy</button>
        <button type="button" className="btn" disabled={busy} onClick={submit}>
          {busy ? 'Đang đóng gói…' : 'Niêm phong Pallet SSCC-18'}
        </button>
      </div>
    </Modal>
  )
}

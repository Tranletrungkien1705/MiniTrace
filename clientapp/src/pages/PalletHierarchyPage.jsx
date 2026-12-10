import React, { useEffect, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, fmtDateTime } from '../api'
import { Badge, DetailDrawer, ExportButtons, Field, Flash, Modal, Pagination, usePagination } from '../components/Ui'
import { Icon } from '../components/EnterprisePrimitives'

const STATUS_CSS = {
  OPEN: 'info',
  SEALED: 'primary',
  DISPATCHED: 'success',
  RECALLED: 'danger'
}

export default function PalletHierarchyPage() {
  const [pallets, setPallets] = useState([])
  const [serials, setSerials] = useState([])
  const [agents, setAgents] = useState([])
  const [invs, setInvs] = useState([])
  const [q, setQ] = useState('')
  const [loading, setLoading] = useState(true)
  const [flash, setFlash] = useState(null)

  const [selectedSscc, setSelectedSscc] = useState(null)
  const [tree, setTree] = useState(null)
  const [treeLoading, setTreeLoading] = useState(false)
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

  const openTree = async (sscc) => {
    setSelectedSscc(sscc)
    setTree(null)
    setTreeLoading(true)
    try {
      const r = await api.palletTree(sscc)
      setTree(r.data)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setTreeLoading(false)
    }
  }

  const unpackTarget = async (sscc, { canNos, serialNos }) => {
    try {
      const r = await api.unpackPallet(sscc, { canNos, serialNos, actor: 'admin' })
      setFlash({ ok: true, text: r.data.msg })
      await loadAll(q)
      await openTree(sscc)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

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
          <h1 style={{ margin: 0 }}>Phân cấp Đóng gói GS1 Pallet SSCC-18</h1>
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
            title: 'Danh sách Pallet GS1 SSCC-18',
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

      <div className="card" style={{ padding: 0 }}>
        <div className="table-scroll">
          <table>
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
                <th className="right">Cây GS1</th>
              </tr>
            </thead>
            <tbody>
              {loading && (
                <tr><td colSpan={9} className="muted center" style={{ padding: 20 }}>Đang tải danh sách Pallet SSCC-18…</td></tr>
              )}
              {!loading && pg.pagedRows.map((p) => (
                <tr key={p.id} className="clickable" onClick={() => openTree(p.palletSSCC)} onDoubleClick={() => openTree(p.palletSSCC)} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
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
                    <button type="button" className="btn xs ghost" onClick={() => openTree(p.palletSSCC)}>Xem cây →</button>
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

      {selectedSscc && (
        <DetailDrawer
          title={`Cây Phân cấp GS1 · Pallet ${selectedSscc}`}
          subtitle={tree ? `${tree.totalCartons} thùng · ${tree.totalBoxes} hộp · ${tree.totalSerials} serial` : 'Đang tải…'}
          badge={tree && <Badge text={tree.pallet.status} css={STATUS_CSS[tree.pallet.status] || 'secondary'} />}
          onClose={() => { setSelectedSscc(null); setTree(null) }}
          wide
          footer={tree && (
            <>
              <Link to={`/recalls?q=${encodeURIComponent(tree.pallet.palletSSCC)}`} className="btn warning sm">
                Kiểm tra Tác động Thu hồi →
              </Link>
              <Link to={`/trace?code=${encodeURIComponent(tree.pallet.palletSSCC)}`} className="btn sm">
                Tra cứu Công khai GS1 ↗
              </Link>
            </>
          )}
        >
          {treeLoading && <div className="muted center" style={{ padding: 20 }}>Đang nạp cây phân cấp Pallet → Thùng → Hộp → Serial…</div>}
          {!treeLoading && tree && (
            <>
              <dl className="dl">
                <dt>SSCC-18</dt><dd className="mono"><b>{tree.pallet.palletSSCC}</b></dd>
                <dt>Kho / Đơn vị</dt><dd className="mono">{tree.pallet.invCode} / {tree.pallet.dlCode}</dd>
                <dt>Đại lý đích</dt><dd className="mono">{tree.pallet.agentCode || 'Lưu kho'}</dd>
                <dt>Vị trí</dt><dd>{tree.pallet.location || '—'}</dd>
                <dt>Đã xuất / Thu hồi</dt>
                <dd>{tree.dispatchedCount} đã xuất · <span style={{ color: tree.recalledCount > 0 ? 'var(--err)' : 'inherit' }}>{tree.recalledCount} thu hồi</span></dd>
              </dl>

              <div className="section-h">
                <span>Cấu trúc Thùng ({tree.cartons.length}) → Hộp → Serial</span>
                {tree.pallet.status !== 'DISPATCHED' && tree.totalSerials > 0 && (
                  <button
                    type="button"
                    className="btn xs danger"
                    onClick={() => unpackTarget(tree.pallet.palletSSCC, { canNos: [], serialNos: [] })}
                  >
                    Tháo toàn bộ Pallet
                  </button>
                )}
              </div>

              {tree.cartons.map((c) => (
                <div key={c.canNo} className="card" style={{ padding: '12px 14px', marginBottom: 10 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, marginBottom: 8 }}>
                    <div>
                      <Badge text="THÙNG (Carton)" css="dark" />{' '}
                      <b className="mono">{c.canNo}</b>{' '}
                      <span className="muted">({c.boxCount} hộp · {c.serialCount} serial)</span>
                    </div>
                    <div style={{ display: 'flex', gap: 6 }}>
                      {c.agentCode && <Badge text={c.agentCode} css="info" />}
                      {tree.pallet.status !== 'DISPATCHED' && !c.canNo.startsWith('(') && (
                        <button
                          type="button"
                          className="btn xs gray"
                          onClick={() => unpackTarget(tree.pallet.palletSSCC, { canNos: [c.canNo] })}
                        >
                          Tháo thùng
                        </button>
                      )}
                    </div>
                  </div>
                  {c.boxes.map((b) => (
                    <div key={b.boxNo} style={{ paddingLeft: 16, borderLeft: '2px solid var(--brand-border)', marginBottom: 6 }}>
                      <div style={{ fontSize: 12.5, fontWeight: 600, marginBottom: 4 }}>
                        <Icon name="package" size={13} /> Hộp: <span className="mono">{b.boxNo}</span> ({b.serialCount} serial)
                      </div>
                      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
                        {b.serials.map((s) => (
                          <Link
                            key={s.id}
                            to={`/trace?code=${encodeURIComponent(s.serialNo_Actual)}`}
                            className={`badge ${s.flagRecall === '1' ? 'danger' : s.flagSales === '1' ? 'success' : 'secondary'} mono`}
                            title={`${s.partCode} · ${s.serialNo_Actual}`}
                          >
                            {s.partCode}: {s.serialNo_Actual.split('?qr=').pop()}
                          </Link>
                        ))}
                      </div>
                    </div>
                  ))}
                </div>
              ))}
              {tree.cartons.length === 0 && (
                <div className="muted center" style={{ padding: 20 }}>Pallet đang trống (chưa gắn thùng/serial).</div>
              )}
            </>
          )}
        </DetailDrawer>
      )}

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
            if (sscc) openTree(sscc)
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
      setErr('Chọn ít nhất 1 mã thùng (CanNo) để đóng Pallet SSCC-18.')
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
            {invs.map((i) => <option key={i.invCode} value={i.invCode}>{i.invCode} — {i.invName}</option>)}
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

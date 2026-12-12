import QRCode from 'qrcode'
import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, fmtDateTime } from '../api'
import { Badge, ExportButtons, Flash } from '../components/Ui'
import { Icon } from '../components/EnterprisePrimitives'
import { openVinaMediaZoom } from '../vinacore-ui/index.js'

const STATUS_CSS = {
  OPEN: 'info',
  SEALED: 'primary',
  DISPATCHED: 'success',
  RECALLED: 'danger'
}

export default function PalletDetailPage() {
  const { sscc } = useParams()
  const navigate = useNavigate()
  const [tree, setTree] = useState(null)
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [flash, setFlash] = useState(null)
  const [tab, setTab] = useState('tree') // tree | serials
  const [q, setQ] = useState('')
  const [qrDataUrl, setQrDataUrl] = useState('')

  const load = useCallback(async () => {
    setLoading(true)
    try {
      const r = await api.palletTree(sscc)
      setTree(r.data)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }, [sscc])

  useEffect(() => { load() }, [load])

  useEffect(() => {
    if (!sscc) return
    const traceUrl = `${window.location.origin}/trace?code=${encodeURIComponent(sscc)}`
    QRCode.toDataURL(traceUrl, { width: 320, margin: 2, color: { dark: '#0f172a', light: '#ffffff' } })
      .then(setQrDataUrl)
      .catch(() => {})
  }, [sscc])

  const allSerials = useMemo(() => {
    if (!tree?.cartons) return []
    const list = []
    for (const c of tree.cartons) {
      for (const b of c.boxes || []) {
        for (const s of b.serials || []) {
          list.push({ ...s, canNo: c.canNo, boxNo: b.boxNo })
        }
      }
    }
    const term = q.trim().toLowerCase()
    if (!term) return list
    return list.filter(s => [s.serialNo_Actual, s.partCode, s.canNo, s.boxNo].some(v => String(v || '').toLowerCase().includes(term)))
  }, [tree, q])

  const unpackTarget = async ({ canNos = [], serialNos = [] }) => {
    if (!tree) return
    const label = canNos.length > 0 ? `thùng ${canNos.join(', ')}` : `toàn bộ Pallet ${tree.pallet.palletSSCC}`
    if (!window.confirm(`Xác nhận tháo ${label}?`)) return
    setBusy(true)
    try {
      const r = await api.unpackPallet(tree.pallet.palletSSCC, { canNos, serialNos, actor: 'admin' })
      setFlash({ ok: true, text: r.data.msg })
      await load()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const openQrZoom = () => {
    if (!qrDataUrl) return
    openVinaMediaZoom({
      src: qrDataUrl,
      title: `Tem QR GS1 Pallet SSCC-18: ${sscc}`,
      subtitle: `${window.location.origin}/trace?code=${sscc} · Khung tương phản cao sẵn sàng quét`,
      kind: 'qr',
      downloadName: `Pallet-SSCC-${sscc}.png`
    })
  }

  return (
    <div data-testid="pallet-detail-page">
      <ExportButtons
        onError={(text) => setFlash({ ok: false, text })}
        getPayload={() => ({
          title: `Chi tiết Phân cấp Pallet SSCC-18 · ${sscc}`,
          subtitle: tree ? `${tree.totalCartons} thùng · ${tree.totalBoxes} hộp · ${tree.totalSerials} serial` : '',
          fileName: `MiniTrace-Pallet-${sscc}`,
          headers: ['Mã Thùng (Carton)', 'Mã Hộp (Box)', 'Mã SP', 'Serial thực tế', 'Trạng thái bán', 'Thu hồi'],
          rows: allSerials.map(s => [s.canNo, s.boxNo, s.partCode, s.serialNo_Actual, s.flagSales === '1' ? 'Đã xuất' : 'Trong kho', s.flagRecall === '1' ? 'THU HỒI' : 'Bình thường'])
        })}
      />

      <div className="card" style={{ padding: '14px 18px', marginBottom: 14 }}>
        <div className="toolbar" style={{ marginBottom: 0, gap: 10 }}>
          <button type="button" className="btn ghost sm" onClick={() => navigate('/pallets')}>
            ← Phân cấp Pallet SSCC-18
          </button>
          <div style={{ minWidth: 0, flex: '1 1 240px' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              <h1 style={{ margin: 0, fontSize: 19 }} className="mono">Pallet SSCC-18 · {sscc}</h1>
              {tree?.pallet && <Badge text={tree.pallet.status} css={STATUS_CSS[tree.pallet.status] || 'secondary'} />}
            </div>
            <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>
              {tree ? `Kho ${tree.pallet.invCode} · ${tree.totalCartons} thùng · ${tree.totalBoxes} hộp · ${tree.totalSerials} serial · Cập nhật ${fmtDateTime(tree.pallet.updatedAt)}` : 'Đang nạp cây phân cấp GS1 SSCC-18…'}
            </div>
          </div>
          {tree && (
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <button type="button" className="btn ghost sm" onClick={openQrZoom} disabled={!qrDataUrl}>
                <Icon name="qr" size={14} /> Phóng to QR SSCC
              </button>
              <Link to={`/recalls?q=${encodeURIComponent(tree.pallet.palletSSCC)}`} className="btn warning sm">
                Kiểm tra Thu hồi →
              </Link>
              <Link to={`/trace?code=${encodeURIComponent(tree.pallet.palletSSCC)}`} className="btn sm">
                Tra cứu Công khai ↗
              </Link>
            </div>
          )}
        </div>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {loading ? (
        <div className="card muted center" style={{ padding: 28 }}>Đang tải cây phân cấp Pallet → Thùng → Hộp → Serial…</div>
      ) : !tree ? (
        <div className="card center" style={{ padding: 28 }}>
          <div className="muted">Không tìm thấy Pallet SSCC-18 "{sscc}".</div>
          <button type="button" className="btn sm" style={{ marginTop: 12 }} onClick={() => navigate('/pallets')}>Quay lại danh sách Pallet</button>
        </div>
      ) : (
        <>
          {/* Summary + Scannable QR Zoom Card */}
          <div className="grid-2" style={{ gridTemplateColumns: 'minmax(0, 1fr) 260px', alignItems: 'stretch', marginBottom: 14 }}>
            <div className="card" style={{ marginBottom: 0 }}>
              <div className="kpi-grid" style={{ marginBottom: 14 }}>
                <div className="kpi"><div className="kpi-label">Tổng Thùng (Carton)</div><div className="kpi-val tnum">{tree.totalCartons}</div></div>
                <div className="kpi"><div className="kpi-label">Tổng Hộp (Box)</div><div className="kpi-val tnum">{tree.totalBoxes}</div></div>
                <div className="kpi"><div className="kpi-label">Tổng tem Serial</div><div className="kpi-val tnum" style={{ color: 'var(--brand)' }}>{tree.totalSerials}</div></div>
                <div className="kpi">
                  <div className="kpi-label">Đã xuất / Thu hồi</div>
                  <div className="kpi-val tnum">{tree.dispatchedCount} / <span style={{ color: tree.recalledCount > 0 ? 'var(--err)' : 'inherit' }}>{tree.recalledCount}</span></div>
                </div>
              </div>
              <dl className="dl" style={{ marginBottom: 0 }}>
                <dt>Mã GS1 SSCC-18</dt><dd className="mono"><b>{tree.pallet.palletSSCC}</b></dd>
                <dt>Kho / Đơn vị</dt><dd className="mono">{tree.pallet.invCode} / {tree.pallet.dlCode}</dd>
                <dt>Đại lý đích</dt><dd className="mono">{tree.pallet.agentCode || 'Lưu kho chờ xuất'}</dd>
                <dt>Vị trí niêm phong</dt><dd>{tree.pallet.location || '—'}</dd>
                <dt>Ghi chú</dt><dd>{tree.pallet.remark || '—'}</dd>
              </dl>
            </div>

            <div className="card center" style={{ marginBottom: 0, display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', gap: 10 }}>
              <div style={{ fontSize: 12, fontWeight: 700, color: 'var(--brand)', textTransform: 'uppercase' }}>Tem QR GS1 SSCC-18</div>
              {qrDataUrl ? (
                <div
                  className="qr-box"
                  onClick={openQrZoom}
                  title="Nhấp để phóng to mã QR sẵn sàng quét"
                  style={{ padding: 10, background: '#fff', border: '2px solid var(--brand-border)', borderRadius: 12, cursor: 'zoom-in' }}
                >
                  <img
                    src={qrDataUrl}
                    alt={`QR Pallet ${sscc}`}
                    data-zoomable="1"
                    data-zoom-title={`Tem QR GS1 Pallet SSCC-18: ${sscc}`}
                    data-zoom-subtitle="Quét bằng điện thoại để mở trang truy xuất công khai"
                    style={{ width: 156, height: 156, display: 'block', imageRendering: 'pixelated' }}
                  />
                </div>
              ) : (
                <div className="muted" style={{ padding: 30 }}>Đang sinh mã QR…</div>
              )}
              <div className="mono" style={{ fontSize: 11.5, fontWeight: 700, wordBreak: 'break-all' }}>{sscc}</div>
              <button type="button" className="btn ghost xs" onClick={openQrZoom} disabled={!qrDataUrl}>
                🔍 Phóng to &amp; Tải QR
              </button>
            </div>
          </div>

          <div className="toolbar" style={{ marginBottom: 12 }}>
            <div className="tabs" style={{ marginBottom: 0 }}>
              <button type="button" className={`tab-btn ${tab === 'tree' ? 'active' : ''}`} onClick={() => setTab('tree')}>
                1. Cây Phân cấp Thùng ({tree.cartons.length}) → Hộp → Serial
              </button>
              <button type="button" className={`tab-btn ${tab === 'serials' ? 'active' : ''}`} onClick={() => setTab('serials')}>
                2. Bảng danh sách Serial ({allSerials.length})
              </button>
            </div>
            <div className="sp" />
            <input style={{ maxWidth: 240 }} placeholder="Lọc mã thùng, hộp, serial, SP…" value={q} onChange={e => setQ(e.target.value)} />
            {tree.pallet.status !== 'DISPATCHED' && tree.totalSerials > 0 && (
              <button type="button" className="btn danger sm" disabled={busy} onClick={() => unpackTarget({})}>
                Tháo toàn bộ Pallet
              </button>
            )}
          </div>

          {tab === 'tree' && (
            <div>
              {tree.cartons.map((c) => (
                <div key={c.canNo} className="card" style={{ padding: '14px 16px', marginBottom: 12 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, marginBottom: 10, flexWrap: 'wrap' }}>
                    <div>
                      <Badge text="THÙNG (Carton)" css="dark" />{' '}
                      <b className="mono" style={{ fontSize: 14 }}>{c.canNo}</b>{' '}
                      <span className="muted">({c.boxCount} hộp · {c.serialCount} serial)</span>
                    </div>
                    <div style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                      {c.agentCode && <Badge text={c.agentCode} css="info" />}
                      {tree.pallet.status !== 'DISPATCHED' && !c.canNo.startsWith('(') && (
                        <button type="button" className="btn xs gray" disabled={busy} onClick={() => unpackTarget({ canNos: [c.canNo] })}>
                          Tháo thùng khỏi Pallet
                        </button>
                      )}
                    </div>
                  </div>
                  {(c.boxes || []).map((b) => (
                    <div key={b.boxNo} style={{ paddingLeft: 16, borderLeft: '3px solid var(--brand-border)', marginBottom: 8 }}>
                      <div style={{ fontSize: 12.5, fontWeight: 700, marginBottom: 6 }}>
                        <Icon name="package" size={13} /> Hộp (Box): <span className="mono">{b.boxNo}</span> ({b.serialCount} serial)
                      </div>
                      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
                        {(b.serials || []).map((s) => (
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
                <div className="card muted center" style={{ padding: 24 }}>Pallet đang trống (chưa gắn thùng/serial).</div>
              )}
            </div>
          )}

          {tab === 'serials' && (
            <div className="card" style={{ padding: 0 }}>
              <div className="table-scroll">
                <table>
                  <thead>
                    <tr><th>#</th><th>Thùng (Carton)</th><th>Hộp (Box)</th><th>Mã SP</th><th>Mã Serial</th><th>Trạng thái</th><th className="right">Tra cứu</th></tr>
                  </thead>
                  <tbody>
                    {allSerials.map((s, idx) => (
                      <tr key={s.id || idx}>
                        <td>{idx + 1}</td>
                        <td className="mono">{s.canNo}</td>
                        <td className="mono">{s.boxNo}</td>
                        <td className="mono"><b>{s.partCode}</b></td>
                        <td className="mono">{s.serialNo_Actual}</td>
                        <td>
                          {s.flagRecall === '1'
                            ? <Badge text="THU HỒI" css="danger" />
                            : s.flagSales === '1'
                              ? <Badge text="Đã xuất bán" css="success" />
                              : <Badge text="Trong kho" css="secondary" />}
                        </td>
                        <td className="right">
                          <Link to={`/trace?code=${encodeURIComponent(s.serialNo_Actual)}`} className="btn xs ghost">Tra cứu ↗</Link>
                        </td>
                      </tr>
                    ))}
                    {allSerials.length === 0 && <tr><td colSpan={7} className="muted center" style={{ padding: 20 }}>Không có serial phù hợp bộ lọc.</td></tr>}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </>
      )}
    </div>
  )
}

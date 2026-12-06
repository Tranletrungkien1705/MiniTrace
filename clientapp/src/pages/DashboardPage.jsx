import React, { useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, fmtDateTime, fmtNum } from '../api'
import { Badge, Flash } from '../components/Ui'

export default function DashboardPage() {
  const nav = useNavigate()
  const [dash, setDash] = useState(null)
  const [cache, setCache] = useState('')
  const [about, setAbout] = useState(null)
  const [recentUnits, setRecentUnits] = useState([])
  const [quickCode, setQuickCode] = useState('')
  const [err, setErr] = useState('')

  const load = async () => {
    try {
      const [dRes, aRes, uRes] = await Promise.all([
        api.dashboard(),
        api.systemAbout(),
        api.units('')
      ])
      setDash(dRes.data)
      setCache(dRes.cache || '')
      setAbout(aRes.data)
      setRecentUnits((uRes.data || []).slice(0, 6))
      setErr('')
    } catch (e) {
      setErr(e.message)
    }
  }

  useEffect(() => { load() }, [])

  const goTrace = (e) => {
    e.preventDefault()
    if (!quickCode.trim()) return
    nav(`/trace?code=${encodeURIComponent(quickCode.trim())}`)
  }

  if (!dash && !err) return <p className="muted">Đang tải dữ liệu tổng quan…</p>

  const maxStage = dash ? Math.max(1, ...dash.byStage.map((s) => s.count)) : 1
  const counts = about?.counts || {}

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Tổng quan MiniTrace × InBrand</h1>
        {cache && <span className="pill">Redis cache: {cache}</span>}
        <div className="sp" />
        <button type="button" className="btn ghost sm" onClick={load}>↻ Làm mới</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="card" style={{ background: 'linear-gradient(135deg, #0f172a, #1e3a8a)', color: '#fff', border: 'none' }}>
        <div className="row" style={{ alignItems: 'center' }}>
          <div style={{ flex: 2 }}>
            <div style={{ fontSize: 12, textTransform: 'uppercase', letterSpacing: '0.06em', opacity: 0.75 }}>
              Tra cứu công khai chuẩn GS1 CTE/KDE &amp; Tem xác thực
            </div>
            <div style={{ fontSize: 18, fontWeight: 700, marginTop: 4 }}>
              Kiểm tra nhanh hành trình lô hàng hoặc mã QR sản phẩm
            </div>
          </div>
          <form onSubmit={goTrace} style={{ flex: 2, display: 'flex', gap: 8 }}>
            <input
              value={quickCode}
              onChange={(e) => setQuickCode(e.target.value)}
              placeholder="Nhập mã truy xuất (VD: 89DEMO0001AB)…"
              style={{ borderColor: 'rgba(255,255,255,0.25)' }}
            />
            <button type="submit" className="btn warning">Tra cứu ngay</button>
          </form>
        </div>
      </div>

      <div className="section-t">Chỉ số Chuỗi Truy xuất (GS1 CTE/KDE)</div>
      {dash && (
        <div className="grid kpis" style={{ marginBottom: 16 }}>
          <div className="kpi">
            <div className="v">{fmtNum(dash.products)}</div>
            <div className="l">Sản phẩm truy xuất</div>
          </div>
          <div className="kpi">
            <div className="v" style={{ color: 'var(--brand)' }}>{fmtNum(dash.units)}</div>
            <div className="l">Đơn vị / Lô truy xuất</div>
          </div>
          <div className="kpi">
            <div className="v" style={{ color: 'var(--info)' }}>{fmtNum(dash.events)}</div>
            <div className="l">Sự kiện chuỗi cung ứng</div>
          </div>
          <div className="kpi">
            <div className="v" style={{ color: 'var(--success)' }}>{fmtNum(dash.completed)}</div>
            <div className="l">Đã đến tay NTD (Đã bán)</div>
          </div>
        </div>
      )}

      <div className="section-t">Chỉ số Kho Tem &amp; Vận hành InBrand</div>
      <div className="grid kpis" style={{ marginBottom: 18 }}>
        <div className="kpi">
          <div className="v">{fmtNum(counts.parts)}</div>
          <div className="l">Danh mục Mst_Part</div>
        </div>
        <div className="kpi">
          <div className="v">{fmtNum(counts.agents)}</div>
          <div className="l">Đại lý phân phối</div>
        </div>
        <div className="kpi">
          <div className="v">{fmtNum(counts.inventories)}</div>
          <div className="l">Kho hàng</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ color: 'var(--primary)' }}>{fmtNum(counts.serialBalances)}</div>
          <div className="l">Serial tồn kho</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ color: 'var(--success)' }}>{fmtNum(counts.inDocs)}</div>
          <div className="l">Phiếu nhập kho TP</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ color: 'var(--warning)' }}>{fmtNum(counts.outDocs)}</div>
          <div className="l">Phiếu xuất kho TP</div>
        </div>
      </div>

      <div className="grid-2">
        <div className="card funnel">
          <div className="card-header-row">
            <h2 style={{ margin: 0 }}>Phễu đơn vị theo 8 giai đoạn GS1</h2>
            <button type="button" className="btn ghost xs" onClick={() => nav('/units')}>Mở Đơn vị truy xuất</button>
          </div>
          {(dash?.byStage || []).map((s) => (
            <div className="bar" key={s.stage} style={{ cursor: 'pointer' }} onClick={() => nav('/units')}>
              <div className="lbl">{s.stageText}</div>
              <div className="track">
                <div className="fill" style={{ width: `${(s.count / maxStage) * 100}%` }} />
              </div>
              <div className="n">{s.count}</div>
            </div>
          ))}
        </div>

        <div className="card">
          <div className="card-header-row">
            <h2 style={{ margin: 0 }}>Lô / Đơn vị truy xuất gần nhất</h2>
            <button type="button" className="btn ghost xs" onClick={() => nav('/units')}>Xem tất cả</button>
          </div>
          <div className="table-scroll">
            <table>
              <thead>
                <tr>
                  <th>Mã truy xuất</th>
                  <th>Sản phẩm</th>
                  <th>Số lô</th>
                  <th>Chặng cuối</th>
                  <th>Ngày tạo</th>
                </tr>
              </thead>
              <tbody>
                {recentUnits.map((u) => (
                  <tr key={u.id} style={{ cursor: 'pointer' }} onClick={() => nav(`/trace?code=${encodeURIComponent(u.code)}`)}>
                    <td className="mono">{u.code}</td>
                    <td>{u.product}</td>
                    <td>{u.lotNo || '—'}</td>
                    <td>
                      <Badge text={u.lastStage || 'Chưa có'} css={u.lastStage === 'Đã bán' ? 'success' : 'info'} />
                    </td>
                    <td className="muted" style={{ fontSize: 12 }}>{fmtDateTime(u.createdAt)}</td>
                  </tr>
                ))}
                {recentUnits.length === 0 && (
                  <tr>
                    <td colSpan={5} className="muted center" style={{ padding: 16 }}>Chưa có đơn vị truy xuất.</td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      </div>

      <div className="card">
        <h2>Lối tắt nghiệp vụ nhanh</h2>
        <div className="row">
          <button type="button" className="btn ghost" onClick={() => nav('/units')}>+ Sinh lô &amp; Sự kiện truy xuất</button>
          <button type="button" className="btn ghost" onClick={() => nav('/serial-scan')}>Quét ghép Serial - Hộp - Thùng</button>
          <button type="button" className="btn ghost" onClick={() => nav('/inv-in')}>Lập phiếu nhập kho TP &amp; Import Excel</button>
          <button type="button" className="btn ghost" onClick={() => nav('/inv-out')}>Lập phiếu xuất kho &amp; Duyệt phiếu</button>
          <button type="button" className="btn ghost" onClick={() => nav('/reports')}>Xem 4 báo cáo tồn kho &amp; XNT</button>
        </div>
      </div>
    </>
  )
}

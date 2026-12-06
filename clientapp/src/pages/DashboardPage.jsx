/**
 * DashboardPage.jsx — Bảng điều khiển Điều hành Truy xuất nguồn gốc & Kho Serial InBrand.
 * Hiển thị KPI điều hành, biểu đồ SVG phễu 8 chặng GS1, biểu đồ Donut phân bổ tồn kho Serial,
 * ô tra cứu QR nhanh và danh sách lô hàng mới nhất.
 */
import React, { useEffect, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, fmtDateTime, fmtNum } from '../api'
import { Badge, Flash } from '../components/Ui'
import { EnterpriseBarChart, EnterpriseDonutChart, Icon } from '../components/EnterprisePrimitives'

const STAGE_SHORT = [
  'Sản xuất',
  'Kiểm định',
  'Đóng gói',
  'Nhập kho',
  'Vận chuyển',
  'Đại lý',
  'Bày bán',
  'Đã bán'
]

/**
 * Trang Tổng quan Điều hành InBrand GS1 Trace Pro.
 * @returns {JSX.Element}
 */
export default function DashboardPage() {
  const nav = useNavigate()
  const [dash, setDash] = useState(null)
  const [cache, setCache] = useState('')
  const [about, setAbout] = useState(null)
  const [recentUnits, setRecentUnits] = useState([])
  const [serialRows, setSerialRows] = useState([])
  const [quickCode, setQuickCode] = useState('')
  const [err, setErr] = useState('')

  const load = async () => {
    try {
      const [dRes, aRes, uRes, sRes] = await Promise.all([
        api.dashboard(),
        api.systemAbout(),
        api.units(''),
        api.serialBalances({})
      ])
      setDash(dRes.data)
      setCache(dRes.cache || '')
      setAbout(aRes.data)
      setRecentUnits((uRes.data || []).slice(0, 6))
      setSerialRows(sRes.data || [])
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

  const stageBars = useMemo(() => {
    const palette = ['#065f46', '#047857', '#059669', '#0d9488', '#0284c7', '#2563eb', '#d97706', '#10b981']
    return (dash?.byStage || []).map((s, idx) => ({
      label: STAGE_SHORT[s.stage] || s.stageText,
      value: s.count,
      color: palette[idx % palette.length]
    }))
  }, [dash])

  const serialDonut = useMemo(() => {
    const sold = serialRows.filter((s) => s.flagSales === '1').length
    const inCanOrBox = serialRows.filter((s) => s.flagSales !== '1' && (s.flagCan === '1' || s.flagBox === '1')).length
    const mappedOnly = serialRows.filter((s) => s.flagSales !== '1' && s.flagCan !== '1' && s.flagBox !== '1').length
    return [
      { label: 'Đã đóng hộp/thùng (Sẵn xuất)', value: inCanOrBox, color: '#065f46' },
      { label: 'Đã xuất bán đại lý', value: sold, color: '#10b981' },
      { label: 'Serial mới gắn SP', value: mappedOnly, color: '#0284c7' }
    ]
  }, [serialRows])

  if (!dash && !err) return <p className="muted">Đang tải dữ liệu tổng quan…</p>

  const counts = about?.counts || {}

  return (
    <>
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Tổng quan Điều hành InBrand × GS1</h1>
          <div className="muted">Giám sát chuỗi truy xuất 8 chặng CTE/KDE và tồn kho tem xác thực</div>
        </div>
        {cache && <span className="pill">Redis cache: {cache}</span>}
        <div className="sp" />
        <button type="button" className="btn ghost sm" onClick={load}>↻ Làm mới dữ liệu</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      {/* Hero tra cứu QR nhanh */}
      <div className="card" style={{ background: 'linear-gradient(135deg, #064e3b, #065f46 58%, #047857)', color: '#fff', border: 'none', boxShadow: '0 8px 24px -8px rgba(6, 95, 70, 0.35)' }}>
        <div className="row" style={{ alignItems: 'center', gap: 16 }}>
          <div style={{ flex: 2, minWidth: 260 }}>
            <div style={{ fontSize: 11.5, textTransform: 'uppercase', letterSpacing: '0.07em', color: '#a7f3d0', fontWeight: 700 }}>
              Tra cứu công khai chuẩn GS1 CTE/KDE &amp; Tem PIN
            </div>
            <div style={{ fontSize: 18.5, fontWeight: 800, marginTop: 4, letterSpacing: '-0.01em' }}>
              Kiểm tra nhanh hành trình lô hàng hoặc mã QR sản phẩm
            </div>
          </div>
          <form onSubmit={goTrace} style={{ flex: 2, minWidth: 260, display: 'flex', gap: 8 }}>
            <input
              value={quickCode}
              onChange={(e) => setQuickCode(e.target.value)}
              placeholder="Nhập mã truy xuất (VD: 89DEMO0001AB, 89VGC2026001)…"
              style={{ borderColor: 'rgba(167,243,208,0.4)', background: '#ffffff', color: '#0f172a' }}
            />
            <button type="submit" className="btn warning" style={{ flex: 'none' }}>
              <Icon name="qr" size={15} /> Tra cứu ngay
            </button>
          </form>
        </div>
      </div>

      {/* Executive KPI Cards */}
      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top">
            <span className="kpi-label">Sản phẩm GS1</span>
            <span className="kpi-icon"><Icon name="package" /></span>
          </div>
          <div className="kpi-val">{fmtNum(dash?.products)}</div>
          <div className="kpi-sub">
            <span>Danh mục Mst_Part: <b>{fmtNum(counts.parts)}</b></span>
            <span className="delta-up">GS1</span>
          </div>
        </div>

        <div className="kpi">
          <div className="kpi-top">
            <span className="kpi-label">Lô / Đơn vị truy xuất</span>
            <span className="kpi-icon"><Icon name="layers" /></span>
          </div>
          <div className="kpi-val" style={{ color: 'var(--brand)' }}>{fmtNum(dash?.units)}</div>
          <div className="kpi-sub">
            <span>Sự kiện CTE: <b>{fmtNum(dash?.events)}</b></span>
            <span className="delta-up">8 chặng</span>
          </div>
        </div>

        <div className="kpi">
          <div className="kpi-top">
            <span className="kpi-label">Serial tồn &amp; xuất kho</span>
            <span className="kpi-icon"><Icon name="qr" /></span>
          </div>
          <div className="kpi-val">{fmtNum(counts.serialBalances)}</div>
          <div className="kpi-sub">
            <span>Kho: <b>{fmtNum(counts.inventories)}</b> · ĐL: <b>{fmtNum(counts.agents)}</b></span>
            <span className="delta-up">45 cột</span>
          </div>
        </div>

        <div className="kpi">
          <div className="kpi-top">
            <span className="kpi-label">Chứng từ Nhập / Xuất TP</span>
            <span className="kpi-icon"><Icon name="warehouse" /></span>
          </div>
          <div className="kpi-val">{fmtNum((counts.inDocs || 0) + (counts.outDocs || 0))}</div>
          <div className="kpi-sub">
            <span>Nhập: <b>{fmtNum(counts.inDocs)}</b> · Xuất: <b>{fmtNum(counts.outDocs)}</b></span>
            <span className="delta-up">Đã bán: {fmtNum(dash?.completed)}</span>
          </div>
        </div>
      </div>

      {/* Charts Grid: 8-Stage GS1 Funnel + Lot/Serial Inventory Donut */}
      <div className="charts-grid">
        <div className="card" style={{ marginBottom: 0 }}>
          <div className="card-header">
            <div>
              <h2 className="card-title">Phễu Chuỗi Truy xuất 8 Giai đoạn GS1</h2>
              <div className="muted">Phân bố số lượng lô/đơn vị theo trạng thái cuối trên chuỗi cung ứng</div>
            </div>
            <button type="button" className="btn ghost xs" onClick={() => nav('/units')}>Chi tiết Lô/Đơn vị</button>
          </div>
          <EnterpriseBarChart data={stageBars} height={225} />
        </div>

        <div className="card" style={{ marginBottom: 0 }}>
          <div className="card-header">
            <div>
              <h2 className="card-title">Phân bổ Tồn kho Serial &amp; Đóng gói</h2>
              <div className="muted">Tỷ trọng trạng thái tem xác thực InBrand</div>
            </div>
            <button type="button" className="btn ghost xs" onClick={() => nav('/serial-balance')}>Tồn Serial</button>
          </div>
          <EnterpriseDonutChart slices={serialDonut} centerLabel="Tem Serial" />
        </div>
      </div>

      {/* Recent Units */}
      <div className="card" style={{ marginTop: 18 }}>
        <div className="card-header">
          <div>
            <h2 className="card-title">Lô / Đơn vị truy xuất gần nhất</h2>
            <div className="muted">Nhấn vào từng dòng để xem chi tiết hành trình truy xuất QR</div>
          </div>
          <button type="button" className="btn ghost xs" onClick={() => nav('/units')}>Xem tất cả ({fmtNum(dash?.units)})</button>
        </div>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã truy xuất</th>
                <th>Sản phẩm</th>
                <th>Số lô</th>
                <th>Chặng cuối</th>
                <th className="right">Số sự kiện</th>
                <th>Ngày tạo</th>
              </tr>
            </thead>
            <tbody>
              {recentUnits.map((u) => (
                <tr key={u.id} className="clickable" onClick={() => nav(`/trace?code=${encodeURIComponent(u.code)}`)}>
                  <td className="mono"><b>{u.code}</b></td>
                  <td>{u.product}</td>
                  <td className="mono">{u.lotNo || '—'}</td>
                  <td>
                    <Badge text={u.lastStage || 'Chưa có'} css={u.lastStage === 'Đã bán' ? 'success' : 'primary'} />
                  </td>
                  <td className="right tnum">{u.events}</td>
                  <td className="muted" style={{ fontSize: 12 }}>{fmtDateTime(u.createdAt)}</td>
                </tr>
              ))}
              {recentUnits.length === 0 && (
                <tr>
                  <td colSpan={6} className="muted center" style={{ padding: 16 }}>Chưa có đơn vị truy xuất.</td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <h2 className="card-title">Lối tắt Nghiệp vụ Nhanh</h2>
          <span className="muted">Truy cập trực tiếp các tác vụ vận hành thường dùng</span>
        </div>
        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 10 }}>
          <button type="button" className="btn ghost" onClick={() => nav('/units')}>+ Sinh lô &amp; Sự kiện GS1</button>
          <button type="button" className="btn ghost" onClick={() => nav('/serial-scan')}>Quét ghép Serial - Hộp - Thùng</button>
          <button type="button" className="btn ghost" onClick={() => nav('/inv-in')}>Lập phiếu nhập kho TP</button>
          <button type="button" className="btn ghost" onClick={() => nav('/pin-verify')}>Kiểm tra PIN &amp; Bảo hành</button>
          <button type="button" className="btn ghost" onClick={() => nav('/media-library')}>Thư viện ảnh Pickup</button>
        </div>
      </div>
    </>
  )
}

/**
 * DashboardPage.jsx — Bảng điều khiển Điều hành Truy xuất nguồn gốc & Kho Serial InBrand.
 */
import React, { useEffect, useMemo, useState } from 'react'
import { useNavigate, Link } from 'react-router-dom'
import { api, fmtDateTime, fmtNum, STAGES } from '../api'
import { Badge, DetailDrawer, Field, Flash } from '../components/Ui'
import { EnterpriseBarChart, EnterpriseDonutChart, Icon, WorkflowStepper } from '../components/EnterprisePrimitives'
import { VinaWorkflowMap, useVinaPageExport } from '../vinacore-ui/index.js'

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

export default function DashboardPage() {
  const nav = useNavigate()
  const [dash, setDash] = useState(null)
  const [about, setAbout] = useState(null)
  const [recentUnits, setRecentUnits] = useState([])
  const [serialRows, setSerialRows] = useState([])
  const [supSummary, setSupSummary] = useState(null)
  const [pallets, setPallets] = useState([])
  const [quickCode, setQuickCode] = useState('')
  const [selectedUnitId, setSelectedUnitId] = useState(null)
  const [unitDetail, setUnitDetail] = useState(null)
  const [evForm, setEvForm] = useState({ type: 1, actor: 'Kho trung tâm', location: 'Hưng Yên', note: '' })
  const [recallReason, setRecallReason] = useState('')
  const [drawerFlash, setDrawerFlash] = useState(null)
  const [busy, setBusy] = useState(false)
  const [err, setErr] = useState('')

  const load = async () => {
    try {
      const [dRes, aRes, uRes, sRes, supRes, palRes] = await Promise.allSettled([
        api.dashboard(),
        api.systemAbout(),
        api.units(''),
        api.serialBalances({}),
        api.supplierSummary(),
        api.pallets('')
      ])
      if (dRes.status === 'fulfilled') setDash(dRes.value.data)
      if (aRes.status === 'fulfilled') setAbout(aRes.value.data)
      if (uRes.status === 'fulfilled') setRecentUnits((uRes.value.data || []).slice(0, 8))
      if (sRes.status === 'fulfilled') setSerialRows(sRes.value.data || [])
      if (supRes.status === 'fulfilled') setSupSummary(supRes.value.data || null)
      if (palRes.status === 'fulfilled') setPallets(palRes.value.data || [])
      if (dRes.status === 'rejected') setErr(dRes.reason?.message || 'Lỗi tải dữ liệu tổng quan')
      else setErr('')
    } catch (e) {
      setErr(e.message)
    }
  }

  useEffect(() => { load() }, [])

  useVinaPageExport({
    onExcel: () => api.exportTraceExcel().catch(e => setErr(e.message)),
    onPdf: () => api.exportTracePdf().catch(e => setErr(e.message))
  }, [])

  const openUnitDrawer = async (id) => {
    setSelectedUnitId(id)
    setDrawerFlash(null)
    try {
      const r = await api.unit(id)
      const u = r.data
      setUnitDetail(u)
      setRecallReason(u.recallReason || '')
      const nextStage = Math.min(7, (u.lastStage ?? -1) + 1)
      setEvForm({ type: nextStage, actor: 'Kho trung tâm', location: 'Hưng Yên', note: '' })
    } catch (e) {
      setDrawerFlash({ ok: false, text: e.message })
    }
  }

  const submitQuickEvent = async () => {
    if (!unitDetail) return
    setBusy(true); setDrawerFlash(null)
    try {
      const r = await api.addEvent(unitDetail.id, { ...evForm, type: Number(evForm.type) })
      setDrawerFlash({ ok: true, text: r.data.msg })
      await openUnitDrawer(unitDetail.id)
      await load()
    } catch (e) {
      setDrawerFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const toggleRecall = async (recall) => {
    if (!unitDetail) return
    setBusy(true); setDrawerFlash(null)
    try {
      const r = await api.toggleUnitRecall(unitDetail.id, {
        flagRecall: recall ? '1' : '0',
        recallReason: recall ? (recallReason || 'Kiểm tra chất lượng lô hàng.') : '',
        actor: 'admin'
      })
      setDrawerFlash({ ok: true, text: r.data.msg })
      await openUnitDrawer(unitDetail.id)
      await load()
    } catch (e) {
      setDrawerFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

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

  const counts = about?.counts || {}

  const workflowSteps = useMemo(() => {
    const recalledCount = recentUnits.filter(u => u.flagRecall === '1').length + Number(supSummary?.openRecalls || 0)
    const pendingSups = Number(supSummary?.pendingSuppliers || 0)
    const pendingLots = Number(supSummary?.pendingLots || 0)
    const packedCount = pallets.length || serialRows.filter(s => s.flagCan === '1' || s.flagBox === '1').length

    return [
      {
        id: 'mt-b1',
        stepNo: 1,
        phase: 'input',
        title: 'Khai báo NCC & Vùng nguyên liệu',
        subtitle: 'Onboarding nhà cung cấp, chứng nhận ISO/CoA/CoO & quản lý vùng nguyên liệu.',
        role: 'QL NCC',
        count: supSummary?.totalSuppliers ?? 0,
        countLabel: pendingSups > 0 ? `(${pendingSups} chờ duyệt)` : 'NCC',
        status: pendingSups > 0 ? 'warn' : 'ok',
        route: '/supplier-portal',
        passLabel: 'Bước 2 · Tạo Lô SX',
        passRoute: '/units',
        failLabel: 'Từ chối / Chờ bổ sung NCC',
        failRoute: '/supplier-portal?tab=recalls',
      },
      {
        id: 'mt-b2',
        stepNo: 2,
        phase: 'input',
        title: 'Tạo Lô sản xuất & Serial/QR',
        subtitle: 'Khởi tạo đơn vị truy xuất GS1, sinh dải Serial định danh & mã QR xác thực.',
        role: 'Sản xuất',
        count: dash?.units ?? 0,
        countLabel: 'lô sản xuất',
        status: 'ok',
        route: '/units',
      },
      {
        id: 'mt-b3',
        stepNo: 3,
        phase: 'process',
        title: 'Kiểm định QA/QC & Chốt Lô đạt',
        subtitle: 'Kiểm tra chất lượng CoA/KCS lô hàng & phê duyệt chốt cân đối tồn kho.',
        role: 'QA/QC',
        count: pendingLots || (counts.inDocs ?? 0),
        countLabel: pendingLots > 0 ? 'lô chờ KCS' : 'phiếu nhập TP',
        status: pendingLots > 0 ? 'warn' : 'ok',
        route: '/inv-bal-approval',
        passLabel: 'Bước 4 · Đóng gói GS1',
        passRoute: '/pallets',
        failLabel: 'Khóa Lô NG / Thu hồi (/recalls)',
        failRoute: '/recalls',
      },
      {
        id: 'mt-b4',
        stepNo: 4,
        phase: 'process',
        title: 'Đóng gói & Ghi nhận Chuỗi lưu ký',
        subtitle: 'Quét ghép Serial → Hộp → Thùng, đóng Pallet SSCC-18 & ghi nhận lưu ký GS1.',
        role: 'Kho vận',
        count: packedCount || (counts.serialBalances ?? 0),
        countLabel: pallets.length ? 'pallet SSCC' : 'serial đóng gói',
        status: 'ok',
        route: '/pallets',
      },
      {
        id: 'mt-b5',
        stepNo: 5,
        phase: 'approve',
        title: 'Xuất hàng Đại lý & Chặn Lô NG/Recall',
        subtitle: 'Xuất thành phẩm tới đại lý, khóa lô không đạt NG & mô phỏng thu hồi khẩn cấp.',
        role: 'Điều phối',
        count: recalledCount || (counts.outDocs ?? 0),
        countLabel: recalledCount > 0 ? 'cảnh báo thu hồi' : 'phiếu xuất ĐL',
        status: recalledCount > 0 ? 'danger' : 'ok',
        route: recalledCount > 0 ? '/recalls' : '/inv-out',
        passLabel: 'Bước 6 · Xác thực NTD',
        passRoute: '/pin-verify',
        failLabel: 'Thu hồi khẩn cấp (/recalls)',
        failRoute: '/recalls',
      },
      {
        id: 'mt-b6',
        stepNo: 6,
        phase: 'finance',
        title: 'Quét Xác thực Người tiêu dùng & Bảo hành',
        subtitle: 'Kiểm tra tem VerifiedID, xác thực PIN phủ cào & kích hoạt bảo hành khách hàng.',
        role: 'CSKH',
        count: dash?.completed ?? 0,
        countLabel: 'đã xác thực',
        status: 'ok',
        route: '/pin-verify',
        passLabel: 'Bước 7 · Truy xuất & BI',
        passRoute: '/reports?tab=bi',
        failLabel: 'Cảnh báo giả / Sai PIN (/enterprise-ops)',
        failRoute: '/enterprise-ops',
      },
      {
        id: 'mt-b7',
        stepNo: 7,
        phase: 'done',
        title: 'Truy xuất Nguồn gốc 8 chặng & BI',
        subtitle: 'Cổng tra cứu chuỗi 8 chặng GS1 công khai & báo cáo phân tích BI chuỗi cung ứng.',
        role: 'Quản lý',
        count: dash?.events ?? 0,
        countLabel: 'sự kiện GS1',
        status: 'ok',
        route: '/reports?tab=bi',
      },
    ]
  }, [supSummary, dash, counts, pallets, serialRows, recentUnits])

  return (
    <>
      <VinaWorkflowMap
        title="Bản đồ Chuỗi Truy xuất Nguồn gốc — 7 Bước Chuẩn"
        subtitle="Lọc theo vai trò (QL NCC, Sản xuất, QA/QC, Kho vận, Điều phối, CSKH, Quản lý) hoặc bấm trực tiếp để mở màn hình nghiệp vụ."
        steps={workflowSteps}
        activeStepId="mt-b4"
        onSelectStep={(step) => step?.route && nav(step.route)}
      />

      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Tổng quan Điều hành Truy xuất Nguồn gốc</h1>
          <div className="muted">Giám sát chuỗi truy xuất 8 chặng và tồn kho tem xác thực</div>
        </div>
        <div className="sp" />
        <button type="button" className="btn ghost sm" onClick={load}>↻ Làm mới dữ liệu</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}
      {!dash && !err && <p className="muted">Đang tải dữ liệu tổng quan…</p>}
      {(dash || err) && (
        <>

      <div className="card" style={{ background: 'linear-gradient(135deg, #064e3b, #065f46 58%, #047857)', color: '#fff', border: 'none', boxShadow: '0 8px 24px -8px rgba(6, 95, 70, 0.35)' }}>
        <div className="row" style={{ alignItems: 'center', gap: 16 }}>
          <div style={{ flex: '1 1 280px', minWidth: 0 }}>
            <div style={{ fontSize: 11.5, textTransform: 'uppercase', letterSpacing: '0.07em', color: '#a7f3d0', fontWeight: 700 }}>
              Tra cứu công khai nguồn gốc &amp; Tem PIN
            </div>
            <div style={{ fontSize: 18.5, fontWeight: 800, marginTop: 4, letterSpacing: '-0.01em' }}>
              Kiểm tra nhanh hành trình lô hàng, tem Serial hoặc mã thùng
            </div>
          </div>
          <form onSubmit={goTrace} style={{ flex: '1 1 280px', minWidth: 0, display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            <input
              value={quickCode}
              onChange={(e) => setQuickCode(e.target.value)}
              placeholder="Nhập mã truy xuất (VD: 89VGC2026001, VGC20260001)…"
              style={{ flex: '1 1 200px', minWidth: 0, borderColor: 'rgba(167,243,208,0.4)', background: '#ffffff', color: '#0f172a' }}
            />
            <button type="submit" className="btn warning" style={{ flex: 'none' }}>
              <Icon name="qr" size={15} /> Tra cứu ngay
            </button>
          </form>
        </div>
      </div>

      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top">
            <span className="kpi-label">Sản phẩm truy xuất</span>
            <span className="kpi-icon"><Icon name="package" /></span>
          </div>
          <div className="kpi-val">{fmtNum(dash?.products)}</div>
          <div className="kpi-sub">
            <span>Danh mục hàng hóa: <b>{fmtNum(counts.parts)}</b></span>
            <span className="delta-up">Đã định danh</span>
          </div>
        </div>

        <div className="kpi">
          <div className="kpi-top">
            <span className="kpi-label">Lô / Đơn vị truy xuất</span>
            <span className="kpi-icon"><Icon name="layers" /></span>
          </div>
          <div className="kpi-val" style={{ color: 'var(--brand)' }}>{fmtNum(dash?.units)}</div>
          <div className="kpi-sub">
            <span>Sự kiện chuỗi: <b>{fmtNum(dash?.events)}</b></span>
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
            <span className="delta-up">Đủ chuẩn</span>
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

      <div className="charts-grid">
        <div className="card" style={{ marginBottom: 0 }}>
          <div className="card-header">
            <div>
              <h2 className="card-title">Phễu Chuỗi Truy xuất 8 Giai đoạn</h2>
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

      <div className="card" style={{ marginTop: 18 }}>
        <div className="card-header">
          <div>
            <h2 className="card-title">Lô / Đơn vị truy xuất gần nhất</h2>
            <div className="muted">Nhấn vào từng dòng để mở ngăn chi tiết, ghi tiếp sự kiện hoặc xem cổng công khai</div>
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
                <th>Cảnh báo</th>
                <th className="right">Số sự kiện</th>
                <th>Ngày tạo</th>
              </tr>
            </thead>
            <tbody>
              {recentUnits.map((u) => (
                <tr key={u.id} className="clickable" onClick={() => openUnitDrawer(u.id)} onDoubleClick={() => openUnitDrawer(u.id)} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                  <td className="mono"><b>{u.code}</b></td>
                  <td>{u.product}</td>
                  <td className="mono">{u.lotNo || '—'}</td>
                  <td>
                    <Badge text={u.lastStage || 'Chưa có'} css={u.lastStage === 'Đã bán' ? 'success' : 'primary'} />
                  </td>
                  <td>
                    {u.flagRecall === '1'
                      ? <Badge text="Thu hồi" css="danger" />
                      : <Badge text="Bình thường" css="secondary" />}
                  </td>
                  <td className="right tnum">{u.events}</td>
                  <td className="muted" style={{ fontSize: 12 }}>{fmtDateTime(u.createdAt)}</td>
                </tr>
              ))}
              {recentUnits.length === 0 && (
                <tr>
                  <td colSpan={7} className="muted center" style={{ padding: 16 }}>Chưa có đơn vị truy xuất.</td>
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
          <button type="button" className="btn ghost" onClick={() => nav('/pallets')}>Đóng gói Pallet SSCC-18</button>
          <button type="button" className="btn ghost" onClick={() => nav('/recalls')}>Mô phỏng Thu hồi &amp; Phạm vi</button>
          <button type="button" className="btn ghost" onClick={() => nav('/reports?tab=bi')}>Báo cáo BI Chuỗi GS1</button>
          <button type="button" className="btn ghost" onClick={() => nav('/pin-verify')}>Kiểm tra PIN &amp; Bảo hành</button>
          <button type="button" className="btn ghost" onClick={() => nav('/media-library')}>Thư viện Ảnh &amp; Tài liệu</button>
        </div>
      </div>

      {selectedUnitId && (
        <DetailDrawer
          title={unitDetail ? `Chi tiết Lô · ${unitDetail.code}` : 'Đang tải lô…'}
          subtitle={unitDetail ? `${unitDetail.product} · Số lô: ${unitDetail.lotNo || '—'}` : ''}
          badge={unitDetail?.flagRecall === '1' ? <Badge text="Đang thu hồi" css="danger" /> : <Badge text="Hợp lệ" css="success" />}
          onClose={() => { setSelectedUnitId(null); setUnitDetail(null) }}
          wide
          footer={unitDetail && (
            <>
              <button type="button" className="btn ghost sm" onClick={() => nav(`/trace?code=${encodeURIComponent(unitDetail.code)}`)}>
                Xem trang Tra cứu nội bộ
              </button>
              <Link to={`/recalls?q=${encodeURIComponent(unitDetail.lotNo || unitDetail.code)}`} className="btn warning sm">
                Phân tích Thu hồi →
              </Link>
              <Link to={`/trace?code=${encodeURIComponent(unitDetail.code)}`} className="btn sm">
                Mở Cổng Công khai /trace ↗
              </Link>
            </>
          )}
        >
          <Flash msg={drawerFlash} onClose={() => setDrawerFlash(null)} />
          {!unitDetail ? <p className="muted">Đang tải thông tin lô…</p> : (
            <>
              {unitDetail.flagRecall === '1' && (
                <div className="recall-alert">
                  <div className="recall-alert-title">Cảnh báo thu hồi sản phẩm</div>
                  <div>{unitDetail.recallReason || 'Lô đang bị gắn cờ thu hồi.'}</div>
                </div>
              )}

              <WorkflowStepper steps={STAGE_SHORT} currentIdx={unitDetail.lastStage ?? 0} />

              <div className="section-t">Hành trình chuỗi cung ứng ({unitDetail.events.length} chặng)</div>
              <div className="timeline">
                {unitDetail.events.map((e, i) => (
                  <div key={i} className="timeline-item">
                    <div className={`timeline-dot ${e.stage === 7 ? 'ok' : ''}`} />
                    <b>{e.stageText}</b> <span className="muted" style={{ fontSize: 12 }}>{fmtDateTime(e.occurredAt)}</span>
                    <div className="muted" style={{ fontSize: 13 }}>
                      {e.actor || '—'} · {e.location || '—'}{e.note ? ` — ${e.note}` : ''}
                    </div>
                  </div>
                ))}
              </div>

              {(unitDetail.lastStage ?? -1) < 7 && (
                <div className="card" style={{ background: '#f8fafc', marginTop: 14 }}>
                  <h3 style={{ margin: '0 0 8px' }}>Ghi tiếp sự kiện chuỗi cung ứng</h3>
                  <div className="grid-2">
                    <Field label="Giai đoạn tiếp theo">
                      <select value={evForm.type} onChange={(e) => setEvForm({ ...evForm, type: Number(e.target.value) })}>
                        {STAGES.filter((s) => s.id > (unitDetail.lastStage ?? -1)).map((s) => (
                          <option key={s.id} value={s.id}>{s.text}</option>
                        ))}
                      </select>
                    </Field>
                    <Field label="Đơn vị thực hiện">
                      <input value={evForm.actor} onChange={(e) => setEvForm({ ...evForm, actor: e.target.value })} />
                    </Field>
                    <Field label="Địa điểm">
                      <input value={evForm.location} onChange={(e) => setEvForm({ ...evForm, location: e.target.value })} />
                    </Field>
                    <Field label="Ghi chú">
                      <input value={evForm.note} onChange={(e) => setEvForm({ ...evForm, note: e.target.value })} />
                    </Field>
                  </div>
                  <div style={{ marginTop: 10, textAlign: 'right' }}>
                    <button type="button" className="btn sm" disabled={busy} onClick={submitQuickEvent}>+ Ghi sự kiện mới</button>
                  </div>
                </div>
              )}

              <div className="card" style={{ background: '#fffafa', borderColor: '#fecaca', marginBottom: 0 }}>
                <h3 style={{ margin: '0 0 8px', color: '#991b1b' }}>Quản lý Thu hồi &amp; Cảnh báo</h3>
                <Field label="Lý do thu hồi (hiển thị trên cổng tra cứu công khai)">
                  <input value={recallReason} onChange={(e) => setRecallReason(e.target.value)} placeholder="VD: Lô kiểm tra lại van trộn nhiệt KCS…" />
                </Field>
                <div style={{ marginTop: 10, display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                  {unitDetail.flagRecall === '1' ? (
                    <button type="button" className="btn ghost sm" disabled={busy} onClick={() => toggleRecall(false)}>Gỡ cảnh báo thu hồi</button>
                  ) : (
                    <button type="button" className="btn danger sm" disabled={busy} onClick={() => toggleRecall(true)}>Phát lệnh Thu hồi lô</button>
                  )}
                </div>
              </div>
            </>
          )}
        </DetailDrawer>
      )}
        </>
      )}
    </>
  )
}

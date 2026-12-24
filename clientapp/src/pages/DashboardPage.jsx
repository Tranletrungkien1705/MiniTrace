/**
 * DashboardPage.jsx: trục thời gian tám chặng. Cuộn tới chặng nào thì cảnh sợi xích bên cạnh đi tới trạm đó.
 */
import React, { useEffect, useMemo, useRef, useState } from 'react'
import { useNavigate, Link } from 'react-router-dom'
import { api, fmtDateTime, fmtNum, STAGES } from '../api'
import { Badge, DetailDrawer, Field, Flash } from '../components/Ui'
import { WorkflowStepper } from '../components/EnterprisePrimitives'
import { VinaWorkflowMap, useVinaPageExport } from '../vinacore-ui/index.js'
import { VinaScene } from '../scene/VinaScene.jsx'
import { chainAt } from '../scene/chainAt.js'
import { Part, useSources } from './useSources.jsx'
import '@fontsource-variable/lexend/wght.css'
import './dashboard.css'

const STAGE_SHORT = ['Sản xuất', 'Kiểm định', 'Đóng gói', 'Nhập kho', 'Vận chuyển', 'Đại lý', 'Bày bán', 'Đã bán']
const body = (p) => p.then((r) => r.data)
const SOURCES = {
  dash: () => body(api.dashboard()),
  about: () => body(api.systemAbout()),
  units: () => body(api.units('')),
  serials: () => body(api.serialBalances({})),
  sup: () => body(api.supplierSummary()),
  pallets: () => body(api.pallets('')),
}

export default function DashboardPage() {
  const nav = useNavigate()
  const { data, part } = useSources(SOURCES)
  const [quickCode, setQuickCode] = useState('')
  const [err, setErr] = useState('')
  const [selectedUnitId, setSelectedUnitId] = useState(null)
  const [unitDetail, setUnitDetail] = useState(null)
  const [evForm, setEvForm] = useState({ type: 1, actor: 'Kho trung tâm', location: 'Hưng Yên', note: '' })
  const [recallReason, setRecallReason] = useState('')
  const [drawerFlash, setDrawerFlash] = useState(null)
  const [busy, setBusy] = useState(false)
  const axis = useRef(null)
  const [at, setAt] = useState(-1)

  const dash = data.dash
  const units = Array.isArray(data.units) ? data.units : []
  const serialRows = Array.isArray(data.serials) ? data.serials : []
  const pallets = Array.isArray(data.pallets) ? data.pallets : []
  const supSummary = data.sup
  const recentUnits = units
  const counts = data.about?.counts || {}
  const load = async () => ['dash', 'units', 'sup'].forEach((k) => part(k).retry())

  useVinaPageExport({
    onExcel: () => api.exportTraceExcel().catch(e => setErr(e.message)),
    onPdf: () => api.exportTracePdf().catch(e => setErr(e.message))
  }, [])

  useEffect(() => { // cột mốc nằm giữa màn hình là chặng đang đọc
    const read = () => {
      const mid = window.innerHeight * 0.52
      const list = [...(axis.current?.children || [])]
      const i = list.length && list[0].getBoundingClientRect().top < mid ? list.filter((el) => el.getBoundingClientRect().top < mid).length - 1 : -1
      const done = list.length && list[list.length - 1].getBoundingClientRect().bottom < window.innerHeight * 0.3
      chainAt.at = done ? -1 : i
      setAt(chainAt.at)
    }
    read()
    document.addEventListener('scroll', read, { passive: true, capture: true })
    return () => { document.removeEventListener('scroll', read, { capture: true }); chainAt.at = -1 }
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

  const stages = useMemo(() => dash && STAGE_SHORT.map((name, i) => ({ name, count: dash.byStage?.find((s) => s.stage === i)?.count ?? 0, text: dash.byStage?.find((s) => s.stage === i)?.stageText })), [dash])
  const recalled = units.filter((u) => u.flagRecall === '1')
  const sold = serialRows.filter((s) => s.flagSales === '1').length
  const packed = serialRows.filter((s) => s.flagSales !== '1' && (s.flagCan === '1' || s.flagBox === '1')).length
  const loose = serialRows.length - sold - packed

  const todos = [
    [recalled.length, 'lô đang bị thu hồi', '/recalls', 'red'],
    [Number(supSummary?.pendingSuppliers || 0), 'nhà cung cấp chờ duyệt', '/supplier-portal'],
    [Number(supSummary?.pendingLots || 0), 'lô nguyên liệu chờ kiểm', '/supplier-portal'],
    [Number(supSummary?.openRecalls || 0), 'yêu cầu trả hàng đang mở', '/supplier-portal'],
  ].filter(([n]) => n > 0)

  const workflowSteps = useMemo(() => {
    const recalledCount = recentUnits.filter(u => u.flagRecall === '1').length + Number(supSummary?.openRecalls || 0)
    const pendingSups = Number(supSummary?.pendingSuppliers || 0)
    const pendingLots = Number(supSummary?.pendingLots || 0)
    const packedCount = pallets.length || packed

    return [
      {
        id: 'mt-b1',
        stepNo: 1,
        phase: 'input',
        title: 'Khai báo NCC & Vùng nguyên liệu',
        subtitle: 'Hồ sơ nhà cung cấp, chứng nhận và vùng nguyên liệu.',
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
        title: 'Kiểm định và chốt lô đạt',
        subtitle: 'Kiểm tra chất lượng CoA/KCS lô hàng & phê duyệt chốt cân đối tồn kho.',
        role: 'QA/QC',
        count: pendingLots || (counts.inDocs ?? 0),
        countLabel: pendingLots > 0 ? 'lô chờ KCS' : 'phiếu nhập TP',
        status: pendingLots > 0 ? 'warn' : 'ok',
        route: '/inv-bal-approval',
        passLabel: 'Bước 4 · Đóng gói GS1',
        passRoute: '/pallets',
        failLabel: 'Khóa lô lỗi, thu hồi',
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
        title: 'Xuất hàng đại lý, chặn lô lỗi',
        subtitle: 'Xuất thành phẩm tới đại lý, khóa lô không đạt NG & mô phỏng thu hồi khẩn cấp.',
        role: 'Điều phối',
        count: recalledCount || (counts.outDocs ?? 0),
        countLabel: recalledCount > 0 ? 'cảnh báo thu hồi' : 'phiếu xuất ĐL',
        status: recalledCount > 0 ? 'danger' : 'ok',
        route: recalledCount > 0 ? '/recalls' : '/inv-out',
        passLabel: 'Bước 6 · Xác thực NTD',
        passRoute: '/pin-verify',
        failLabel: 'Thu hồi khẩn cấp',
        failRoute: '/recalls',
      },
      {
        id: 'mt-b6',
        stepNo: 6,
        phase: 'finance',
        title: 'Người mua quét xác thực, bảo hành',
        subtitle: 'Kiểm tra tem VerifiedID, xác thực PIN phủ cào & kích hoạt bảo hành khách hàng.',
        role: 'CSKH',
        count: dash?.completed ?? 0,
        countLabel: 'đã xác thực',
        status: 'ok',
        route: '/pin-verify',
        passLabel: 'Bước 7 · Truy xuất & BI',
        passRoute: '/reports?tab=bi',
        failLabel: 'Cảnh báo giả hoặc sai PIN',
        failRoute: '/enterprise-ops',
      },
      {
        id: 'mt-b7',
        stepNo: 7,
        phase: 'done',
        title: 'Tra cứu công khai và báo cáo',
        subtitle: 'Cổng tra cứu chuỗi 8 chặng GS1 công khai & báo cáo phân tích BI chuỗi cung ứng.',
        role: 'Quản lý',
        count: dash?.events ?? 0,
        countLabel: 'sự kiện GS1',
        status: 'ok',
        route: '/reports?tab=bi',
      },
    ]
  }, [supSummary, dash, counts, pallets, packed, recentUnits])

  return (
    <div className="tl" data-dash="dong-thoi-gian">
      {err && <Flash msg={{ ok: false, text: err }} onClose={() => setErr('')} />}
      <div className="tl-top">
        <div className="tl-road">
          <section className="tl-head">
            <Part of={part('dash')} height={260}>
              <h1><b>{fmtNum(dash?.events)}</b>lượt truy xuất đã ghi</h1>
              <p>cho {fmtNum(dash?.units)} lô hàng của {fmtNum(dash?.products)} sản phẩm</p>
            </Part>
            <form onSubmit={goTrace}>
              <input value={quickCode} onChange={(e) => setQuickCode(e.target.value)} placeholder="Mã truy xuất, serial hoặc mã thùng" aria-label="Mã cần tra cứu" />
              <button type="submit">Tra cứu</button>
            </form>
            <nav aria-label="Việc cần làm">
              <Part of={part('sup').data ? part('units') : part('sup')} height={110}>
                {todos.length === 0 ? <p>Không có cảnh báo nào.</p> : todos.map(([n, label, to, tone]) => <button type="button" key={label} className={tone} onClick={() => nav(to)}><b>{fmtNum(n)}</b> {label}</button>)}
              </Part>
            </nav>
          </section>

          <Part of={part('dash')} height={900}>
            <ol className="tl-axis" ref={axis}>
              {(stages || []).map((s, i) => {
                const here = units.filter((u) => u.lastStage === s.text || u.lastStage === s.name).slice(0, 3)
                return (
                  <li key={s.name} className={at === i ? 'now' : ''}>
                    <h2>{s.name}</h2>
                    <p>{s.count > 0 ? <><b>{fmtNum(s.count)}</b> lô đang dừng ở đây</> : 'Chưa có lô nào dừng ở đây'}</p>
                    {here.map((u) => (
                      <button type="button" key={u.id} onClick={() => openUnitDrawer(u.id)}>
                        <strong>{u.product}</strong><span>{u.code}{u.lotNo ? `, lô ${u.lotNo}` : ''}</span>{u.flagRecall === '1' && <em>thu hồi</em>}
                      </button>
                    ))}
                  </li>
                )
              })}
            </ol>
          </Part>
        </div>

        <div className="tl-view">
          <VinaScene className="tl-scene" load={() => import('../scene/chain.js')} data={stages} label="Tám chặng của chuỗi truy xuất" onPick={() => nav('/units')}
            items={(stages || []).map((s) => ({ label: s.name, note: `${fmtNum(s.count)} lô` }))} />
        </div>
      </div>

      <section className="tl-seal">
        <h2>Tem serial trong kho</h2>
        <Part of={part('serials')} height={120}>
          {serialRows.length === 0 ? <p>Chưa có serial nào.</p> : (
            <>
              <div className="tl-bar" role="img" aria-label={`${sold} đã bán, ${packed} đã đóng gói, ${loose} mới gắn sản phẩm`}>
                {[[sold, 'a'], [packed, 'b'], [loose, 'c']].map(([n, c]) => n > 0 && <i key={c} className={c} style={{ flexGrow: n }} />)}
              </div>
              <ul><li className="a"><b>{fmtNum(sold)}</b> đã xuất bán</li><li className="b"><b>{fmtNum(packed)}</b> đã đóng hộp, sẵn xuất</li><li className="c"><b>{fmtNum(loose)}</b> mới gắn sản phẩm</li></ul>
              <button type="button" className="tl-link" onClick={() => nav('/serial-balance')}>Mở tồn serial</button>
            </>
          )}
        </Part>
      </section>

      <VinaWorkflowMap title="Việc của từng bộ phận" subtitle="" steps={dash ? workflowSteps : workflowSteps.map((s) => ({ ...s, count: '…' }))} activeStepId="mt-b4" onSelectStep={(step) => step?.route && nav(step.route)} />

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
    </div>
  )
}

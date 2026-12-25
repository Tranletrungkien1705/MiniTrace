import React, { useEffect, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { api, fmtNum } from '../api'
import { Badge, nhanTrangThai, ExportButtons, Field, Flash, Pagination, usePagination, ROW } from '../components/Ui'
import {
  BlastRadiusSummary,
  GenealogyGraph,
  QuarantineActionModal,
} from '../components/GenealogyRecallWidgets'
import { VinaAuditDiffDrawer } from '../vinacore-ui/index.js'

const SAMPLES = [
  { label: 'Lô mẫu Thu hồi (LOT-VG514-RC)', q: 'LOT-VG514-RC' },
  { label: 'Lô TP Sữa (FG-2603-C)', q: 'FG-2603-C' },
  { label: 'Thùng THU-2026-0001', q: 'THU-2026-0001' },
  { label: 'Pallet 008935011100000016', q: '008935011100000016' },
  { label: 'Mã hàng SV-VG111', q: 'SV-VG111' }
]

const RECALL_AUDIT_LABELS = {
  rootLotCode: 'Mã lô gốc',
  code: 'Mã chiến dịch',
  status: 'Trạng thái',
  lotStatus: 'Trạng thái lô',
  palletStatus: 'Trạng thái Pallet',
  affectedUnits: 'Đơn vị chịu ảnh hưởng',
  quarantinedUnits: 'Đơn vị đã cách ly',
  impactedWarehousesCount: 'Kho ảnh hưởng',
  impactedDealersCount: 'Đại lý ảnh hưởng',
  shippedUnitsCount: 'SL đã xuất đại lý',
  retailScansCount: 'Tem bán lẻ / NTD',
  lockedEdges: 'Mắt xích đã khóa',
  lockedUnits: 'Lô GS1 đã khóa',
  lockedSerials: 'Tem Serial đã khóa',
  lockedPallets: 'Pallet SSCC đã khóa',
  lockedVerifiedIds: 'Tem xác thực đã khóa',
}

export default function RecallImpactPage() {
  const navigate = useNavigate()
  const [searchParams, setSearchParams] = useSearchParams()
  const initialQ = searchParams.get('q') || 'LOT-VG514-RC'
  const [query, setQuery] = useState(initialQ)
  const [reason, setReason] = useState('Kiểm tra chất lượng & thu hồi lô theo cảnh báo KCS')
  const [impact, setImpact] = useState(null)
  const [loading, setLoading] = useState(false)
  const [busy, setBusy] = useState(false)
  const [flash, setFlash] = useState(null)

  // Multi-hop Genealogy Graph + Mock Recall Campaign Quarantine state
  const [direction, setDirection] = useState('both')
  const [depth, setDepth] = useState(6)
  const [graphData, setGraphData] = useState(null)
  const [graphLoading, setGraphLoading] = useState(false)
  const [campaignSim, setCampaignSim] = useState(null) // { campaign, blastRadius }
  const [simBusy, setSimBusy] = useState(false)
  const [quarantineModal, setQuarantineModal] = useState({ open: false, campaign: null, notice: null })
  const [auditDrawer, setAuditDrawer] = useState({ open: false, title: '', subtitle: '', entries: [] })

  const loadGraphForQuery = async (target, dir = direction, dep = depth) => {
    const q = (target || '').trim()
    if (!q) return
    setGraphLoading(true)
    try {
      const gRes = await api.traceGenealogy(q, dir, dep)
      setGraphData(gRes.data)
    } catch {
      setGraphData(null)
    } finally {
      setGraphLoading(false)
    }
  }

  const runTrace = async (target = query) => {
    const q = (target || '').trim()
    if (!q) return
    setSearchParams({ q })
    setLoading(true)
    try {
      const [impactRes] = await Promise.all([
        api.recallImpactTrace(q),
        loadGraphForQuery(q, direction, depth),
      ])
      setImpact(impactRes.data)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => { runTrace(initialQ) }, [])

  useEffect(() => {
    if (query.trim()) {
      loadGraphForQuery(query.trim(), direction, depth)
    }
  }, [direction, depth])

  const executeCascade = async (recall) => {
    if (!query.trim()) return
    setBusy(true); setFlash(null)
    try {
      const r = await api.recallCascadeExecute({
        query: query.trim(),
        recall,
        reason: recall ? reason : null,
        actor: 'admin'
      })
      setFlash({ ok: true, text: r.data.msg })
      await runTrace(query.trim())
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const handleSimulateCampaign = async (overrideLot = null) => {
    const target = (overrideLot || query || '').trim()
    if (!target) return
    if (overrideLot) setQuery(target)
    setSimBusy(true)
    setFlash(null)
    try {
      const res = await api.simulateRecallCampaign({
        lotCode: target,
        direction,
        reason: reason.trim() || `Mô phỏng thu hồi & đánh giá phạm vi cho ${target}`,
      })
      const payload = res.data
      setCampaignSim({ campaign: payload.campaign, blastRadius: payload.blastRadius })
      if (payload.graph) setGraphData(payload.graph)
      setFlash({
        ok: true,
        text: `Đã tạo chiến dịch mô phỏng ${payload.campaign.code}: ${fmtNum(payload.campaign.affectedUnits)} đơn vị tại ${payload.campaign.impactedWarehousesCount} kho & ${payload.campaign.impactedDealersCount} đại lý.`,
      })
    } catch (e) {
      setFlash({ ok: false, text: e?.message || 'Không mô phỏng được chiến dịch từ truy vấn này.' })
    } finally {
      setSimBusy(false)
    }
  }

  const openCampaignAudit = (campaign) => {
    if (!campaign) return
    const entries = Array.isArray(campaign.auditTrail) && campaign.auditTrail.length > 0
      ? campaign.auditTrail
      : [{
          id: `rec-${campaign.id}`,
          actionLabel: `${campaign.code} · ${nhanTrangThai(campaign.status)}`,
          actor: campaign.quarantinedBy || campaign.createdBy || 'admin',
          actorRole: 'QA / Điều phối Thu hồi',
          timestamp: campaign.quarantinedAtUtc || campaign.createdAtUtc,
          note: campaign.quarantineNote || campaign.reason,
          before: { status: 'ACTIVE', quarantinedUnits: 0 },
          after: {
            status: campaign.status,
            affectedUnits: campaign.affectedUnits,
            quarantinedUnits: campaign.quarantinedUnits,
          },
        }]
    setAuditDrawer({
      open: true,
      title: `Audit Diff · ${campaign.code}`,
      subtitle: `Lô gốc ${campaign.rootLotCode}`,
      entries,
    })
  }

  const pgItems = usePagination(impact?.impactedSerialSamples || [], 15)

  const sevCss = impact?.severityTier === 'CRITICAL' ? 'danger'
    : impact?.severityTier === 'HIGH' ? 'warning'
    : impact?.severityTier === 'MEDIUM' ? 'info' : 'secondary'

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
      <div className="toolbar" style={{ marginBottom: 0 }}>
        <div>
          <h1 style={{ margin: 0 }}>Mô phỏng Thu hồi &amp; Truy vết Phạm vi Ảnh hưởng</h1>
          <div className="muted">1-click truy ngược nguồn gốc lô SX &amp; truy xuôi toàn bộ đại lý / bảo hành / kho bị tác động</div>
        </div>
        <div className="sp" />
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          {campaignSim?.campaign && (
            <button type="button" className="btn ghost sm" onClick={() => openCampaignAudit(campaignSim.campaign)}>
              Xem Audit Diff
            </button>
          )}
          <button
            type="button"
            className="btn danger sm"
            disabled={simBusy || !query.trim()}
            onClick={() => handleSimulateCampaign()}
          >
            {simBusy ? 'Đang mô phỏng...' : 'Tạo Chiến dịch Mock Recall 1-Click'}
          </button>
          {impact && (
            <ExportButtons
              onError={(text) => setFlash({ ok: false, text })}
              getPayload={() => ({
                title: `BaoCao-PhamVi-ThuHoi-${impact.query}`,
                fileName: `MiniTrace-RecallImpact-${impact.query}.xlsx`,
                headers: ['PartCode', 'Số lô', 'Serial thực tế', 'Mã hộp', 'Mã thùng', 'Pallet SSCC', 'Kho', 'Đại lý', 'Thu hồi'],
                rows: (impact.impactedSerialSamples || []).map((s) => [s.partCode, s.partLotNo || '—', s.serialNo_Actual, s.boxNo || '—', s.canNo || '—', s.palletSSCC || '—', s.invCode, s.agentCode || '—', s.flagRecall === '1' ? 'Thu hồi' : 'Bình thường'])
              })}
            />
          )}
        </div>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="card" style={{ marginBottom: 0 }}>
        <div className="row" style={{ alignItems: 'flex-end' }}>
          <Field label="Truy vấn phạm vi (Số lô / Mã SP / Serial / Thùng / Pallet SSCC)">
            <input
              className="mono"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              onKeyDown={(e) => e.key === 'Enter' && runTrace(query)}
              placeholder="VD: LOT-VG514-RC, FG-2603-C, THU-2026-0001, SV-VG111…"
              data-testid="input-recall-query"
            />
          </Field>
          <div style={{ flex: 'none', display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" className="btn" disabled={loading} onClick={() => runTrace(query)} data-testid="btn-simulate-recall">
              {loading ? 'Đang phân tích…' : 'Phân tích Phạm vi (Blast Radius)'}
            </button>
          </div>
        </div>
        <div style={{ marginTop: 10, display: 'flex', flexWrap: 'wrap', gap: 6, alignItems: 'center' }}>
          <span className="muted" style={{ fontSize: 12 }}>Mẫu kiểm tra nhanh:</span>
          {SAMPLES.map((s) => (
            <button
              key={s.q}
              type="button"
              className="btn xs ghost"
              onClick={() => { setQuery(s.q); runTrace(s.q) }}
            >
              {s.label}
            </button>
          ))}
        </div>
      </div>

      {/* Interactive Multi-Hop Genealogy Tree for Queried Lot/Serial */}
      {graphData?.rootNode && (
        <GenealogyGraph
          graphData={graphData}
          loading={graphLoading}
          direction={direction}
          onDirectionChange={setDirection}
          depth={depth}
          onDepthChange={setDepth}
          onSelectFocusLot={(code) => { setQuery(code); runTrace(code) }}
          onTriggerMockRecall={(code) => handleSimulateCampaign(code)}
        />
      )}

      {/* Campaign Blast Radius + 1-Click Quarantine Notice */}
      {campaignSim && (
        <BlastRadiusSummary
          campaign={campaignSim.campaign}
          blastRadius={campaignSim.blastRadius}
          onOpenQuarantine={(c) => setQuarantineModal({ open: true, campaign: c, notice: null })}
          onOpenAuditDiff={openCampaignAudit}
        />
      )}

      {impact && (
        <>
          <div className="card" style={{ marginBottom: 0, borderLeft: `5px solid ${impact.severityTier === 'CRITICAL' ? 'var(--err)' : impact.severityTier === 'HIGH' ? 'var(--warn)' : 'var(--brand)'}` }}>
            <div className="card-header">
              <div>
                <Badge text={`Mức độ rủi ro: ${impact.severityTier}`} css={sevCss} />{' '}
                <span className="mono" style={{ fontWeight: 700, fontSize: 15 }}>Truy vấn: {impact.query}</span>
              </div>
              <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                <button
                  type="button"
                  className="btn danger sm"
                  disabled={busy || (impact.matchedUnitsCount + impact.matchedSerialsCount) === 0}
                  onClick={() => executeCascade(true)}
                  data-testid="btn-cascade-recall"
                >
                  Kích hoạt Thu hồi Dây chuyền &amp; Khóa Xuất
                </button>
                {impact.alreadyRecalledCount > 0 && (
                  <button type="button" className="btn ghost sm" disabled={busy} onClick={() => executeCascade(false)}>
                    Gỡ Thu hồi
                  </button>
                )}
              </div>
            </div>

            <Field label="Lý do phát lệnh thu hồi (nếu kích hoạt)">
              <input value={reason} onChange={(e) => setReason(e.target.value)} />
            </Field>

            <div className="grid kpis" style={{ marginTop: 14, marginBottom: 0 }}>
              <div className="kpi">
                <div className="l">Lô GS1 / Tem Serial ảnh hưởng</div>
                <div className="v">{impact.matchedUnitsCount} / {impact.matchedSerialsCount}</div>
                <div className="sub">Đã khóa: {impact.alreadyRecalledCount} · Mở: {impact.unrecalledExposureCount}</div>
              </div>
              <div className="kpi">
                <div className="l">Tồn kho vs Đã xuất đại lý</div>
                <div className="v">{impact.inWarehouseCount} / {impact.dispatchedCount}</div>
                <div className="sub">{impact.uniquePalletsCount} Pallet · {impact.uniqueCartonsCount} Thùng · {impact.uniqueBoxesCount} Hộp</div>
              </div>
              <div className="kpi">
                <div className="l">Khách hàng đã kích hoạt BH</div>
                <div className="v" style={{ color: impact.activatedWarrantyCount > 0 ? 'var(--err)' : 'var(--ok)' }}>{impact.activatedWarrantyCount}</div>
                <div className="sub">SĐT che ẩn bảo mật PII</div>
              </div>
              <div className="kpi">
                <div className="l">Giá trị bán lẻ ước tính</div>
                <div className="v">{fmtNum(impact.estimatedRetailExposure)} đ</div>
                <div className="sub">Theo đơn giá niêm yết UPOut</div>
              </div>
            </div>
          </div>

          <div className="grid-2">
            <div className="card" style={{ marginBottom: 0 }}>
              <div className="card-header">
                <h2 className="card-title">1. Truy ngược Nguồn gốc (Backward Origin)</h2>
                <span className="pill">{impact.backwardOrigins.length} lô nguồn</span>
              </div>
              <div className="table-scroll">
                <table>
                  <thead><tr><th>Mã SP</th><th>Số lô SX</th><th>Ngày SX</th><th>Kho gốc</th><th>Phiếu nhập FG</th><th>Thương hiệu</th></tr></thead>
                  <tbody>
                    {impact.backwardOrigins.map((b, i) => (
                      <tr key={i} {...ROW}>
                        <td className="mono"><b>{b.partCode || '—'}</b><div className="muted" style={{ fontSize: 11 }}>{b.partName}</div></td>
                        <td className="mono">{b.lotNo || '—'}</td>
                        <td className="mono">{b.productionDate || '—'}</td>
                        <td className="mono">{b.originalInvCode || '—'}</td>
                        <td className="mono">{b.invInDocNo || '—'}</td>
                        <td>{b.manufacturer || '—'}</td>
                      </tr>
                    ))}
                    {impact.backwardOrigins.length === 0 && <tr><td colSpan={6} className="muted center">Không có dữ liệu lô nguồn.</td></tr>}
                  </tbody>
                </table>
              </div>
            </div>

            <div className="card" style={{ marginBottom: 0 }}>
              <div className="card-header">
                <h2 className="card-title">2. Truy xuôi Đại lý &amp; Pallet (Forward Blast)</h2>
                <span className="pill">{impact.forwardAgents.length} đại lý · {impact.affectedPalletSsccs.length} Pallet</span>
              </div>
              <div className="table-scroll">
                <table>
                  <thead><tr><th>Mã ĐL</th><th>Tên Đại lý</th><th>Tỉnh</th><th className="right">SL Serial</th><th className="right">Thùng</th><th className="right">Thu hồi</th></tr></thead>
                  <tbody>
                    {impact.forwardAgents.map((a) => (
                      <tr key={a.agentCode} {...ROW}>
                        <td className="mono"><b>{a.agentCode}</b></td>
                        <td>{a.agentName}</td>
                        <td className="mono">{a.provinceCode || '—'}</td>
                        <td className="right tnum">{a.serialCount}</td>
                        <td className="right tnum">{a.cartonCount}</td>
                        <td className="right tnum">{a.recalledCount}</td>
                      </tr>
                    ))}
                    {impact.forwardAgents.length === 0 && <tr><td colSpan={6} className="muted center">Chưa xuất qua đại lý phân phối.</td></tr>}
                  </tbody>
                </table>
              </div>
              {impact.affectedPalletSsccs.length > 0 && (
                <div style={{ marginTop: 10, display: 'flex', flexWrap: 'wrap', gap: 6 }}>
                  <span className="muted" style={{ fontSize: 12 }}>Pallet liên quan:</span>
                  {impact.affectedPalletSsccs.map((sscc) => (
                    <Link key={sscc} to={`/trace?code=${encodeURIComponent(sscc)}`} className="badge primary mono">{sscc}</Link>
                  ))}
                </div>
              )}
            </div>
          </div>

          {impact.activatedCustomers.length > 0 && (
            <div className="card" style={{ marginBottom: 0 }}>
              <div className="card-header">
                <h2 className="card-title">3. Khách hàng cuối đã kích hoạt Bảo hành PIN ({impact.activatedCustomers.length})</h2>
                <Badge text="PII Masked" css="info" />
              </div>
              <div className="table-scroll">
                <table>
                  <thead><tr><th>Serial tem</th><th>Mã SP</th><th>Khách hàng</th><th>SĐT (đã che)</th><th>Địa chỉ / Khu vực</th><th>Thời gian kích hoạt</th></tr></thead>
                  <tbody>
                    {impact.activatedCustomers.map((c, idx) => (
                      <tr key={idx} {...ROW}>
                        <td className="mono">{c.serialNoActual}</td>
                        <td className="mono">{c.partCode}</td>
                        <td><b>{c.customerName}</b></td>
                        <td className="mono">{c.maskedPhone}</td>
                        <td>{c.customerAddress || c.ipLocation || '—'}</td>
                        <td className="muted">{c.activatedAt}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}

          <div className="card" style={{ padding: 0, marginBottom: 0 }}>
            <div className="card-header" style={{ padding: '14px 18px', marginBottom: 0 }}>
              <h2 className="card-title">Danh sách Tem Serial trong phạm vi tác động ({pgItems.totalCount})</h2>
            </div>
            <div className="table-scroll">
              <table>
                <thead><tr><th>Mã SP</th><th>Số lô</th><th>Serial thực tế</th><th>Hộp / Thùng</th><th>Pallet SSCC</th><th>Kho / Đại lý</th><th>Trạng thái</th></tr></thead>
                <tbody>
                  {pgItems.pagedRows.map((s) => (
                    <tr key={s.id} className="clickable" title="Nhấp đúp để mở truy xuất" onDoubleClick={() => navigate(`/trace?code=${encodeURIComponent(s.serialNo_Actual)}`)}>
                      <td className="mono"><b>{s.partCode}</b></td>
                      <td className="mono">{s.partLotNo || '—'}</td>
                      <td className="mono"><Link to={`/trace?code=${encodeURIComponent(s.serialNo_Actual)}`}>{s.serialNo_Actual}</Link></td>
                      <td className="mono">{s.boxNo || '—'} / {s.canNo || '—'}</td>
                      <td className="mono">{s.palletSSCC || '—'}</td>
                      <td className="mono">{s.invCode} {s.agentCode ? `→ ${s.agentCode}` : ''}</td>
                      <td>
                        <div style={{ display: 'flex', gap: 4 }}>
                          {s.flagRecall === '1' ? <Badge text="THU HỒI" css="danger" /> : <Badge text="Mở" css="secondary" />}
                          {s.flagSales === '1' && <Badge text="Đã xuất" css="warning" />}
                        </div>
                      </td>
                    </tr>
                  ))}
                  {pgItems.pagedRows.length === 0 && <tr><td colSpan={7} className="muted center" style={{ padding: 20 }}>Không có serial nào thuộc truy vấn này.</td></tr>}
                </tbody>
              </table>
            </div>
            <Pagination page={pgItems.page} pageSize={pgItems.pageSize} totalCount={pgItems.totalCount} onPage={pgItems.setPage} onPageSize={pgItems.setPageSize} />
          </div>
        </>
      )}

      <QuarantineActionModal
        open={quarantineModal.open}
        campaign={quarantineModal.campaign}
        initialNotice={quarantineModal.notice}
        onClose={() => setQuarantineModal({ open: false, campaign: null, notice: null })}
        onQuarantined={async (payload) => {
          setQuarantineModal((prev) => ({
            ...prev,
            campaign: payload.campaign,
            notice: payload.recallNotice,
          }))
          setCampaignSim((prev) => (prev ? { ...prev, campaign: payload.campaign } : prev))
          setFlash({ ok: true, text: payload.msg })
          await runTrace(query)
        }}
      />

      <VinaAuditDiffDrawer
        open={auditDrawer.open}
        onClose={() => setAuditDrawer((d) => ({ ...d, open: false }))}
        title={auditDrawer.title}
        subtitle={auditDrawer.subtitle}
        entries={auditDrawer.entries}
        fieldLabels={RECALL_AUDIT_LABELS}
      />
    </div>
  )
}

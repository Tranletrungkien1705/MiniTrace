import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { api, fmtDateTime, fmtNum } from '../api'
import { Icon } from '../components/EnterprisePrimitives'
import { Badge, nhanTrangThai } from '../components/Ui'
import {
  BlastRadiusSummary,
  GenealogyGraph,
  QuarantineActionModal,
  RecallSimulator,
} from '../components/GenealogyRecallWidgets'
import {
  useVinaPageExport,
  VinaAuditDiffDrawer,
  VinaEmptyState,
  VinaKpiStrip,
  VinaListToolbar,
  VinaSavedViewsBar,
  VinaSkeletonTable,
} from '../vinacore-ui/index.js'

const AUDIT_FIELD_LABELS = {
  rootLotCode: 'Mã lô gốc',
  code: 'Mã chiến dịch / diễn tập',
  targetLotCode: 'Mã lô diễn tập',
  drillCode: 'Mã phiên Mock Recall',
  direction: 'Hướng truy vết',
  severityTier: 'Mức độ rủi ro',
  status: 'Trạng thái chiến dịch',
  lotStatus: 'Trạng thái lô hàng',
  palletStatus: 'Trạng thái Pallet SSCC',
  affectedUnits: 'Tổng đơn vị chịu tác động',
  quarantinedUnits: 'Số đơn vị đã cách ly',
  impactedWarehousesCount: 'Số kho chịu tác động',
  impactedDealersCount: 'Số đại lý cần thu hồi',
  shippedUnitsCount: 'Số đơn vị đã xuất kho',
  retailScansCount: 'Tem bán lẻ / Quét NTD',
  lockedEdges: 'Số mắt xích đã khóa',
  lockedUnits: 'Số lô GS1 đã khóa',
  lockedSerials: 'Số tem Serial đã khóa',
  lockedPallets: 'Số Pallet SSCC đã khóa',
  lockedVerifiedIds: 'Số tem xác thực đã khóa',
}

const DEFAULT_VIEWS = [
  { id: 'all_both', name: 'Toàn chuỗi 2 chiều (6 chặng)', filters: { direction: 'both', depth: 6, q: '' } },
  { id: 'forward_fg', name: 'Truy xuôi từ Thành phẩm', filters: { direction: 'forward', depth: 6, q: 'FG-2601-C' } },
  { id: 'backward_sold', name: 'Truy ngược từ Tem NTD', filters: { direction: 'backward', depth: 6, q: '89VGC2026016' } },
  { id: 'quarantined_lot', name: 'Lô mẫu VG514 đã cách ly', filters: { direction: 'both', depth: 6, q: 'LOT-VG514-RC' } },
]

export default function LotGenealogyPage() {
  const [loading, setLoading] = useState(true)
  const [graphLoading, setGraphLoading] = useState(false)
  const [simBusy, setSimBusy] = useState(false)
  const [flash, setFlash] = useState(null)

  const [searchQ, setSearchQ] = useState('')
  const [lotInput, setLotInput] = useState('FG-2601-C')
  const [selectedLotCode, setSelectedLotCode] = useState('FG-2601-C')
  const [direction, setDirection] = useState('both') // forward | backward | both
  const [depth, setDepth] = useState(6)

  const [chains, setChains] = useState([])
  const [campaigns, setCampaigns] = useState([])
  const [graphData, setGraphData] = useState(null)

  const [simReason, setSimReason] = useState('Diễn tập thu hồi định kỳ ISO 22000 / GS1 — kiểm tra phạm vi kho, đại lý & tem bán lẻ')
  const [activeSimulation, setActiveSimulation] = useState(null) // { campaign, blastRadius }
  const [quarantineModal, setQuarantineModal] = useState({ open: false, campaign: null, notice: null })

  const [auditDrawer, setAuditDrawer] = useState({
    open: false,
    title: 'Nhật ký Kiểm toán Thu hồi (Recall Audit Trail)',
    subtitle: '',
    entries: [],
  })

  const notify = (ok, text) => {
    setFlash({ ok, text })
    window.setTimeout(() => {
      setFlash((cur) => (cur?.text === text ? null : cur))
    }, 6500)
  }

  const loadDirectoryAndCampaigns = useCallback(async () => {
    setLoading(true)
    try {
      const [rootsRes, campRes] = await Promise.all([
        api.traceGenealogyRoots(searchQ.trim() || undefined),
        api.recallCampaigns(30),
      ])
      const nextChains = rootsRes.data?.chains || []
      const nextCampaigns = campRes.data?.items || []
      setChains(nextChains)
      setCampaigns(nextCampaigns)
      if (!activeSimulation && nextCampaigns.length > 0) {
        setActiveSimulation({ campaign: nextCampaigns[0], blastRadius: nextCampaigns[0].impactSummary })
      }
    } catch (e) {
      notify(false, e?.message || 'Không tải được dữ liệu Phả hệ Lô hàng.')
    } finally {
      setLoading(false)
    }
  }, [searchQ])

  const loadGraph = useCallback(async (lotCode, dir, dep) => {
    if (!lotCode || !lotCode.trim()) return
    setGraphLoading(true)
    try {
      const res = await api.traceGenealogy(lotCode.trim(), dir || 'both', dep || 6)
      setGraphData(res.data)
    } catch (e) {
      notify(false, e?.message || `Không tìm thấy phả hệ cho mã '${lotCode}'.`)
    } finally {
      setGraphLoading(false)
    }
  }, [])

  useEffect(() => {
    loadDirectoryAndCampaigns()
  }, [loadDirectoryAndCampaigns])

  useEffect(() => {
    if (selectedLotCode) {
      loadGraph(selectedLotCode, direction, depth)
    }
  }, [selectedLotCode, direction, depth, loadGraph])

  const handleSelectLot = (code) => {
    const clean = String(code || '').trim()
    if (!clean) return
    setLotInput(clean)
    setSelectedLotCode(clean)
  }

  const handleRunSimulation = async (overrideLot = null) => {
    const target = (overrideLot || selectedLotCode || lotInput || '').trim()
    if (!target) return
    if (overrideLot) {
      setLotInput(target)
      setSelectedLotCode(target)
    }
    setSimBusy(true)
    try {
      const res = await api.simulateRecallCampaign({
        lotCode: target,
        direction,
        reason: simReason.trim() || `Mô phỏng thu hồi 1-Click cho lô ${target}`,
      })
      const payload = res.data
      setActiveSimulation({
        campaign: payload.campaign,
        blastRadius: payload.blastRadius,
      })
      if (payload.graph) setGraphData(payload.graph)
      notify(
        true,
        `Hoàn tất mô phỏng ${payload.campaign.code}: ${fmtNum(payload.campaign.affectedUnits)} đơn vị tại ${payload.campaign.impactedWarehousesCount} kho, ${payload.campaign.impactedDealersCount} đại lý (${fmtNum(payload.campaign.retailScansCount)} tem bán lẻ).`
      )
      await loadDirectoryAndCampaigns()
    } catch (e) {
      notify(false, e?.message || 'Chạy mô phỏng Mock Recall thất bại.')
    } finally {
      setSimBusy(false)
    }
  }

  const openCampaignAudit = (campaign) => {
    const entries = Array.isArray(campaign?.auditTrail) && campaign.auditTrail.length > 0
      ? campaign.auditTrail
      : [{
          id: `camp-${campaign?.id}`,
          actionLabel: `${campaign?.code} · ${nhanTrangThai(campaign?.status)}`,
          actor: campaign?.quarantinedBy || campaign?.createdBy || 'qa.admin',
          actorRole: 'QA / Điều phối Thu hồi',
          timestamp: campaign?.quarantinedAtUtc || campaign?.createdAtUtc,
          note: campaign?.quarantineNote || campaign?.reason,
          before: { status: 'ACTIVE', quarantinedUnits: 0 },
          after: {
            status: campaign?.status,
            affectedUnits: campaign?.affectedUnits,
            quarantinedUnits: campaign?.quarantinedUnits,
            impactedWarehousesCount: campaign?.impactedWarehousesCount,
            impactedDealersCount: campaign?.impactedDealersCount,
          },
        }]
    setAuditDrawer({
      open: true,
      title: `Audit Diff · ${campaign?.code || 'Chiến dịch Thu hồi'}`,
      subtitle: `Lô gốc ${campaign?.rootLotCode || ''} · ${campaign?.productName || ''}`,
      entries,
    })
  }

  const openQuarantineOrNotice = async (campaign) => {
    if (!campaign) return
    if (String(campaign.status).toLowerCase() === 'quarantined') {
      try {
        const res = await api.recallCampaignDetail(campaign.id)
        setQuarantineModal({
          open: true,
          campaign: res.data?.campaign || campaign,
          notice: res.data?.recallNotice || null,
        })
        return
      } catch (err) {
        console.warn('Không tải được chi tiết chiến dịch thu hồi, dùng dữ liệu cục bộ:', err?.message || err)
      }
    }
    setQuarantineModal({ open: true, campaign, notice: null })
  }

  // Export configuration for topbar Export Excel & PDF buttons
  const exportRef = useRef(null)
  exportRef.current = () => ({
    title: `Pha-He-Lo-Hang-Va-Mock-Recall-${selectedLotCode || 'GS1'}`,
    subtitle: `Tổng số chuỗi: ${chains.length} | Chiến dịch thu hồi: ${campaigns.length}`,
    fileName: `MiniTrace-LotGenealogy-${selectedLotCode || 'All'}`,
    headers: ['Mã chiến dịch', 'Lô gốc', 'Sản phẩm', 'SL ảnh hưởng', 'SL cách ly', 'Kho', 'Đại lý', 'Trạng thái', 'Người tạo'],
    rows: campaigns.map((c) => [
      c.code,
      c.rootLotCode,
      c.productName || '—',
      String(c.affectedUnits ?? 0),
      String(c.quarantinedUnits ?? 0),
      String(c.impactedWarehousesCount ?? 0),
      String(c.impactedDealersCount ?? 0),
      c.status,
      c.createdBy,
    ]),
  })

  useVinaPageExport({
    onExcel: () => api.exportTableExcel(exportRef.current()).catch((e) => notify(false, e.message)),
    onPdf: () => api.exportTablePdf(exportRef.current()).catch((e) => notify(false, e.message)),
  }, [])

  const kpiItems = useMemo(() => {
    const quarantinedCount = campaigns.filter((c) => String(c.status).toLowerCase() === 'quarantined').length
    const totalDealers = chains.reduce((s, c) => s + (c.dealerCount || 0), 0)
    const totalEdges = chains.reduce((s, c) => s + (c.edgeCount || 0), 0)
    return [
      {
        key: 'chains',
        label: 'Chuỗi phả hệ 6 cấp GS1',
        value: fmtNum(chains.length),
        subtext: `${fmtNum(totalEdges)} mắt xích liên kết`,
        tone: 'brand',
        icon: <Icon name="layers" size={16} />,
      },
      {
        key: 'dealers',
        label: 'Điểm phân phối đại lý',
        value: fmtNum(totalDealers),
        subtext: 'Truy vết BFS 2 chiều tức thì',
        tone: 'info',
        icon: <Icon name="building" size={16} />,
      },
      {
        key: 'campaigns',
        label: 'Chiến dịch Mock Recall',
        value: fmtNum(campaigns.length),
        delta: `${quarantinedCount} đã khóa cách ly`,
        deltaType: quarantinedCount > 0 ? 'down' : 'up',
        tone: 'warning',
        icon: <Icon name="alert" size={16} />,
      },
      {
        key: 'graph_nodes',
        label: 'Phạm vi cây đang mở',
        value: fmtNum(graphData?.summary?.totalNodes ?? 0),
        delta: `${graphData?.summary?.maxUpstreamDepth ?? 0}↑ / ${graphData?.summary?.maxDownstreamDepth ?? 0}↓ hop`,
        deltaType: 'up',
        tone: 'success',
        icon: <Icon name="shield" size={16} />,
      },
    ]
  }, [chains, campaigns, graphData])

  const currentFilters = useMemo(
    () => ({ direction, depth, q: selectedLotCode }),
    [direction, depth, selectedLotCode]
  )

  const applySavedView = (filters) => {
    if (!filters || Object.keys(filters).length === 0) {
      setDirection('both')
      setDepth(6)
      handleSelectLot('FG-2601-C')
      return
    }
    if (filters.direction) setDirection(filters.direction)
    if (filters.depth) setDepth(Number(filters.depth))
    if (filters.q) handleSelectLot(filters.q)
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 14, paddingBottom: 32 }}>
      {/* Hero Header */}
      <div
        className="card"
        style={{
          marginBottom: 0,
          display: 'flex',
          flexWrap: 'wrap',
          justifyContent: 'space-between',
          alignItems: 'center',
          gap: 12,
        }}
      >
        <div style={{ minWidth: 0, flex: '1 1 320px' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
            <span
              style={{
                fontSize: 12,
                fontWeight: 700,
                padding: '3px 10px',
                borderRadius: 999,
                background: '#ecfdf5',
                color: '#047857',
                border: '1px solid #a7f3d0',
              }}
            >
              GS1 Lot Genealogy · 6-Hop BFS
            </span>
            <h2 style={{ margin: 0, fontSize: 18, fontWeight: 700, color: '#0f172a' }}>
              Phả hệ Lô hàng Đa chặng &amp; Khóa Cách Ly Mock Recall 1-Click
            </h2>
          </div>
          <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
            Truy vết ngược về Nguyên liệu đầu vào và truy xuôi qua Lô SX → Thành phẩm → Pallet SSCC-18 → Đại lý → Tem bán lẻ, tính phạm vi ảnh hưởng và khóa cách ly nguyên tử kèm Thông báo Thu hồi.
          </p>
        </div>

        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          {activeSimulation?.campaign && (
            <button
              type="button"
              className="btn ghost sm"
              onClick={() => openCampaignAudit(activeSimulation.campaign)}
            >
              Audit Diff ({campaigns.length})
            </button>
          )}
          <button
            type="button"
            className="btn danger sm"
            disabled={simBusy || !selectedLotCode}
            onClick={() => handleRunSimulation()}
          >
            {simBusy ? 'Đang mô phỏng...' : `Mô phỏng Mock Recall · ${selectedLotCode}`}
          </button>
        </div>
      </div>

      {flash && (
        <div className={`flash ${flash.ok ? 'ok' : 'err'}`} role="status" style={{ marginBottom: 0 }}>
          <span>{flash.text}</span>
          <button type="button" className="btn xs gray" onClick={() => setFlash(null)} aria-label="Đóng thông báo">
            ×
          </button>
        </div>
      )}

      {/* KPI Strip */}
      <VinaKpiStrip items={kpiItems} loading={loading && chains.length === 0} />

      {/* Saved Views */}
      <VinaSavedViewsBar
        appCode="minitrace"
        screenKey="lot_genealogy"
        currentFilters={currentFilters}
        defaultViews={DEFAULT_VIEWS}
        onApplyView={applySavedView}
        onResetFilters={() => applySavedView({})}
        apiBaseUrl="/api/v1/saved-views"
      />

      {/* Interactive 6-Stage BFS Genealogy Graph */}
      <GenealogyGraph
        graphData={graphData}
        loading={graphLoading}
        lotInput={lotInput}
        onLotInputChange={setLotInput}
        onSearchLot={handleSelectLot}
        direction={direction}
        onDirectionChange={setDirection}
        depth={depth}
        onDepthChange={setDepth}
        onSelectFocusLot={handleSelectLot}
        onTriggerMockRecall={(code) => handleRunSimulation(code)}
      />

      {/* 1-Click Mock Recall Simulator */}
      <RecallSimulator
        lotCode={selectedLotCode}
        reason={simReason}
        onReasonChange={setSimReason}
        busy={simBusy}
        onSimulate={() => handleRunSimulation()}
      />

      {/* Live Blast Radius Summary + 1-Click Quarantine Lock */}
      {activeSimulation && (
        <BlastRadiusSummary
          campaign={activeSimulation.campaign}
          blastRadius={activeSimulation.blastRadius}
          onOpenQuarantine={openQuarantineOrNotice}
          onOpenAuditDiff={openCampaignAudit}
        />
      )}

      {/* Lot Chains Directory */}
      <div className="card" style={{ marginBottom: 0 }}>
        <VinaListToolbar
          searchValue={searchQ}
          onSearchChange={setSearchQ}
          searchPlaceholder="Lọc danh sách chuỗi theo mã lô, sản phẩm, kho hoặc đại lý..."
          filters={[
            { key: 'all', label: `Tất cả chuỗi (${chains.length})`, active: true, onClick: () => setSearchQ('') },
          ]}
        />

        {loading ? (
          <VinaSkeletonTable rows={5} columns={6} />
        ) : chains.length === 0 ? (
          <VinaEmptyState
            title="Không tìm thấy chuỗi phả hệ phù hợp"
            description="Thử xóa bộ lọc hoặc nhập trực tiếp mã lô/serial vào ô truy vết phía trên."
          />
        ) : (
          <div className="table-scroll" style={{ marginTop: 10 }}>
            <table style={{ minWidth: 820 }}>
              <thead>
                <tr>
                  <th>Mã chuỗi</th>
                  <th>Sản phẩm</th>
                  <th>Lô Nguyên liệu → Thành phẩm</th>
                  <th>Kho gốc</th>
                  <th className="right">SL</th>
                  <th>Trạng thái</th>
                  <th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {chains.map((c) => {
                  const isActive = graphData?.rootNode?.chainCode === c.chainCode
                  const isQuar = c.status === 'QUARANTINED' || c.status === 'RECALLED'
                  return (
                    <tr key={c.chainCode} style={isActive ? { background: '#f0fdf4' } : undefined}>
                      <td className="mono" style={{ fontWeight: 700 }}>{c.chainCode}</td>
                      <td>
                        <div style={{ fontWeight: 600 }}>{c.productName}</div>
                        <div className="mono muted" style={{ fontSize: 11.5 }}>{c.productCode}</div>
                      </td>
                      <td>
                        <button type="button" className="btn xs ghost mono" onClick={() => handleSelectLot(c.rawLotCode)}>
                          {c.rawLotCode}
                        </button>
                        <span className="muted" style={{ margin: '0 4px' }}>→</span>
                        <button type="button" className="btn xs ghost mono" onClick={() => handleSelectLot(c.focusLotCode)}>
                          <b>{c.focusLotCode}</b>
                        </button>
                      </td>
                      <td className="mono">{c.warehouseCode || '—'}</td>
                      <td className="right tnum"><b>{fmtNum(c.totalQty)}</b> {c.unit}</td>
                      <td><Badge text={c.status} css={isQuar ? 'danger' : 'success'} /></td>
                      <td className="right" style={{ whiteSpace: 'nowrap' }}>
                        <button type="button" className="btn xs" onClick={() => handleSelectLot(c.focusLotCode)}>
                          Xem cây 6 chặng
                        </button>{' '}
                        <button type="button" className="btn xs danger" onClick={() => handleRunSimulation(c.focusLotCode)}>
                          Mock Recall
                        </button>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* Campaigns History & Audit Diff */}
      <div className="card" style={{ marginBottom: 0 }}>
        <div className="card-header">
          <h2 className="card-title">Lịch sử Chiến dịch Mô phỏng &amp; Khóa Cách Ly ({campaigns.length})</h2>
          <span className="muted" style={{ fontSize: 12.5 }}>
            Bấm &quot;Khóa / Thông báo&quot; để thực thi cách ly hoặc in Thông báo Thu hồi Đại lý; bấm &quot;Audit Diff&quot; để kiểm toán trước/sau.
          </span>
        </div>

        <div className="table-scroll">
          <table style={{ minWidth: 860 }}>
            <thead>
              <tr>
                <th>Mã chiến dịch</th>
                <th>Lô gốc &amp; Sản phẩm</th>
                <th className="right">Ảnh hưởng</th>
                <th className="right">Đã cách ly</th>
                <th>Kho / Đại lý / Bán lẻ</th>
                <th>Trạng thái</th>
                <th>Thời điểm</th>
                <th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {campaigns.map((c) => {
                const isQuar = String(c.status).toLowerCase() === 'quarantined'
                return (
                  <tr key={c.id}>
                    <td className="mono" style={{ fontWeight: 700, whiteSpace: 'nowrap' }}>{c.code}</td>
                    <td>
                      <button type="button" className="btn xs ghost mono" onClick={() => handleSelectLot(c.rootLotCode)}>
                        {c.rootLotCode}
                      </button>
                      <div className="muted" style={{ fontSize: 12 }}>{c.productName}</div>
                    </td>
                    <td className="right tnum"><b>{fmtNum(c.affectedUnits)}</b></td>
                    <td className="right tnum" style={{ color: isQuar ? '#be123c' : '#64748b', fontWeight: 700 }}>
                      {fmtNum(c.quarantinedUnits)}
                    </td>
                    <td className="tnum" style={{ fontSize: 12 }}>
                      {c.impactedWarehousesCount} kho · {c.impactedDealersCount} đại lý · {fmtNum(c.retailScansCount)} bán lẻ
                    </td>
                    <td>
                      <Badge text={isQuar ? 'QUARANTINED' : 'SIMULATED'} css={isQuar ? 'danger' : 'warning'} />
                    </td>
                    <td className="muted" style={{ fontSize: 11.5 }}>
                      <div>{c.quarantinedBy || c.createdBy}</div>
                      <div>{fmtDateTime(c.quarantinedAtUtc || c.createdAtUtc)}</div>
                    </td>
                    <td className="right" style={{ whiteSpace: 'nowrap' }}>
                      <button
                        type="button"
                        className={`btn xs ${isQuar ? 'ghost' : 'danger'}`}
                        onClick={() => openQuarantineOrNotice(c)}
                      >
                        {isQuar ? 'Thông báo' : 'Khóa cách ly'}
                      </button>{' '}
                      <button type="button" className="btn xs ghost" onClick={() => openCampaignAudit(c)}>
                        Audit Diff
                      </button>
                    </td>
                  </tr>
                )
              })}
              {campaigns.length === 0 && (
                <tr><td colSpan={8} className="muted center">Chưa có chiến dịch mô phỏng thu hồi nào.</td></tr>
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Quarantine Confirmation & Printable Distributor Recall Notice Modal */}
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
          setActiveSimulation((prev) => (prev ? { ...prev, campaign: payload.campaign } : prev))
          notify(true, payload.msg || `Đã khóa cách ly chiến dịch ${payload.campaign.code}.`)
          await Promise.all([loadDirectoryAndCampaigns(), loadGraph(selectedLotCode, direction, depth)])
        }}
      />

      {/* Immutable Audit Diff Drawer */}
      <VinaAuditDiffDrawer
        open={auditDrawer.open}
        onClose={() => setAuditDrawer((d) => ({ ...d, open: false }))}
        title={auditDrawer.title}
        subtitle={auditDrawer.subtitle}
        entries={auditDrawer.entries}
        fieldLabels={AUDIT_FIELD_LABELS}
      />
    </div>
  )
}

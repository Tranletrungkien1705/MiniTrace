import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { Icon } from '../components/EnterprisePrimitives'
import {
  VinaAuditDiffDrawer,
  VinaEmptyState,
  VinaKpiStrip,
  VinaListToolbar,
  VinaSavedViewsBar,
  VinaSkeletonTable,
} from '../vinacore-ui/index.js'

const STAGE_META = {
  RAW_MATERIAL: { idx: 1, title: '1. Nguyên liệu đầu vào', color: '#0369a1', bg: '#f0f9ff', bd: '#bae6fd' },
  PRODUCTION: { idx: 2, title: '2. Lô sản xuất', color: '#6d28d9', bg: '#f5f3ff', bd: '#ddd6fe' },
  FINISHED_GOODS: { idx: 3, title: '3. Lô thành phẩm FG', color: '#047857', bg: '#ecfdf5', bd: '#a7f3d0' },
  DISTRIBUTOR: { idx: 4, title: '4. Lô phân phối đại lý', color: '#b45309', bg: '#fffbeb', bd: '#fde68a' },
  SOLD_SERIAL: { idx: 5, title: '5. Serial đã bán NTD', color: '#be123c', bg: '#fff1f2', bd: '#fecdd3' },
}

const AUDIT_FIELD_LABELS = {
  targetLotCode: 'Mã lô diễn tập',
  drillCode: 'Mã phiên Mock Recall',
  chainCode: 'Mã chuỗi phả hệ',
  direction: 'Hướng truy vết',
  recallStatus: 'Trạng thái thu hồi',
  status: 'Trạng thái',
  stage: 'Công đoạn gốc',
  affectedNodes: 'Số mắt xích ảnh hưởng',
  affectedUnits: 'Tổng đơn vị chịu tác động',
  affectedDealers: 'Số đại lý cần thu hồi',
  recoveredUnits: 'Số đơn vị thu hồi được',
  recoveryRatePct: 'Tỷ lệ thu hồi (%)',
  elapsedSeconds: 'Thời gian truy vết (giây)',
}

const DEFAULT_VIEWS = [
  { id: 'all_both', name: 'Toàn chuỗi 2 chiều', filters: { direction: 'both', stageFilter: 'ALL' } },
  { id: 'forward_fg', name: 'Truy xuôi từ Thành phẩm', filters: { direction: 'forward', stageFilter: 'FINISHED_GOODS' } },
  { id: 'backward_sold', name: 'Truy ngược từ Serial đã bán', filters: { direction: 'backward', stageFilter: 'SOLD_SERIAL' } },
  { id: 'raw_origin', name: 'Lô Nguyên liệu đầu vào', filters: { direction: 'forward', stageFilter: 'RAW_MATERIAL' } },
]

async function fetchJson(url, opts = {}) {
  const res = await fetch(url, {
    credentials: 'same-origin',
    headers: { 'Content-Type': 'application/json', ...(opts.headers || {}) },
    ...opts,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined,
  })
  const text = await res.text()
  let data = null
  try {
    data = text ? JSON.parse(text) : null
  } catch {
    data = { raw: text }
  }
  if (!res.ok) {
    throw new Error(data?.error || data?.message || `Lỗi HTTP ${res.status}`)
  }
  return data
}

function fmtNum(n) {
  const v = Number(n)
  return Number.isNaN(v) ? '0' : v.toLocaleString('vi-VN')
}

function fmtDateTime(s) {
  if (!s) return '—'
  const d = new Date(s)
  return Number.isNaN(d.getTime()) ? String(s) : d.toLocaleString('vi-VN')
}

export default function LotGenealogyPage() {
  const [loading, setLoading] = useState(true)
  const [treeLoading, setTreeLoading] = useState(false)
  const [drillBusy, setDrillBusy] = useState(false)
  const [flash, setFlash] = useState(null)

  const [searchQ, setSearchQ] = useState('')
  const [direction, setDirection] = useState('both') // forward | backward | both
  const [stageFilter, setStageFilter] = useState('ALL')

  const [nodes, setNodes] = useState([])
  const [chains, setChains] = useState([])
  const [drills, setDrills] = useState([])
  const [summary, setSummary] = useState({
    totalChains: 0,
    totalNodes: 0,
    totalDistributors: 0,
    totalDrills: 0,
    avgRecoveryPct: 0,
    avgElapsedSeconds: 0,
  })

  const [selectedLotCode, setSelectedLotCode] = useState('FG-2601-C')
  const [treeData, setTreeData] = useState(null)
  const [lastDrillResult, setLastDrillResult] = useState(null)
  const [drillReason, setDrillReason] = useState('Diễn tập thu hồi định kỳ ISO 22000 / GS1 — kiểm tra tốc độ khoanh vùng đại lý')

  const [auditDrawer, setAuditDrawer] = useState({
    open: false,
    title: 'Nhật ký Diễn tập Thu hồi (Mock Recall Audit)',
    subtitle: '',
    entries: [],
  })

  const notify = (ok, text) => {
    setFlash({ ok, text })
    window.setTimeout(() => {
      setFlash((cur) => (cur?.text === text ? null : cur))
    }, 6500)
  }

  const loadList = useCallback(async () => {
    setLoading(true)
    try {
      const sp = new URLSearchParams()
      if (searchQ.trim()) sp.set('q', searchQ.trim())
      if (direction) sp.set('direction', direction)
      if (stageFilter && stageFilter !== 'ALL') sp.set('stage', stageFilter)
      const data = await fetchJson(`/api/v1/lot-genealogy?${sp.toString()}`)
      setNodes(data?.items || [])
      setChains(data?.chains || [])
      setDrills(data?.drills || [])
      if (data?.summary) setSummary(data.summary)
      if (data?.items?.length && !data.items.some((x) => x.lotCode === selectedLotCode)) {
        const nextCode = data.chains?.[0]?.focusLotCode || data.items[0].lotCode
        setSelectedLotCode(nextCode)
      }
    } catch (e) {
      notify(false, e?.message || 'Không tải được dữ liệu Phả hệ Lô hàng.')
    } finally {
      setLoading(false)
    }
  }, [searchQ, direction, stageFilter])

  const loadTree = useCallback(async (lotCode, dir) => {
    if (!lotCode) return
    setTreeLoading(true)
    try {
      const data = await fetchJson(
        `/api/v1/lot-genealogy/${encodeURIComponent(lotCode)}/tree?direction=${encodeURIComponent(dir || 'both')}`
      )
      setTreeData(data)
    } catch (e) {
      notify(false, e?.message || `Không tải được cây phả hệ cho lô ${lotCode}.`)
    } finally {
      setTreeLoading(false)
    }
  }, [])

  useEffect(() => {
    loadList()
  }, [loadList])

  useEffect(() => {
    if (selectedLotCode) {
      loadTree(selectedLotCode, direction)
    }
  }, [selectedLotCode, direction, loadTree])

  const openDrillAudit = (title, subtitle, drillList) => {
    const entries = (drillList && drillList.length > 0 ? drillList : drills).map((d) => ({
      id: d.id,
      actionLabel: `${d.drillCode} · Mock Recall (${d.targetLotCode})`,
      actor: d.executedBy,
      actorRole: 'QA / Điều phối Thu hồi',
      timestamp: d.executedAtUtc,
      note: `${d.reason} · Thu hồi ${d.recoveryRatePct}% (${fmtNum(d.recoveredUnits)}/${fmtNum(d.affectedUnits)}) trong ${d.elapsedSeconds}s`,
      before: d.before,
      after: d.after,
    }))
    setAuditDrawer({ open: true, title, subtitle, entries })
  }

  const handleRunMockRecall = async () => {
    if (!selectedLotCode) return
    setDrillBusy(true)
    try {
      const res = await fetchJson(`/api/v1/lot-genealogy/${encodeURIComponent(selectedLotCode)}/mock-recall`, {
        method: 'POST',
        body: {
          direction: direction === 'backward' ? 'backward' : 'forward',
          reason: drillReason.trim() || `Diễn tập thu hồi 1-Click cho lô ${selectedLotCode}`,
        },
      })
      setLastDrillResult(res.drill)
      notify(
        true,
        `Hoàn tất Mock Recall ${res.drill.drillCode}: khoanh vùng ${fmtNum(res.drill.affectedUnits)} đơn vị tại ${res.drill.affectedDealers} đại lý (${res.drill.recoveryRatePct}% thu hồi) trong ${res.drill.elapsedSeconds} giây.`
      )
      await Promise.all([loadList(), loadTree(selectedLotCode, direction)])
    } catch (e) {
      notify(false, e?.message || 'Chạy diễn tập Mock Recall thất bại.')
    } finally {
      setDrillBusy(false)
    }
  }

  const kpiItems = useMemo(
    () => [
      {
        key: 'chains',
        label: 'Chuỗi phả hệ 5 chặng',
        value: fmtNum(summary.totalChains),
        subtext: `${fmtNum(summary.totalNodes)} mắt xích liên kết`,
        tone: 'brand',
        icon: <Icon name="layers" size={16} />,
      },
      {
        key: 'dealers',
        label: 'Điểm phân phối đại lý',
        value: fmtNum(summary.totalDistributors),
        subtext: 'Truy vết 2 chiều tức thì',
        tone: 'info',
        icon: <Icon name="building" size={16} />,
      },
      {
        key: 'drills',
        label: 'Diễn tập Mock Recall đã chạy',
        value: fmtNum(summary.totalDrills),
        delta: `${summary.avgElapsedSeconds}s TB`,
        deltaType: 'up',
        tone: 'warning',
        icon: <Icon name="alert" size={16} />,
      },
      {
        key: 'recovery',
        label: 'Tỷ lệ thu hồi trung bình',
        value: `${summary.avgRecoveryPct}%`,
        delta: 'Chuẩn GS1 / ISO',
        deltaType: 'up',
        tone: 'success',
        icon: <Icon name="shield" size={16} />,
      },
    ],
    [summary]
  )

  const currentFilters = useMemo(
    () => ({ direction, stageFilter, q: searchQ }),
    [direction, stageFilter, searchQ]
  )

  const applySavedView = (filters) => {
    if (!filters || Object.keys(filters).length === 0) {
      setDirection('both')
      setStageFilter('ALL')
      setSearchQ('')
      return
    }
    if (filters.direction) setDirection(filters.direction)
    if (filters.stageFilter !== undefined) setStageFilter(filters.stageFilter)
    if (filters.q !== undefined) setSearchQ(filters.q)
  }

  // Group tree nodes by stage 1..5 for visual genealogy lane
  const groupedStages = useMemo(() => {
    const map = new Map()
    const order = ['RAW_MATERIAL', 'PRODUCTION', 'FINISHED_GOODS', 'DISTRIBUTOR', 'SOLD_SERIAL']
    for (const k of order) map.set(k, [])
    const all = treeData?.allNodes || []
    for (const n of all) {
      if (!map.has(n.stageKey)) map.set(n.stageKey, [])
      map.get(n.stageKey).push(n)
    }
    return order.map((key) => ({
      key,
      meta: STAGE_META[key],
      items: map.get(key) || [],
    }))
  }, [treeData])

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 14, paddingBottom: 32 }}>
      {/* Hero header */}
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
        <div>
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
              GS1 Lot Genealogy
            </span>
            <h2 style={{ margin: 0, fontSize: 18, fontWeight: 700, color: '#0f172a' }}>
              Phả hệ Lô hàng 5 Chặng &amp; Diễn tập Mock Recall 1-Click
            </h2>
          </div>
          <p className="muted" style={{ margin: '4px 0 0', fontSize: 13 }}>
            Truy vết ngược về Nguyên liệu đầu vào và truy xuôi tới từng Đại lý / Serial đã bán, chạy diễn tập thu hồi giả định trong dưới 2 giây kèm Audit Diff bất biến.
          </p>
        </div>

        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() => openDrillAudit('Nhật ký Diễn tập Mock Recall', `${drills.length} đợt diễn tập gần nhất`, drills)}
          >
            Lịch sử Audit Diff ({drills.length})
          </button>
          <button
            type="button"
            className="btn sm"
            style={{ background: '#be123c', color: '#fff', borderColor: '#be123c' }}
            disabled={drillBusy || !selectedLotCode}
            onClick={handleRunMockRecall}
          >
            {drillBusy ? 'Đang chạy diễn tập...' : `Chạy Diễn tập Thu hồi (Mock Recall) · ${selectedLotCode}`}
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

      {/* Saved Views Bar */}
      <VinaSavedViewsBar
        appCode="minitrace"
        screenKey="lot_genealogy"
        currentFilters={currentFilters}
        defaultViews={DEFAULT_VIEWS}
        onApplyView={applySavedView}
        onResetFilters={() => applySavedView({})}
        apiBaseUrl="/api/v1/saved-views"
      />

      {/* Toolbar */}
      <VinaListToolbar
        searchValue={searchQ}
        onSearchChange={setSearchQ}
        searchPlaceholder="Tìm mã lô (RM/PRD/FG/DIST/SER), sản phẩm, đại lý, serial..."
        filters={[
          { key: 'both', label: 'Toàn chuỗi 2 chiều', active: direction === 'both', onClick: () => setDirection('both') },
          { key: 'forward', label: 'Truy xuôi (Forward →)', active: direction === 'forward', onClick: () => setDirection('forward') },
          { key: 'backward', label: 'Truy ngược (← Backward)', active: direction === 'backward', onClick: () => setDirection('backward') },
        ]}
        extra={
          <select
            aria-label="Lọc theo công đoạn"
            value={stageFilter}
            onChange={(e) => setStageFilter(e.target.value)}
            style={{ fontSize: 14, padding: '6px 10px', borderRadius: 8, border: '1px solid #cbd5e1', background: '#fff' }}
          >
            <option value="ALL">Tất cả 5 công đoạn</option>
            <option value="RAW_MATERIAL">1. Nguyên liệu đầu vào</option>
            <option value="PRODUCTION">2. Lô sản xuất</option>
            <option value="FINISHED_GOODS">3. Lô thành phẩm</option>
            <option value="DISTRIBUTOR">4. Lô phân phối đại lý</option>
            <option value="SOLD_SERIAL">5. Serial đã bán</option>
          </select>
        }
      />

      {/* INTERACTIVE VISUAL GENEALOGY TREE + 1-CLICK MOCK RECALL PANEL */}
      <div className="card" style={{ marginBottom: 0 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 12, flexWrap: 'wrap', marginBottom: 14 }}>
          <div>
            <div style={{ fontSize: 12, fontWeight: 700, color: '#047857', textTransform: 'uppercase' }}>
              Sơ đồ Phả hệ Tương tác (Upstream ↔ Downstream)
            </div>
            <h3 style={{ margin: '2px 0 0', fontSize: 16, color: '#0f172a' }}>
              Lô trung tâm: <span className="mono">{selectedLotCode}</span>{' '}
              {treeData?.rootNode ? `— ${treeData.rootNode.productName}` : ''}
            </h3>
            {treeData?.impactSummary && (
              <div className="muted" style={{ fontSize: 12.5, marginTop: 4 }}>
                Chuỗi gồm <strong>{treeData.impactSummary.totalNodesInChain}</strong> mắt xích (
                {treeData.impactSummary.upstreamCount} ngược nguồn · {treeData.impactSummary.downstreamCount} xuôi dòng) ·{' '}
                <strong>{fmtNum(treeData.impactSummary.affectedUnits)}</strong> đơn vị phân phối tại{' '}
                <strong>{treeData.impactSummary.dealerCount}</strong> đại lý ·{' '}
                <strong>{fmtNum(treeData.impactSummary.soldUnits)}</strong> serial đã kích hoạt.
              </div>
            )}
          </div>

          <div style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap', flex: '1 1 320px', justifyContent: 'flex-end' }}>
            <input
              type="text"
              value={drillReason}
              onChange={(e) => setDrillReason(e.target.value)}
              placeholder="Lý do diễn tập Mock Recall..."
              aria-label="Lý do diễn tập Mock Recall"
              style={{ flex: '1 1 220px', maxWidth: 360, fontSize: 14, padding: '6px 10px', borderRadius: 8, border: '1px solid #cbd5e1' }}
            />
            <button
              type="button"
              className="btn sm"
              style={{ background: '#be123c', color: '#fff', borderColor: '#be123c', whiteSpace: 'nowrap' }}
              disabled={drillBusy || !selectedLotCode}
              onClick={handleRunMockRecall}
            >
              {drillBusy ? 'Đang mô phỏng...' : 'Chạy Diễn tập Thu hồi (Mock Recall)'}
            </button>
          </div>
        </div>

        {/* 5-Stage Horizontal Flow Lanes (responsive scrollable) */}
        {treeLoading ? (
          <VinaSkeletonTable rows={3} columns={5} />
        ) : !treeData?.rootNode ? (
          <VinaEmptyState title="Chọn một lô hàng để xem phả hệ 5 chặng" description="Bấm vào bất kỳ chuỗi lô nào bên dưới để dựng sơ đồ truy vết 2 chiều." />
        ) : (
          <div style={{ overflowX: 'auto', paddingBottom: 6 }}>
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(5, minmax(210px, 1fr))', gap: 10, minWidth: 1080 }}>
              {groupedStages.map((col, colIdx) => (
                <div
                  key={col.key}
                  style={{
                    background: '#f8fafc',
                    border: '1px solid #e2e8f0',
                    borderRadius: 10,
                    padding: 10,
                    display: 'flex',
                    flexDirection: 'column',
                    gap: 8,
                  }}
                >
                  <div
                    style={{
                      fontSize: 12,
                      fontWeight: 700,
                      color: col.meta.color,
                      background: col.meta.bg,
                      border: `1px solid ${col.meta.bd}`,
                      padding: '5px 8px',
                      borderRadius: 8,
                      display: 'flex',
                      justifyContent: 'space-between',
                      alignItems: 'center',
                    }}
                  >
                    <span>{col.meta.title}</span>
                    {colIdx < 4 && <span aria-hidden="true">→</span>}
                  </div>

                  {col.items.length === 0 ? (
                    <div className="muted" style={{ fontSize: 12, padding: '14px 6px', textAlign: 'center', border: '1px dashed #cbd5e1', borderRadius: 8 }}>
                      Không nằm trong hướng lọc ({direction})
                    </div>
                  ) : (
                    col.items.map((node) => {
                      const isFocus = node.lotCode === selectedLotCode
                      return (
                        <button
                          key={node.id}
                          type="button"
                          onClick={() => setSelectedLotCode(node.lotCode)}
                          style={{
                            textAlign: 'left',
                            background: isFocus ? '#fff1f2' : '#ffffff',
                            border: isFocus ? '2px solid #be123c' : `1px solid ${col.meta.bd}`,
                            borderRadius: 8,
                            padding: 10,
                            cursor: 'pointer',
                            display: 'flex',
                            flexDirection: 'column',
                            gap: 4,
                            boxShadow: isFocus ? '0 0 0 3px rgba(190,18,60,0.12)' : 'none',
                          }}
                        >
                          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 4 }}>
                            <span className="mono" style={{ fontWeight: 700, fontSize: 12.5, color: '#0f172a' }}>
                              {node.lotCode}
                            </span>
                            {isFocus && (
                              <span style={{ fontSize: 10, fontWeight: 700, padding: '1px 6px', borderRadius: 999, background: '#be123c', color: '#fff' }}>
                                Đang chọn
                              </span>
                            )}
                          </div>
                          <div style={{ fontSize: 12.5, fontWeight: 600, color: '#1e293b' }}>{node.partnerName}</div>
                          <div className="muted" style={{ fontSize: 11.5 }}>{node.location}</div>
                          <div className="tabular-nums" style={{ fontSize: 12, fontWeight: 700, color: col.meta.color }}>
                            {fmtNum(node.quantity)} {node.unit} · {node.qualityStatus}
                          </div>
                          <div className="mono muted" style={{ fontSize: 10.5, overflowWrap: 'anywhere' }}>
                            {node.serialRange}
                          </div>
                          {node.parentLotCode && (
                            <div className="muted" style={{ fontSize: 10.5 }}>
                              ↑ Từ: <span className="mono">{node.parentLotCode}</span>
                            </div>
                          )}
                        </button>
                      )
                    })
                  )}
                </div>
              ))}
            </div>
          </div>
        )}

        {/* Instant Mock Recall Impact Breakdown Card */}
        {lastDrillResult && (
          <div
            style={{
              marginTop: 14,
              background: '#fff1f2',
              border: '1px solid #fecdd3',
              borderRadius: 10,
              padding: 14,
              display: 'flex',
              flexDirection: 'column',
              gap: 10,
            }}
          >
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
              <div>
                <span style={{ fontSize: 11.5, fontWeight: 700, color: '#be123c' }}>
                  KẾT QUẢ DIỄN TẬP MOCK RECALL TỨC THÌ · {lastDrillResult.drillCode}
                </span>
                <div style={{ fontWeight: 700, fontSize: 15, color: '#0f172a' }}>
                  Lô {lastDrillResult.targetLotCode} — {lastDrillResult.productName}
                </div>
              </div>
              <button
                type="button"
                className="btn ghost xs"
                onClick={() =>
                  openDrillAudit(
                    `Audit Diff · ${lastDrillResult.drillCode}`,
                    `Lô ${lastDrillResult.targetLotCode}`,
                    [lastDrillResult]
                  )
                }
              >
                Xem Audit Diff
              </button>
            </div>

            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))', gap: 8 }}>
              <div style={{ background: '#fff', borderRadius: 8, padding: 10, border: '1px solid #ffe4e6' }}>
                <div className="muted" style={{ fontSize: 11.5 }}>Đơn vị ảnh hưởng</div>
                <div className="tabular-nums" style={{ fontSize: 18, fontWeight: 700, color: '#be123c' }}>
                  {fmtNum(lastDrillResult.affectedUnits)}
                </div>
              </div>
              <div style={{ background: '#fff', borderRadius: 8, padding: 10, border: '1px solid #ffe4e6' }}>
                <div className="muted" style={{ fontSize: 11.5 }}>Đại lý cần khoanh vùng</div>
                <div className="tabular-nums" style={{ fontSize: 18, fontWeight: 700, color: '#0f172a' }}>
                  {fmtNum(lastDrillResult.affectedDealers)}
                </div>
              </div>
              <div style={{ background: '#fff', borderRadius: 8, padding: 10, border: '1px solid #ffe4e6' }}>
                <div className="muted" style={{ fontSize: 11.5 }}>Tỷ lệ thu hồi đạt</div>
                <div className="tabular-nums" style={{ fontSize: 18, fontWeight: 700, color: '#047857' }}>
                  {lastDrillResult.recoveryRatePct}% ({fmtNum(lastDrillResult.recoveredUnits)})
                </div>
              </div>
              <div style={{ background: '#fff', borderRadius: 8, padding: 10, border: '1px solid #ffe4e6' }}>
                <div className="muted" style={{ fontSize: 11.5 }}>Thời gian truy vết</div>
                <div className="tabular-nums" style={{ fontSize: 18, fontWeight: 700, color: '#0369a1' }}>
                  {lastDrillResult.elapsedSeconds} giây
                </div>
              </div>
            </div>

            {lastDrillResult.dealerBreakdown?.length > 0 && (
              <div style={{ overflowX: 'auto' }}>
                <table className="tbl" style={{ width: '100%', background: '#fff', fontSize: 13 }}>
                  <thead>
                    <tr>
                      <th>Đại lý / Điểm phân phối</th>
                      <th>Khu vực</th>
                      <th>Mã lô đại lý</th>
                      <th>SL chịu ảnh hưởng</th>
                      <th>SL thu hồi dự kiến</th>
                      <th>Tỷ lệ thu hồi</th>
                    </tr>
                  </thead>
                  <tbody>
                    {lastDrillResult.dealerBreakdown.map((d, idx) => (
                      <tr key={idx}>
                        <td style={{ fontWeight: 600 }}>{d.dealerName}</td>
                        <td>{d.location}</td>
                        <td className="mono">{d.lotCode}</td>
                        <td className="tabular-nums">{fmtNum(d.affectedUnits)}</td>
                        <td className="tabular-nums" style={{ fontWeight: 700, color: '#047857' }}>{fmtNum(d.recoveredUnits)}</td>
                        <td className="tabular-nums" style={{ fontWeight: 700 }}>{d.recoveryPct}%</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        )}
      </div>

      {/* 8+ LOT CHAINS DIRECTORY */}
      <div className="card" style={{ marginBottom: 0 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 10, flexWrap: 'wrap', gap: 8 }}>
          <strong style={{ fontSize: 15, color: '#0f172a' }}>
            Danh sách Chuỗi Phả hệ Lô hàng ({chains.length} chuỗi · {nodes.length} mắt xích)
          </strong>
          <span className="muted" style={{ fontSize: 12.5 }}>
            Chọn một chuỗi để mở sơ đồ truy vết 5 chặng phía trên và thực hiện Mock Recall 1-Click.
          </span>
        </div>

        {loading ? (
          <VinaSkeletonTable rows={6} columns={6} />
        ) : chains.length === 0 ? (
          <VinaEmptyState title="Không tìm thấy chuỗi lô hàng khớp từ khóa" description="Thử xóa bộ lọc hoặc tìm theo mã lô RM / PRD / FG / DIST." />
        ) : (
          <div style={{ overflowX: 'auto', maxWidth: '100%' }}>
            <table className="tbl" style={{ width: '100%', minWidth: 840 }}>
              <thead>
                <tr>
                  <th>Mã chuỗi</th>
                  <th>Sản phẩm</th>
                  <th>Lô trọng tâm</th>
                  <th>Mắt xích 5 chặng</th>
                  <th>Tổng SL</th>
                  <th>NSX / HSD</th>
                  <th>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {chains.map((c) => {
                  const isActiveChain = treeData?.rootNode?.chainCode === c.chainCode
                  return (
                    <tr key={c.chainCode} style={isActiveChain ? { background: '#f0fdf4' } : undefined}>
                      <td className="mono" style={{ fontWeight: 700 }}>{c.chainCode}</td>
                      <td>
                        <div style={{ fontWeight: 600, color: '#0f172a' }}>{c.productName}</div>
                        <div className="mono muted" style={{ fontSize: 11.5 }}>{c.productCode}</div>
                      </td>
                      <td className="mono" style={{ fontWeight: 700, color: '#047857' }}>{c.focusLotCode}</td>
                      <td>
                        <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
                          {c.stages.map((s) => (
                            <button
                              key={s.lotCode}
                              type="button"
                              className="btn xs ghost"
                              style={{ fontSize: 11, padding: '2px 6px' }}
                              onClick={() => setSelectedLotCode(s.lotCode)}
                              title={`${s.stageLabel}: ${s.partnerName}`}
                            >
                              {s.lotCode}
                            </button>
                          ))}
                        </div>
                      </td>
                      <td className="tabular-nums" style={{ fontWeight: 600 }}>
                        {fmtNum(c.totalUnits)} {c.unit}
                      </td>
                      <td className="mono muted" style={{ fontSize: 12, whiteSpace: 'nowrap' }}>
                        {c.manufacturedDate} → {c.expiryDate}
                      </td>
                      <td>
                        <button
                          type="button"
                          className="btn xs"
                          onClick={() => setSelectedLotCode(c.focusLotCode)}
                        >
                          Xem cây phả hệ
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

      {/* HISTORICAL MOCK RECALL DRILLS TABLE */}
      <div className="card" style={{ marginBottom: 0 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 10, flexWrap: 'wrap', gap: 8 }}>
          <strong style={{ fontSize: 15, color: '#0f172a' }}>
            Lịch sử Diễn tập Thu hồi Bất biến ({drills.length} đợt)
          </strong>
          <span className="muted" style={{ fontSize: 12.5 }}>
            Bấm &quot;Xem Audit Diff&quot; để kiểm tra đối chiếu trước/sau phục vụ thẩm định ISO / GS1.
          </span>
        </div>
        <div style={{ overflowX: 'auto', maxWidth: '100%' }}>
          <table className="tbl" style={{ width: '100%', minWidth: 840 }}>
            <thead>
              <tr>
                <th>Mã diễn tập</th>
                <th>Lô mục tiêu &amp; Sản phẩm</th>
                <th>Hướng</th>
                <th>Ảnh hưởng</th>
                <th>Tỷ lệ thu hồi</th>
                <th>Thời gian</th>
                <th>Người chạy</th>
                <th>Audit Diff</th>
              </tr>
            </thead>
            <tbody>
              {drills.map((d) => (
                <tr key={d.id}>
                  <td className="mono" style={{ fontWeight: 700, whiteSpace: 'nowrap' }}>{d.drillCode}</td>
                  <td>
                    <div className="mono" style={{ fontWeight: 600 }}>{d.targetLotCode}</div>
                    <div className="muted" style={{ fontSize: 12 }}>{d.productName}</div>
                  </td>
                  <td className="mono">{d.direction}</td>
                  <td className="tabular-nums">
                    <strong>{fmtNum(d.affectedUnits)}</strong> đv · {d.affectedDealers} đại lý
                  </td>
                  <td className="tabular-nums" style={{ fontWeight: 700, color: '#047857' }}>
                    {d.recoveryRatePct}%
                  </td>
                  <td className="tabular-nums">{d.elapsedSeconds}s</td>
                  <td>
                    <div>{d.executedBy}</div>
                    <div className="muted" style={{ fontSize: 11 }}>{fmtDateTime(d.executedAtUtc)}</div>
                  </td>
                  <td>
                    <button
                      type="button"
                      className="btn ghost xs"
                      onClick={() => openDrillAudit(`Audit Diff · ${d.drillCode}`, `Lô ${d.targetLotCode}`, [d])}
                    >
                      Audit Diff
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* Audit Diff Drawer */}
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

import React, { useMemo, useState } from 'react'
import { api, fmtDateTime, fmtNum } from '../api'
import { Badge } from './Ui'
import { VinaEmptyState, VinaSkeletonTable } from '../vinacore-ui/index.js'

export const GENEALOGY_STAGES = [
  { key: 'RawMaterial', title: '1. Nguyên liệu', color: '#0369a1', bg: '#f0f9ff', bd: '#bae6fd' },
  { key: 'ProductionBatch', title: '2. Lô sản xuất', color: '#6d28d9', bg: '#f5f3ff', bd: '#ddd6fe' },
  { key: 'FinishedLot', title: '3. Thành phẩm FG', color: '#047857', bg: '#ecfdf5', bd: '#a7f3d0' },
  { key: 'Pallet', title: '4. Pallet SSCC-18', color: '#0f766e', bg: '#f0fdfa', bd: '#99f6e4' },
  { key: 'Dealer', title: '5. Đại lý phân phối', color: '#b45309', bg: '#fffbeb', bd: '#fde68a' },
  { key: 'RetailScan', title: '6. Người tiêu dùng', color: '#be123c', bg: '#fff1f2', bd: '#fecdd3' },
]

export const QUICK_GENEALOGY_SAMPLES = [
  { label: 'FG-2601-C (Sứ V514)', code: 'FG-2601-C' },
  { label: 'FG-2603-C (Sữa Hữu cơ)', code: 'FG-2603-C' },
  { label: '008935011100000016 (Pallet SSCC)', code: '008935011100000016' },
  { label: 'LOT-VG514-RC (Sen VG514)', code: 'LOT-VG514-RC' },
  { label: '89VGC2026016 (Tem NTD)', code: '89VGC2026016' },
]

function statusBadgeProps(status) {
  const s = String(status || '').toUpperCase()
  if (s === 'QUARANTINED' || s === 'RECALLED') return { text: s, css: 'danger' }
  if (s === 'MONITORED' || s === 'SIMULATED') return { text: s, css: 'warning' }
  return { text: s || 'ACTIVE', css: 'success' }
}

/**
 * GenealogyGraph — Sơ đồ Phả hệ đa chặng 6 cấp (Nguyên liệu -> Lô SX -> Thành phẩm -> Pallet -> Đại lý -> NTD)
 * hỗ trợ đổi hướng Truy xuôi / Truy ngược / Toàn chuỗi, tìm theo Lô/Serial, chỉnh độ sâu & drilldown từng mắt xích.
 */
export function GenealogyGraph({
  graphData,
  loading = false,
  lotInput,
  onLotInputChange,
  onSearchLot,
  direction = 'both',
  onDirectionChange,
  depth = 6,
  onDepthChange,
  onSelectFocusLot,
  onTriggerMockRecall,
}) {
  const [drillNode, setDrillNode] = useState(null)
  const [viewMode, setViewMode] = useState('stages') // 'stages' | 'hops'

  const nodes = graphData?.nodes || []
  const edges = graphData?.edges || []
  const depthLevels = graphData?.depthLevels || []
  const focusCode = graphData?.focusCode || graphData?.rootNode?.code || ''

  const activeNode = useMemo(() => {
    if (drillNode && nodes.some((n) => n.code === drillNode.code)) {
      return nodes.find((n) => n.code === drillNode.code)
    }
    return graphData?.rootNode || nodes[0] || null
  }, [drillNode, nodes, graphData])

  const groupedByStage = useMemo(() => {
    const map = new Map()
    GENEALOGY_STAGES.forEach((s) => map.set(s.key, []))
    for (const n of nodes) {
      if (!map.has(n.stage)) map.set(n.stage, [])
      map.get(n.stage).push(n)
    }
    return GENEALOGY_STAGES.map((st) => ({
      ...st,
      items: map.get(st.key) || [],
    }))
  }, [nodes])

  const relatedEdges = useMemo(() => {
    if (!activeNode) return { incoming: [], outgoing: [] }
    return {
      incoming: edges.filter((e) => e.childCode === activeNode.code),
      outgoing: edges.filter((e) => e.parentCode === activeNode.code),
    }
  }, [activeNode, edges])

  return (
    <div className="card" style={{ marginBottom: 0 }}>
      <div
        style={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'flex-start',
          gap: 12,
          flexWrap: 'wrap',
          marginBottom: 12,
        }}
      >
        <div style={{ minWidth: 0, flex: '1 1 280px' }}>
          <div style={{ fontSize: 11.5, fontWeight: 700, color: '#047857', textTransform: 'uppercase' }}>
            Đồ thị Phả hệ Đa chặng BFS (6 Cấp GS1)
          </div>
          <h3 style={{ margin: '2px 0 0', fontSize: 16, color: '#0f172a', overflowWrap: 'anywhere' }}>
            {focusCode ? (
              <>
                Tâm truy vết: <span className="mono">{focusCode}</span>{' '}
                {graphData?.rootNode?.productName ? `— ${graphData.rootNode.productName}` : ''}
              </>
            ) : (
              'Tìm theo Số lô / Pallet SSCC-18 / Serial để dựng cây phả hệ'
            )}
          </h3>
          {graphData?.summary && (
            <div className="muted" style={{ fontSize: 12.5, marginTop: 4 }}>
              <strong>{graphData.summary.totalNodes}</strong> mắt xích ·{' '}
              <strong>{graphData.summary.totalEdges}</strong> liên kết (
              {graphData.summary.upstreamCount} ngược nguồn · {graphData.summary.downstreamCount} xuôi dòng) ·{' '}
              <strong>{graphData.summary.warehouseCount}</strong> kho ·{' '}
              <strong>{graphData.summary.palletCount}</strong> pallet ·{' '}
              <strong>{graphData.summary.dealerCount}</strong> đại lý ·{' '}
              <strong>{graphData.summary.retailScanCount}</strong> điểm bán lẻ
              {graphData.summary.quarantinedCount > 0 && (
                <>
                  {' · '}
                  <span style={{ color: '#be123c', fontWeight: 700 }}>
                    {graphData.summary.quarantinedCount} đang cách ly
                  </span>
                </>
              )}
            </div>
          )}
        </div>

        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', alignItems: 'center' }}>
          <button
            type="button"
            className={`btn xs ${viewMode === 'stages' ? '' : 'ghost'}`}
            onClick={() => setViewMode('stages')}
          >
            6 Chặng Chuỗi cung ứng
          </button>
          <button
            type="button"
            className={`btn xs ${viewMode === 'hops' ? '' : 'ghost'}`}
            onClick={() => setViewMode('hops')}
          >
            Theo tầng BFS ({depthLevels.length})
          </button>
        </div>
      </div>

      {/* Search & Direction Switcher */}
      <div
        style={{
          display: 'flex',
          flexWrap: 'wrap',
          gap: 8,
          alignItems: 'center',
          padding: 10,
          background: '#f8fafc',
          border: '1px solid #e2e8f0',
          borderRadius: 10,
          marginBottom: 12,
        }}
      >
        {onLotInputChange && onSearchLot && (
          <div style={{ display: 'flex', gap: 6, flex: '1 1 260px', minWidth: 0 }}>
            <input
              type="text"
              className="mono"
              value={lotInput ?? ''}
              onChange={(e) => onLotInputChange(e.target.value)}
              onKeyDown={(e) => e.key === 'Enter' && onSearchLot(lotInput)}
              placeholder="Nhập mã lô, Pallet SSCC, Thùng hoặc Serial..."
              aria-label="Tìm mã lô hoặc serial trong phả hệ"
              style={{ flex: 1, minWidth: 0 }}
            />
            <button
              type="button"
              className="btn sm"
              onClick={() => onSearchLot(lotInput)}
              disabled={loading || !(lotInput || '').trim()}
            >
              Truy vết
            </button>
          </div>
        )}

        <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
          {[
            { key: 'both', label: 'Toàn chuỗi 2 chiều' },
            { key: 'forward', label: 'Truy xuôi (Forward →)' },
            { key: 'backward', label: 'Truy ngược (← Backward)' },
          ].map((opt) => (
            <button
              key={opt.key}
              type="button"
              className={`btn xs ${direction === opt.key ? '' : 'ghost'}`}
              onClick={() => onDirectionChange && onDirectionChange(opt.key)}
            >
              {opt.label}
            </button>
          ))}
        </div>

        {onDepthChange && (
          <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, margin: 0, fontSize: 12.5 }}>
            <span className="muted">Độ sâu BFS:</span>
            <select
              aria-label="Độ sâu BFS"
              value={depth}
              onChange={(e) => onDepthChange(Number(e.target.value))}
              style={{ width: 'auto', padding: '4px 8px', fontSize: 13 }}
            >
              {[2, 4, 6, 8, 10].map((d) => (
                <option key={d} value={d}>{d} chặng</option>
              ))}
            </select>
          </label>
        )}
      </div>

      {onSelectFocusLot && (
        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, alignItems: 'center', marginBottom: 12 }}>
          <span className="muted" style={{ fontSize: 12 }}>Mẫu nhanh:</span>
          {QUICK_GENEALOGY_SAMPLES.map((s) => (
            <button
              key={s.code}
              type="button"
              className="btn xs ghost"
              onClick={() => onSelectFocusLot(s.code)}
            >
              {s.label}
            </button>
          ))}
        </div>
      )}

      {/* Multi-hop graph lanes */}
      {loading ? (
        <VinaSkeletonTable rows={3} columns={6} />
      ) : !graphData?.rootNode ? (
        <VinaEmptyState
          title="Chưa có dữ liệu đồ thị phả hệ"
          description="Nhập mã lô (RM / PRD / FG / PLT / DIST / SER) hoặc chọn chuỗi bên dưới để dựng cây đa chặng."
        />
      ) : viewMode === 'stages' ? (
        <div className="table-scroll" style={{ paddingBottom: 6 }}>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(6, minmax(195px, 1fr))', gap: 10, minWidth: 1210 }}>
            {groupedByStage.map((col, colIdx) => (
              <div
                key={col.key}
                style={{
                  background: '#f8fafc',
                  border: '1px solid #e2e8f0',
                  borderRadius: 10,
                  padding: 9,
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 8,
                }}
              >
                <div
                  style={{
                    fontSize: 12,
                    fontWeight: 700,
                    color: col.color,
                    background: col.bg,
                    border: `1px solid ${col.bd}`,
                    padding: '5px 8px',
                    borderRadius: 8,
                    display: 'flex',
                    justifyContent: 'space-between',
                    alignItems: 'center',
                  }}
                >
                  <span>{col.title}</span>
                  {colIdx < 5 && <span aria-hidden="true">→</span>}
                </div>

                {col.items.length === 0 ? (
                  <div
                    className="muted"
                    style={{ fontSize: 11.5, padding: '14px 6px', textAlign: 'center', border: '1px dashed #cbd5e1', borderRadius: 8 }}
                  >
                    Ngoài hướng lọc ({direction})
                  </div>
                ) : (
                  col.items.map((node) => {
                    const isFocus = node.code === focusCode
                    const isSelected = activeNode?.code === node.code
                    const isQuarantined = node.status === 'QUARANTINED' || node.status === 'RECALLED'
                    const stBadge = statusBadgeProps(node.status)
                    return (
                      <button
                        key={node.code}
                        type="button"
                        onClick={() => setDrillNode(node)}
                        style={{
                          textAlign: 'left',
                          background: isQuarantined ? '#fef2f2' : isFocus ? '#ecfdf5' : '#ffffff',
                          border: isSelected
                            ? '2px solid #00703c'
                            : isQuarantined
                              ? '1.5px solid #dc2626'
                              : `1px solid ${col.bd}`,
                          borderRadius: 8,
                          padding: 9,
                          cursor: 'pointer',
                          display: 'flex',
                          flexDirection: 'column',
                          gap: 4,
                          boxShadow: isSelected ? '0 0 0 3px rgba(0,112,60,0.14)' : 'none',
                        }}
                      >
                        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 4, flexWrap: 'wrap' }}>
                          <span className="mono" style={{ fontWeight: 700, fontSize: 12, color: '#0f172a', overflowWrap: 'anywhere' }}>
                            {node.code}
                          </span>
                          <span
                            style={{
                              fontSize: 10,
                              fontWeight: 700,
                              padding: '1px 6px',
                              borderRadius: 999,
                              background: node.depth === 0 ? '#00703c' : '#e2e8f0',
                              color: node.depth === 0 ? '#fff' : '#334155',
                            }}
                          >
                            {node.depth === 0 ? 'Gốc (0)' : `Hop ${node.depth > 0 ? `+${node.depth}` : node.depth}`}
                          </span>
                        </div>
                        <div style={{ fontSize: 12.5, fontWeight: 600, color: '#1e293b' }}>{node.partnerName}</div>
                        <div className="muted" style={{ fontSize: 11.5 }}>{node.locationName}</div>
                        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 4, flexWrap: 'wrap', marginTop: 2 }}>
                          <span className="tabular-nums" style={{ fontSize: 12, fontWeight: 700, color: col.color }}>
                            {fmtNum(node.qty)} {node.unit}
                          </span>
                          <Badge text={stBadge.text} css={stBadge.css} />
                        </div>
                      </button>
                    )
                  })
                )}
              </div>
            ))}
          </div>
        </div>
      ) : (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
          {depthLevels.map((lvl) => (
            <div key={lvl.depth} style={{ background: '#f8fafc', border: '1px solid #e2e8f0', borderRadius: 10, padding: 10 }}>
              <div style={{ fontSize: 12, fontWeight: 700, color: lvl.depth === 0 ? '#00703c' : '#334155', marginBottom: 8 }}>
                {lvl.label} · {lvl.nodes.length} mắt xích
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(220px, 1fr))', gap: 8 }}>
                {lvl.nodes.map((node) => {
                  const stBadge = statusBadgeProps(node.status)
                  return (
                    <button
                      key={node.code}
                      type="button"
                      onClick={() => setDrillNode(node)}
                      style={{
                        textAlign: 'left',
                        background: activeNode?.code === node.code ? '#ecfdf5' : '#fff',
                        border: activeNode?.code === node.code ? '2px solid #00703c' : '1px solid #cbd5e1',
                        borderRadius: 8,
                        padding: 10,
                        cursor: 'pointer',
                      }}
                    >
                      <div className="mono" style={{ fontWeight: 700, fontSize: 12.5 }}>{node.code}</div>
                      <div className="muted" style={{ fontSize: 11.5 }}>{node.stageLabel}</div>
                      <div style={{ fontSize: 12.5, fontWeight: 600, marginTop: 2 }}>{node.partnerName}</div>
                      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginTop: 4 }}>
                        <span className="tabular-nums" style={{ fontSize: 12, fontWeight: 700 }}>{fmtNum(node.qty)} {node.unit}</span>
                        <Badge text={stBadge.text} css={stBadge.css} />
                      </div>
                    </button>
                  )
                })}
              </div>
            </div>
          ))}
        </div>
      )}

      {/* Node Drilldown Details Panel */}
      {activeNode && (
        <div
          style={{
            marginTop: 12,
            background: '#f8fafc',
            border: '1px solid #cbd5e1',
            borderRadius: 10,
            padding: 12,
          }}
        >
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, flexWrap: 'wrap', marginBottom: 8 }}>
            <div>
              <span style={{ fontSize: 11, fontWeight: 700, color: '#0369a1', textTransform: 'uppercase' }}>
                Chi tiết mắt xích đang chọn (Node Drilldown)
              </span>
              <div style={{ fontWeight: 700, fontSize: 14.5, color: '#0f172a' }}>
                <span className="mono">{activeNode.code}</span> · {activeNode.stageLabel}
              </div>
            </div>
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
              {onSelectFocusLot && activeNode.code !== focusCode && (
                <button
                  type="button"
                  className="btn xs ghost"
                  onClick={() => onSelectFocusLot(activeNode.code)}
                >
                  Đặt làm tâm truy vết
                </button>
              )}
              {onTriggerMockRecall && (
                <button
                  type="button"
                  className="btn xs danger"
                  onClick={() => onTriggerMockRecall(activeNode.code)}
                >
                  Mô phỏng Thu hồi từ nút này
                </button>
              )}
            </div>
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))', gap: 8, fontSize: 12.5 }}>
            <div><span className="muted">Sản phẩm:</span> <b>{activeNode.productName || activeNode.productCode}</b></div>
            <div><span className="muted">Đối tác / Đơn vị:</span> <b>{activeNode.partnerName}</b></div>
            <div><span className="muted">Kho / Địa điểm:</span> <b>{activeNode.locationName}</b> {activeNode.warehouseCode ? <span className="mono">({activeNode.warehouseCode})</span> : ''}</div>
            <div><span className="muted">Số lượng:</span> <b className="tabular-nums">{fmtNum(activeNode.qty)} {activeNode.unit}</b></div>
            <div><span className="muted">Dải Serial / Tham chiếu:</span> <span className="mono">{activeNode.serialRange || '—'}</span></div>
            <div><span className="muted">Thời điểm ghi:</span> <span>{fmtDateTime(activeNode.createdAtUtc)}</span></div>
          </div>

          {(relatedEdges.incoming.length > 0 || relatedEdges.outgoing.length > 0) && (
            <div style={{ marginTop: 8, paddingTop: 8, borderTop: '1px dashed #cbd5e1', display: 'flex', flexWrap: 'wrap', gap: 12, fontSize: 12 }}>
              {relatedEdges.incoming.length > 0 && (
                <div>
                  <span className="muted">← Nguồn vào ({relatedEdges.incoming.length}):</span>{' '}
                  {relatedEdges.incoming.map((e) => (
                    <span key={`${e.parentCode}-${e.childCode}`} className="badge secondary mono" style={{ marginRight: 4 }}>
                      {e.parentCode} ({e.relationType})
                    </span>
                  ))}
                </div>
              )}
              {relatedEdges.outgoing.length > 0 && (
                <div>
                  <span className="muted">→ Phân nhánh ({relatedEdges.outgoing.length}):</span>{' '}
                  {relatedEdges.outgoing.map((e) => (
                    <span key={`${e.parentCode}-${e.childCode}`} className="badge primary mono" style={{ marginRight: 4 }}>
                      {e.childCode} ({e.relationType})
                    </span>
                  ))}
                </div>
              )}
            </div>
          )}
        </div>
      )}
    </div>
  )
}

/**
 * RecallSimulator — Thanh kích hoạt mô phỏng Mock Recall 1-Click.
 */
export function RecallSimulator({
  lotCode,
  reason,
  onReasonChange,
  busy = false,
  onSimulate,
}) {
  return (
    <div
      style={{
        background: '#fff1f2',
        border: '1px solid #fecdd3',
        borderRadius: 10,
        padding: 12,
        display: 'flex',
        flexWrap: 'wrap',
        gap: 8,
        alignItems: 'center',
        justifyContent: 'space-between',
      }}
    >
      <div style={{ flex: '1 1 280px', minWidth: 0 }}>
        <div style={{ fontSize: 11.5, fontWeight: 700, color: '#be123c', textTransform: 'uppercase' }}>
          Mô phỏng Thu hồi 1-Click (Mock Recall Simulator)
        </div>
        <div className="muted" style={{ fontSize: 12 }}>
          Tính toán tức thì kho chịu tác động, đại lý phân phối, pallet SSCC và lượt quét bán lẻ trước khi khóa cách ly lô{' '}
          <span className="mono"><b>{lotCode || '—'}</b></span>.
        </div>
      </div>

      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8, alignItems: 'center', flex: '2 1 360px', justifyContent: 'flex-end' }}>
        <input
          type="text"
          value={reason}
          onChange={(e) => onReasonChange(e.target.value)}
          placeholder="Nhập lý do mô phỏng / phát lệnh thu hồi..."
          aria-label="Lý do mô phỏng thu hồi"
          style={{ flex: '1 1 220px', minWidth: 0 }}
        />
        <button
          type="button"
          className="btn danger sm"
          disabled={busy || !(lotCode || '').trim()}
          onClick={onSimulate}
        >
          {busy ? 'Đang tính phạm vi...' : 'Chạy Mô phỏng Mock Recall'}
        </button>
      </div>
    </div>
  )
}

/**
 * BlastRadiusSummary — Tóm tắt phạm vi ảnh hưởng (Kho, Đại lý, Pallet, Tem bán lẻ) kèm nút Khóa Cách Ly & Audit Diff.
 */
export function BlastRadiusSummary({
  campaign,
  blastRadius,
  onOpenQuarantine,
  onOpenAuditDiff,
}) {
  if (!campaign && !blastRadius) return null

  const br = blastRadius || (campaign?.impactSummary && typeof campaign.impactSummary === 'object' ? campaign.impactSummary : {}) || {}
  const warehouses = br.impactedWarehouses || []
  const dealers = br.impactedDealers || []
  const pallets = br.impactedPallets || []
  const retailScans = br.retailScans || []
  const sev = br.severityTier || (campaign?.retailScansCount > 0 ? 'CRITICAL' : 'HIGH')
  const isQuarantined = String(campaign?.status || '').toLowerCase() === 'quarantined'

  return (
    <div
      className="card"
      style={{
        marginBottom: 0,
        borderLeft: `5px solid ${isQuarantined ? '#dc2626' : '#d97706'}`,
        background: isQuarantined ? '#fff1f2' : '#fffbeb',
      }}
    >
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 10, flexWrap: 'wrap', marginBottom: 12 }}>
        <div>
          <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
            <Badge text={isQuarantined ? 'ĐÃ KHÓA CÁCH LY (QUARANTINED)' : 'MÔ PHỎNG (SIMULATED)'} css={isQuarantined ? 'danger' : 'warning'} />
            <Badge text={`Mức rủi ro: ${sev}`} css={sev === 'CRITICAL' ? 'danger' : 'warning'} />
            {campaign?.code && <span className="mono" style={{ fontWeight: 700 }}>{campaign.code}</span>}
          </div>
          <h3 style={{ margin: '6px 0 2px', fontSize: 15.5, color: '#0f172a' }}>
            Phạm vi ảnh hưởng (Blast Radius) · Lô <span className="mono">{campaign?.rootLotCode || br.rootLotCode}</span>
          </h3>
          {campaign?.reason && <div className="muted" style={{ fontSize: 12.5 }}>{campaign.reason}</div>}
        </div>

        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          {onOpenAuditDiff && campaign && (
            <button type="button" className="btn ghost sm" onClick={() => onOpenAuditDiff(campaign)}>
              Xem Audit Diff
            </button>
          )}
          {onOpenQuarantine && campaign && (
            <button
              type="button"
              className={`btn sm ${isQuarantined ? 'ghost' : 'danger'}`}
              onClick={() => onOpenQuarantine(campaign)}
            >
              {isQuarantined ? 'Xem / In Thông báo Thu hồi' : 'Khóa Cách Ly 1-Click (Quarantine)'}
            </button>
          )}
        </div>
      </div>

      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))', gap: 8, marginBottom: 12 }}>
        <div style={{ background: '#fff', borderRadius: 8, padding: 10, border: '1px solid #e2e8f0' }}>
          <div className="muted" style={{ fontSize: 11.5 }}>Tổng đơn vị ảnh hưởng</div>
          <div className="tabular-nums" style={{ fontSize: 18, fontWeight: 800, color: '#be123c' }}>
            {fmtNum(campaign?.affectedUnits ?? br.affectedUnits ?? 0)}
          </div>
          {isQuarantined && (
            <div style={{ fontSize: 11, color: '#047857', fontWeight: 700 }}>
              Đã cách ly: {fmtNum(campaign?.quarantinedUnits ?? 0)}
            </div>
          )}
        </div>
        <div style={{ background: '#fff', borderRadius: 8, padding: 10, border: '1px solid #e2e8f0' }}>
          <div className="muted" style={{ fontSize: 11.5 }}>Kho chịu tác động</div>
          <div className="tabular-nums" style={{ fontSize: 18, fontWeight: 800, color: '#0f172a' }}>
            {fmtNum(campaign?.impactedWarehousesCount ?? warehouses.length)}
          </div>
          <div className="muted" style={{ fontSize: 11 }}>{pallets.length} Pallet SSCC</div>
        </div>
        <div style={{ background: '#fff', borderRadius: 8, padding: 10, border: '1px solid #e2e8f0' }}>
          <div className="muted" style={{ fontSize: 11.5 }}>Đại lý phân phối</div>
          <div className="tabular-nums" style={{ fontSize: 18, fontWeight: 800, color: '#b45309' }}>
            {fmtNum(campaign?.impactedDealersCount ?? dealers.length)}
          </div>
          <div className="muted" style={{ fontSize: 11 }}>Đã xuất: {fmtNum(campaign?.shippedUnitsCount ?? br.shippedUnits ?? 0)}</div>
        </div>
        <div style={{ background: '#fff', borderRadius: 8, padding: 10, border: '1px solid #e2e8f0' }}>
          <div className="muted" style={{ fontSize: 11.5 }}>Tem bán lẻ / Quét NTD</div>
          <div className="tabular-nums" style={{ fontSize: 18, fontWeight: 800, color: '#0369a1' }}>
            {fmtNum(campaign?.retailScansCount ?? br.retailScansCount ?? 0)}
          </div>
          <div className="muted" style={{ fontSize: 11 }}>{br.elapsedMs ? `${br.elapsedMs} ms truy vết` : 'Truy vết BFS'}</div>
        </div>
      </div>

      <div className="grid-2" style={{ gap: 12 }}>
        <div style={{ background: '#fff', borderRadius: 8, padding: 10, border: '1px solid #e2e8f0', minWidth: 0 }}>
          <div style={{ fontWeight: 700, fontSize: 13, marginBottom: 6 }}>Kho &amp; Pallet cần niêm phong ({warehouses.length})</div>
          <div className="table-scroll">
            <table>
              <thead><tr><th>Mã kho</th><th>Vị trí</th><th className="right">SL</th><th className="right">Pallet</th></tr></thead>
              <tbody>
                {warehouses.map((w, i) => (
                  <tr key={i}>
                    <td className="mono"><b>{w.warehouseCode}</b></td>
                    <td>{w.locationName}</td>
                    <td className="right tnum">{fmtNum(w.units)}</td>
                    <td className="right tnum">{w.pallets}</td>
                  </tr>
                ))}
                {warehouses.length === 0 && <tr><td colSpan={4} className="muted center">Không có tồn kho cần niêm phong.</td></tr>}
              </tbody>
            </table>
          </div>
        </div>

        <div style={{ background: '#fff', borderRadius: 8, padding: 10, border: '1px solid #e2e8f0', minWidth: 0 }}>
          <div style={{ fontWeight: 700, fontSize: 13, marginBottom: 6 }}>Đại lý &amp; Điểm bán cần thu hồi ({dealers.length})</div>
          <div className="table-scroll">
            <table>
              <thead><tr><th>Đại lý</th><th>Khu vực</th><th className="right">Đã giao</th><th className="right">Bán lẻ</th></tr></thead>
              <tbody>
                {dealers.map((d, i) => (
                  <tr key={i}>
                    <td><b>{d.dealerName}</b><div className="mono muted" style={{ fontSize: 11 }}>{d.dealerCode}</div></td>
                    <td>{d.locationName}</td>
                    <td className="right tnum">{fmtNum(d.shippedUnits)}</td>
                    <td className="right tnum">{fmtNum(d.retailScans)}</td>
                  </tr>
                ))}
                {dealers.length === 0 && <tr><td colSpan={4} className="muted center">Chưa xuất tới đại lý phân phối.</td></tr>}
              </tbody>
            </table>
          </div>
        </div>
      </div>

      {retailScans.length > 0 && (
        <div style={{ background: '#fff', borderRadius: 8, padding: 10, border: '1px solid #e2e8f0', marginTop: 10 }}>
          <div style={{ fontWeight: 700, fontSize: 13, marginBottom: 6 }}>Điểm quét Tem bán lẻ / Người tiêu dùng ({retailScans.length})</div>
          <div className="table-scroll">
            <table>
              <thead><tr><th>Mã tem/nhánh</th><th>Nguồn đại lý</th><th>Dải serial</th><th className="right">SL</th><th>Trạng thái</th></tr></thead>
              <tbody>
                {retailScans.map((r, i) => {
                  const st = statusBadgeProps(r.status)
                  return (
                    <tr key={i}>
                      <td className="mono"><b>{r.scanCode}</b></td>
                      <td>{r.dealerName} {r.maskedPhone ? `(${r.maskedPhone})` : ''}</td>
                      <td className="mono">{r.serialRange}</td>
                      <td className="right tnum">{fmtNum(r.units)}</td>
                      <td><Badge text={st.text} css={st.css} /></td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  )
}

/**
 * QuarantineActionModal — Xác nhận khóa cách ly 1-Click + Xem / In / Tải PDF Thông báo Thu hồi Đại lý.
 */
export function QuarantineActionModal({
  open,
  campaign,
  initialNotice = null,
  onClose,
  onQuarantined,
}) {
  const [note, setNote] = useState('Khóa cách ly khẩn cấp theo quy trình kiểm soát chất lượng QA/QC')
  const [busy, setBusy] = useState(false)
  const [pdfBusy, setPdfBusy] = useState(false)
  const [err, setErr] = useState('')
  const [notice, setNotice] = useState(initialNotice)

  React.useEffect(() => {
    setNotice(initialNotice)
    setErr('')
  }, [initialNotice, campaign?.id, open])

  if (!open || !campaign) return null

  const isQuarantined = String(campaign.status || '').toLowerCase() === 'quarantined' || Boolean(notice?.status === 'Quarantined')
  const displayNotice = notice || {
    noticeNo: `TBTH-${campaign.code}`,
    campaignCode: campaign.code,
    rootLotCode: campaign.rootLotCode,
    productName: campaign.productName || campaign.rootLotCode,
    status: campaign.status,
    severityTier: campaign.retailScansCount > 0 ? 'CRITICAL' : 'HIGH',
    reason: campaign.reason,
    quarantineNote: campaign.quarantineNote,
    quarantinedUnits: campaign.quarantinedUnits || campaign.affectedUnits,
    impactedWarehousesCount: campaign.impactedWarehousesCount,
    impactedDealersCount: campaign.impactedDealersCount,
    shippedUnitsCount: campaign.shippedUnitsCount,
    retailScansCount: campaign.retailScansCount,
    issuedBy: campaign.quarantinedBy || campaign.createdBy,
    issuedAtUtc: campaign.quarantinedAtUtc || campaign.createdAtUtc,
    impactedWarehouses: campaign.impactSummary?.impactedWarehouses || [],
    impactedDealers: campaign.impactSummary?.impactedDealers || [],
    impactedPallets: campaign.impactSummary?.impactedPallets || [],
    affectedLotCodes: campaign.impactSummary?.affectedLotCodes || [campaign.rootLotCode],
    actionInstructions: [
      `1. Ngừng ngay việc xuất kho, giao nhận và bán lẻ đối với lô ${campaign.rootLotCode}.`,
      '2. Chuyển toàn bộ hàng tồn tại kho và đại lý vào khu vực BIỆT TRỮ (QUARANTINE).',
      '3. Xác nhận số lượng kiểm đếm thực tế trên hệ thống trong vòng 24 giờ.',
    ],
  }

  const handleConfirmLock = async () => {
    setBusy(true)
    setErr('')
    try {
      const res = await api.quarantineRecallCampaign(campaign.id, { note: note.trim() })
      const payload = res.data
      setNotice(payload.recallNotice)
      if (onQuarantined) onQuarantined(payload)
    } catch (e) {
      setErr(e?.message || 'Khóa cách ly thất bại.')
    } finally {
      setBusy(false)
    }
  }

  const handleDownloadPdf = async () => {
    setPdfBusy(true)
    setErr('')
    try {
      const rows = (displayNotice.impactedDealers || []).map((d) => [
        d.dealerCode || '—',
        d.dealerName || '—',
        d.locationName || '—',
        String(d.shippedUnits ?? 0),
        String(d.retailScans ?? 0),
        (d.lotCodes || []).join(', '),
      ])
      if (rows.length === 0) {
        rows.push([
          displayNotice.rootLotCode,
          displayNotice.productName,
          'Kho nội bộ',
          String(displayNotice.quarantinedUnits ?? 0),
          String(displayNotice.retailScansCount ?? 0),
          (displayNotice.affectedLotCodes || []).join(', '),
        ])
      }
      await api.exportTablePdf({
        title: `THONG BAO THU HOI LO HANG - ${displayNotice.noticeNo}`,
        subtitle: `Lo goc: ${displayNotice.rootLotCode} | San pham: ${displayNotice.productName} | Ly do: ${displayNotice.reason}`,
        fileName: `${displayNotice.noticeNo}.pdf`,
        headers: ['Mã ĐL / Kho', 'Tên Đại lý / Điểm phân phối', 'Khu vực', 'SL đã giao', 'Tem bán lẻ', 'Mã lô liên đới'],
        rows,
      })
    } catch (e) {
      setErr(e?.message || 'Không xuất được PDF thông báo thu hồi.')
    } finally {
      setPdfBusy(false)
    }
  }

  return (
    <div className="modal-bg top" onClick={onClose}>
      <div className="modal wide" onClick={(e) => e.stopPropagation()} role="dialog" aria-modal="true" aria-label="Khóa cách ly và Thông báo Thu hồi">
        <div className="card-header" style={{ marginBottom: 12 }}>
          <div>
            <div style={{ fontSize: 11.5, fontWeight: 700, color: '#be123c', textTransform: 'uppercase' }}>
              {isQuarantined ? 'Thông báo Thu hồi Chính thức (Distributor Recall Notice)' : 'Xác nhận Khóa Cách Ly 1-Click (Quarantine Lock)'}
            </div>
            <h2 className="card-title">
              {displayNotice.noticeNo} · Lô <span className="mono">{displayNotice.rootLotCode}</span>
            </h2>
          </div>
          <button type="button" className="btn xs gray no-print" onClick={onClose} aria-label="Đóng">×</button>
        </div>

        {err && <div className="flash err">{err}</div>}

        {!isQuarantined ? (
          <>
            <div className="recall-alert">
              <div className="recall-alert-title">Cảnh báo thao tác nguyên tử (Atomic Quarantine Lock)</div>
              <div>
                Hệ thống sẽ khóa xuất kho toàn bộ <b>{fmtNum(campaign.affectedUnits)}</b> đơn vị thuộc{' '}
                <b>{campaign.impactedWarehousesCount}</b> kho, <b>{campaign.impactedDealersCount}</b> đại lý, chuyển toàn bộ Pallet SSCC &amp; Tem Serial liên đới sang trạng thái{' '}
                <span className="mono"><b>QUARANTINED / RECALLED</b></span> và lưu Audit Trail bất biến.
              </div>
            </div>

            <div className="field" style={{ marginBottom: 12 }}>
              <label>Ghi chú biên bản niêm phong cách ly</label>
              <textarea rows={2} value={note} onChange={(e) => setNote(e.target.value)} />
            </div>

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8, flexWrap: 'wrap' }}>
              <button type="button" className="btn gray" onClick={onClose} disabled={busy}>Hủy</button>
              <button type="button" className="btn danger" onClick={handleConfirmLock} disabled={busy}>
                {busy ? 'Đang khóa cách ly...' : 'Xác nhận Khóa Cách Ly & Phát Thông báo'}
              </button>
            </div>
          </>
        ) : (
          <>
            {/* Printable Distributor Recall Notice */}
            <div
              style={{
                border: '1.5px solid #cbd5e1',
                borderRadius: 10,
                padding: 16,
                background: '#fff',
              }}
            >
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 10, borderBottom: '2px solid #0f172a', paddingBottom: 10, marginBottom: 12 }}>
                <div>
                  <div style={{ fontWeight: 800, fontSize: 15, color: '#be123c' }}>THÔNG BÁO THU HỒI &amp; BIỆT TRỮ LÔ HÀNG</div>
                  <div className="muted" style={{ fontSize: 12 }}>Số thông báo: <b className="mono">{displayNotice.noticeNo}</b> · Chiến dịch: <b className="mono">{displayNotice.campaignCode}</b></div>
                </div>
                <div style={{ textAlign: 'right', fontSize: 12 }}>
                  <div><Badge text={`Mức: ${displayNotice.severityTier}`} css="danger" /> <Badge text="QUARANTINED" css="danger" /></div>
                  <div className="muted" style={{ marginTop: 4 }}>Ban hành: {fmtDateTime(displayNotice.issuedAtUtc)} · {displayNotice.issuedBy}</div>
                </div>
              </div>

              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(180px, 1fr))', gap: 8, marginBottom: 12, fontSize: 12.5 }}>
                <div><span className="muted">Lô gốc:</span> <b className="mono">{displayNotice.rootLotCode}</b></div>
                <div><span className="muted">Sản phẩm:</span> <b>{displayNotice.productName}</b></div>
                <div><span className="muted">SL đã cách ly:</span> <b className="tabular-nums" style={{ color: '#be123c' }}>{fmtNum(displayNotice.quarantinedUnits)}</b></div>
                <div><span className="muted">Phạm vi:</span> <b>{displayNotice.impactedWarehousesCount} kho · {displayNotice.impactedDealersCount} đại lý</b></div>
              </div>

              <div style={{ fontSize: 12.5, marginBottom: 10 }}>
                <div><b>Lý do thu hồi:</b> {displayNotice.reason}</div>
                {displayNotice.quarantineNote && <div className="muted"><b>Ghi chú niêm phong:</b> {displayNotice.quarantineNote}</div>}
              </div>

              {(displayNotice.impactedDealers || []).length > 0 && (
                <div className="table-scroll" style={{ marginBottom: 10 }}>
                  <table>
                    <thead><tr><th>Mã ĐL</th><th>Đại lý nhận thông báo</th><th>Khu vực</th><th className="right">SL giao</th><th className="right">Bán lẻ</th></tr></thead>
                    <tbody>
                      {displayNotice.impactedDealers.map((d, idx) => (
                        <tr key={idx}>
                          <td className="mono">{d.dealerCode}</td>
                          <td><b>{d.dealerName}</b></td>
                          <td>{d.locationName}</td>
                          <td className="right tnum">{fmtNum(d.shippedUnits)}</td>
                          <td className="right tnum">{fmtNum(d.retailScans)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}

              <div style={{ background: '#f8fafc', borderRadius: 8, padding: 10, fontSize: 12.5 }}>
                <div style={{ fontWeight: 700, marginBottom: 4 }}>Hướng dẫn thực hiện bắt buộc đối với Kho &amp; Đại lý:</div>
                {(displayNotice.actionInstructions || []).map((line, i) => (
                  <div key={i} style={{ marginBottom: 2 }}>{line}</div>
                ))}
              </div>
            </div>

            <div className="no-print" style={{ marginTop: 14, display: 'flex', justifyContent: 'flex-end', gap: 8, flexWrap: 'wrap' }}>
              <button type="button" className="btn ghost sm" onClick={() => window.print()}>
                In Thông báo (Print)
              </button>
              <button type="button" className="btn sm" onClick={handleDownloadPdf} disabled={pdfBusy}>
                {pdfBusy ? 'Đang tạo PDF...' : 'Tải PDF Thông báo (.pdf)'}
              </button>
              <button type="button" className="btn gray sm" onClick={onClose}>
                Đóng
              </button>
            </div>
          </>
        )}
      </div>
    </div>
  )
}

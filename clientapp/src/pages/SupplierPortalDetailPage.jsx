import React, { useCallback, useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, fmtDateTime, fmtNum } from '../api'
import { Badge, ExportButtons, Field, Flash } from '../components/Ui'
import { WorkflowStepper } from '../components/EnterprisePrimitives'

const STATUS_BADGE = {
  APPROVED: 'success',
  VERIFIED: 'success',
  RECEIVED: 'success',
  CLOSED: 'success',
  CONTAINED: 'info',
  ACKNOWLEDGED: 'info',
  ARRIVED: 'info',
  IN_TRANSIT: 'warning',
  SUBMITTED: 'warning',
  PENDING: 'warning',
  OPEN: 'warning',
  REJECTED: 'danger',
  SUSPENDED: 'danger',
  DRAFT: 'secondary'
}

export default function SupplierPortalDetailPage({ kind = 'lot' }) {
  const { id } = useParams()
  const navigate = useNavigate()
  const numId = Number(id)

  const [item, setItem] = useState(null)
  const [supplier, setSupplier] = useState(null)
  const [relatedAsns, setRelatedAsns] = useState([])
  const [relatedLot, setRelatedLot] = useState(null)
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [flash, setFlash] = useState(null)

  // Action inputs
  const [actor, setActor] = useState('kcs01')
  const [remark, setRemark] = useState('')
  const [receivedQty, setReceivedQty] = useState(0)
  const [capaForm, setCapaForm] = useState({
    quarantinedQty: 0,
    status: 'CONTAINED',
    evidenceDoc: '',
    respondedBy: 'qa-supplier',
    correctiveAction: ''
  })

  const backTab = kind === 'lot' ? 'lots' : kind === 'asn' ? 'asns' : 'recalls'

  const load = useCallback(async () => {
    setLoading(true)
    try {
      const [supRes, lotRes, asnRes, recRes] = await Promise.all([
        api.suppliers({ pageSize: 200 }).catch(() => ({ data: { items: [] } })),
        api.supplierLots({ pageSize: 200 }).catch(() => ({ data: { items: [] } })),
        api.supplierAsns({ pageSize: 200 }).catch(() => ({ data: { items: [] } })),
        api.supplierRecalls({ pageSize: 200 }).catch(() => ({ data: { items: [] } }))
      ])
      const sups = supRes.data?.items || []
      const lots = lotRes.data?.items || []
      const asns = asnRes.data?.items || []
      const recs = recRes.data?.items || []

      let found = null
      if (kind === 'lot') {
        found = lots.find(x => x.id === numId || String(x.submissionNo) === String(id))
        if (found) {
          setRelatedAsns(asns.filter(a => a.submissionNo === found.submissionNo))
        }
      } else if (kind === 'asn') {
        found = asns.find(x => x.id === numId || String(x.asnNo) === String(id))
        if (found) {
          setReceivedQty(found.receivedQty || found.shippedQty || 0)
          setRelatedLot(lots.find(l => l.submissionNo === found.submissionNo) || null)
        }
      } else {
        found = recs.find(x => x.id === numId || String(x.responseNo) === String(id))
        if (found) {
          setCapaForm({
            quarantinedQty: found.quarantinedQty ?? 0,
            status: found.status === 'OPEN' ? 'CONTAINED' : (found.status || 'CONTAINED'),
            evidenceDoc: found.evidenceDoc || '',
            respondedBy: found.respondedBy || 'qa-supplier',
            correctiveAction: found.correctiveAction || ''
          })
          setRelatedLot(lots.find(l => l.lotNo === found.lotNo && l.supCode === found.supCode) || null)
        }
      }

      setItem(found || null)
      if (found) {
        setSupplier(sups.find(s => s.supCode === found.supCode) || null)
      }
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }, [kind, id, numId])

  useEffect(() => { load() }, [load])

  const handleVerifyLot = async (approve) => {
    if (!item) return
    setBusy(true)
    try {
      const r = await api.verifySupplierLot(item.id, {
        approve,
        actor: actor || 'kcs01',
        remark: remark || (approve ? 'Đạt chuẩn kiểm định CoA/CoO' : 'Không đạt kiểm tra CoA/CoO')
      })
      setFlash({ ok: true, text: r.data.message || 'Đã cập nhật kết quả kiểm định CoA/CoO.' })
      await load()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const handleAsnStatus = async (status) => {
    if (!item) return
    setBusy(true)
    try {
      const r = await api.updateSupplierAsnStatus(item.id, {
        status,
        receivedQty: status === 'RECEIVED' ? Number(receivedQty || item.shippedQty) : undefined,
        actor: actor || (status === 'RECEIVED' ? 'wh-admin' : 'gate')
      })
      setFlash({ ok: true, text: r.data.message || `Đã chuyển trạng thái ASN sang ${status}.` })
      await load()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const handleRespondRecall = async (e) => {
    e.preventDefault()
    if (!item) return
    setBusy(true)
    try {
      const r = await api.respondSupplierRecall(item.id, {
        quarantinedQty: Number(capaForm.quarantinedQty) || 0,
        status: capaForm.status,
        evidenceDoc: capaForm.evidenceDoc,
        respondedBy: capaForm.respondedBy,
        correctiveAction: capaForm.correctiveAction
      })
      setFlash({ ok: true, text: r.data.message || 'Đã ghi nhận phản hồi CAPA & cách ly lô thu hồi.' })
      await load()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const titleLabel =
    kind === 'lot' ? `Hồ sơ Lô & CoA/CoO · ${item?.submissionNo || `#${id}`}` :
    kind === 'asn' ? `Vận đơn Giao hàng ASN · ${item?.asnNo || `#${id}`}` :
    `Phản hồi Thu hồi NCC · ${item?.responseNo || `#${id}`}`

  const statusVal = kind === 'lot' ? item?.approvalStatus : item?.status

  return (
    <div data-testid="supplier-portal-detail-page">
      <ExportButtons
        onError={(text) => setFlash({ ok: false, text })}
        getPayload={() => ({
          title: titleLabel,
          fileName: `MiniTrace-Supplier-${kind}-${id}`,
          headers: ['Trường thông tin', 'Giá trị'],
          rows: item ? Object.entries(item).map(([k, v]) => [k, String(v ?? '—')]) : []
        })}
      />

      <div className="card" style={{ padding: '14px 18px', marginBottom: 14 }}>
        <div className="toolbar" style={{ marginBottom: 0, gap: 10 }}>
          <button type="button" className="btn ghost sm" onClick={() => navigate(`/supplier-portal?tab=${backTab}`)}>
            ← Cổng Nhà cung cấp
          </button>
          <div style={{ minWidth: 0, flex: '1 1 240px' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              <h1 style={{ margin: 0, fontSize: 19 }}>{titleLabel}</h1>
              {statusVal && <Badge text={statusVal} css={STATUS_BADGE[statusVal] || 'secondary'} />}
            </div>
            <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>
              {item ? `Nhà cung cấp: ${item.supCode}${item.supName ? ` — ${item.supName}` : ''}` : 'Không gian chi tiết toàn trang Cổng Nhà cung cấp (bizSupplier.web)'}
            </div>
          </div>
          {item && kind === 'lot' && (
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <button type="button" className="btn success sm" disabled={busy || item.approvalStatus === 'VERIFIED'} onClick={() => handleVerifyLot(true)}>Duyệt CoA/CoO</button>
              <button type="button" className="btn danger sm" disabled={busy || item.approvalStatus === 'REJECTED'} onClick={() => handleVerifyLot(false)}>Từ chối</button>
            </div>
          )}
          {item && kind === 'asn' && (
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <button type="button" className="btn ghost sm" disabled={busy || item.status === 'ARRIVED' || item.status === 'RECEIVED'} onClick={() => handleAsnStatus('ARRIVED')}>Đã đến cổng</button>
              <button type="button" className="btn success sm" disabled={busy || item.status === 'RECEIVED'} onClick={() => handleAsnStatus('RECEIVED')}>Xác nhận Đã nhận kho</button>
            </div>
          )}
          {item && kind === 'recall' && (
            <Link to={`/recalls?q=${encodeURIComponent(item.lotNo || '')}`} className="btn warning sm">
              Mô phỏng Tác động Thu hồi →
            </Link>
          )}
        </div>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {loading ? (
        <div className="card muted center" style={{ padding: 28 }}>Đang tải chi tiết hồ sơ Cổng Nhà cung cấp…</div>
      ) : !item ? (
        <div className="card center" style={{ padding: 28 }}>
          <div className="muted">Không tìm thấy bản ghi #{id} trong Cổng Nhà cung cấp.</div>
          <button type="button" className="btn sm" style={{ marginTop: 12 }} onClick={() => navigate(`/supplier-portal?tab=${backTab}`)}>Quay lại danh sách</button>
        </div>
      ) : (
        <>
          {/* KIND = LOT */}
          {kind === 'lot' && (
            <>
              <div className="kpi-grid" style={{ marginBottom: 14 }}>
                <div className="kpi"><div className="kpi-label">Số lô SX</div><div className="kpi-val mono" style={{ fontSize: 18 }}>{item.lotNo}</div><div className="kpi-sub"><span>Ngày SX: {item.productionDate || '—'}</span></div></div>
                <div className="kpi"><div className="kpi-label">Sản phẩm</div><div className="kpi-val mono" style={{ fontSize: 18 }}>{item.partCode}</div><div className="kpi-sub"><span>{item.partName || '—'}</span></div></div>
                <div className="kpi"><div className="kpi-label">Số lượng khai báo</div><div className="kpi-val tnum">{fmtNum(item.quantity)} {item.unitCode}</div><div className="kpi-sub"><span>HSD: {item.expiryDate || '—'}</span></div></div>
                <div className="kpi"><div className="kpi-label">Vận đơn ASN liên kết</div><div className="kpi-val tnum">{relatedAsns.length}</div><div className="kpi-sub"><span>Quốc gia CoO: {item.cooOriginCountry || 'Việt Nam'}</span></div></div>
              </div>

              <div className="grid-2">
                <div className="card">
                  <h2 style={{ marginBottom: 12 }}>Thông tin Lô &amp; Chứng từ CoA / CoO</h2>
                  <dl className="dl">
                    <dt>Mã hồ sơ</dt><dd className="mono"><b>{item.submissionNo}</b></dd>
                    <dt>Nhà cung cấp</dt><dd><span className="mono">{item.supCode}</span> — {item.supName || supplier?.supName || '—'}</dd>
                    <dt>Mã / Tên SP</dt><dd><span className="mono">{item.partCode}</span> — {item.partName || '—'}</dd>
                    <dt>Số lô &amp; Hạn dùng</dt><dd className="mono">{item.lotNo} (SX: {item.productionDate || '—'} · HSD: {item.expiryDate || '—'})</dd>
                    <dt>Chứng chỉ phân tích CoA</dt><dd><b>{item.coaFileName || '—'}</b> (Ref: <span className="mono">{item.coaRefNo || '—'}</span>)</dd>
                    <dt>Chứng nhận xuất xứ CoO</dt><dd><b>{item.cooFileName || '—'}</b> · Xuất xứ: {item.cooOriginCountry || '—'}</dd>
                    <dt>Trạng thái KCS</dt><dd><Badge text={item.approvalStatus} css={STATUS_BADGE[item.approvalStatus]} /></dd>
                    <dt>Ghi chú</dt><dd>{item.remark || '—'}</dd>
                  </dl>
                </div>

                <div className="card" style={{ background: 'var(--brand-soft)', borderColor: 'var(--brand-border)' }}>
                  <h2 style={{ marginBottom: 12 }}>Kiểm định KCS / QA-QC (CoA &amp; CoO Verification)</h2>
                  <Field label="Cán bộ KCS kiểm định">
                    <input value={actor} onChange={e => setActor(e.target.value)} placeholder="VD: kcs01" />
                  </Field>
                  <Field label="Nhận xét kiểm định / Lý do từ chối" style={{ marginTop: 10 }}>
                    <textarea rows={3} value={remark} onChange={e => setRemark(e.target.value)} placeholder="Nhập kết luận kiểm tra hồ sơ CoA/CoO, tiêu chuẩn kỹ thuật…" />
                  </Field>
                  <div style={{ display: 'flex', gap: 8, marginTop: 14, flexWrap: 'wrap' }}>
                    <button type="button" className="btn success" disabled={busy || item.approvalStatus === 'VERIFIED'} onClick={() => handleVerifyLot(true)}>
                      ✓ Phê duyệt Đạt CoA/CoO (VERIFIED)
                    </button>
                    <button type="button" className="btn danger" disabled={busy || item.approvalStatus === 'REJECTED'} onClick={() => handleVerifyLot(false)}>
                      ✕ Từ chối Lô (REJECTED)
                    </button>
                  </div>
                </div>
              </div>

              <div className="card">
                <h3 style={{ marginBottom: 10 }}>Vận đơn ASN gắn với hồ sơ lô {item.submissionNo} ({relatedAsns.length})</h3>
                <div className="table-scroll">
                  <table>
                    <thead><tr><th>Số ASN</th><th>Kho đích</th><th>Vận tải / BKS</th><th className="right">SL Giao / Nhận</th><th>Dự kiến đến</th><th>Trạng thái</th><th className="right">Chi tiết</th></tr></thead>
                    <tbody>
                      {relatedAsns.map(a => (
                        <tr key={a.id}>
                          <td className="mono"><b>{a.asnNo}</b></td>
                          <td className="mono">{a.invCode}</td>
                          <td>{a.carrierName || '—'} · {a.vehiclePlate || '—'}</td>
                          <td className="right tnum">{fmtNum(a.shippedQty)} / <b>{fmtNum(a.receivedQty)}</b></td>
                          <td>{a.expectedArrival || '—'}</td>
                          <td><Badge text={a.status} css={STATUS_BADGE[a.status]} /></td>
                          <td className="right"><Link to={`/supplier-portal/asn/${a.id}`} className="btn xs ghost">Mở ASN →</Link></td>
                        </tr>
                      ))}
                      {relatedAsns.length === 0 && <tr><td colSpan={7} className="muted center" style={{ padding: 16 }}>Chưa có vận đơn ASN nào gắn với hồ sơ lô này.</td></tr>}
                    </tbody>
                  </table>
                </div>
              </div>
            </>
          )}

          {/* KIND = ASN */}
          {kind === 'asn' && (
            <>
              <div className="card" style={{ padding: '14px 18px', marginBottom: 14 }}>
                <WorkflowStepper
                  steps={['Khởi tạo ASN', 'Đang vận chuyển (IN_TRANSIT)', 'Đã đến cổng (ARRIVED)', 'Đã nhận kho (RECEIVED)']}
                  currentIdx={item.status === 'RECEIVED' ? 3 : item.status === 'ARRIVED' ? 2 : 1}
                />
              </div>

              <div className="kpi-grid" style={{ marginBottom: 14 }}>
                <div className="kpi"><div className="kpi-label">Số vận đơn ASN</div><div className="kpi-val mono" style={{ fontSize: 18 }}>{item.asnNo}</div></div>
                <div className="kpi"><div className="kpi-label">Kho đích nhận hàng</div><div className="kpi-val mono" style={{ fontSize: 18 }}>{item.invCode}</div></div>
                <div className="kpi"><div className="kpi-label">Số lượng Giao / Thực nhận</div><div className="kpi-val tnum">{fmtNum(item.shippedQty)} / <span style={{ color: 'var(--ok)' }}>{fmtNum(item.receivedQty)}</span></div></div>
                <div className="kpi"><div className="kpi-label">Dự kiến đến (ETA)</div><div className="kpi-val" style={{ fontSize: 18 }}>{item.expectedArrival || '—'}</div></div>
              </div>

              <div className="grid-2">
                <div className="card">
                  <h2 style={{ marginBottom: 12 }}>Thông tin Vận tải &amp; Tracking</h2>
                  <dl className="dl">
                    <dt>Số ASN</dt><dd className="mono"><b>{item.asnNo}</b></dd>
                    <dt>Nhà cung cấp</dt><dd><span className="mono">{item.supCode}</span> {supplier ? `— ${supplier.supName}` : ''}</dd>
                    <dt>Hồ sơ Lô liên kết</dt>
                    <dd className="mono">
                      {relatedLot ? <Link to={`/supplier-portal/lots/${relatedLot.id}`}>{item.submissionNo} (Xem Lô &amp; CoA →)</Link> : item.submissionNo}
                    </dd>
                    <dt>Đơn vị vận tải</dt><dd>{item.carrierName || '—'}</dd>
                    <dt>Biển số xe</dt><dd className="mono">{item.vehiclePlate || '—'}</dd>
                    <dt>Mã vận đơn Tracking</dt><dd className="mono">{item.trackingNo || '—'}</dd>
                    <dt>Trạng thái chặng</dt><dd><Badge text={item.status} css={STATUS_BADGE[item.status]} /></dd>
                  </dl>
                </div>

                <div className="card" style={{ background: 'var(--brand-soft)', borderColor: 'var(--brand-border)' }}>
                  <h2 style={{ marginBottom: 12 }}>Xác nhận Cổng &amp; Nhập kho thực tế</h2>
                  <Field label="Số lượng thực nhận tại kho">
                    <input type="number" min="0" value={receivedQty} onChange={e => setReceivedQty(e.target.value)} disabled={item.status === 'RECEIVED'} />
                  </Field>
                  <Field label="Người xác nhận (Cổng / Thủ kho)" style={{ marginTop: 10 }}>
                    <input value={actor} onChange={e => setActor(e.target.value)} placeholder="VD: wh-admin / gate" />
                  </Field>
                  <div style={{ display: 'flex', gap: 8, marginTop: 14, flexWrap: 'wrap' }}>
                    <button type="button" className="btn ghost" disabled={busy || item.status === 'ARRIVED' || item.status === 'RECEIVED'} onClick={() => handleAsnStatus('ARRIVED')}>
                      1. Xác nhận Xe đã đến cổng (ARRIVED)
                    </button>
                    <button type="button" className="btn success" disabled={busy || item.status === 'RECEIVED'} onClick={() => handleAsnStatus('RECEIVED')}>
                      2. Xác nhận Nhập kho &amp; Đồng bộ Trace (RECEIVED)
                    </button>
                  </div>
                </div>
              </div>
            </>
          )}

          {/* KIND = RECALL */}
          {kind === 'recall' && (
            <>
              {(() => {
                const aff = Number(item.affectedQty) || 0
                const quar = Number(item.quarantinedQty) || 0
                const pct = aff > 0 ? Math.min(100, Math.round((quar / aff) * 100)) : 0
                return (
                  <div className="kpi-grid" style={{ marginBottom: 14 }}>
                    <div className="kpi"><div className="kpi-label">Lệnh Thu hồi gốc</div><div className="kpi-val mono" style={{ fontSize: 18 }}>{item.recallRefNo}</div></div>
                    <div className="kpi"><div className="kpi-label">Lô / Sản phẩm ảnh hưởng</div><div className="kpi-val mono" style={{ fontSize: 18 }}>{item.lotNo}</div><div className="kpi-sub"><span>SP: {item.partCode}</span></div></div>
                    <div className="kpi"><div className="kpi-label">SL Ảnh hưởng / Đã cách ly</div><div className="kpi-val tnum">{fmtNum(aff)} / <span style={{ color: 'var(--ok)' }}>{fmtNum(quar)}</span></div></div>
                    <div className="kpi"><div className="kpi-label">Tỷ lệ thu hồi cách ly</div><div className="kpi-val tnum" style={{ color: pct >= 100 ? 'var(--ok)' : 'var(--warn)' }}>{pct}%</div></div>
                  </div>
                )
              })()}

              <div className="grid-2">
                <div className="card">
                  <h2 style={{ marginBottom: 12 }}>Thông tin Lệnh Thu hồi &amp; Nhà cung cấp</h2>
                  <dl className="dl">
                    <dt>Mã phản hồi</dt><dd className="mono"><b>{item.responseNo}</b></dd>
                    <dt>Mã lệnh thu hồi</dt><dd className="mono">{item.recallRefNo}</dd>
                    <dt>Nhà cung cấp</dt><dd><span className="mono">{item.supCode}</span> {supplier ? `— ${supplier.supName}` : ''}</dd>
                    <dt>Lô bị thu hồi</dt>
                    <dd className="mono">
                      {relatedLot ? <Link to={`/supplier-portal/lots/${relatedLot.id}`}>{item.lotNo} (Xem Hồ sơ Lô →)</Link> : item.lotNo}
                    </dd>
                    <dt>Sản phẩm</dt><dd className="mono">{item.partCode}</dd>
                    <dt>Trạng thái hiện tại</dt><dd><Badge text={item.status} css={STATUS_BADGE[item.status]} /></dd>
                    <dt>Cập nhật gần nhất</dt><dd>{fmtDateTime(item.respondedAtUtc)}</dd>
                    <dt>Chứng từ biên bản</dt><dd>{item.evidenceDoc || '—'}</dd>
                  </dl>
                </div>

                <div className="card">
                  <h2 style={{ marginBottom: 12 }}>Cập nhật Phản hồi Cách ly &amp; Biện pháp khắc phục (CAPA)</h2>
                  <form onSubmit={handleRespondRecall} className="form-grid">
                    <Field label="Số lượng đã cách ly / thu hồi">
                      <input type="number" min="0" value={capaForm.quarantinedQty} onChange={e => setCapaForm({ ...capaForm, quarantinedQty: e.target.value })} />
                    </Field>
                    <Field label="Trạng thái xử lý">
                      <select value={capaForm.status} onChange={e => setCapaForm({ ...capaForm, status: e.target.value })}>
                        <option value="ACKNOWLEDGED">ACKNOWLEDGED (Đã tiếp nhận)</option>
                        <option value="CONTAINED">CONTAINED (Đã cách ly xong)</option>
                        <option value="CLOSED">CLOSED (Hoàn tất thu hồi)</option>
                      </select>
                    </Field>
                    <Field label="Chứng từ biên bản (PDF / Số BB)">
                      <input value={capaForm.evidenceDoc} onChange={e => setCapaForm({ ...capaForm, evidenceDoc: e.target.value })} placeholder="VD: BB-CachLy-2026.pdf" />
                    </Field>
                    <Field label="Người đại diện phản hồi">
                      <input value={capaForm.respondedBy} onChange={e => setCapaForm({ ...capaForm, respondedBy: e.target.value })} />
                    </Field>
                    <Field label="Biện pháp khắc phục & phòng ngừa (CAPA)" style={{ gridColumn: '1 / -1' }}>
                      <textarea rows={4} value={capaForm.correctiveAction} onChange={e => setCapaForm({ ...capaForm, correctiveAction: e.target.value })} placeholder="Mô tả chi tiết nguyên nhân gốc, phương án cách ly, đổi trả và biện pháp phòng ngừa tái diễn…" />
                    </Field>
                    <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                      <button type="submit" className="btn success" disabled={busy}>
                        {busy ? 'Đang lưu…' : 'Ghi nhận Phản hồi & Cập nhật CAPA'}
                      </button>
                    </div>
                  </form>
                </div>
              </div>
            </>
          )}

          {/* Linked Supplier Card */}
          {supplier && (
            <div className="card">
              <h3 style={{ marginBottom: 10 }}>Hồ sơ Nhà cung cấp liên quan — {supplier.supCode}</h3>
              <dl className="dl" style={{ marginBottom: 0 }}>
                <dt>Tên doanh nghiệp</dt><dd><b>{supplier.supName}</b> ({supplier.supType})</dd>
                <dt>Mã số thuế / ISO</dt><dd className="mono">{supplier.taxCode || '—'} · {supplier.certIso || '—'}</dd>
                <dt>Liên hệ</dt><dd>{supplier.contactName || '—'} · {supplier.contactPhone || ''} · {supplier.contactEmail || ''}</dd>
                <dt>Địa chỉ</dt><dd>{supplier.address || '—'}</dd>
              </dl>
            </div>
          )}
        </>
      )}
    </div>
  )
}

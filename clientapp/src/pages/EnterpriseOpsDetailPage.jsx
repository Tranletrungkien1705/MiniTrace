import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, fmtDateTime, fmtNum } from '../api'
import { Badge, nhanTrangThai, ExportButtons, Field, Flash } from '../components/Ui'
import { Icon, WorkflowStepper } from '../components/EnterprisePrimitives'

const TYPE_META = {
  verified: { label: 'Tem VerifiedID', backTab: 'verified', backLabel: 'Tem VerifiedID' },
  mapbox: { label: 'Đóng thùng (MapIDInBox)', backTab: 'mapbox', backLabel: 'Đóng thùng' },
  que: { label: 'Hàng đợi QueSync', backTab: 'sync', backLabel: 'Đồng bộ ELTS & QueSync' },
  elts: { label: 'Batch Đồng bộ ELTS', backTab: 'sync', backLabel: 'Đồng bộ ELTS & QueSync' },
  nnt: { label: 'Hồ sơ Người nộp thuế', backTab: 'nnt', backLabel: 'Người nộp thuế' },
  license: { label: 'Bản quyền OSInos License', backTab: 'osinos', backLabel: 'Bản quyền OSInos' },
  order: { label: 'Đơn hàng OSInos', backTab: 'osinos', backLabel: 'Bản quyền OSInos' },
  invoice: { label: 'Chứng từ ReportServer', backTab: 'reportserver', backLabel: 'ReportServer Summary' },
  balance: { label: 'Tồn kho & Serial (ReportServer)', backTab: 'reportserver', backLabel: 'ReportServer Summary' }
}

function inferType(rawType, rawId) {
  if (rawType && TYPE_META[rawType]) return rawType
  const upper = String(rawId || '').toUpperCase()
  if (upper.startsWith('QUE-')) return 'que'
  if (upper.startsWith('ELTS-')) return 'elts'
  if (upper.startsWith('BOX-')) return 'mapbox'
  if (upper.startsWith('ORD-') || upper.startsWith('LICORD-')) return 'order'
  if (upper.startsWith('LIC-')) return 'license'
  if (upper.includes('::')) return 'balance'
  return 'verified'
}

function safePrettyJson(str) {
  if (!str) return '{}'
  try {
    return JSON.stringify(JSON.parse(str), null, 2)
  } catch {
    return String(str)
  }
}

export default function EnterpriseOpsDetailPage() {
  const params = useParams()
  const navigate = useNavigate()

  const resolvedType = useMemo(
    () => inferType(params.type, params.id),
    [params.type, params.id]
  )
  const decodedId = useMemo(() => {
    try {
      return decodeURIComponent(params.id || '')
    } catch {
      return params.id || ''
    }
  }, [params.id])
  const meta = TYPE_META[resolvedType] || TYPE_META.verified

  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [flash, setFlash] = useState(null)

  // Entity state per type
  const [verifiedDetail, setVerifiedDetail] = useState(null) // { item, boxes, siblings, traceData, partSpec }
  const [scanInput, setScanInput] = useState({ pin: '', latitude: '21.0285', longitude: '105.8542', actor: 'kcs01' })
  const [scanResult, setScanResult] = useState(null)
  const [blockReason, setBlockReason] = useState('')
  const [actor, setActor] = useState('admin')

  const [boxDetail, setBoxDetail] = useState(null) // { boxNo, items, history }
  const [addIdsText, setAddIdsText] = useState('')
  const [mergeTargetBox, setMergeTargetBox] = useState('')

  const [queDetail, setQueDetail] = useState(null) // { item, eltsStatus, relatedLogs }
  const [eltsDetail, setEltsDetail] = useState(null) // { log, eltsStatus, recentLogs }

  const [nntDetail, setNntDetail] = useState(null) // { item, licenses, orders }
  const [nntEdit, setNntEdit] = useState(null)

  const [licenseDetail, setLicenseDetail] = useState(null) // { license, pkg, nnt, orders }
  const [licQuotaEdit, setLicQuotaEdit] = useState({ totalQuota: 0, status: 'ACTIVE' })

  const [orderDetail, setOrderDetail] = useState(null) // { order, pkg, nnt, license }

  const [invoiceDetail, setInvoiceDetail] = useState(null)
  const [balanceDetail, setBalanceDetail] = useState(null) // { row, serials, verifiedIds }

  const load = useCallback(async () => {
    setLoading(true)
    setFlash(null)
    try {
      if (resolvedType === 'verified') {
        const [vRes, mapRes, traceRes] = await Promise.all([
          api.verifiedIdDetail(decodedId).catch(() => null),
          api.mapIdInBoxById(decodedId).catch(() => ({ data: null })),
          api.trace(decodedId).catch(() => ({ data: null }))
        ])
        let item = vRes?.data?.item || null
        let boxes = vRes?.data?.boxes || []
        if (!item) {
          const listRes = await api.verifiedIds({ q: decodedId, page: 1, pageSize: 20 }).catch(() => ({ data: { items: [] } }))
          const hit = (listRes.data?.items || []).find(
            x => String(x.idNo).toLowerCase() === decodedId.toLowerCase() || String(x.id) === decodedId
          )
          if (hit) {
            const retry = await api.verifiedIdDetail(hit.idNo).catch(() => null)
            item = retry?.data?.item || hit
            boxes = retry?.data?.boxes || []
          }
        }
        let partSpec = null
        if (item?.productCode) {
          const pRes = await api.getMstPart(item.productCode).catch(() => null)
          partSpec = pRes?.data || null
        }
        setVerifiedDetail(item ? {
          item,
          boxes,
          siblings: mapRes?.data?.siblings || [],
          activeBox: mapRes?.data?.activeBox || item.boxNo || null,
          traceData: traceRes?.data || null,
          partSpec
        } : null)
        if (item) {
          setScanInput(prev => ({ ...prev, pin: item.pin || '' }))
          setBlockReason(item.blockReason || '')
        }
      } else if (resolvedType === 'mapbox') {
        let targetBoxNo = decodedId
        const [listRes, histRes] = await Promise.all([
          api.mapIdInBoxList({ boxNo: decodedId, page: 1, pageSize: 200 }).catch(() => ({ data: { items: [] } })),
          api.mapBoxHistory({ boxNo: decodedId, page: 1, pageSize: 100 }).catch(() => ({ data: { items: [] } }))
        ])
        let items = (listRes.data?.items || []).filter(x => String(x.boxNo).toLowerCase() === decodedId.toLowerCase())
        let history = histRes.data?.items || []
        if (items.length === 0) {
          const byId = await api.mapIdInBoxById(decodedId).catch(() => ({ data: null }))
          if (byId?.data?.activeBox) {
            targetBoxNo = byId.data.activeBox
            items = byId.data.siblings || []
            const h2 = await api.mapBoxHistory({ boxNo: targetBoxNo, page: 1, pageSize: 100 }).catch(() => ({ data: { items: [] } }))
            history = h2.data?.items || []
          }
        }
        setBoxDetail(items.length > 0 || history.length > 0 ? { boxNo: targetBoxNo, items, history } : null)
      } else if (resolvedType === 'que') {
        const [qRes, stRes, logRes] = await Promise.all([
          api.queSyncList({ page: 1, pageSize: 200 }).catch(() => ({ data: { items: [] } })),
          api.eltsStatus().catch(() => ({ data: null })),
          api.eltsLogs({ page: 1, pageSize: 30 }).catch(() => ({ data: { items: [] } }))
        ])
        const qItems = qRes.data?.items || []
        const numId = Number(decodedId)
        const found = qItems.find(x => x.id === numId || String(x.queueNo).toLowerCase() === decodedId.toLowerCase())
        setQueDetail(found ? { item: found, eltsStatus: stRes.data, relatedLogs: logRes.data?.items || [] } : null)
      } else if (resolvedType === 'elts') {
        const [logRes, stRes] = await Promise.all([
          api.eltsLogs({ page: 1, pageSize: 200 }).catch(() => ({ data: { items: [] } })),
          api.eltsStatus().catch(() => ({ data: null }))
        ])
        const allLogs = logRes.data?.items || []
        const numId = Number(decodedId)
        const found = allLogs.find(x => x.id === numId || String(x.syncBatchNo).toLowerCase() === decodedId.toLowerCase())
        setEltsDetail(found ? { log: found, eltsStatus: stRes.data, recentLogs: allLogs.slice(0, 12) } : null)
      } else if (resolvedType === 'nnt') {
        const [nntRes, licRes, ordRes] = await Promise.all([
          api.mstNntList({ q: decodedId, page: 1, pageSize: 50 }).catch(() => ({ data: { items: [] } })),
          api.osInosLicenses().catch(() => ({ data: [] })),
          api.osInosOrders().catch(() => ({ data: [] }))
        ])
        const list = nntRes.data?.items || []
        const numId = Number(decodedId)
        const found = list.find(x => String(x.mst).toLowerCase() === decodedId.toLowerCase() || x.id === numId) || list[0] || null
        if (found) {
          const licenses = (licRes.data || []).filter(l => l.mst === found.mst)
          const orders = (ordRes.data || []).filter(o => o.mst === found.mst)
          setNntDetail({ item: found, licenses, orders })
          setNntEdit({ ...found })
        } else {
          setNntDetail(null)
          setNntEdit(null)
        }
      } else if (resolvedType === 'license') {
        const [licRes, pkgRes, ordRes, nntRes] = await Promise.all([
          api.osInosLicenses().catch(() => ({ data: [] })),
          api.osInosPackages().catch(() => ({ data: [] })),
          api.osInosOrders().catch(() => ({ data: [] })),
          api.mstNntList({ page: 1, pageSize: 200 }).catch(() => ({ data: { items: [] } }))
        ])
        const numId = Number(decodedId)
        const found = (licRes.data || []).find(l => String(l.licenseKey).toLowerCase() === decodedId.toLowerCase() || l.id === numId)
        if (found) {
          const pkg = (pkgRes.data || []).find(p => p.packageCode === found.packageCode) || null
          const nnt = (nntRes.data?.items || []).find(n => n.mst === found.mst) || null
          const orders = (ordRes.data || []).filter(o => o.mst === found.mst)
          setLicenseDetail({ license: found, pkg, nnt, orders })
          setLicQuotaEdit({ totalQuota: found.totalQuota ?? 0, status: found.status || 'ACTIVE' })
        } else {
          setLicenseDetail(null)
        }
      } else if (resolvedType === 'order') {
        const [ordRes, pkgRes, licRes, nntRes] = await Promise.all([
          api.osInosOrders().catch(() => ({ data: [] })),
          api.osInosPackages().catch(() => ({ data: [] })),
          api.osInosLicenses().catch(() => ({ data: [] })),
          api.mstNntList({ page: 1, pageSize: 200 }).catch(() => ({ data: { items: [] } }))
        ])
        const numId = Number(decodedId)
        const found = (ordRes.data || []).find(o => String(o.orderNo).toLowerCase() === decodedId.toLowerCase() || o.id === numId)
        if (found) {
          const pkg = (pkgRes.data || []).find(p => p.packageCode === found.packageCode) || null
          const nnt = (nntRes.data?.items || []).find(n => n.mst === found.mst) || null
          const license = (licRes.data || []).find(l => l.mst === found.mst) || null
          setOrderDetail({ order: found, pkg, nnt, license })
        } else {
          setOrderDetail(null)
        }
      } else if (resolvedType === 'invoice') {
        const invRes = await api.reportServerInvoices({ page: 1, pageSize: 200 }).catch(() => ({ data: { items: [] } }))
        const found = (invRes.data?.items || []).find(r => String(r.invoiceNo).toLowerCase() === decodedId.toLowerCase()) || null
        setInvoiceDetail(found)
      } else if (resolvedType === 'balance') {
        const [invCode, partCode] = decodedId.includes('::') ? decodedId.split('::') : ['', decodedId]
        const [balRes, serRes, vidRes] = await Promise.all([
          api.reportServerBalanceSerial({ invCode, partCode }).catch(() => ({ data: { rows: [] } })),
          api.serialBalances({ invCode, partCode }).catch(() => ({ data: [] })),
          api.verifiedIds({ invCode, partCode, page: 1, pageSize: 50 }).catch(() => ({ data: { items: [] } }))
        ])
        const row = (balRes.data?.rows || []).find(b =>
          (!invCode || b.invCode === invCode) && (!partCode || b.partCode === partCode)
        ) || (balRes.data?.rows || [])[0] || null
        setBalanceDetail(row ? {
          row,
          serials: Array.isArray(serRes.data) ? serRes.data : (serRes.data?.items || []),
          verifiedIds: vidRes.data?.items || []
        } : null)
      }
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }, [resolvedType, decodedId])

  useEffect(() => { load() }, [load])

  const exportPayload = useCallback(() => {
    const title = `${meta.label} · ${decodedId}`
    let rows = []
    if (resolvedType === 'verified' && verifiedDetail?.item) {
      rows = Object.entries(verifiedDetail.item).map(([k, v]) => [k, String(v ?? '—')])
    } else if (resolvedType === 'mapbox' && boxDetail) {
      return {
        title,
        fileName: `MiniTrace-Box-${decodedId}`,
        headers: ['BoxNo', 'IDNo', 'Kho', 'Mã SP', 'Hộp tham chiếu', 'Ngày ghép'],
        rows: boxDetail.items.map(m => [m.boxNo, m.idNo, m.invCode, m.productCode, m.refBoxNo || '', fmtDateTime(m.dTimeCreate)])
      }
    } else if (resolvedType === 'que' && queDetail?.item) {
      rows = Object.entries(queDetail.item).map(([k, v]) => [k, String(v ?? '—')])
    } else if (resolvedType === 'elts' && eltsDetail?.log) {
      rows = Object.entries(eltsDetail.log).map(([k, v]) => [k, String(v ?? '—')])
    } else if (resolvedType === 'nnt' && nntDetail?.item) {
      rows = Object.entries(nntDetail.item).map(([k, v]) => [k, String(v ?? '—')])
    } else if (resolvedType === 'license' && licenseDetail?.license) {
      rows = Object.entries(licenseDetail.license).map(([k, v]) => [k, String(v ?? '—')])
    } else if (resolvedType === 'order' && orderDetail?.order) {
      rows = Object.entries(orderDetail.order).map(([k, v]) => [k, String(v ?? '—')])
    } else if (resolvedType === 'invoice' && invoiceDetail) {
      rows = Object.entries(invoiceDetail).map(([k, v]) => [k, String(v ?? '—')])
    } else if (resolvedType === 'balance' && balanceDetail?.row) {
      rows = Object.entries(balanceDetail.row).map(([k, v]) => [k, String(v ?? '—')])
    }
    return {
      title,
      fileName: `MiniTrace-EnterpriseOps-${resolvedType}-${decodedId.replace(/[^a-zA-Z0-9_-]/g, '_')}`,
      headers: ['Trường thông tin', 'Giá trị'],
      rows
    }
  }, [meta.label, decodedId, resolvedType, verifiedDetail, boxDetail, queDetail, eltsDetail, nntDetail, licenseDetail, orderDetail, invoiceDetail, balanceDetail])

  const runAction = async (fn, afterReload = true) => {
    setBusy(true)
    setFlash(null)
    try {
      const res = await fn()
      setFlash({ ok: true, text: res?.data?.message || 'Thao tác hoàn tất.' })
      if (afterReload) await load()
      return res
    } catch (e) {
      setFlash({ ok: false, text: e.message })
      return null
    } finally {
      setBusy(false)
    }
  }

  const hasRecord = Boolean(
    (resolvedType === 'verified' && verifiedDetail?.item) ||
    (resolvedType === 'mapbox' && boxDetail) ||
    (resolvedType === 'que' && queDetail?.item) ||
    (resolvedType === 'elts' && eltsDetail?.log) ||
    (resolvedType === 'nnt' && nntDetail?.item) ||
    (resolvedType === 'license' && licenseDetail?.license) ||
    (resolvedType === 'order' && orderDetail?.order) ||
    (resolvedType === 'invoice' && invoiceDetail) ||
    (resolvedType === 'balance' && balanceDetail?.row)
  )

  const headerBadge = useMemo(() => {
    if (resolvedType === 'verified' && verifiedDetail?.item) {
      const v = verifiedDetail.item
      if (v.flagRecall === '1') return <Badge text="THU HỒI" css="danger" />
      if (v.flagBlock === '1') return <Badge text="ĐANG KHÓA" css="dark" />
      return <Badge text={v.flagSales === '1' ? 'ĐÃ BÁN' : 'HIỆU LỰC'} css={v.flagSales === '1' ? 'info' : 'success'} />
    }
    if (resolvedType === 'mapbox' && boxDetail) {
      return <Badge text={`${boxDetail.items.length} tem trong hộp`} css="primary" />
    }
    if (resolvedType === 'que' && queDetail?.item) {
      const st = queDetail.item.status
      return <Badge text={st} css={st === 'DONE' ? 'success' : st === 'FAILED' ? 'danger' : 'warning'} />
    }
    if (resolvedType === 'elts' && eltsDetail?.log) {
      const st = eltsDetail.log.status
      return <Badge text={st} css={st === 'SUCCESS' ? 'success' : st === 'FAILED' ? 'danger' : 'warning'} />
    }
    if (resolvedType === 'nnt' && nntDetail?.item) {
      const st = nntDetail.item.registerStatus
      return <Badge text={st} css={st === 'APPROVED' ? 'success' : 'warning'} />
    }
    if (resolvedType === 'license' && licenseDetail?.license) {
      return <Badge text={licenseDetail.license.status} css={licenseDetail.license.status === 'ACTIVE' ? 'success' : 'warning'} />
    }
    if (resolvedType === 'order' && orderDetail?.order) {
      return <Badge text={orderDetail.order.status} css={orderDetail.order.status === 'ACTIVATED' ? 'success' : 'warning'} />
    }
    if (resolvedType === 'invoice' && invoiceDetail) {
      return <Badge text={invoiceDetail.status} css="success" />
    }
    if (resolvedType === 'balance' && balanceDetail?.row) {
      return <Badge text={`Kho ${balanceDetail.row.invCode}`} css="primary" />
    }
    return null
  }, [resolvedType, verifiedDetail, boxDetail, queDetail, eltsDetail, nntDetail, licenseDetail, orderDetail, invoiceDetail, balanceDetail])

  return (
    <div data-testid="enterprise-ops-detail-page" data-no-row-detail="true">
      <ExportButtons
        onError={(text) => setFlash({ ok: false, text })}
        getPayload={exportPayload}
      />

      <div className="card" style={{ padding: '14px 18px', marginBottom: 14 }}>
        <div className="toolbar" style={{ marginBottom: 0, gap: 10 }}>
          <button
            type="button"
            className="btn ghost sm"
            onClick={() => navigate(`/enterprise-ops?tab=${meta.backTab}`)}
          >
            ← {meta.backLabel}
          </button>
          <div style={{ minWidth: 0, flex: '1 1 260px' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              <h1 style={{ margin: 0, fontSize: 19, overflowWrap: 'anywhere' }}>
                {meta.label} · <span className="mono">{decodedId}</span>
              </h1>
              {headerBadge}
            </div>
            <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>
              Không gian chi tiết toàn trang Trung tâm InBrand &amp; Đồng bộ ELTS · Dữ liệu trực tiếp từ DB
            </div>
          </div>

          {hasRecord && resolvedType === 'verified' && verifiedDetail?.item && (
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <Link to={`/trace?code=${encodeURIComponent(verifiedDetail.item.idNo)}`} className="btn ghost sm">
                Tra cứu Công khai ↗
              </Link>
              <button
                type="button"
                className="btn danger sm"
                disabled={busy}
                onClick={() => runAction(() => api.toggleVerifiedIdRecall(verifiedDetail.item.idNo, { flag: verifiedDetail.item.flagRecall !== '1', actor }))}
              >
                {verifiedDetail.item.flagRecall === '1' ? 'Gỡ thu hồi' : 'Thu hồi tem'}
              </button>
              <button
                type="button"
                className="btn warning sm"
                disabled={busy}
                onClick={() => runAction(() => api.toggleVerifiedIdBlock(verifiedDetail.item.idNo, { flag: verifiedDetail.item.flagBlock !== '1', reason: blockReason || 'Khóa từ trang chi tiết', actor }))}
              >
                {verifiedDetail.item.flagBlock === '1' ? 'Mở khóa tem' : 'Khóa tem'}
              </button>
            </div>
          )}

          {hasRecord && resolvedType === 'que' && queDetail?.item && (
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <button
                type="button"
                className="btn sm"
                disabled={busy}
                onClick={() => runAction(() => api.retryQueSync(queDetail.item.id))}
              >
                Chạy lại (Retry)
              </button>
              <button
                type="button"
                className="btn success sm"
                disabled={busy}
                onClick={() => runAction(() => api.processQueSync())}
              >
                Xử lý hàng đợi
              </button>
              <button
                type="button"
                className="btn danger sm"
                disabled={busy}
                onClick={async () => {
                  if (!window.confirm(`Xóa mục hàng đợi ${queDetail.item.queueNo}?`)) return
                  const r = await runAction(() => api.deleteQueSync(queDetail.item.id), false)
                  if (r) navigate('/enterprise-ops?tab=sync')
                }}
              >
                Xóa mục
              </button>
            </div>
          )}

          {hasRecord && resolvedType === 'elts' && eltsDetail?.log && (
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <button
                type="button"
                className="btn sm"
                disabled={busy}
                onClick={() => runAction(() => api.triggerEltsSync({ syncType: eltsDetail.log.syncType, actor }))}
              >
                Kích hoạt đồng bộ lại ({eltsDetail.log.syncType})
              </button>
            </div>
          )}

          {hasRecord && resolvedType === 'nnt' && nntDetail?.item && (
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <button
                type="button"
                className="btn success sm"
                disabled={busy || nntDetail.item.registerStatus === 'APPROVED'}
                onClick={() => runAction(() => api.updateMstNntStatus(nntDetail.item.mst, 'APPROVED'))}
              >
                Phê duyệt NNT
              </button>
              <button
                type="button"
                className="btn ghost sm"
                disabled={busy}
                onClick={() => runAction(() => api.enqueueMstNntSync(nntDetail.item.mst))}
              >
                Đẩy QueSync
              </button>
            </div>
          )}

          {hasRecord && resolvedType === 'order' && orderDetail?.order && (
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <button
                type="button"
                className="btn success sm"
                disabled={busy || orderDetail.order.status === 'ACTIVATED'}
                onClick={() => runAction(() => api.activateOsInosOrder(orderDetail.order.orderNo))}
              >
                {orderDetail.order.status === 'ACTIVATED' ? 'Đã kích hoạt' : 'Kích hoạt Đơn & Cộng Quota'}
              </button>
            </div>
          )}
        </div>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {loading ? (
        <div className="card muted center" style={{ padding: 28 }}>Đang tải hồ sơ chi tiết {meta.label}…</div>
      ) : !hasRecord ? (
        <div className="card center" style={{ padding: 28 }}>
          <div className="muted">Không tìm thấy bản ghi "{decodedId}" trong phân hệ {meta.label}.</div>
          <button type="button" className="btn sm" style={{ marginTop: 12 }} onClick={() => navigate(`/enterprise-ops?tab=${meta.backTab}`)}>
            Quay lại {meta.backLabel}
          </button>
        </div>
      ) : (
        <>
          {/* ── 1. VERIFIED ID DETAIL ── */}
          {resolvedType === 'verified' && verifiedDetail?.item && (() => {
            const v = verifiedDetail.item
            const ps = verifiedDetail.partSpec
            const traceEvents = verifiedDetail.traceData?.journey || verifiedDetail.traceData?.events || []
            return (
              <>
                <div className="kpi-grid" style={{ marginBottom: 14 }}>
                  <div className="kpi">
                    <div className="kpi-top"><span className="kpi-label">Mã tem VerifiedID</span><span className="kpi-icon"><Icon name="qr" size={16} /></span></div>
                    <div className="kpi-val mono" style={{ fontSize: 18 }}>{v.idNo}</div>
                    <div className="kpi-sub"><span>PIN: <b className="mono">{v.pin || '—'}</b></span><span>Loại: {v.idType}</span></div>
                  </div>
                  <div className="kpi">
                    <div className="kpi-top"><span className="kpi-label">Sản phẩm &amp; Số lô</span><span className="kpi-icon"><Icon name="package" size={16} /></span></div>
                    <div className="kpi-val mono" style={{ fontSize: 18 }}>{v.productCode}</div>
                    <div className="kpi-sub"><span>Lô: <b className="mono">{v.productionLotNo || '—'}</b></span></div>
                  </div>
                  <div className="kpi">
                    <div className="kpi-top"><span className="kpi-label">Kho · Hộp · Thùng</span><span className="kpi-icon"><Icon name="warehouse" size={16} /></span></div>
                    <div className="kpi-val mono" style={{ fontSize: 17 }}>{v.invCode}</div>
                    <div className="kpi-sub">
                      <span>Hộp: {v.boxNo ? <Link to={`/enterprise-ops/mapbox/${encodeURIComponent(v.boxNo)}`} className="mono">{v.boxNo}</Link> : '—'}</span>
                      <span>Thùng: {v.canNo || '—'}</span>
                    </div>
                  </div>
                  <div className="kpi">
                    <div className="kpi-top"><span className="kpi-label">Lượt quét xác thực</span><span className="kpi-icon"><Icon name="shield" size={16} /></span></div>
                    <div className="kpi-val tnum">{fmtNum(v.scanCount)}</div>
                    <div className="kpi-sub"><span>Gần nhất: {fmtDateTime(v.lastScanAtUtc)}</span></div>
                  </div>
                </div>

                <div className="grid-2" style={{ marginBottom: 14 }}>
                  <div className="card" style={{ marginBottom: 0 }}>
                    <h2 style={{ marginBottom: 12 }}>Hồ sơ Định danh &amp; Thông số Sản phẩm</h2>
                    <dl className="dl" style={{ marginBottom: 0 }}>
                      <dt>IDNo / PIN</dt><dd className="mono"><b>{v.idNo}</b> · {v.pin || '—'}</dd>
                      <dt>Mã / Tên sản phẩm</dt><dd><span className="mono"><b>{v.productCode}</b></span> — {v.productName || ps?.partName || '—'}</dd>
                      <dt>Lô SX &amp; Ngày SX</dt><dd className="mono">{v.productionLotNo || '—'} · {v.productionDate || '—'} (Ca: {v.shiftInCode || '—'})</dd>
                      <dt>Cán bộ KCS</dt><dd>{v.userKCS || '—'}</dd>
                      <dt>Kho / Hộp / Thùng</dt>
                      <dd className="mono">
                        {v.invCode} / {v.boxNo ? <Link to={`/enterprise-ops/mapbox/${encodeURIComponent(v.boxNo)}`}>{v.boxNo} →</Link> : '—'} / {v.canNo || '—'}
                      </dd>
                      <dt>Khách hàng / Đại lý</dt><dd>{v.customerName || v.dealerNameUser || v.customerCode || '—'} {v.phoneNoUser ? `(${v.phoneNoUser})` : ''}</dd>
                      <dt>Kích hoạt bảo hành</dt><dd>{v.warrantyDateStart || 'Chưa kích hoạt'}</dd>
                      <dt>Tọa độ GPS quét cuối</dt><dd className="mono">{v.mapLatitude && v.mapLongitude ? `${v.mapLatitude}, ${v.mapLongitude}` : '—'}</dd>
                      <dt>Cờ kiểm soát</dt>
                      <dd>
                        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                          <Badge text={v.flagNG === '1' ? 'NG (LỖI)' : 'OK'} css={v.flagNG === '1' ? 'danger' : 'success'} />
                          <Badge text={v.flagBox === '1' ? 'Đã đóng hộp' : 'Chưa hộp'} css={v.flagBox === '1' ? 'info' : 'secondary'} />
                          <Badge text={v.flagSales === '1' ? 'Đã xuất bán' : 'Lưu kho'} css={v.flagSales === '1' ? 'primary' : 'secondary'} />
                          {v.flagRecall === '1' && <Badge text="THU HỒI" css="danger" />}
                          {v.flagBlock === '1' && <Badge text="ĐÃ KHÓA" css="dark" />}
                        </div>
                      </dd>
                      {v.blockReason && <><dt>Lý do khóa</dt><dd style={{ color: 'var(--err)' }}>{v.blockReason}</dd></>}
                      <dt>Cập nhật cuối</dt><dd>{v.logLUBy || '—'} · {v.logLUDTimeUTC || '—'}</dd>
                    </dl>
                  </div>

                  <div className="card" style={{ marginBottom: 0, background: 'var(--brand-soft)', borderColor: 'var(--brand-border)' }}>
                    <h2 style={{ marginBottom: 12 }}>Kiểm định Scan GPS &amp; Kiểm soát Trạng thái</h2>
                    <form
                      onSubmit={async (e) => {
                        e.preventDefault()
                        setBusy(true)
                        try {
                          const { data } = await api.scanCheckVerifiedId({
                            idNo: v.idNo,
                            pin: scanInput.pin,
                            latitude: scanInput.latitude,
                            longitude: scanInput.longitude,
                            actor: scanInput.actor || actor
                          })
                          setScanResult(data)
                          await load()
                        } catch (err) {
                          setFlash({ ok: false, text: err.message })
                        } finally {
                          setBusy(false)
                        }
                      }}
                      className="form-grid"
                    >
                      <Field label="Mã PIN đối chiếu">
                        <input value={scanInput.pin} onChange={e => setScanInput({ ...scanInput, pin: e.target.value })} placeholder="PIN..." />
                      </Field>
                      <Field label="Người kiểm tra">
                        <input value={scanInput.actor} onChange={e => setScanInput({ ...scanInput, actor: e.target.value })} />
                      </Field>
                      <Field label="Vĩ độ GPS">
                        <input value={scanInput.latitude} onChange={e => setScanInput({ ...scanInput, latitude: e.target.value })} />
                      </Field>
                      <Field label="Kinh độ GPS">
                        <input value={scanInput.longitude} onChange={e => setScanInput({ ...scanInput, longitude: e.target.value })} />
                      </Field>
                      <div style={{ gridColumn: '1 / -1', display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                        <button type="submit" className="btn sm" disabled={busy}>Thực hiện Quét Scan GPS</button>
                      </div>
                    </form>
                    {scanResult && (
                      <div className={`flash ${scanResult.valid ? 'ok' : 'err'}`} style={{ marginTop: 10, marginBottom: 0 }}>
                        <span><b>[{scanResult.verdict}]</b> {scanResult.message}</span>
                      </div>
                    )}

                    <div style={{ borderTop: '1px solid var(--brand-border)', marginTop: 14, paddingTop: 12 }}>
                      <Field label="Lý do khóa / thu hồi &amp; Người thực hiện">
                        <div className="grid-2">
                          <input value={blockReason} onChange={e => setBlockReason(e.target.value)} placeholder="Nhập lý do khóa hoặc thu hồi…" />
                          <input value={actor} onChange={e => setActor(e.target.value)} placeholder="Người thực hiện (admin)" />
                        </div>
                      </Field>
                      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginTop: 10 }}>
                        <button
                          type="button"
                          className="btn danger sm"
                          disabled={busy}
                          onClick={() => runAction(() => api.toggleVerifiedIdRecall(v.idNo, { flag: v.flagRecall !== '1', reason: blockReason, actor }))}
                        >
                          {v.flagRecall === '1' ? 'Gỡ cờ Thu hồi' : 'Đánh dấu Thu hồi'}
                        </button>
                        <button
                          type="button"
                          className="btn warning sm"
                          disabled={busy}
                          onClick={() => runAction(() => api.toggleVerifiedIdBlock(v.idNo, { flag: v.flagBlock !== '1', reason: blockReason || 'Khóa lưu hành', actor }))}
                        >
                          {v.flagBlock === '1' ? 'Mở khóa tem' : 'Khóa lưu hành tem'}
                        </button>
                      </div>
                    </div>
                  </div>
                </div>

                {verifiedDetail.boxes.length > 0 && (
                  <div className="card">
                    <h3 style={{ marginBottom: 10 }}>Liên kết Đóng gói Hộp ({verifiedDetail.boxes.length})</h3>
                    <div className="table-wrap">
                      <table data-no-row-detail="true">
                        <thead><tr><th>Mã hộp (BoxNo)</th><th>Kho</th><th>Mã SP</th><th>Hộp tham chiếu</th><th>Trạng thái</th><th>Ngày ghép</th><th className="right">Chi tiết</th></tr></thead>
                        <tbody>
                          {verifiedDetail.boxes.map(b => (
                            <tr key={b.id} className="clickable" onClick={() => navigate(`/enterprise-ops/mapbox/${encodeURIComponent(b.boxNo)}`)}>
                              <td className="mono"><b>{b.boxNo}</b></td>
                              <td className="mono">{b.invCode}</td>
                              <td className="mono">{b.productCode}</td>
                              <td className="mono">{b.refBoxNo || '—'}</td>
                              <td><Badge text={b.flagActive === '1' ? 'ACTIVE' : 'REMOVED'} css={b.flagActive === '1' ? 'success' : 'secondary'} /></td>
                              <td>{fmtDateTime(b.dTimeCreate)}</td>
                              <td className="right" onClick={e => e.stopPropagation()}>
                                <Link to={`/enterprise-ops/mapbox/${encodeURIComponent(b.boxNo)}`} className="btn xs ghost">Mở Hộp →</Link>
                              </td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  </div>
                )}

                <div className="card">
                  <h3 style={{ marginBottom: 12 }}>Dòng thời gian Truy xuất &amp; Sự kiện ({traceEvents.length > 0 ? traceEvents.length : 3})</h3>
                  <div className="timeline">
                    {traceEvents.length > 0 ? traceEvents.map((ev, i) => (
                      <div key={ev.id || i} className="timeline-item">
                        <div className="timeline-dot ok" />
                        <div><b>{ev.stage || ev.stageName || `Chặng ${i + 1}`}</b> · <span className="muted">{ev.location || '—'} · {fmtDateTime(ev.occurredAt || ev.timestamp || ev.createdAtUtc)}</span></div>
                        <div className="muted">{ev.note || '—'}</div>
                      </div>
                    )) : (
                      <>
                        <div className="timeline-item">
                          <div className="timeline-dot ok" />
                          <div><b>Cấp phát tem định danh VerifiedID</b> · <span className="mono">{v.productionDate || v.logLUDTimeUTC || '—'}</span></div>
                          <div className="muted">Lô {v.productionLotNo || '—'} · KCS: {v.userKCS || '—'} · Kho {v.invCode}</div>
                        </div>
                        <div className="timeline-item">
                          <div className={`timeline-dot ${v.flagBox === '1' ? 'ok' : ''}`} />
                          <div><b>Đóng gói Hộp / Thùng</b> · <span className="mono">{v.boxNo || 'Chưa đóng hộp'} / {v.canNo || 'Chưa đóng thùng'}</span></div>
                          <div className="muted">Số tem cùng hộp: {verifiedDetail.siblings.length}</div>
                        </div>
                        <div className="timeline-item">
                          <div className={`timeline-dot ${v.scanCount > 0 ? 'ok' : ''}`} />
                          <div><b>Quét xác thực &amp; Lưu hành</b> · <span>{fmtNum(v.scanCount)} lượt quét</span></div>
                          <div className="muted">Lần quét gần nhất: {fmtDateTime(v.lastScanAtUtc)} {v.mapLatitude ? `(${v.mapLatitude}, ${v.mapLongitude})` : ''}</div>
                        </div>
                      </>
                    )}
                  </div>
                </div>
              </>
            )
          })()}

          {/* ── 2. MAP ID IN BOX DETAIL ── */}
          {resolvedType === 'mapbox' && boxDetail && (() => {
            const first = boxDetail.items[0] || {}
            return (
              <>
                <div className="kpi-grid" style={{ marginBottom: 14 }}>
                  <div className="kpi"><div className="kpi-label">Mã Hộp (BoxNo)</div><div className="kpi-val mono" style={{ fontSize: 18 }}>{boxDetail.boxNo}</div></div>
                  <div className="kpi"><div className="kpi-label">Tổng Tem ID trong Hộp</div><div className="kpi-val tnum">{fmtNum(boxDetail.items.length)}</div></div>
                  <div className="kpi"><div className="kpi-label">Kho &amp; Mã Sản phẩm</div><div className="kpi-val mono" style={{ fontSize: 17 }}>{first.invCode || '—'} · {first.productCode || '—'}</div></div>
                  <div className="kpi"><div className="kpi-label">Sự kiện Lịch sử Hộp</div><div className="kpi-val tnum">{fmtNum(boxDetail.history.length)}</div></div>
                </div>

                <div className="grid-2" style={{ marginBottom: 14 }}>
                  <div className="card" style={{ marginBottom: 0 }}>
                    <h2 style={{ marginBottom: 12 }}>Thông tin Đóng gói Hộp</h2>
                    <dl className="dl" style={{ marginBottom: 0 }}>
                      <dt>Mã hộp</dt><dd className="mono"><b>{boxDetail.boxNo}</b></dd>
                      <dt>Kho lưu trữ</dt><dd className="mono">{first.invCode || '—'}</dd>
                      <dt>Sản phẩm</dt><dd><span className="mono">{first.productCode || '—'}</span> {first.productName ? `— ${first.productName}` : ''}</dd>
                      <dt>Hộp tham chiếu</dt><dd className="mono">{first.refBoxNo || '—'}</dd>
                      <dt>Thời gian tạo</dt><dd>{fmtDateTime(first.dTimeCreate)}</dd>
                      <dt>Cập nhật bởi</dt><dd>{first.logLUBy || '—'} · {first.logLUDTimeUTC || '—'}</dd>
                    </dl>
                  </div>

                  <div className="card" style={{ marginBottom: 0, background: 'var(--brand-soft)', borderColor: 'var(--brand-border)' }}>
                    <h2 style={{ marginBottom: 12 }}>Thao tác Ghép thêm &amp; Gộp Hộp</h2>
                    <Field label="Ghép thêm IDNo vào hộp này (phân cách dấu phẩy / xuống dòng)">
                      <textarea rows={2} value={addIdsText} onChange={e => setAddIdsText(e.target.value)} placeholder="VD: VGC20260008, VGC20260009" />
                    </Field>
                    <button
                      type="button"
                      className="btn sm"
                      style={{ marginTop: 8 }}
                      disabled={busy || !addIdsText.trim()}
                      onClick={() => {
                        const idNos = addIdsText.split(/[\s,;]+/).filter(Boolean)
                        runAction(async () => {
                          const r = await api.addToBox({ boxNo: boxDetail.boxNo, idNos, invCode: first.invCode || 'HUNGYEN', productCode: first.productCode || 'SV-VG111', actor: 'kcs01' })
                          setAddIdsText('')
                          return r
                        })
                      }}
                    >
                      + Ghép tem vào {boxDetail.boxNo}
                    </button>

                    <div style={{ borderTop: '1px solid var(--brand-border)', marginTop: 12, paddingTop: 10 }}>
                      <Field label="Gộp toàn bộ tem từ hộp này sang Hộp đích">
                        <div style={{ display: 'flex', gap: 8 }}>
                          <input value={mergeTargetBox} onChange={e => setMergeTargetBox(e.target.value)} placeholder="Nhập mã hộp đích (Target BoxNo)" />
                          <button
                            type="button"
                            className="btn warning sm"
                            disabled={busy || !mergeTargetBox.trim()}
                            onClick={async () => {
                              const target = mergeTargetBox.trim()
                              const r = await runAction(() => api.mergeBoxes({ sourceBoxNo: boxDetail.boxNo, targetBoxNo: target, actor: 'kcs01' }), false)
                              if (r) navigate(`/enterprise-ops/mapbox/${encodeURIComponent(target)}`)
                            }}
                          >
                            Gộp hộp
                          </button>
                        </div>
                      </Field>
                    </div>
                  </div>
                </div>

                <div className="card" style={{ padding: 0 }}>
                  <div className="card-header" style={{ padding: '12px 16px', margin: 0 }}>
                    <h3 className="card-title">Danh sách Tem ID đang nằm trong hộp ({boxDetail.items.length})</h3>
                  </div>
                  <div className="table-wrap">
                    <table data-no-row-detail="true">
                      <thead><tr><th>IDNo</th><th>Kho</th><th>Mã SP</th><th>Hộp tham chiếu</th><th>Ngày ghép</th><th className="right">Thao tác</th></tr></thead>
                      <tbody>
                        {boxDetail.items.map(m => (
                          <tr key={m.id} className="clickable" onClick={() => navigate(`/enterprise-ops/verified/${encodeURIComponent(m.idNo)}`)}>
                            <td className="mono"><b>{m.idNo}</b></td>
                            <td className="mono">{m.invCode}</td>
                            <td className="mono">{m.productCode}</td>
                            <td className="mono">{m.refBoxNo || '—'}</td>
                            <td>{fmtDateTime(m.dTimeCreate)}</td>
                            <td className="right" onClick={e => e.stopPropagation()}>
                              <div style={{ display: 'inline-flex', gap: 6 }}>
                                <Link to={`/enterprise-ops/verified/${encodeURIComponent(m.idNo)}`} className="btn xs ghost">Chi tiết</Link>
                                <button type="button" className="btn xs danger" disabled={busy} onClick={() => runAction(() => api.restoreBox({ boxNo: m.boxNo, idNo: m.idNo, actor: 'kcs01' }))}>Tháo hộp</button>
                              </div>
                            </td>
                          </tr>
                        ))}
                        {boxDetail.items.length === 0 && <tr><td colSpan={6} className="center muted" style={{ padding: 16 }}>Hộp này hiện không còn tem đang hoạt động.</td></tr>}
                      </tbody>
                    </table>
                  </div>
                </div>

                <div className="card">
                  <h3 style={{ marginBottom: 12 }}>Dòng thời gian Thao tác Hộp ({boxDetail.history.length})</h3>
                  <div className="timeline">
                    {boxDetail.history.map(h => (
                      <div key={h.id} className="timeline-item">
                        <div className="timeline-dot ok" />
                        <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                          <Badge text={h.actionType} css={h.actionType === 'RESTORE' ? 'danger' : h.actionType === 'MERGE' ? 'warning' : 'success'} />
                          <span className="mono"><b>{h.idNo}</b></span>
                          {h.targetBoxNo && <span className="muted">→ {h.targetBoxNo}</span>}
                          <span className="muted">· {h.actor} · {fmtDateTime(h.createdAtUtc)}</span>
                        </div>
                        {h.note && <div className="muted" style={{ marginTop: 2 }}>{h.note}</div>}
                      </div>
                    ))}
                    {boxDetail.history.length === 0 && <div className="muted">Chưa có lịch sử thao tác cho hộp này.</div>}
                  </div>
                </div>
              </>
            )
          })()}

          {/* ── 3. QUESYNC DETAIL ── */}
          {resolvedType === 'que' && queDetail?.item && (() => {
            const q = queDetail.item
            return (
              <>
                <div className="kpi-grid" style={{ marginBottom: 14 }}>
                  <div className="kpi"><div className="kpi-label">Mã hàng đợi QueueNo</div><div className="kpi-val mono" style={{ fontSize: 17 }}>{q.queueNo}</div></div>
                  <div className="kpi"><div className="kpi-label">Loại &amp; RefKey</div><div className="kpi-val mono" style={{ fontSize: 17 }}>{q.queueType}</div><div className="kpi-sub"><span>RefKey: <b className="mono">{q.refKey}</b></span></div></div>
                  <div className="kpi"><div className="kpi-label">Số lần Retry</div><div className="kpi-val tnum">{fmtNum(q.retryCount)}</div></div>
                  <div className="kpi"><div className="kpi-label">Trạng thái xử lý</div><div className="kpi-val" style={{ fontSize: 18 }}>{nhanTrangThai(q.status)}</div><div className="kpi-sub"><span>{fmtDateTime(q.processedAtUtc || q.createdAtUtc)}</span></div></div>
                </div>

                <div className="grid-2" style={{ marginBottom: 14 }}>
                  <div className="card" style={{ marginBottom: 0 }}>
                    <h2 style={{ marginBottom: 12 }}>Thông tin Hàng đợi QueSync</h2>
                    <dl className="dl" style={{ marginBottom: 0 }}>
                      <dt>Queue ID / No</dt><dd className="mono">#{q.id} · <b>{q.queueNo}</b></dd>
                      <dt>Loại đồng bộ</dt><dd><Badge text={q.queueType} css="info" /></dd>
                      <dt>RefKey</dt><dd className="mono"><b>{q.refKey}</b></dd>
                      <dt>Trạng thái</dt><dd><Badge text={q.status} css={q.status === 'DONE' ? 'success' : q.status === 'FAILED' ? 'danger' : 'warning'} /></dd>
                      <dt>Số lần thử lại</dt><dd className="tnum">{q.retryCount}</dd>
                      <dt>Người tạo</dt><dd>{q.createdBy || '—'}</dd>
                      <dt>Thời gian tạo</dt><dd>{fmtDateTime(q.createdAtUtc)}</dd>
                      <dt>Thời gian xử lý</dt><dd>{fmtDateTime(q.processedAtUtc)}</dd>
                      <dt>Thông báo lỗi</dt><dd style={{ color: q.errorMessage ? 'var(--err)' : 'inherit' }}>{q.errorMessage || 'Không có lỗi'}</dd>
                    </dl>
                  </div>

                  <div className="card" style={{ marginBottom: 0 }}>
                    <h2 style={{ marginBottom: 10 }}>Payload JSON Đồng bộ</h2>
                    <pre
                      className="mono"
                      style={{
                        background: '#0f172a',
                        color: '#e2e8f0',
                        padding: 14,
                        borderRadius: 10,
                        margin: 0,
                        maxHeight: 280,
                        overflow: 'auto',
                        whiteSpace: 'pre-wrap',
                        wordBreak: 'break-word',
                        fontSize: 12
                      }}
                    >
                      {safePrettyJson(q.payloadJson)}
                    </pre>
                  </div>
                </div>

                <div className="card" style={{ padding: 0 }}>
                  <div className="card-header" style={{ padding: '12px 16px', margin: 0 }}>
                    <h3 className="card-title">Lịch sử Batch ELTS liên quan gần đây ({queDetail.relatedLogs.length})</h3>
                  </div>
                  <div className="table-wrap">
                    <table data-no-row-detail="true">
                      <thead><tr><th>Mã Batch</th><th>Loại</th><th>Bảng đích</th><th className="right">Thành công</th><th>Trạng thái</th><th>Thời gian</th><th className="right">Chi tiết</th></tr></thead>
                      <tbody>
                        {queDetail.relatedLogs.slice(0, 10).map(l => (
                          <tr key={l.id} className="clickable" onClick={() => navigate(`/enterprise-ops/elts/${encodeURIComponent(l.syncBatchNo)}`)}>
                            <td className="mono"><b>{l.syncBatchNo}</b></td>
                            <td><Badge text={l.syncType} css="primary" /></td>
                            <td className="mono">{l.targetEntity}</td>
                            <td className="right tnum">{fmtNum(l.successCount)}</td>
                            <td><Badge text={l.status} css="success" /></td>
                            <td>{fmtDateTime(l.syncedAtUtc)}</td>
                            <td className="right" onClick={e => e.stopPropagation()}>
                              <Link to={`/enterprise-ops/elts/${encodeURIComponent(l.syncBatchNo)}`} className="btn xs ghost">Chi tiết</Link>
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </div>
              </>
            )
          })()}

          {/* ── 4. ELTS BATCH LOG DETAIL ── */}
          {resolvedType === 'elts' && eltsDetail?.log && (() => {
            const l = eltsDetail.log
            return (
              <>
                <div className="kpi-grid" style={{ marginBottom: 14 }}>
                  <div className="kpi"><div className="kpi-label">Mã Batch ELTS</div><div className="kpi-val mono" style={{ fontSize: 16 }}>{l.syncBatchNo}</div></div>
                  <div className="kpi"><div className="kpi-label">Tổng bản ghi xử lý</div><div className="kpi-val tnum">{fmtNum(l.recordCount)}</div></div>
                  <div className="kpi"><div className="kpi-label">Thành công / Lỗi</div><div className="kpi-val tnum"><span style={{ color: 'var(--ok)' }}>{fmtNum(l.successCount)}</span> / <span style={{ color: l.errorCount > 0 ? 'var(--err)' : 'inherit' }}>{fmtNum(l.errorCount)}</span></div></div>
                  <div className="kpi"><div className="kpi-label">Thời điểm đồng bộ</div><div className="kpi-val" style={{ fontSize: 15 }}>{fmtDateTime(l.syncedAtUtc)}</div></div>
                </div>

                <div className="grid-2" style={{ marginBottom: 14 }}>
                  <div className="card" style={{ marginBottom: 0 }}>
                    <h2 style={{ marginBottom: 12 }}>Chi tiết Lô Đồng bộ ELTS</h2>
                    <dl className="dl" style={{ marginBottom: 0 }}>
                      <dt>Batch No</dt><dd className="mono"><b>{l.syncBatchNo}</b></dd>
                      <dt>Loại đồng bộ</dt><dd><Badge text={l.syncType} css="primary" /></dd>
                      <dt>Bảng đích</dt><dd className="mono">{l.targetEntity}</dd>
                      <dt>Trạng thái</dt><dd><Badge text={l.status} css={l.status === 'SUCCESS' ? 'success' : 'danger'} /></dd>
                      <dt>Người kích hoạt</dt><dd>{l.triggeredBy}</dd>
                      <dt>Thời gian UTC</dt><dd>{fmtDateTime(l.syncedAtUtc)}</dd>
                      <dt>Chi tiết lỗi</dt><dd style={{ color: l.errorDetail ? 'var(--err)' : 'inherit' }}>{l.errorDetail || 'Không ghi nhận lỗi'}</dd>
                    </dl>
                  </div>

                  <div className="card" style={{ marginBottom: 0 }}>
                    <h2 style={{ marginBottom: 12 }}>Trạng thái Chỉ mục ELTS hiện tại</h2>
                    {eltsDetail.eltsStatus ? (
                      <dl className="dl" style={{ marginBottom: 0 }}>
                        <dt>VerifiedID Indexed</dt><dd className="tnum"><b>{fmtNum(eltsDetail.eltsStatus.verifiedCount)}</b></dd>
                        <dt>TraceEvents Indexed</dt><dd className="tnum"><b>{fmtNum(eltsDetail.eltsStatus.eventCount)}</b></dd>
                        <dt>MapIDInBox Active</dt><dd className="tnum"><b>{fmtNum(eltsDetail.eltsStatus.boxCount)}</b></dd>
                      </dl>
                    ) : <div className="muted">Chưa có dữ liệu trạng thái ELTS.</div>}
                  </div>
                </div>
              </>
            )
          })()}

          {/* ── 5. MST NNT DETAIL ── */}
          {resolvedType === 'nnt' && nntDetail?.item && nntEdit && (() => {
            const n = nntDetail.item
            return (
              <>
                <div className="kpi-grid" style={{ marginBottom: 14 }}>
                  <div className="kpi"><div className="kpi-label">Mã số thuế (MST)</div><div className="kpi-val mono" style={{ fontSize: 18 }}>{n.mst}</div></div>
                  <div className="kpi"><div className="kpi-label">Mã định danh GLN</div><div className="kpi-val mono" style={{ fontSize: 17 }}>{n.gln || '—'}</div></div>
                  <div className="kpi"><div className="kpi-label">Bản quyền OSInos</div><div className="kpi-val tnum">{nntDetail.licenses.length}</div></div>
                  <div className="kpi"><div className="kpi-label">Đơn hàng gia hạn</div><div className="kpi-val tnum">{nntDetail.orders.length}</div></div>
                </div>

                <div className="grid-2" style={{ marginBottom: 14 }}>
                  <div className="card" style={{ marginBottom: 0 }}>
                    <h2 style={{ marginBottom: 12 }}>Hồ sơ Pháp lý Doanh nghiệp / NNT</h2>
                    <dl className="dl" style={{ marginBottom: 0 }}>
                      <dt>Mã số thuế</dt><dd className="mono"><b>{n.mst}</b></dd>
                      <dt>Tên đầy đủ</dt><dd><b>{n.nntFullName}</b></dd>
                      <dt>NetworkID / DLCode</dt><dd className="mono">{n.networkID || '—'} / {n.dlCode || '—'}</dd>
                      <dt>Loại hình / Đại lý</dt><dd>{n.bizType} · {n.dealerType}</dd>
                      <dt>Đại diện pháp luật</dt><dd>{n.presentBy || '—'}</dd>
                      <dt>Liên hệ</dt><dd>{n.contactName || '—'} · {n.contactPhone || n.nntPhone || ''} {n.contactEmail ? `· ${n.contactEmail}` : ''}</dd>
                      <dt>Địa chỉ</dt><dd>{n.nntAddress || '—'}</dd>
                      <dt>Trạng thái đăng ký</dt><dd><Badge text={n.registerStatus} css={n.registerStatus === 'APPROVED' ? 'success' : 'warning'} /></dd>
                    </dl>
                  </div>

                  <div className="card" style={{ marginBottom: 0 }}>
                    <h2 style={{ marginBottom: 12 }}>Cập nhật thông tin NNT</h2>
                    <form
                      onSubmit={(e) => {
                        e.preventDefault()
                        runAction(() => api.updateMstNnt(n.mst, nntEdit))
                      }}
                      className="form-grid"
                    >
                      <Field label="Tên đầy đủ NNT *">
                        <input required value={nntEdit.nntFullName || ''} onChange={e => setNntEdit({ ...nntEdit, nntFullName: e.target.value })} />
                      </Field>
                      <Field label="GLN">
                        <input value={nntEdit.gln || ''} onChange={e => setNntEdit({ ...nntEdit, gln: e.target.value })} />
                      </Field>
                      <Field label="Người đại diện PL">
                        <input value={nntEdit.presentBy || ''} onChange={e => setNntEdit({ ...nntEdit, presentBy: e.target.value })} />
                      </Field>
                      <Field label="Điện thoại liên hệ">
                        <input value={nntEdit.contactPhone || ''} onChange={e => setNntEdit({ ...nntEdit, contactPhone: e.target.value })} />
                      </Field>
                      <Field label="Địa chỉ" style={{ gridColumn: '1 / -1' }}>
                        <input value={nntEdit.nntAddress || ''} onChange={e => setNntEdit({ ...nntEdit, nntAddress: e.target.value })} />
                      </Field>
                      <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                        <button type="submit" className="btn sm" disabled={busy}>Lưu cập nhật NNT</button>
                      </div>
                    </form>
                  </div>
                </div>

                <div className="grid-2">
                  <div className="card" style={{ padding: 0 }}>
                    <div className="card-header" style={{ padding: '12px 16px', margin: 0 }}><h3 className="card-title">License gắn với MST {n.mst} ({nntDetail.licenses.length})</h3></div>
                    <div className="table-wrap">
                      <table data-no-row-detail="true">
                        <thead><tr><th>LicenseKey</th><th>Gói</th><th className="right">Quota</th><th>Trạng thái</th><th className="right">Chi tiết</th></tr></thead>
                        <tbody>
                          {nntDetail.licenses.map(l => (
                            <tr key={l.id} className="clickable" onClick={() => navigate(`/enterprise-ops/license/${encodeURIComponent(l.licenseKey)}`)}>
                              <td className="mono"><b>{l.licenseKey}</b></td>
                              <td className="mono">{l.packageCode}</td>
                              <td className="right tnum">{fmtNum(l.totalQuota)} / {fmtNum(l.usedQuota)}</td>
                              <td><Badge text={l.status} css="success" /></td>
                              <td className="right" onClick={e => e.stopPropagation()}><Link to={`/enterprise-ops/license/${encodeURIComponent(l.licenseKey)}`} className="btn xs ghost">Mở →</Link></td>
                            </tr>
                          ))}
                          {nntDetail.licenses.length === 0 && <tr><td colSpan={5} className="center muted" style={{ padding: 14 }}>Chưa có license cho MST này.</td></tr>}
                        </tbody>
                      </table>
                    </div>
                  </div>
                  <div className="card" style={{ padding: 0 }}>
                    <div className="card-header" style={{ padding: '12px 16px', margin: 0 }}><h3 className="card-title">Đơn hàng OSInos ({nntDetail.orders.length})</h3></div>
                    <div className="table-wrap">
                      <table data-no-row-detail="true">
                        <thead><tr><th>Mã đơn</th><th>Gói</th><th className="right">Tổng tiền</th><th>Trạng thái</th><th className="right">Chi tiết</th></tr></thead>
                        <tbody>
                          {nntDetail.orders.map(o => (
                            <tr key={o.id} className="clickable" onClick={() => navigate(`/enterprise-ops/order/${encodeURIComponent(o.orderNo)}`)}>
                              <td className="mono"><b>{o.orderNo}</b></td>
                              <td className="mono">{o.packageCode}</td>
                              <td className="right tnum">{fmtNum(o.totalAmount)} đ</td>
                              <td><Badge text={o.status} css={o.status === 'ACTIVATED' ? 'success' : 'warning'} /></td>
                              <td className="right" onClick={e => e.stopPropagation()}><Link to={`/enterprise-ops/order/${encodeURIComponent(o.orderNo)}`} className="btn xs ghost">Mở →</Link></td>
                            </tr>
                          ))}
                          {nntDetail.orders.length === 0 && <tr><td colSpan={5} className="center muted" style={{ padding: 14 }}>Chưa có đơn hàng gia hạn.</td></tr>}
                        </tbody>
                      </table>
                    </div>
                  </div>
                </div>
              </>
            )
          })()}

          {/* ── 6. OSINOS LICENSE DETAIL ── */}
          {resolvedType === 'license' && licenseDetail?.license && (() => {
            const lic = licenseDetail.license
            const pct = lic.totalQuota > 0 ? Math.min(100, Math.round((lic.usedQuota / lic.totalQuota) * 100)) : 0
            return (
              <>
                <div className="kpi-grid" style={{ marginBottom: 14 }}>
                  <div className="kpi"><div className="kpi-label">License Key</div><div className="kpi-val mono" style={{ fontSize: 16 }}>{lic.licenseKey}</div></div>
                  <div className="kpi"><div className="kpi-label">Gói bản quyền</div><div className="kpi-val mono" style={{ fontSize: 17 }}>{lic.packageCode}</div></div>
                  <div className="kpi">
                    <div className="kpi-label">Hạn mức Tem (Đã dùng / Tổng)</div>
                    <div className="kpi-val tnum">{fmtNum(lic.usedQuota)} / {fmtNum(lic.totalQuota)}</div>
                    <div className="kpi-sub"><span>Tỷ lệ sử dụng: <b>{pct}%</b></span></div>
                  </div>
                  <div className="kpi"><div className="kpi-label">Hiệu lực đến</div><div className="kpi-val" style={{ fontSize: 16 }}>{fmtDateTime(lic.endAtUtc)}</div></div>
                </div>

                <div className="grid-2" style={{ marginBottom: 14 }}>
                  <div className="card" style={{ marginBottom: 0 }}>
                    <h2 style={{ marginBottom: 12 }}>Thông số Bản quyền OSInos</h2>
                    <dl className="dl" style={{ marginBottom: 0 }}>
                      <dt>LicenseKey</dt><dd className="mono"><b>{lic.licenseKey}</b></dd>
                      <dt>Gói dịch vụ</dt><dd>{lic.packageCode} {licenseDetail.pkg ? `— ${licenseDetail.pkg.name}` : ''}</dd>
                      <dt>Mã số thuế (MST)</dt>
                      <dd className="mono">
                        <Link to={`/enterprise-ops/nnt/${encodeURIComponent(lic.mst)}`}>{lic.mst} (Xem hồ sơ NNT →)</Link>
                      </dd>
                      <dt>Đơn vị sử dụng</dt><dd>{lic.orgName || licenseDetail.nnt?.nntFullName || '—'}</dd>
                      <dt>Ngày bắt đầu</dt><dd>{fmtDateTime(lic.startAtUtc)}</dd>
                      <dt>Ngày hết hạn</dt><dd>{fmtDateTime(lic.endAtUtc)}</dd>
                      <dt>Trạng thái</dt><dd><Badge text={lic.status} css={lic.status === 'ACTIVE' ? 'success' : 'warning'} /></dd>
                    </dl>
                  </div>

                  <div className="card" style={{ marginBottom: 0, background: 'var(--brand-soft)', borderColor: 'var(--brand-border)' }}>
                    <h2 style={{ marginBottom: 12 }}>Điều chỉnh Hạn mức Quota &amp; Trạng thái</h2>
                    <form
                      onSubmit={(e) => {
                        e.preventDefault()
                        runAction(() => api.saveOsInosLicense({
                          licenseKey: lic.licenseKey,
                          packageCode: lic.packageCode,
                          mst: lic.mst,
                          orgName: lic.orgName,
                          totalQuota: Number(licQuotaEdit.totalQuota) || lic.totalQuota,
                          usedQuota: lic.usedQuota,
                          status: licQuotaEdit.status
                        }))
                      }}
                      className="form-grid"
                    >
                      <Field label="Tổng Quota tem cấp phép">
                        <input type="number" min="0" value={licQuotaEdit.totalQuota} onChange={e => setLicQuotaEdit({ ...licQuotaEdit, totalQuota: e.target.value })} />
                      </Field>
                      <Field label="Trạng thái License">
                        <select value={licQuotaEdit.status} onChange={e => setLicQuotaEdit({ ...licQuotaEdit, status: e.target.value })}>
                          <option value="ACTIVE">Đang hoạt động</option>
                          <option value="SUSPENDED">Tạm ngưng</option>
                          <option value="EXPIRED">Hết hạn</option>
                        </select>
                      </Field>
                      <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end' }}>
                        <button type="submit" className="btn sm" disabled={busy}>Lưu thay đổi License</button>
                      </div>
                    </form>
                  </div>
                </div>
              </>
            )
          })()}

          {/* ── 7. OSINOS ORDER DETAIL ── */}
          {resolvedType === 'order' && orderDetail?.order && (() => {
            const ord = orderDetail.order
            const stepIdx = ord.status === 'ACTIVATED' ? 2 : ord.status === 'PAID' ? 1 : 0
            return (
              <>
                <div className="card" style={{ padding: '14px 18px', marginBottom: 14 }}>
                  <WorkflowStepper
                    steps={['Tạo đơn gia hạn (PENDING)', 'Thanh toán xác nhận (PAID)', 'Kích hoạt & Cấp Quota (ACTIVATED)']}
                    currentIdx={stepIdx}
                  />
                </div>
                <div className="kpi-grid" style={{ marginBottom: 14 }}>
                  <div className="kpi"><div className="kpi-label">Mã đơn hàng</div><div className="kpi-val mono" style={{ fontSize: 17 }}>{ord.orderNo}</div></div>
                  <div className="kpi"><div className="kpi-label">Gói cước × SL</div><div className="kpi-val mono" style={{ fontSize: 17 }}>{ord.packageCode} × {ord.qty}</div></div>
                  <div className="kpi"><div className="kpi-label">Tổng thanh toán</div><div className="kpi-val tnum">{fmtNum(ord.totalAmount)} đ</div></div>
                  <div className="kpi"><div className="kpi-label">Kích hoạt lúc</div><div className="kpi-val" style={{ fontSize: 15 }}>{fmtDateTime(ord.activatedAtUtc)}</div></div>
                </div>
                <div className="grid-2">
                  <div className="card">
                    <h2 style={{ marginBottom: 12 }}>Chi tiết Đơn hàng Bản quyền</h2>
                    <dl className="dl" style={{ marginBottom: 0 }}>
                      <dt>Mã đơn hàng</dt><dd className="mono"><b>{ord.orderNo}</b></dd>
                      <dt>Gói cước</dt><dd>{ord.packageCode} {orderDetail.pkg ? `— ${orderDetail.pkg.name} (Quota ${fmtNum(orderDetail.pkg.stampQuota)})` : ''}</dd>
                      <dt>Số lượng</dt><dd className="tnum">{ord.qty}</dd>
                      <dt>Mã giảm giá</dt><dd className="mono">{ord.discountCode || '—'}</dd>
                      <dt>Tổng tiền</dt><dd className="tnum"><b>{fmtNum(ord.totalAmount)} VNĐ</b></dd>
                      <dt>Ngày tạo</dt><dd>{fmtDateTime(ord.createdAtUtc)}</dd>
                      <dt>Ghi chú</dt><dd>{ord.remark || '—'}</dd>
                    </dl>
                  </div>
                  <div className="card">
                    <h2 style={{ marginBottom: 12 }}>Đơn vị thụ hưởng &amp; License liên kết</h2>
                    <dl className="dl" style={{ marginBottom: 0 }}>
                      <dt>MST Đơn vị</dt>
                      <dd className="mono"><Link to={`/enterprise-ops/nnt/${encodeURIComponent(ord.mst)}`}>{ord.mst} (Xem NNT →)</Link></dd>
                      <dt>Tên Doanh nghiệp</dt><dd>{orderDetail.nnt?.nntFullName || '—'}</dd>
                      <dt>License đích</dt>
                      <dd className="mono">
                        {orderDetail.license ? (
                          <Link to={`/enterprise-ops/license/${encodeURIComponent(orderDetail.license.licenseKey)}`}>
                            {orderDetail.license.licenseKey} (Quota {fmtNum(orderDetail.license.totalQuota)} →)
                          </Link>
                        ) : 'Sẽ tự cấp mới khi kích hoạt'}
                      </dd>
                    </dl>
                  </div>
                </div>
              </>
            )
          })()}

          {/* ── 8. REPORTSERVER INVOICE DETAIL ── */}
          {resolvedType === 'invoice' && invoiceDetail && (
            <div className="card">
              <h2 style={{ marginBottom: 12 }}>Chi tiết Chứng từ / Hóa đơn Tổng hợp (ReportServer)</h2>
              <dl className="dl">
                <dt>Số chứng từ</dt><dd className="mono"><b>{invoiceDetail.invoiceNo}</b></dd>
                <dt>Loại chứng từ</dt><dd><Badge text={invoiceDetail.sourceType} css="info" /></dd>
                <dt>Đối tượng tham chiếu</dt><dd className="mono">{invoiceDetail.refCode || '—'}</dd>
                <dt>Kho / Gói</dt><dd className="mono">{invoiceDetail.invCode || '—'}</dd>
                <dt>Trạng thái</dt><dd><Badge text={invoiceDetail.status} css="success" /></dd>
                <dt>Ngày phát sinh</dt><dd>{invoiceDetail.issuedAt || '—'}</dd>
                <dt>Ghi chú</dt><dd>{invoiceDetail.remark || '—'}</dd>
              </dl>
              <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                {String(invoiceDetail.sourceType || '').toUpperCase().includes('IN') && !String(invoiceDetail.sourceType || '').toUpperCase().includes('OSINOS') && (
                  <Link to={`/inv-in-fg/${encodeURIComponent(invoiceDetail.invoiceNo)}`} className="btn sm">Mở Phiếu Nhập kho FG →</Link>
                )}
                {String(invoiceDetail.sourceType || '').toUpperCase().includes('OUT') && (
                  <Link to={`/inv-out-fg/${encodeURIComponent(invoiceDetail.invoiceNo)}`} className="btn sm">Mở Phiếu Xuất kho FG →</Link>
                )}
                {String(invoiceDetail.sourceType || '').toUpperCase().includes('LIC') && (
                  <Link to={`/enterprise-ops/order/${encodeURIComponent(invoiceDetail.invoiceNo)}`} className="btn sm">Mở Đơn hàng Bản quyền →</Link>
                )}
              </div>
            </div>
          )}

          {/* ── 9. REPORTSERVER BALANCE DETAIL ── */}
          {resolvedType === 'balance' && balanceDetail?.row && (() => {
            const b = balanceDetail.row
            return (
              <>
                <div className="kpi-grid" style={{ marginBottom: 14 }}>
                  <div className="kpi"><div className="kpi-label">Kho / Sản phẩm</div><div className="kpi-val mono" style={{ fontSize: 17 }}>{b.invCode} · {b.partCode}</div></div>
                  <div className="kpi"><div className="kpi-label">Tổng tồn OK</div><div className="kpi-val tnum">{fmtNum(b.qtyTotalOK)}</div></div>
                  <div className="kpi"><div className="kpi-label">Khả dụng OK</div><div className="kpi-val tnum" style={{ color: 'var(--ok)' }}>{fmtNum(b.qtyAvailOK)}</div></div>
                  <div className="kpi"><div className="kpi-label">Tổng hàng NG</div><div className="kpi-val tnum" style={{ color: (b.qtyTotalNG || 0) > 0 ? 'var(--err)' : 'inherit' }}>{fmtNum(b.qtyTotalNG)}</div></div>
                </div>

                <div className="card" style={{ padding: 0 }}>
                  <div className="card-header" style={{ padding: '12px 16px', margin: 0 }}>
                    <h3 className="card-title">Tem VerifiedID thuộc {b.invCode} / {b.partCode} ({balanceDetail.verifiedIds.length})</h3>
                  </div>
                  <div className="table-wrap">
                    <table data-no-row-detail="true">
                      <thead><tr><th>IDNo</th><th>PIN</th><th>Số lô</th><th>Hộp / Thùng</th><th className="right">Lượt quét</th><th>Trạng thái</th><th className="right">Chi tiết</th></tr></thead>
                      <tbody>
                        {balanceDetail.verifiedIds.map(v => (
                          <tr key={v.id} className="clickable" onClick={() => navigate(`/enterprise-ops/verified/${encodeURIComponent(v.idNo)}`)}>
                            <td className="mono"><b>{v.idNo}</b></td>
                            <td className="mono">{v.pin}</td>
                            <td className="mono">{v.productionLotNo || '—'}</td>
                            <td className="mono">{v.boxNo || '—'} / {v.canNo || '—'}</td>
                            <td className="right tnum">{v.scanCount}</td>
                            <td><Badge text={v.flagRecall === '1' ? 'THU HỒI' : v.flagSales === '1' ? 'ĐÃ BÁN' : 'HIỆU LỰC'} css={v.flagRecall === '1' ? 'danger' : v.flagSales === '1' ? 'info' : 'success'} /></td>
                            <td className="right" onClick={e => e.stopPropagation()}><Link to={`/enterprise-ops/verified/${encodeURIComponent(v.idNo)}`} className="btn xs ghost">Chi tiết</Link></td>
                          </tr>
                        ))}
                        {balanceDetail.verifiedIds.length === 0 && <tr><td colSpan={7} className="center muted" style={{ padding: 14 }}>Chưa có tem VerifiedID cho SKU này tại kho {b.invCode}.</td></tr>}
                      </tbody>
                    </table>
                  </div>
                </div>
              </>
            )
          })()}
        </>
      )}
    </div>
  )
}

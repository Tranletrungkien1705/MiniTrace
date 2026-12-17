import React, { useCallback, useEffect, useState } from 'react'
import { useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { api, fmtNum } from '../api'
import { Badge, ExportButtons, Field, Flash, PickerInput, PickerModal } from '../components/Ui'

const statusCss = (s) => (s === 'APPROVE' ? 'success' : s === 'PENDING' ? 'warning' : s === 'CANCEL' ? 'danger' : 'secondary')

export default function InventoryFgDetailPage({ mode = 'in' }) {
  const { docNo } = useParams()
  const [searchParams] = useSearchParams()
  const navigate = useNavigate()
  const isIn = mode === 'in'
  const isNew = !docNo || docNo === 'new'
  const listPath = isIn ? '/inv-in' : '/inv-out'

  const [tab, setTab] = useState('doc') // doc | trace
  const [outMode, setOutMode] = useState(() => (searchParams.get('type') === 'noserial' ? 'noserial' : 'serial'))
  const [doc, setDoc] = useState(null)
  const [parts, setParts] = useState([])
  const [invs, setInvs] = useState([])
  const [dealers, setDealers] = useState([])
  const [agents, setAgents] = useState([])
  const [availSerials, setAvailSerials] = useState([])
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [flash, setFlash] = useState(null)

  // Editable / Create form state
  const today = new Date().toISOString().slice(0, 10)
  const [invCode, setInvCode] = useState('HUNGYEN')
  const [dlCode, setDlCode] = useState('HUNGYEN')
  const [initStatus, setInitStatus] = useState('PENDING')
  const [remark, setRemark] = useState('')
  const [lines, setLines] = useState([{ partCode: 'SV-VG111', qty: 5, productionDate: today }])

  // OutFG Serial create state
  const [serialPartCode, setSerialPartCode] = useState('SV-VG111')
  const [serialAgentCode, setSerialAgentCode] = useState('DL-HN01')
  const [serialText, setSerialText] = useState('')

  // Pickers
  const [picker, setPicker] = useState(null) // number | 'inv' | 'dl' | 'part' | 'agent' | 'serials'

  const loadAll = useCallback(async () => {
    setLoading(true)
    try {
      const [pRes, iRes, dRes, aRes, sRes] = await Promise.all([
        api.listMstParts({ pageSize: 200 }).catch(() => ({ data: { items: [] } })),
        api.mstInventories().catch(() => ({ data: [] })),
        api.listMstDealers({ pageSize: 200 }).catch(() => ({ data: { items: [] } })),
        api.mstAgents().catch(() => ({ data: [] })),
        api.serialBalances({}).catch(() => ({ data: [] }))
      ])
      const pList = pRes.data?.items || []
      const iList = iRes.data || []
      const dList = dRes.data?.items || []
      const aList = aRes.data || []
      setParts(pList)
      setInvs(iList)
      setDealers(dList)
      setAgents(aList)
      setAvailSerials((sRes.data || []).filter((x) => x.flagSales !== '1'))

      if (isNew) {
        setDoc(null)
        setInvCode(iList[0]?.invCode || 'HUNGYEN')
        setDlCode(dList[0]?.dlCode || 'HUNGYEN')
        setSerialPartCode(pList[0]?.partCode || 'SV-VG111')
        setSerialAgentCode(aList[0]?.agentCode || 'DL-HN01')
        setLines([{ partCode: pList[0]?.partCode || 'SV-VG111', qty: isIn ? 5 : 2, productionDate: today }])
      } else {
        const res = isIn ? await api.getInvInFG(docNo) : await api.getInvOutFG(docNo)
        const d = res.data
        setDoc(d)
        setInvCode(d.invCode || '')
        setDlCode(d.dlCode || '')
        setRemark(d.remark || '')
        setLines((d.details || []).map((x) => ({
          partCode: x.partCode,
          partName: x.partName,
          qty: x.qty,
          productionDate: x.productionDate || today,
          statusDtl: x.statusDtl
        })))
      }
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }, [isIn, isNew, docNo, today])

  useEffect(() => { loadAll() }, [loadAll])

  const docStatus = isIn ? doc?.iF_InvInFGStatus : doc?.iF_InvOutFGStatus
  const isPending = isNew || docStatus === 'PENDING'
  const currentDocNo = isIn ? doc?.iF_InvInFGNo : doc?.iF_InvOutFGNo
  const totalQty = lines.reduce((s, l) => s + (Number(l.qty) || 0), 0)

  const updLine = (idx, patch) => setLines(prev => prev.map((r, i) => (i === idx ? { ...r, ...patch } : r)))

  const handleCreate = async () => {
    setBusy(true)
    setFlash(null)
    try {
      if (isIn) {
        if (lines.length === 0 || lines.some((l) => !l.partCode || Number(l.qty) <= 0)) {
          throw new Error('Mỗi dòng chi tiết cần Mã sản phẩm và Số lượng > 0.')
        }
        const r = await api.createInvInFG({
          invCode,
          dlCode,
          formInType: 'MANUAL',
          iF_InvInFGStatus: initStatus,
          remark,
          createBySv: 'admin',
          details: lines.map((l) => ({ partCode: l.partCode, qty: Number(l.qty), productionDate: l.productionDate }))
        })
        setFlash({ ok: true, text: `Đã tạo phiếu nhập ${r.data.iF_InvInFGNo} (${r.data.iF_InvInFGStatus}).` })
        navigate(`/inv-in-fg/${encodeURIComponent(r.data.iF_InvInFGNo)}`, { replace: true })
      } else if (outMode === 'serial') {
        const serialNos = serialText.split(/\r?\n/).map((s) => s.trim()).filter(Boolean)
        const r = await api.createInvOutFGSerial({
          partCode: serialPartCode,
          agentCode: serialAgentCode,
          invCode,
          remark,
          serialNos,
          createBySv: 'admin'
        })
        setFlash({ ok: true, text: `Đã xuất kho ${r.data.iF_InvOutFGNo} (${r.data.serialCount} serial → ${serialAgentCode}).` })
        navigate(`/inv-out-fg/${encodeURIComponent(r.data.iF_InvOutFGNo)}`, { replace: true })
      } else {
        if (lines.length === 0 || lines.some((l) => !l.partCode || Number(l.qty) <= 0)) {
          throw new Error('Mỗi dòng xuất cần Mã sản phẩm và Số lượng > 0.')
        }
        const r = await api.createInvOutFGNoSerial({
          invCode,
          formOutType: 'KHONGMAVACH',
          remark,
          actor: 'admin',
          details: lines.map((l) => ({ partCode: l.partCode, qty: Number(l.qty) }))
        })
        setFlash({ ok: true, text: `Đã tạo phiếu xuất Không mã vạch ${r.data.iF_InvOutFGNo} (PENDING).` })
        navigate(`/inv-out-fg/${encodeURIComponent(r.data.iF_InvOutFGNo)}`, { replace: true })
      }
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const handleSaveEdit = async () => {
    if (!currentDocNo) return
    setBusy(true)
    setFlash(null)
    try {
      const r = isIn
        ? await api.updateInvInFG(currentDocNo, {
            remark,
            invCode,
            actor: 'admin',
            details: lines.map((d) => ({ partCode: d.partCode, qty: Number(d.qty), productionDate: d.productionDate }))
          })
        : await api.updateInvOutFG(currentDocNo, {
            remark,
            invCode,
            actor: 'admin',
            details: lines.map((d) => ({ partCode: d.partCode, qty: Number(d.qty) }))
          })
      setFlash({ ok: true, text: r.data.msg || 'Đã lưu cập nhật phiếu kho.' })
      await loadAll()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const handleApprove = async () => {
    if (!currentDocNo) return
    setBusy(true)
    try {
      const r = isIn ? await api.approveInvInFG(currentDocNo) : await api.approveInvOutFG(currentDocNo)
      setFlash({ ok: true, text: r.data.msg || 'Đã duyệt phiếu thành công!' })
      await loadAll()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const handleDelete = async () => {
    if (!currentDocNo || !window.confirm(`Xóa phiếu ${currentDocNo}?`)) return
    setBusy(true)
    try {
      if (isIn) await api.deleteInvInFG(currentDocNo)
      else await api.deleteInvOutFG(currentDocNo)
      navigate(listPath)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const syncToTrace = async () => {
    const first = lines[0]
    if (!first || !currentDocNo) return
    setBusy(true)
    try {
      const r = await api.extWhEvent({
        product: first.partName || first.partCode,
        lotNo: currentDocNo,
        stage: isIn ? 3 : 4,
        location: `Kho ${invCode}`,
        note: `Đồng bộ từ phiếu ${isIn ? 'nhập' : 'xuất'} kho ${currentDocNo}`
      })
      setFlash({ ok: true, text: `Đã ghi nhận sự kiện lên chuỗi Trace (Mã tra cứu: ${r.data.code}).` })
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  return (
    <div data-testid="inventory-fg-detail-page">
      <ExportButtons
        onError={(text) => setFlash({ ok: false, text })}
        getPayload={() => ({
          title: isIn ? `Phiếu nhập kho TP ${currentDocNo || 'Mới'}` : `Phiếu xuất kho TP ${currentDocNo || 'Mới'}`,
          fileName: `MiniTrace-${currentDocNo || (isIn ? 'InvInFG' : 'InvOutFG')}`,
          headers: isIn ? ['Mã SP', 'Tên SP', 'Số lượng', 'Ngày SX'] : ['Mã SP', 'Tên SP', 'Số lượng', 'Trạng thái'],
          rows: lines.map((d) => [d.partCode, d.partName || '', d.qty, isIn ? (d.productionDate || '') : (d.statusDtl || '')])
        })}
      />

      <div className="card" style={{ padding: '14px 18px', marginBottom: 14 }}>
        <div className="toolbar" style={{ marginBottom: 0, gap: 10 }}>
          <button type="button" className="btn ghost sm" onClick={() => navigate(listPath)}>
            ← {isIn ? 'Danh sách Phiếu nhập FG' : 'Danh sách Phiếu xuất FG'}
          </button>
          <div style={{ minWidth: 0, flex: '1 1 240px' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              <h1 style={{ margin: 0, fontSize: 19 }}>
                {isNew
                  ? (isIn ? 'Lập Phiếu nhập kho Thành phẩm FG mới' : 'Lập Phiếu xuất kho Thành phẩm FG mới')
                  : `${isIn ? 'Phiếu nhập kho' : 'Phiếu xuất kho'} ${currentDocNo}`}
              </h1>
              {!isNew && docStatus && <Badge text={docStatus} css={statusCss(docStatus)} />}
            </div>
            <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>
              {isNew
                ? 'Không gian chứng từ kho toàn trang · Chọn mã hàng, kho, serial và kiểm soát duyệt tồn'
                : `Kho: ${doc?.invCode || '—'} · Hình thức: ${(isIn ? doc?.formInType : doc?.formOutType) || '—'} · Người tạo: ${doc?.createBySv || '—'}`}
            </div>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            {isNew ? (
              <button type="button" className="btn" disabled={busy || loading} onClick={handleCreate} data-testid="btn-save-inv-fg">
                {busy ? 'Đang lưu…' : (isIn ? 'Lưu phiếu nhập' : outMode === 'serial' ? 'Lưu & Xuất kho Serial' : 'Lưu phiếu xuất PENDING')}
              </button>
            ) : (
              <>
                {isPending && (
                  <>
                    <button type="button" className="btn danger sm" disabled={busy} onClick={handleDelete}>Xóa phiếu</button>
                    <button type="button" className="btn ghost sm" disabled={busy} onClick={handleSaveEdit}>Lưu sửa</button>
                    <button type="button" className="btn success sm" disabled={busy} onClick={handleApprove} data-testid="btn-approve-fg">
                      {isIn ? 'Duyệt phiếu' : 'Duyệt & Trừ tồn kho'}
                    </button>
                  </>
                )}
              </>
            )}
          </div>
        </div>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {!loading && !isNew && doc && (
        <div className="kpi-grid" style={{ marginBottom: 14 }}>
          <div className="kpi"><div className="kpi-label">Số chứng từ</div><div className="kpi-val mono" style={{ fontSize: 18 }}>{currentDocNo}</div></div>
          <div className="kpi"><div className="kpi-label">Kho thực hiện</div><div className="kpi-val mono" style={{ fontSize: 18 }}>{doc.invCode || '—'}</div></div>
          <div className="kpi"><div className="kpi-label">Tổng số dòng / Tổng SL</div><div className="kpi-val tnum">{lines.length} dòng · {fmtNum(totalQty)}</div></div>
          <div className="kpi"><div className="kpi-label">Trạng thái duyệt</div><div className="kpi-val" style={{ fontSize: 18 }}>{docStatus}</div><div className="kpi-sub"><span>Duyệt: {doc.apprBy || 'Chưa duyệt'}</span></div></div>
        </div>
      )}

      {!isNew && (
        <div className="tabs">
          <button type="button" className={`tab-btn ${tab === 'doc' ? 'active' : ''}`} onClick={() => setTab('doc')}>
            1. Thông tin chứng từ &amp; Dòng hàng ({lines.length})
          </button>
          <button type="button" className={`tab-btn ${tab === 'trace' ? 'active' : ''}`} onClick={() => setTab('trace')}>
            2. Liên kết Truy xuất Trace &amp; Tồn kho Serial
          </button>
        </div>
      )}

      {isNew && !isIn && (
        <div className="tabs">
          <button type="button" className={`tab-btn ${outMode === 'serial' ? 'active' : ''}`} onClick={() => setOutMode('serial')}>
            1. Xuất theo Serial → Đại lý (APPROVE ngay)
          </button>
          <button type="button" className={`tab-btn ${outMode === 'noserial' ? 'active' : ''}`} onClick={() => setOutMode('noserial')}>
            2. Xuất Không mã vạch (PENDING chờ duyệt)
          </button>
        </div>
      )}

      {loading ? (
        <div className="card muted center" style={{ padding: 28 }}>Đang tải dữ liệu phiếu kho thành phẩm…</div>
      ) : (
        <>
          {(isNew || tab === 'doc') && (
            <>
              {isNew && !isIn && outMode === 'serial' ? (
                <div className="card">
                  <h2 style={{ marginBottom: 12 }}>Xuất kho theo Serial cho Đại lý (APPROVE)</h2>
                  <div className="grid-3">
                    <Field label="Mã sản phẩm (Popup Picker) *">
                      <PickerInput value={serialPartCode} onChange={setSerialPartCode} onOpenPicker={() => setPicker('part')} />
                    </Field>
                    <Field label="Đại lý nhận hàng (Popup Picker) *">
                      <PickerInput value={serialAgentCode} onChange={setSerialAgentCode} onOpenPicker={() => setPicker('agent')} />
                    </Field>
                    <Field label="Kho xuất">
                      <select value={invCode} onChange={(e) => setInvCode(e.target.value)}>
                        {invs.length > 0
                          ? invs.map((i) => <option key={i.invCode} value={i.invCode}>{i.invCode} — {i.invName}</option>)
                          : <option value={invCode || 'HUNGYEN'}>{invCode || 'HUNGYEN'}</option>}
                      </select>
                    </Field>
                  </div>
                  <Field label="Ghi chú" style={{ marginTop: 10 }}>
                    <input value={remark} onChange={(e) => setRemark(e.target.value)} placeholder="Ghi chú giao nhận đại lý…" />
                  </Field>
                  <div className="card-header-row" style={{ marginTop: 14 }}>
                    <h3 style={{ margin: 0 }}>Danh sách Serial xuất (mỗi dòng 1 mã Serial)</h3>
                    <button type="button" className="btn ghost sm" onClick={() => setPicker('serials')}>+ Chọn Serial từ tồn kho ({availSerials.length} sẵn sàng)…</button>
                  </div>
                  <textarea
                    rows={6}
                    className="mono"
                    value={serialText}
                    onChange={(e) => setSerialText(e.target.value)}
                    placeholder="Chọn từ Popup Serial tồn kho hoặc dán danh sách mã Serial…"
                  />
                </div>
              ) : (
                <>
                  <div className="card">
                    <h2 style={{ marginBottom: 12 }}>Thông tin chung chứng từ</h2>
                    <div className="grid-3">
                      <Field label={isIn ? 'Kho nhập *' : 'Kho xuất *'}>
                        {isPending ? (
                          <PickerInput value={invCode} onChange={setInvCode} onOpenPicker={() => setPicker('inv')} />
                        ) : (
                          <input value={invCode} disabled />
                        )}
                      </Field>
                      {isIn && (
                        <Field label="Đơn vị (Popup Picker)">
                          {isPending ? (
                            <PickerInput value={dlCode} onChange={setDlCode} onOpenPicker={() => setPicker('dl')} />
                          ) : (
                            <input value={dlCode} disabled />
                          )}
                        </Field>
                      )}
                      {isNew && isIn ? (
                        <Field label="Trạng thái khởi tạo">
                          <select value={initStatus} onChange={(e) => setInitStatus(e.target.value)}>
                            <option value="PENDING">PENDING (Chờ duyệt)</option>
                            <option value="APPROVE">APPROVE (Duyệt &amp; Cộng tồn ngay)</option>
                          </select>
                        </Field>
                      ) : (
                        <Field label="Hình thức / Người tạo">
                          <input value={`${(isIn ? doc?.formInType : doc?.formOutType) || (isIn ? 'MANUAL' : 'KHONGMAVACH')} · ${doc?.createBySv || 'admin'}`} disabled />
                        </Field>
                      )}
                    </div>
                    <Field label="Ghi chú phiếu kho" style={{ marginTop: 10 }}>
                      <input value={remark} disabled={!isPending} onChange={(e) => setRemark(e.target.value)} placeholder="Ghi chú chứng từ kho…" />
                    </Field>
                  </div>

                  <div className="card">
                    <div className="card-header-row">
                      <h2 style={{ margin: 0 }}>Danh sách chi tiết dòng hàng ({lines.length} dòng · Tổng {fmtNum(totalQty)})</h2>
                      {isPending && (
                        <button type="button" className="btn ghost sm" onClick={() => setLines([...lines, { partCode: '', qty: 1, productionDate: today }])}>
                          + Thêm dòng sản phẩm
                        </button>
                      )}
                    </div>
                    <div className="table-scroll">
                      <table>
                        <thead>
                          <tr>
                            <th style={{ width: 40 }}>#</th>
                            <th style={{ minWidth: 220 }}>Mã sản phẩm (PartCode)</th>
                            <th>Tên sản phẩm</th>
                            <th className="right" style={{ width: 120 }}>Số lượng</th>
                            <th>{isIn ? 'Ngày sản xuất' : 'Trạng thái dòng'}</th>
                            {isPending && <th style={{ width: 64 }}></th>}
                          </tr>
                        </thead>
                        <tbody>
                          {lines.map((l, idx) => (
                            <tr key={idx}>
                              <td>{idx + 1}</td>
                              <td className="mono">
                                {isPending ? (
                                  <PickerInput
                                    value={l.partCode}
                                    onChange={(v) => updLine(idx, { partCode: v })}
                                    onOpenPicker={() => setPicker(idx)}
                                    placeholder="Chọn mã SP…"
                                  />
                                ) : <b>{l.partCode}</b>}
                              </td>
                              <td>{l.partName || parts.find(x => x.partCode === l.partCode)?.partName || '—'}</td>
                              <td className="right tnum">
                                {isPending ? (
                                  <input type="number" min="1" style={{ textAlign: 'right' }} value={l.qty} onChange={(e) => updLine(idx, { qty: e.target.value })} />
                                ) : <b>{fmtNum(l.qty)}</b>}
                              </td>
                              <td>
                                {isIn ? (
                                  isPending ? (
                                    <input type="date" value={l.productionDate || today} onChange={(e) => updLine(idx, { productionDate: e.target.value })} />
                                  ) : (l.productionDate || '—')
                                ) : (l.statusDtl || '—')}
                              </td>
                              {isPending && (
                                <td className="right">
                                  {lines.length > 1 && (
                                    <button type="button" className="btn danger xs" onClick={() => setLines(lines.filter((_, i) => i !== idx))}>Xóa</button>
                                  )}
                                </td>
                              )}
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  </div>
                </>
              )}
            </>
          )}

          {!isNew && tab === 'trace' && doc && (
            <div className="card">
              <h2 style={{ marginBottom: 10 }}>Đồng bộ Chuỗi Truy xuất GS1 &amp; Đối soát Kho</h2>
              <p className="muted" style={{ marginTop: 0 }}>
                Chứng từ <b>{currentDocNo}</b> tại kho <b>{doc.invCode}</b> có thể ghi nhận tức thì vào hành trình 8 chặng truy xuất nguồn gốc và đối soát với tồn kho Serial / Báo cáo XNT.
              </p>
              <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap', marginTop: 12 }}>
                <button type="button" className="btn sm" disabled={busy} onClick={syncToTrace}>
                  Ghi nhận sự kiện lên chuỗi Trace
                </button>
                <button type="button" className="btn ghost sm" onClick={() => navigate('/serial-balance')}>
                  Mở Tồn kho Serial →
                </button>
                {isIn ? (
                  <button type="button" className="btn ghost sm" onClick={() => navigate('/inv-out-fg/new')}>
                    Lập phiếu Xuất kho TP →
                  </button>
                ) : (
                  <button type="button" className="btn ghost sm" onClick={() => navigate('/reports')}>
                    Xem Báo cáo XNT →
                  </button>
                )}
              </div>
            </div>
          )}
        </>
      )}

      {typeof picker === 'number' && (
        <PickerModal
          title="Chọn Sản phẩm"
          items={parts}
          rowKey={(p) => p.partCode}
          columns={[{ label: 'Mã SP', key: 'partCode', mono: true }, { label: 'Tên sản phẩm', key: 'partName' }, { label: 'Nhóm', key: 'pmType' }]}
          onSelect={(p) => { updLine(picker, { partCode: p.partCode, partName: p.partName }); setPicker(null) }}
          onClose={() => setPicker(null)}
        />
      )}
      {picker === 'inv' && (
        <PickerModal
          title="Chọn Kho hàng"
          items={invs}
          rowKey={(i) => i.invCode}
          columns={[{ label: 'Mã kho', key: 'invCode', mono: true }, { label: 'Tên kho', key: 'invName' }]}
          onSelect={(i) => { setInvCode(i.invCode); setPicker(null) }}
          onClose={() => setPicker(null)}
        />
      )}
      {picker === 'dl' && (
        <PickerModal
          title="Chọn Đơn vị"
          items={dealers}
          rowKey={(d) => d.dlCode}
          columns={[{ label: 'Mã ĐV', key: 'dlCode', mono: true }, { label: 'Tên đơn vị', key: 'dlName' }]}
          onSelect={(d) => { setDlCode(d.dlCode); setPicker(null) }}
          onClose={() => setPicker(null)}
        />
      )}
      {picker === 'part' && (
        <PickerModal
          title="Chọn Sản phẩm"
          items={parts}
          rowKey={(p) => p.partCode}
          columns={[{ label: 'Mã SP', key: 'partCode', mono: true }, { label: 'Tên SP', key: 'partName' }]}
          onSelect={(p) => { setSerialPartCode(p.partCode); setPicker(null) }}
          onClose={() => setPicker(null)}
        />
      )}
      {picker === 'agent' && (
        <PickerModal
          title="Chọn Đại lý"
          items={agents}
          rowKey={(a) => a.agentCode}
          columns={[{ label: 'Mã ĐL', key: 'agentCode', mono: true }, { label: 'Tên ĐL', key: 'agentName' }]}
          onSelect={(a) => { setSerialAgentCode(a.agentCode); setPicker(null) }}
          onClose={() => setPicker(null)}
        />
      )}
      {picker === 'serials' && (
        <PickerModal
          title="Chọn Serial tồn kho chưa bán"
          items={availSerials}
          multi
          rowKey={(s) => s.serialNo_Actual}
          columns={[
            { label: 'Serial', key: 'serialNo_Actual', mono: true },
            { label: 'Mã SP', key: 'partCode', mono: true },
            { label: 'Kho', key: 'invCode', mono: true },
            { label: 'Thùng', key: 'canNo', mono: true }
          ]}
          onSelect={(picked) => {
            setSerialText(picked.map((x) => x.serialNo_Actual).join('\n'))
            if (picked[0]?.partCode) setSerialPartCode(picked[0].partCode)
            setPicker(null)
          }}
          onClose={() => setPicker(null)}
        />
      )}
    </div>
  )
}

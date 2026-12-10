import React, { useEffect, useMemo, useRef, useState } from 'react'
import { useNavigate, useSearchParams, Link } from 'react-router-dom'
import { api } from '../api'
import { Badge, DetailDrawer, ExportButtons, Field, Flash, Pagination, PickerInput, PickerModal, usePagination, ROW, openRowDetail } from '../components/Ui'
import { useVinaPageExport } from '../vinacore-ui/index.js'

export function SerialBalancePage() {
  const nav = useNavigate()
  const [rows, setRows] = useState([])
  const [parts, setParts] = useState([])
  const [agents, setAgents] = useState([])
  const [invs, setInvs] = useState([])
  const [filters, setFilters] = useState({ partCode: '', serialNo: '', boxNo: '', canNo: '', agentCode: '', invCode: '' })
  const [picker, setPicker] = useState(null) // 'part' | 'agent' | 'inv'
  const [detail, setDetail] = useState(null)
  const [recallReason, setRecallReason] = useState('')
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [flash, setFlash] = useState(null)

  const load = async (f = filters) => {
    setLoading(true)
    try {
      const [sRes, pRes, aRes, iRes] = await Promise.all([
        api.serialBalances(f),
        api.listMstParts({ pageSize: 200 }),
        api.mstAgents(),
        api.mstInventories()
      ])
      const list = sRes.data || []
      setRows(list)
      setParts(pRes.data?.items || [])
      setAgents(aRes.data || [])
      setInvs(iRes.data || [])
      if (detail) {
        const fresh = list.find((x) => x.id === detail.id)
        if (fresh) setDetail(fresh)
      }
      setErrSafe('')
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }

  const setErrSafe = (msg) => {
    if (msg) setFlash({ ok: false, text: msg })
  }

  useEffect(() => { load(filters) }, [])

  const openDetail = (s) => {
    setDetail(s)
    setRecallReason(s.recallReason || '')
  }

  const toggleRecall = async (recall) => {
    if (!detail) return
    setBusy(true)
    try {
      const r = await api.toggleSerialRecall(detail.id, {
        flagRecall: recall ? '1' : '0',
        recallReason: recall ? (recallReason || 'Tem/Sản phẩm thuộc diện kiểm tra & thu hồi.') : '',
        actor: 'admin'
      })
      setFlash({ ok: true, text: r.data.msg })
      setDetail(r.data.serial)
      await load(filters)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const pg = usePagination(rows, 15)

  const serialExportRef = useRef(null)
  serialExportRef.current = (isPdf) => ({
    title: 'Báo cáo Tồn kho Chi tiết Serial & Đóng gói',
    subtitle: `${rows.length} dòng · Kho: ${filters.invCode || 'Tất cả'}`,
    fileName: 'MiniTrace-TonKhoSerial',
    headers: ['Kho', 'Mã SP', 'Serial thực tế', 'Mã hộp', 'Mã thùng', 'Pallet SSCC', 'Đại lý', 'Trạng thái'],
    rows: (isPdf ? rows.slice(0, 200) : rows).map(r => [
      r.invCode, r.partCode, r.serialNo_Actual, r.boxNo || '—', r.canNo || '—',
      r.palletSSCC || '—', r.agentCode || '—',
      r.flagRecall === '1' ? 'Thu hồi' : r.flagSales === '1' ? 'Đã bán' : 'Tồn kho'
    ])
  })

  useVinaPageExport({
    onExcel: () => api.exportTableExcel(serialExportRef.current(false)).catch(e => setFlash({ ok: false, text: e.message })),
    onPdf: () => api.exportTablePdf(serialExportRef.current(true)).catch(e => setFlash({ ok: false, text: e.message }))
  }, [])

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Tồn kho chi tiết Serial &amp; Đóng gói</h1>
        <div className="sp" />
        <button type="button" className="btn ghost sm" onClick={() => { const empty = { partCode: '', serialNo: '', boxNo: '', canNo: '', agentCode: '', invCode: '' }; setFilters(empty); load(empty) }}>
          Xóa lọc
        </button>
        <button type="button" className="btn sm" onClick={() => load(filters)}>Tìm kiếm</button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="card">
        <div className="grid-3">
          <Field label="Mã sản phẩm">
            <PickerInput
              value={filters.partCode}
              onChange={(v) => setFilters({ ...filters, partCode: v })}
              onOpenPicker={() => setPicker('part')}
              placeholder="VD: SV-VG111"
            />
          </Field>
          <Field label="Số Serial">
            <input value={filters.serialNo} onChange={(e) => setFilters({ ...filters, serialNo: e.target.value })} placeholder="VD: VGC2026..." />
          </Field>
          <Field label="Mã hộp">
            <input value={filters.boxNo} onChange={(e) => setFilters({ ...filters, boxNo: e.target.value })} placeholder="VD: B0001" />
          </Field>
          <Field label="Mã thùng">
            <input value={filters.canNo} onChange={(e) => setFilters({ ...filters, canNo: e.target.value })} placeholder="VD: THU-2026" />
          </Field>
          <Field label="Đại lý">
            <PickerInput
              value={filters.agentCode}
              onChange={(v) => setFilters({ ...filters, agentCode: v })}
              onOpenPicker={() => setPicker('agent')}
              placeholder="VD: DL-HN01"
            />
          </Field>
          <Field label="Kho hàng">
            <PickerInput
              value={filters.invCode}
              onChange={(v) => setFilters({ ...filters, invCode: v })}
              onOpenPicker={() => setPicker('inv')}
              placeholder="VD: HUNGYEN"
            />
          </Field>
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th>Kho</th>
                <th>Mã SP</th>
                <th>Serial thực tế</th>
                <th>Mã hộp</th>
                <th>Mã thùng</th>
                <th>Pallet SSCC</th>
                <th>Đại lý</th>
                <th>Trạng thái</th>
                <th>Phiếu nhập / xuất</th>
                <th className="right">Chi tiết</th>
              </tr>
            </thead>
            <tbody>
              {loading && (
                <tr><td colSpan={10} className="muted center" style={{ padding: 20 }}>Đang tải tồn kho Serial…</td></tr>
              )}
              {!loading && pg.pagedRows.map((s) => (
                <tr key={s.id} className="clickable" onDoubleClick={() => openDetail(s)} onClick={() => openDetail(s)}>
                  <td className="mono">{s.invCode}</td>
                  <td className="mono"><b>{s.partCode}</b></td>
                  <td className="mono" style={{ maxWidth: 230, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={s.serialNo_Actual}>
                    {s.serialNo_Actual}
                  </td>
                  <td className="mono" style={{ maxWidth: 160, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={s.boxNo || ''}>
                    {s.boxNo || '—'}
                  </td>
                  <td className="mono">{s.canNo || '—'}</td>
                  <td className="mono">{s.palletSSCC || '—'}</td>
                  <td>{s.agentCode || '—'}</td>
                  <td>
                    <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
                      {s.flagRecall === '1' && <Badge text="Thu hồi" css="danger" />}
                      {s.flagSales === '1' ? <Badge text="Đã xuất bán" css="success" /> : <Badge text="Trong kho" css="info" />}
                      {s.flagBox === '1' && <Badge text="Hộp" css="primary" />}
                      {s.flagCan === '1' && <Badge text="Thùng" css="dark" />}
                    </div>
                  </td>
                  <td className="mono" style={{ fontSize: 12 }}>
                    {s.iF_InvInFGNo || '—'} / {s.iF_InvOutFGNo || '—'}
                  </td>
                  <td className="right">
                    <button type="button" className="btn xs ghost" onClick={(e) => { e.stopPropagation(); openDetail(s) }}>Chi tiết</button>
                  </td>
                </tr>
              ))}
              {!loading && pg.pagedRows.length === 0 && (
                <tr><td colSpan={10} className="muted center" style={{ padding: 20 }}>Không có serial phù hợp.</td></tr>
              )}
            </tbody>
          </table>
        </div>
        <Pagination page={pg.page} pageSize={pg.pageSize} totalCount={pg.totalCount} onPage={pg.setPage} onPageSize={pg.setPageSize} />
      </div>

      {detail && (
        <DetailDrawer
          title={`Chi tiết Tem Serial #${detail.id}`}
          subtitle={`${detail.partCode} · Kho ${detail.invCode}`}
          badge={detail.flagRecall === '1' ? <Badge text="Thu hồi" css="danger" /> : (detail.flagSales === '1' ? <Badge text="Đã xuất bán" css="success" /> : <Badge text="Trong kho" css="info" />)}
          onClose={() => setDetail(null)}
          wide
          footer={
            <>
              <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                <button type="button" className="btn ghost sm" onClick={() => { const code = detail.serialNo_Actual; setDetail(null); nav(`/trace?code=${encodeURIComponent(code)}`) }}>
                  Tra cứu nội bộ
                </button>
                <button type="button" className="btn ghost sm" onClick={() => { setDetail(null); nav('/pin-verify') }}>
                  Kiểm tra PIN &amp; BH
                </button>
                {detail.flagSales !== '1' && (
                  <button type="button" className="btn ghost sm" onClick={() => { setDetail(null); nav('/inv-out') }}>
                    Xuất kho Serial →
                  </button>
                )}
              </div>
              <Link to={`/trace?code=${encodeURIComponent(detail.serialNo_Actual)}`} className="btn sm" onClick={() => setDetail(null)}>
                Mở Cổng Công khai /trace ↗
              </Link>
            </>
          }
        >
          {detail.flagRecall === '1' && (
            <div className="recall-alert">
              <div className="recall-alert-title">CẢNH BÁO THU HỒI TEM SERIAL</div>
              <div>{detail.recallReason}</div>
              {detail.recalledAt && <div className="muted" style={{ fontSize: 12, marginTop: 4 }}>Cập nhật: {detail.recalledAt} · {detail.recalledBy || 'admin'}</div>}
            </div>
          )}

          <div className="section-t" style={{ marginTop: 0 }}>1. Định danh Tem &amp; Sản phẩm</div>
          <div className="grid-2">
            <dl className="dl">
              <dt>Serial thực tế</dt><dd className="mono">{detail.serialNo_Actual}</dd>
              <dt>Serial chuẩn</dt><dd className="mono">{detail.serialNo}</dd>
              <dt>Mã bí mật PIN</dt><dd className="mono">{detail.secretNo || '—'}</dd>
              <dt>Mã sản phẩm</dt><dd className="mono"><b>{detail.partCode}</b></dd>
              <dt>Nhóm vật liệu</dt><dd>{detail.pmType}</dd>
              <dt>Số lô SX</dt><dd className="mono">{detail.partLotNo || '—'}</dd>
              <dt>Ngày SX / Đóng gói</dt><dd>{detail.productionDate || '—'} / {detail.packageDate || '—'}</dd>
              <dt>Ngày kích hoạt BH</dt><dd>{detail.warrantyDateStart || 'Chưa kích hoạt'}</dd>
            </dl>
            <dl className="dl">
              <dt>Kho hiện tại</dt><dd className="mono">{detail.invCode}</dd>
              <dt>Kho gốc ban đầu</dt><dd className="mono">{detail.originalInvCode || '—'}</dd>
              <dt>Đơn vị (DLCode)</dt><dd className="mono">{detail.dlCode}</dd>
              <dt>Mã hộp (BoxNo)</dt><dd className="mono">{detail.boxNo || '—'}</dd>
              <dt>Mã thùng (CanNo)</dt><dd className="mono">{detail.canNo || '—'}</dd>
              <dt>Pallet SSCC-18</dt><dd className="mono">{detail.palletSSCC || '—'}</dd>
              <dt>Đại lý nhận</dt><dd className="mono">{detail.agentCode || '—'}</dd>
              <dt>Khóa / Lỗi NG</dt><dd>{detail.blockStatus} / {detail.flagNG}</dd>
              <dt>Map / UI</dt><dd>{detail.flagMap} / {detail.flagUI}</dd>
            </dl>
          </div>

          <div className="section-t">2. Chứng từ &amp; Quy trình Kho</div>
          <div className="grid-2">
            <dl className="dl">
              <dt>Phiếu nhập TP</dt><dd className="mono">{detail.formInType || '—'} · {detail.iF_InvInFGNo || '—'}</dd>
              <dt>Phiếu xuất TP</dt><dd className="mono">{detail.formOutType || '—'} · {detail.iF_InvOutFGNo || '—'}</dd>
              <dt>Cờ Hộp / Thùng / Bán</dt><dd>{detail.flagBox} / {detail.flagCan} / {detail.flagSales}</dd>
              <dt>Tham chiếu</dt><dd className="mono">{detail.refNo_Type || '—'} {detail.refNo_PK || ''}</dd>
            </dl>
            <dl className="dl">
              <dt>KCS / Kiểm tra</dt><dd>{detail.userKCS || '—'} / {detail.userCheckPart || '—'}</dd>
              <dt>Thao tác Hộp / Thùng</dt><dd>{detail.userBox || '—'} / {detail.userCan || '—'}</dd>
              <dt>Nhập / Đóng hộp</dt><dd className="mono" style={{ fontSize: 12 }}>{detail.invDTime || '—'} / {detail.boxDTime || '—'}</dd>
              <dt>Đóng thùng / Xuất</dt><dd className="mono" style={{ fontSize: 12 }}>{detail.canDTime || '—'} / {detail.outDTime || '—'}</dd>
            </dl>
          </div>

          <div className="section-t">3. Nhật ký Hệ thống</div>
          <dl className="dl">
            <dt>Người tạo / Nhập</dt><dd>{detail.createBy || '—'} · {detail.createBySv || '—'} ({detail.createDTimeSv || '—'})</dd>
            <dt>Người đóng / Xuất</dt><dd>{detail.invBy || '—'} · {detail.boxBy || '—'} · {detail.canBy || '—'} · {detail.outBy || '—'}</dd>
            <dt>Cập nhật cuối</dt><dd>{detail.logLUDTime || detail.luDTime || '—'} · {detail.logLUBy || detail.luBy || detail.updateBy || '—'}</dd>
          </dl>

          <div className="card" style={{ background: '#fffafa', borderColor: '#fecaca', marginBottom: 0 }}>
            <h3 style={{ margin: '0 0 8px', color: '#991b1b' }}>Quản lý Thu hồi &amp; Cách ly kho</h3>
            <Field label="Lý do thu hồi / khóa xuất kho">
              <input value={recallReason} onChange={(e) => setRecallReason(e.target.value)} placeholder="VD: Lỗi KCS cần thu hồi & khóa xuất kho…" />
            </Field>
            <div style={{ marginTop: 10, display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
              {detail.flagRecall === '1' ? (
                <button type="button" className="btn ghost sm" disabled={busy} onClick={() => toggleRecall(false)}>Gỡ thu hồi &amp; Mở khóa</button>
              ) : (
                <button type="button" className="btn danger sm" disabled={busy} onClick={() => toggleRecall(true)} data-testid="btn-recall-serial">
                  Thu hồi &amp; Khóa xuất kho
                </button>
              )}
            </div>
          </div>
        </DetailDrawer>
      )}

      {picker === 'part' && (
        <PickerModal
          title="Chọn Sản phẩm"
          items={parts}
          rowKey={(p) => p.partCode}
          columns={[
            { label: 'Mã SP', key: 'partCode', mono: true },
            { label: 'Tên SP', key: 'partName' },
            { label: 'Nhóm', key: 'pmType' },
            { label: 'Thương hiệu', key: 'brandCode' }
          ]}
          onSelect={(p) => { setFilters({ ...filters, partCode: p.partCode }); setPicker(null) }}
          onClose={() => setPicker(null)}
        />
      )}
      {picker === 'agent' && (
        <PickerModal
          title="Chọn Đại lý"
          items={agents}
          rowKey={(a) => a.agentCode}
          columns={[
            { label: 'Mã ĐL', key: 'agentCode', mono: true },
            { label: 'Tên đại lý', key: 'agentName' },
            { label: 'Địa chỉ', key: 'agentAddress' }
          ]}
          onSelect={(a) => { setFilters({ ...filters, agentCode: a.agentCode }); setPicker(null) }}
          onClose={() => setPicker(null)}
        />
      )}
      {picker === 'inv' && (
        <PickerModal
          title="Chọn Kho hàng"
          items={invs}
          rowKey={(i) => i.invCode}
          columns={[
            { label: 'Mã kho', key: 'invCode', mono: true },
            { label: 'Tên kho', key: 'invName' },
            { label: 'Loại', key: 'invType' }
          ]}
          onSelect={(i) => { setFilters({ ...filters, invCode: i.invCode }); setPicker(null) }}
          onClose={() => setPicker(null)}
        />
      )}
    </>
  )
}

const SCAN_MODES = [
  {
    id: 'part-box-can',
    label: 'SP + Serial + Hộp + Thùng',
    code: 'Quy trình 1',
    desc: 'Thứ tự quét Sen vòi rời: Mã SP -> Serial -> Mã Hộp -> Mã Thùng (THU|VGC...).',
    needs: ['userBox']
  },
  {
    id: 'serial-box-part',
    label: 'Serial + Hộp + SP',
    code: 'Quy trình 2',
    desc: 'Thứ tự quét: Mã SP -> Serial -> Mã Hộp (không cần Thùng).',
    needs: ['userBox']
  },
  {
    id: 'serial-can-part',
    label: 'Serial + Thùng + SP',
    code: 'Quy trình 3',
    desc: 'Thứ tự quét Sứ: Mã SP -> Serial -> Mã Thùng (THU|VGC...).',
    needs: ['userCan', 'userKCS']
  },
  {
    id: 'box-can',
    label: 'Hộp → Thùng',
    code: 'Quy trình 4',
    desc: 'Đóng hộp đã ghép thành thùng: Mã Hộp -> Mã Thùng (THU|VGC...).',
    needs: ['userCan', 'userKCS']
  },
  {
    id: 'serial-can',
    label: 'Serial → Thùng (bộ)',
    code: 'Quy trình 5',
    desc: 'Ghép serial đã gắn SP vào thùng: Serial -> Mã Thùng.',
    needs: ['userCan', 'userKCS']
  },
  {
    id: 'serial-part',
    label: 'Serial → SP (bộ)',
    code: 'Quy trình 6',
    desc: 'Gán serial thô với mã sản phẩm: Mã SP -> Serial.',
    needs: []
  },
  {
    id: 'out-inv',
    label: 'Xuất kho Sứ → ĐL',
    code: 'Quy trình 7',
    desc: 'Xuất kho Sứ theo Thùng: Mã Thùng -> Mã Đại lý (VD: DL-HN01).',
    needs: []
  },
  {
    id: 'out-inv-sv',
    label: 'Xuất kho Sen vòi → ĐL',
    code: 'Quy trình 8',
    desc: 'Xuất kho Sen vòi theo Thùng/Hộp: Mã Thùng hoặc Hộp -> Mã Đại lý.',
    needs: []
  },
  {
    id: 'out-inv-dc',
    label: 'Điều chuyển → HUNGYEN',
    code: 'Quy trình 9',
    desc: 'Xuất điều chuyển kho về trung tâm HUNGYEN: Mã Thùng -> HUNGYEN.',
    needs: []
  },
  {
    id: 'history',
    label: 'Lịch sử Quét & Ghép Tem',
    code: 'Nhật ký DB',
    desc: 'Tra cứu toàn bộ lịch sử quét & ghép nối Serial / Hộp / Thùng / Đại lý đã lưu DB.',
    needs: []
  }
]

export function SerialScanWorkspacePage() {
  const nav = useNavigate()
  const [searchParams, setSearchParams] = useSearchParams()
  const urlMode = searchParams.get('mode') || 'part-box-can'
  const [mode, setMode] = useState(SCAN_MODES.some((m) => m.id === urlMode) ? urlMode : 'part-box-can')
  const [rawText, setRawText] = useState('')
  const [userBox, setUserBox] = useState('kcs01')
  const [userCan, setUserCan] = useState('kcs01')
  const [userKCS, setUserKCS] = useState('kcs01')
  const [rows, setRows] = useState([])
  const [scanFilter, setScanFilter] = useState('')
  const [historyRows, setHistoryRows] = useState([])
  const [historyQ, setHistoryQ] = useState('')
  const [historyFlow, setHistoryFlow] = useState('')
  const [summary, setSummary] = useState(null)
  const [detailRow, setDetailRow] = useState(null)
  const [flash, setFlash] = useState(null)
  const [busy, setBusy] = useState(false)

  const curMode = SCAN_MODES.find((m) => m.id === mode) || SCAN_MODES[0]

  const loadHistory = async (flow = historyFlow, q = historyQ) => {
    try {
      const r = await api.serialMapHistory({ flowCode: flow, q })
      setHistoryRows(r.data?.items || [])
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  useEffect(() => {
    const valid = SCAN_MODES.some((m) => m.id === urlMode) ? urlMode : 'part-box-can'
    setMode(valid)
    setRows([])
    setSummary(null)
    if (valid === 'history') loadHistory()
  }, [urlMode])

  const changeMode = (id) => {
    setMode(id)
    setSearchParams({ mode: id })
    setRows([])
    setSummary(null)
    setFlash(null)
    if (id === 'history') loadHistory()
  }

  const filteredScanRows = useMemo(() => {
    const t = scanFilter.trim().toLowerCase()
    if (!t) return rows
    return rows.filter((r) => [r.partCode, r.serialNo_Actual, r.boxNo, r.canNo, r.agentCode, r.errMapCode].some((v) => String(v || '').toLowerCase().includes(t)))
  }, [rows, scanFilter])
  const pgScan = usePagination(filteredScanRows, 12)
  const pgHist = usePagination(historyRows, 15)

  const fillSample = async () => {
    try {
      const [secRes, boxRes, balRes] = await Promise.all([
        api.invSecrets(''),
        api.invBoxes(),
        api.serialBalances({})
      ])
      const secrets = secRes.data || []
      const boxes = boxRes.data || []
      const bals = balRes.data || []
      const usedSerials = new Set(bals.map((b) => (b.serialNo_Actual || '').toUpperCase()))
      const usedBoxes = new Set(bals.map((b) => (b.boxNo || '').toUpperCase()).filter(Boolean))
      const freeSer = secrets.find((s) => !usedSerials.has(s.serialNo_Actual.toUpperCase()))?.serialNo_Actual || 'http://pms.viglacera.vn/pi?qr=VGC20260015'
      const freeBox = boxes.find((b) => !usedBoxes.has(b.boxNo.toUpperCase()))?.boxNo || 'http://pms.viglacera.vn/BOX?QR=B0015'
      const ts = new Date().toISOString().slice(11, 19).replace(/:/g, '')
      const freeCan = `THU|VGC-${ts}`

      if (mode === 'part-box-can') setRawText(`SV-VG111\n${freeSer}\n${freeBox}\n${freeCan}`)
      else if (mode === 'serial-box-part') setRawText(`SV-VG111\n${freeSer}\n${freeBox}`)
      else if (mode === 'serial-can-part') setRawText(`SU-C108\n${freeSer}\n${freeCan}`)
      else if (mode === 'box-can') {
        const boxReady = bals.find((b) => b.flagBox === '1' && b.flagCan !== '1' && b.boxNo)?.boxNo || 'http://pms.viglacera.vn/BOX?QR=B0005'
        setRawText(`${boxReady}\n${freeCan}`)
      } else if (mode === 'serial-can') {
        const serReady = bals.find((b) => b.flagCan !== '1' && b.flagBox !== '1')?.serialNo_Actual || 'http://pms.viglacera.vn/pi?qr=VGC20260025'
        setRawText(`${serReady}\n${freeCan}`)
      } else if (mode === 'serial-part') setRawText(`SU-C108\n${freeSer}`)
      else if (mode === 'out-inv') {
        const canReady = bals.find((b) => b.flagSales !== '1' && b.flagCan === '1' && b.invCode === 'HUNGYEN' && b.canNo)?.canNo || 'THU-2026-0002'
        setRawText(`${canReady}\nDL-HN01`)
      } else if (mode === 'out-inv-sv') {
        const canOrBox = bals.find((b) => b.flagSales !== '1' && b.invCode === 'HUNGYEN' && (b.canNo || b.boxNo))
        setRawText(`${canOrBox?.canNo || canOrBox?.boxNo || 'THU-2026-0003'}\nDL-HCM02`)
      } else if (mode === 'out-inv-dc') {
        const dcCan = bals.find((b) => b.flagSales !== '1' && b.invCode !== 'HUNGYEN' && b.canNo)?.canNo || 'THU-TN-0001'
        setRawText(`${dcCan}\nHUNGYEN`)
      }
      setFlash({ ok: true, text: 'Đã điền dữ liệu mẫu lấy trực tiếp từ kho thật.' })
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const doParse = async () => {
    setBusy(true); setFlash(null)
    try {
      let r
      if (mode === 'part-box-can') r = await api.parsePartBoxCan({ rawText, userBox })
      else if (mode === 'serial-box-part') r = await api.parseSerialBoxPart({ rawText, userBox })
      else if (mode === 'serial-can-part') r = await api.parseSerialCanPart({ rawText, userCan, userKcs: userKCS })
      else if (mode === 'box-can') r = await api.parseBoxCan({ rawText })
      else if (mode === 'serial-can') r = await api.parseSerialCan({ rawText, userCan, userKcs: userKCS })
      else if (mode === 'serial-part') r = await api.parseSerialPart({ rawText })
      else if (mode === 'out-inv') r = await api.parseOutInv({ rawText })
      else if (mode === 'out-inv-sv') r = await api.parseOutInvSV({ rawText })
      else if (mode === 'out-inv-dc') r = await api.parseOutInvDC({ rawText })

      const parsedRows = r.data?.rows || []
      setRows(parsedRows)
      setSummary({ count: r.data?.count ?? parsedRows.length, validCount: r.data?.validCount ?? 0 })
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const doSave = async () => {
    const validRows = rows.filter((x) => x.inputStatus === '1')
    if (validRows.length === 0) { setFlash({ ok: false, text: 'Không có dòng hợp lệ để lưu.' }); return }
    setBusy(true); setFlash(null)
    try {
      let r
      if (mode === 'part-box-can') r = await api.savePartBoxCan({ userBox, actor: 'admin', rows: validRows })
      else if (mode === 'serial-box-part') r = await api.saveSerialBoxPart({ userBox, actor: 'admin', rows: validRows })
      else if (mode === 'serial-can-part') r = await api.saveSerialCanPart({ userCan, userKCS, actor: 'admin', rows: validRows })
      else if (mode === 'box-can') r = await api.saveBoxCan({ userCan, userKCS, actor: 'admin', rows: validRows })
      else if (mode === 'serial-can') r = await api.saveSerialCan({ userCan, userKCS, actor: 'admin', rows: validRows })
      else if (mode === 'serial-part') r = await api.saveSerialPart({ actor: 'admin', rows: validRows })
      else {
        const details = validRows.flatMap((row) =>
          row.lstInvInvBalSerialOutInvDtls && row.lstInvInvBalSerialOutInvDtls.length > 0
            ? row.lstInvInvBalSerialOutInvDtls
            : [{ canNo: row.canNo, boxNo: row.boxNo, agentCode: row.agentCode, invCode: row.invCode, originalInvCode: row.originalInvCode }]
        )
        if (mode === 'out-inv') r = await api.saveOutInv({ actor: 'admin', details })
        else if (mode === 'out-inv-sv') r = await api.saveOutInvSV({ actor: 'admin', details })
        else r = await api.saveOutInvDC({ actor: 'admin', details })
      }
      setFlash({ ok: true, text: r.data?.msg || 'Đã lưu thành công!' })
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Bàn quét ghép Serial · Hộp · Thùng · Xuất kho</h1>
        <div className="sp" />
        <ExportButtons
          onError={(text) => setFlash({ ok: false, text })}
          getPayload={() => mode === 'history' ? ({
            title: 'Lịch sử Quét & Ghép Serial',
            fileName: 'MiniTrace-SerialMapHistory',
            headers: ['Luồng', 'Màn hình', 'Chứng từ', 'Kho', 'Mã SP', 'Serial', 'Mã Hộp', 'Mã Thùng', 'Đại lý', 'Người thực hiện'],
            rows: historyRows.map((h) => [h.flowCode, h.screenName, h.docNo || '', h.invCode, h.partCode || '', h.serialNo_Actual || '', h.boxNo || '', h.canNo || '', h.agentCode || '', h.actor])
          }) : ({
            title: `Kết quả quét: ${curMode.label}`,
            fileName: `MiniTrace-${mode}`,
            headers: ['#', 'Mã SP', 'Serial', 'Mã Hộp', 'Mã Thùng', 'Đại lý / Kho', 'Trạng thái', 'Lỗi'],
            rows: filteredScanRows.map((r, i) => [r.idx ?? i + 1, r.partCode || '', r.serialNo_Actual || '', r.boxNo || '', r.canNo || '', r.agentCode || r.invCode || '', r.inputStatus === '1' ? 'Hợp lệ' : 'Lỗi', r.errMapCode || 'OK'])
          })}
        />
      </div>

      <div className="tabs">
        {SCAN_MODES.map((m) => (
          <button
            key={m.id}
            type="button"
            className={`tab-btn ${mode === m.id ? 'active' : ''}`}
            onClick={() => changeMode(m.id)}
          >
            {m.label}
          </button>
        ))}
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {mode === 'history' ? (
        <div className="card" style={{ padding: 0 }}>
          <div style={{ padding: '12px 16px', borderBottom: '1px solid var(--line)', display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            <input style={{ maxWidth: 240 }} placeholder="Tìm serial, hộp, thùng, SP, phiếu…" value={historyQ} onChange={(e) => setHistoryQ(e.target.value)} onKeyDown={(e) => e.key === 'Enter' && loadHistory(historyFlow, historyQ)} />
            <select style={{ maxWidth: 220 }} value={historyFlow} onChange={(e) => { setHistoryFlow(e.target.value); loadHistory(e.target.value, historyQ) }}>
              <option value="">Tất cả luồng ghép</option>
              <option value="SerialNoPartBoxCan">SerialNoPartBoxCan</option>
              <option value="SerialNoBoxPartCode">SerialNoBoxPartCode</option>
              <option value="SerialNoCanNoPartCode">SerialNoCanNoPartCode</option>
              <option value="BoxNoCanNo">BoxNoCanNo</option>
              <option value="SerialNoCanNo">SerialNoCanNo</option>
              <option value="SerialNoPartCode">SerialNoPartCode</option>
              <option value="CanNoAgentCode">CanNoAgentCode</option>
              <option value="CanNoAgentCodeSV">CanNoAgentCodeSV</option>
              <option value="CanNoAgentCodeDC">CanNoAgentCodeDC</option>
              <option value="CanBoxReplace">CanBoxReplace</option>
            </select>
            <button type="button" className="btn ghost sm" onClick={() => loadHistory(historyFlow, historyQ)}>Tìm kiếm</button>
          </div>
          <div className="table-scroll">
            <table>
              <thead><tr><th>Luồng</th><th>Màn hình</th><th>Chứng từ</th><th>Kho</th><th>Mã SP</th><th>Serial</th><th>Hộp / Thùng</th><th>Đại lý</th><th>Người thao tác</th></tr></thead>
              <tbody>
                {pgHist.pagedRows.map((h) => (
                  <tr key={h.id} {...ROW}>
                    <td className="mono"><b>{h.flowCode}</b></td>
                    <td className="mono" style={{ fontSize: 12 }}>{h.screenName}</td>
                    <td className="mono">{h.docNo || '—'}</td>
                    <td className="mono">{h.invCode}</td>
                    <td className="mono">{h.partCode || '—'}</td>
                    <td className="mono" style={{ maxWidth: 190, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={h.serialNo_Actual || ''}>{h.serialNo_Actual || '—'}</td>
                    <td className="mono">{[h.boxNo, h.canNo].filter(Boolean).join(' / ') || '—'}</td>
                    <td className="mono">{h.agentCode || '—'}</td>
                    <td>{h.actor}</td>
                  </tr>
                ))}
                {pgHist.pagedRows.length === 0 && <tr><td colSpan={9} className="muted center" style={{ padding: 20 }}>Chưa có lịch sử quét ghép phù hợp.</td></tr>}
              </tbody>
            </table>
          </div>
          <Pagination page={pgHist.page} pageSize={pgHist.pageSize} totalCount={pgHist.totalCount} onPage={pgHist.setPage} />
        </div>
      ) : (
        <>
          <div className="card">
        <div className="card-header-row">
          <div>
            <b>{curMode.label}</b> <span className="pill">{curMode.code}</span>
            <div className="muted" style={{ fontSize: 13, marginTop: 3 }}>{curMode.desc}</div>
          </div>
          <button type="button" className="btn ghost sm" onClick={fillSample}>Điền mẫu từ kho thật</button>
        </div>

        <div className="grid-3" style={{ marginBottom: 10 }}>
          {curMode.needs.includes('userBox') && (
            <Field label="Người đóng hộp">
              <input value={userBox} onChange={(e) => setUserBox(e.target.value)} />
            </Field>
          )}
          {curMode.needs.includes('userCan') && (
            <Field label="Người đóng thùng">
              <input value={userCan} onChange={(e) => setUserCan(e.target.value)} />
            </Field>
          )}
          {curMode.needs.includes('userKCS') && (
            <Field label="Nhân viên KCS">
              <input value={userKCS} onChange={(e) => setUserKCS(e.target.value)} />
            </Field>
          )}
        </div>

        <Field label="Dữ liệu máy quét (mỗi mã một dòng)">
          <textarea
            rows={5}
            className="mono"
            value={rawText}
            onChange={(e) => setRawText(e.target.value)}
            placeholder="Dán dữ liệu từ máy quét mã vạch / QR..."
          />
        </Field>

        <div style={{ marginTop: 12, display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <button type="button" className="btn ghost" disabled={busy || !rawText.trim()} onClick={doParse}>
            1. Kiểm tra &amp; Phân tích
          </button>
          <button
            type="button"
            className="btn success"
            disabled={busy || !rows.some((x) => x.inputStatus === '1')}
            onClick={doSave}
          >
            2. Lưu xác nhận ({rows.filter((x) => x.inputStatus === '1').length} dòng hợp lệ)
          </button>
        </div>
      </div>

      {summary && (
        <div className="card" style={{ padding: 0 }}>
          <div style={{ padding: '12px 16px', borderBottom: '1px solid var(--line)', display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10 }}>
            <b>Kết quả kiểm tra dữ liệu quét (nhấn từng dòng để xem chi tiết)</b>
            <div style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
              <input style={{ maxWidth: 220 }} placeholder="Lọc kết quả…" value={scanFilter} onChange={(e) => setScanFilter(e.target.value)} />
              <span className="pill">{summary.validCount} / {summary.count} dòng hợp lệ</span>
            </div>
          </div>
          <div className="table-scroll">
            <table>
              <thead>
                <tr>
                  <th>#</th>
                  <th>Mã SP</th>
                  <th>Serial</th>
                  <th>Mã Hộp</th>
                  <th>Mã Thùng</th>
                  <th>Đại lý / Kho đích</th>
                  <th>Trạng thái</th>
                  <th>Chi tiết / Lỗi</th>
                </tr>
              </thead>
              <tbody>
                {pgScan.pagedRows.map((r, i) => (
                  <tr key={i} className="clickable" onClick={() => setDetailRow(r)} onDoubleClick={() => setDetailRow(r)} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                    <td>{r.idx ?? i + 1}</td>
                    <td className="mono">{r.partCode || '—'}</td>
                    <td className="mono">{r.serialNo_Actual || '—'}</td>
                    <td className="mono">{r.boxNo || '—'}</td>
                    <td className="mono">{r.canNo || '—'}</td>
                    <td className="mono">{r.agentCode || r.invCode || '—'}</td>
                    <td>
                      <Badge text={r.inputStatus === '1' ? 'Hợp lệ' : 'Lỗi'} css={r.inputStatus === '1' ? 'success' : 'danger'} />
                    </td>
                    <td>
                      {r.errMapCode ? <span className="mono" style={{ color: 'var(--danger)' }}>{r.errMapCode}: {r.errMapName}</span> : 'OK'}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pagination page={pgScan.page} pageSize={pgScan.pageSize} totalCount={pgScan.totalCount} onPage={pgScan.setPage} />
        </div>
      )}
        </>
      )}

      {detailRow && (
        <DetailDrawer
          title="Chi tiết Dòng Quét Ghép"
          subtitle={`Quy trình: ${curMode.label}`}
          badge={<Badge text={detailRow.inputStatus === '1' ? 'Hợp lệ' : 'Lỗi'} css={detailRow.inputStatus === '1' ? 'success' : 'danger'} />}
          onClose={() => setDetailRow(null)}
          footer={
            <>
              <button type="button" className="btn ghost sm" onClick={() => { setDetailRow(null); nav('/serial-balance') }}>
                Mở Tồn kho Serial →
              </button>
              {(detailRow.serialNo_Actual || detailRow.canNo || detailRow.boxNo) && (
                <Link
                  to={`/trace?code=${encodeURIComponent(detailRow.serialNo_Actual || detailRow.canNo || detailRow.boxNo)}`}
                  className="btn sm"
                  onClick={() => setDetailRow(null)}
                >
                  Tra cứu /trace ↗
                </Link>
              )}
            </>
          }
        >
          <dl className="dl">
            <dt>Mã sản phẩm</dt><dd className="mono">{detailRow.partCode || '—'}</dd>
            <dt>Serial thực tế</dt><dd className="mono">{detailRow.serialNo_Actual || '—'}</dd>
            <dt>Mã hộp</dt><dd className="mono">{detailRow.boxNo || '—'}</dd>
            <dt>Mã thùng</dt><dd className="mono">{detailRow.canNo || '—'}</dd>
            <dt>Kho / Đại lý đích</dt><dd className="mono">{detailRow.agentCode || detailRow.invCode || '—'}</dd>
            <dt>Kho nguồn</dt><dd className="mono">{detailRow.originalInvCode || '—'}</dd>
            <dt>Kết quả kiểm tra</dt>
            <dd>{detailRow.errMapCode ? <span style={{ color: 'var(--danger)' }}>{detailRow.errMapCode}: {detailRow.errMapName}</span> : 'Đạt tiêu chuẩn hợp lệ'}</dd>
          </dl>
        </DetailDrawer>
      )}
    </>
  )
}

export function CanBoxReplacePage() {
  const [isSenVoi, setIsSenVoi] = useState(true)
  const [rawText, setRawText] = useState('')
  const [vm, setVm] = useState(null)
  const [logs, setLogs] = useState([])
  const [detailLog, setDetailLog] = useState(null)
  const [logFilter, setLogFilter] = useState('')
  const [flash, setFlash] = useState(null)
  const [busy, setBusy] = useState(false)

  const filteredLogs = useMemo(() => {
    const t = logFilter.trim().toLowerCase()
    if (!t) return logs
    return logs.filter((l) => [l.dTimeImport, l.replaceType, l.codeCurr, l.codeNew, l.replacedBy].some((v) => String(v || '').toLowerCase().includes(t)))
  }, [logs, logFilter])
  const pgLogs = usePagination(filteredLogs, 10)

  const loadLogs = async () => {
    try {
      const r = await api.replaceLogs()
      setLogs(r.data || [])
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  useEffect(() => { loadLogs() }, [])

  const parse = async () => {
    setBusy(true); setFlash(null)
    try {
      const r = await api.parseCanBoxReplace({ rawText, isSenVoi })
      setVm(r.data)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const commit = async () => {
    if (!vm) return
    setBusy(true); setFlash(null)
    try {
      const r = await api.saveCanBoxReplace({
        dTimeImport: vm.dTimeImport,
        isSenVoi: vm.isSenVoi,
        isDataError: vm.isDataError,
        actor: 'admin',
        canCurrents: vm.lstInvInventoryCanCurrents,
        canReplaces: vm.lstInvInventoryCanReplaces,
        boxCurrents: vm.lstInvInventoryBoxCurrents,
        boxReplaces: vm.lstInvInventoryBoxReplaces
      })
      setFlash({ ok: true, text: r.data?.msg || 'Đã thay thế mã thành công!' })
      loadLogs()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Thay thế Mã thùng / Mã hộp KCS</h1>
        <div className="sp" />
        <input style={{ maxWidth: 220 }} placeholder="Tìm mã cũ, mã mới…" value={logFilter} onChange={(e) => setLogFilter(e.target.value)} />
        <ExportButtons
          onError={(text) => setFlash({ ok: false, text })}
          getPayload={() => ({
            title: 'Nhật ký Thay thế Thùng / Hộp KCS',
            fileName: 'MiniTrace-CanBoxReplace',
            headers: ['Đợt thực hiện', 'Loại', 'Mã cũ', 'Mã mới', 'Số serial', 'Trạng thái', 'Người thực hiện'],
            rows: filteredLogs.map((l) => [l.dTimeImport, l.replaceType, l.codeCurr, l.codeNew, l.affectedSerialCount, l.inputStatus === '1' ? 'Thành công' : (l.errMapCode || 'Lỗi'), l.replacedBy || ''])
          })}
        />
      </div>
      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="card">
        <div className="row" style={{ alignItems: 'center', marginBottom: 10 }}>
          <label style={{ margin: 0, display: 'inline-flex', alignItems: 'center', gap: 6, flex: 'none' }}>
            <input type="checkbox" checked={isSenVoi} onChange={(e) => setIsSenVoi(e.target.checked)} />
            Sản phẩm Sen vòi (hỗ trợ cả Mã hộp &amp; Mã thùng)
          </label>
          <div style={{ flex: 1 }} />
          <button
            type="button"
            className="btn ghost sm"
            style={{ flex: 'none' }}
            onClick={() => setRawText('THU-2026-0002\nTHU|VGC-NEW-0002')}
          >
            Điền mẫu thay thế Thùng
          </button>
        </div>
        <Field label="Cặp mã quét (Dòng 1: Mã hiện tại -> Dòng 2: Mã mới)">
          <textarea rows={4} className="mono" value={rawText} onChange={(e) => setRawText(e.target.value)} />
        </Field>
        <div style={{ marginTop: 10, display: 'flex', gap: 8 }}>
          <button type="button" className="btn ghost" disabled={busy || !rawText.trim()} onClick={parse}>1. Kiểm tra cặp mã</button>
          <button type="button" className="btn success" disabled={busy || !vm || vm.isDataError} onClick={commit}>2. Lưu thay thế KCS</button>
        </div>
      </div>

      {vm && (
        <div className="grid-2">
          <div className="card">
            <h3>Thùng thay thế ({vm.lstInvInventoryCanReplaces?.length || 0})</h3>
            <table>
              <thead><tr><th>Mã cũ</th><th>Mã mới</th><th>Trạng thái</th><th>Lỗi</th></tr></thead>
              <tbody>
                {(vm.lstInvInventoryCanReplaces || []).map((c, i) => (
                  <tr key={i} className="clickable" onClick={() => setDetailLog({ replaceType: 'CAN', codeCurr: c.canNo_Curr, codeNew: c.canNo, inputStatus: c.inputStatus, errMapCode: c.errMapCode, affectedSerialCount: '—', dTimeImport: vm.dTimeImport })} onDoubleClick={() => setDetailLog({ replaceType: 'CAN', codeCurr: c.canNo_Curr, codeNew: c.canNo, inputStatus: c.inputStatus, errMapCode: c.errMapCode, affectedSerialCount: '—', dTimeImport: vm.dTimeImport })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                    <td className="mono">{c.canNo_Curr}</td>
                    <td className="mono">{c.canNo}</td>
                    <td><Badge text={c.inputStatus === '1' ? 'OK' : 'Lỗi'} css={c.inputStatus === '1' ? 'success' : 'danger'} /></td>
                    <td>{c.errMapCode || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div className="card">
            <h3>Hộp thay thế ({vm.lstInvInventoryBoxReplaces?.length || 0})</h3>
            <table>
              <thead><tr><th>Mã cũ</th><th>Mã mới</th><th>Trạng thái</th><th>Lỗi</th></tr></thead>
              <tbody>
                {(vm.lstInvInventoryBoxReplaces || []).map((b, i) => (
                  <tr key={i} className="clickable" onClick={() => setDetailLog({ replaceType: 'BOX', codeCurr: b.boxNo_Curr, codeNew: b.boxNo, inputStatus: b.inputStatus, errMapCode: b.errMapCode, affectedSerialCount: '—', dTimeImport: vm.dTimeImport })} onDoubleClick={() => setDetailLog({ replaceType: 'BOX', codeCurr: b.boxNo_Curr, codeNew: b.boxNo, inputStatus: b.inputStatus, errMapCode: b.errMapCode, affectedSerialCount: '—', dTimeImport: vm.dTimeImport })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                    <td className="mono">{b.boxNo_Curr}</td>
                    <td className="mono">{b.boxNo}</td>
                    <td><Badge text={b.inputStatus === '1' ? 'OK' : 'Lỗi'} css={b.inputStatus === '1' ? 'success' : 'danger'} /></td>
                    <td>{b.errMapCode || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      <div className="card" style={{ padding: 0 }}>
        <div style={{ padding: '12px 16px', borderBottom: '1px solid var(--line)' }}><b>Nhật ký thay thế gần nhất</b></div>
        <div className="table-scroll">
          <table>
            <thead><tr><th>Đợt thực hiện</th><th>Loại</th><th>Mã cũ</th><th>Mã mới</th><th className="right">Số serial ảnh hưởng</th><th>Trạng thái</th><th>Người thực hiện</th></tr></thead>
            <tbody>
              {pgLogs.pagedRows.map((l) => (
                <tr key={l.id} className="clickable" onClick={() => setDetailLog(l)} onDoubleClick={() => setDetailLog(l)} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                  <td className="mono">{l.dTimeImport}</td>
                  <td><Badge text={l.replaceType} css="info" /></td>
                  <td className="mono">{l.codeCurr}</td>
                  <td className="mono">{l.codeNew}</td>
                  <td className="right">{l.affectedSerialCount}</td>
                  <td><Badge text={l.inputStatus === '1' ? 'Thành công' : l.errMapCode || 'Lỗi'} css={l.inputStatus === '1' ? 'success' : 'danger'} /></td>
                  <td>{l.replacedBy || '—'}</td>
                </tr>
              ))}
              {pgLogs.pagedRows.length === 0 && <tr><td colSpan={7} className="muted center" style={{ padding: 18 }}>Chưa có nhật ký thay thế.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pagination page={pgLogs.page} pageSize={pgLogs.pageSize} totalCount={pgLogs.totalCount} onPage={pgLogs.setPage} />
      </div>

      {detailLog && (
        <DetailDrawer
          title={`Chi tiết Thay thế ${detailLog.replaceType}`}
          subtitle={`Đợt: ${detailLog.dTimeImport || '—'}`}
          badge={<Badge text={detailLog.inputStatus === '1' ? 'Thành công' : 'Lỗi'} css={detailLog.inputStatus === '1' ? 'success' : 'danger'} />}
          onClose={() => setDetailLog(null)}
          footer={detailLog.codeNew && (
            <Link to={`/trace?code=${encodeURIComponent(detailLog.codeNew)}`} className="btn sm" onClick={() => setDetailLog(null)}>
              Tra cứu mã mới /trace ↗
            </Link>
          )}
        >
          <dl className="dl">
            <dt>Loại thay thế</dt><dd>{detailLog.replaceType}</dd>
            <dt>Mã hiện tại (cũ)</dt><dd className="mono">{detailLog.codeCurr}</dd>
            <dt>Mã thay thế (mới)</dt><dd className="mono"><b>{detailLog.codeNew}</b></dd>
            <dt>Số serial ảnh hưởng</dt><dd>{detailLog.affectedSerialCount}</dd>
            <dt>Người thực hiện</dt><dd>{detailLog.replacedBy || '—'}</dd>
            <dt>Mã lỗi (nếu có)</dt><dd>{detailLog.errMapCode || 'Không'}</dd>
          </dl>
        </DetailDrawer>
      )}
    </>
  )
}

export function SecretsAndBoxesPage() {
  const nav = useNavigate()
  const [tab, setTab] = useState('secrets')
  const [secrets, setSecrets] = useState([])
  const [boxes, setBoxes] = useState([])
  const [canDlcs, setCanDlcs] = useState([])
  const [errMaps, setErrMaps] = useState([])
  const [q, setQ] = useState('')
  const [drawerItem, setDrawerItem] = useState(null)
  const [flash, setFlash] = useState(null)

  const [batchForm, setBatchForm] = useState({ prefix: 'http://pms.viglacera.vn/pi?qr=VGC2026', secretPrefix: 'SEC', startNo: 100, count: 5, remark: 'Sinh dải từ quản trị' })
  const [newBox, setNewBox] = useState({ boxNo: '', secretNo: '', remark: '' })
  const [newCanDlc, setNewCanDlc] = useState('')

  const loadAll = async (search = q) => {
    try {
      const [sRes, bRes, cRes, eRes] = await Promise.all([
        api.invSecrets(search),
        api.invBoxes(),
        api.invCanDlcs(),
        api.errMaps()
      ])
      setSecrets(sRes.data || [])
      setBoxes(bRes.data || [])
      setCanDlcs(cRes.data || [])
      setErrMaps(eRes.data || [])
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  useEffect(() => { loadAll('') }, [])

  const pgSec = usePagination(secrets, 12)
  const pgBox = usePagination(boxes.filter((b) => !q.trim() || [b.boxNo, b.secretNo, b.remark].some((v) => String(v || '').toLowerCase().includes(q.trim().toLowerCase()))), 12)
  const pgDlc = usePagination(canDlcs.filter((c) => !q.trim() || c.canNo.toLowerCase().includes(q.trim().toLowerCase())), 12)
  const pgErr = usePagination(errMaps.filter((e) => !q.trim() || [e.errMapCode, e.errMapName].some((v) => String(v || '').toLowerCase().includes(q.trim().toLowerCase()))), 12)

  const genSecrets = async () => {
    try {
      const r = await api.batchInvSecrets({ ...batchForm, startNo: Number(batchForm.startNo), count: Number(batchForm.count), actor: 'admin' })
      setFlash({ ok: true, text: r.data.msg })
      loadAll(q)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const addBox = async () => {
    try {
      await api.createInvBox(newBox)
      setNewBox({ boxNo: '', secretNo: '', remark: '' })
      setFlash({ ok: true, text: 'Đã thêm mã hộp.' })
      loadAll(q)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const addCanDlc = async () => {
    try {
      await api.createInvCanDlc({ canNo: newCanDlc })
      setNewCanDlc('')
      setFlash({ ok: true, text: 'Đã thêm thùng ngoại lệ.' })
      loadAll(q)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Kho sinh số Serial · Hộp · Thùng ngoại lệ · Mã lỗi</h1>
        <div className="sp" />
        <input style={{ maxWidth: 210 }} placeholder="Tìm kiếm nhanh…" value={q} onChange={(e) => setQ(e.target.value)} onKeyDown={(e) => e.key === 'Enter' && loadAll(q)} />
        <ExportButtons
          onError={(text) => setFlash({ ok: false, text })}
          getPayload={() => tab === 'secrets' ? ({
            title: 'Kho sinh số Serial & PIN',
            fileName: 'MiniTrace-Secrets',
            headers: ['ID', 'Serial thực tế', 'Mã PIN', 'Ghi chú', 'Cập nhật'],
            rows: secrets.map((s) => [s.id, s.serialNo_Actual, s.secretNo, s.remark || '', s.logLUDTime || ''])
          }) : tab === 'boxes' ? ({
            title: 'Kho mã hộp Sen vòi',
            fileName: 'MiniTrace-Boxes',
            headers: ['ID', 'Mã hộp', 'Mã PIN hộp', 'Ghi chú', 'Cập nhật'],
            rows: boxes.map((b) => [b.id, b.boxNo, b.secretNo || '', b.remark || '', b.logLUDTime || ''])
          }) : tab === 'dlcs' ? ({
            title: 'Danh sách Thùng ngoại lệ DLC',
            fileName: 'MiniTrace-CanDlcs',
            headers: ['ID', 'Mã thùng', 'Thời gian', 'Người cập nhật'],
            rows: canDlcs.map((c) => [c.id, c.canNo, c.logLUDTime, c.logLUBy || ''])
          }) : ({
            title: 'Từ điển Mã lỗi Quét kho',
            fileName: 'MiniTrace-ErrMaps',
            headers: ['Mã lỗi', 'Mô tả lỗi', 'Ghi chú'],
            rows: errMaps.map((e) => [e.errMapCode, e.errMapName, e.remark || ''])
          })}
        />
      </div>
      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'secrets' ? 'active' : ''}`} onClick={() => setTab('secrets')}>
          Kho sinh số Serial ({secrets.length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'boxes' ? 'active' : ''}`} onClick={() => setTab('boxes')}>
          Kho mã hộp Sen vòi ({boxes.length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'dlcs' ? 'active' : ''}`} onClick={() => setTab('dlcs')}>
          Thùng ngoại lệ ({canDlcs.length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'errs' ? 'active' : ''}`} onClick={() => setTab('errs')}>
          Từ điển mã lỗi ({errMaps.length})
        </button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {tab === 'secrets' && (
        <>
          <div className="card">
            <h2>Sinh dải số Serial &amp; Mã bí mật hàng loạt</h2>
            <div className="grid-4">
              <Field label="Tiền tố Serial">
                <input className="mono" value={batchForm.prefix} onChange={(e) => setBatchForm({ ...batchForm, prefix: e.target.value })} />
              </Field>
              <Field label="Tiền tố mã PIN">
                <input className="mono" value={batchForm.secretPrefix} onChange={(e) => setBatchForm({ ...batchForm, secretPrefix: e.target.value })} />
              </Field>
              <Field label="Số bắt đầu">
                <input type="number" value={batchForm.startNo} onChange={(e) => setBatchForm({ ...batchForm, startNo: e.target.value })} />
              </Field>
              <Field label="Số lượng (1..100)">
                <input type="number" value={batchForm.count} onChange={(e) => setBatchForm({ ...batchForm, count: e.target.value })} />
              </Field>
            </div>
            <div className="row" style={{ marginTop: 10, alignItems: 'flex-end' }}>
              <Field label="Ghi chú"><input value={batchForm.remark} onChange={(e) => setBatchForm({ ...batchForm, remark: e.target.value })} /></Field>
              <div style={{ flex: 'none' }}><button type="button" className="btn" onClick={genSecrets}>Sinh dải Serial</button></div>
            </div>
          </div>

          <div className="card" style={{ padding: 0 }}>
            <div style={{ padding: '10px 14px', borderBottom: '1px solid var(--line)', display: 'flex', gap: 8 }}>
              <input style={{ maxWidth: 260 }} placeholder="Tìm serial hoặc mã PIN…" value={q} onChange={(e) => setQ(e.target.value)} onKeyDown={(e) => e.key === 'Enter' && loadAll(q)} />
              <button type="button" className="btn ghost sm" onClick={() => loadAll(q)}>Tìm</button>
            </div>
            <div className="table-scroll">
              <table>
                <thead><tr><th>ID</th><th>Mã Serial</th><th>Mã PIN bí mật</th><th>Ghi chú</th><th>Cập nhật</th></tr></thead>
                <tbody>
                  {pgSec.pagedRows.map((s) => (
                    <tr key={s.id} className="clickable" onClick={() => setDrawerItem({ kind: 'secret', item: s })} onDoubleClick={() => setDrawerItem({ kind: 'secret', item: s })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                      <td>{s.id}</td>
                      <td className="mono">{s.serialNo_Actual}</td>
                      <td className="mono"><b>{s.secretNo}</b></td>
                      <td>{s.remark || '—'}</td>
                      <td className="muted">{s.logLUDTime || '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination page={pgSec.page} pageSize={pgSec.pageSize} totalCount={pgSec.totalCount} onPage={pgSec.setPage} />
          </div>
        </>
      )}

      {tab === 'boxes' && (
        <>
          <div className="card">
            <div className="row" style={{ alignItems: 'flex-end' }}>
              <Field label="Mã hộp *"><input className="mono" value={newBox.boxNo} onChange={(e) => setNewBox({ ...newBox, boxNo: e.target.value })} placeholder="http://pms.viglacera.vn/BOX?QR=B0099" /></Field>
              <Field label="Mã bí mật hộp"><input className="mono" value={newBox.secretNo} onChange={(e) => setNewBox({ ...newBox, secretNo: e.target.value })} /></Field>
              <Field label="Ghi chú"><input value={newBox.remark} onChange={(e) => setNewBox({ ...newBox, remark: e.target.value })} /></Field>
              <div style={{ flex: 'none' }}><button type="button" className="btn" onClick={addBox}>+ Thêm hộp</button></div>
            </div>
          </div>
          <div className="card" style={{ padding: 0 }}>
            <div className="table-scroll">
              <table>
                <thead><tr><th>ID</th><th>Mã hộp</th><th>Mã bí mật</th><th>Ghi chú</th><th>Cập nhật</th></tr></thead>
                <tbody>
                  {pgBox.pagedRows.map((b) => (
                    <tr key={b.id} className="clickable" onClick={() => setDrawerItem({ kind: 'box', item: b })} onDoubleClick={() => setDrawerItem({ kind: 'box', item: b })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                      <td>{b.id}</td><td className="mono">{b.boxNo}</td><td className="mono">{b.secretNo || '—'}</td><td>{b.remark || '—'}</td><td>{b.logLUDTime || '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination page={pgBox.page} pageSize={pgBox.pageSize} totalCount={pgBox.totalCount} onPage={pgBox.setPage} />
          </div>
        </>
      )}

      {tab === 'dlcs' && (
        <div className="card">
          <div className="row" style={{ alignItems: 'flex-end', marginBottom: 14 }}>
            <Field label="Mã thùng ngoại lệ *"><input className="mono" value={newCanDlc} onChange={(e) => setNewCanDlc(e.target.value)} placeholder="VD: THU-DLC-001" /></Field>
            <div style={{ flex: 'none' }}><button type="button" className="btn" onClick={addCanDlc}>+ Thêm ngoại lệ</button></div>
          </div>
          <table>
            <thead><tr><th>ID</th><th>Mã thùng</th><th>Thời gian cập nhật</th><th>Người cập nhật</th></tr></thead>
            <tbody>
              {pgDlc.pagedRows.map((c) => (
                <tr key={c.id} className="clickable" onClick={() => setDrawerItem({ kind: 'dlc', item: c })} onDoubleClick={() => setDrawerItem({ kind: 'dlc', item: c })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                  <td>{c.id}</td><td className="mono">{c.canNo}</td><td>{c.logLUDTime}</td><td>{c.logLUBy || '—'}</td>
                </tr>
              ))}
              {pgDlc.pagedRows.length === 0 && <tr><td colSpan={4} className="muted center">Chưa có mã thùng ngoại lệ.</td></tr>}
            </tbody>
          </table>
          <Pagination page={pgDlc.page} pageSize={pgDlc.pageSize} totalCount={pgDlc.totalCount} onPage={pgDlc.setPage} />
        </div>
      )}

      {tab === 'errs' && (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-scroll">
            <table>
              <thead><tr><th>Mã lỗi</th><th>Mô tả lỗi</th><th>Ghi chú</th></tr></thead>
              <tbody>
                {pgErr.pagedRows.map((e) => (
                  <tr key={e.id} className="clickable" onClick={() => setDrawerItem({ kind: 'err', item: e })} onDoubleClick={() => setDrawerItem({ kind: 'err', item: e })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                    <td className="mono"><b>{e.errMapCode}</b></td><td>{e.errMapName}</td><td className="muted">{e.remark || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pagination page={pgErr.page} pageSize={pgErr.pageSize} totalCount={pgErr.totalCount} onPage={pgErr.setPage} />
        </div>
      )}

      {drawerItem && (
        <DetailDrawer
          title={
            drawerItem.kind === 'secret' ? 'Chi tiết Tem Serial & Mã PIN' :
            drawerItem.kind === 'box' ? 'Chi tiết Mã Hộp Sen vòi' :
            drawerItem.kind === 'dlc' ? 'Chi tiết Thùng ngoại lệ' : 'Chi tiết Mã lỗi quét kho'
          }
          onClose={() => setDrawerItem(null)}
          footer={
            drawerItem.kind === 'secret' ? (
              <>
                <button type="button" className="btn ghost sm" onClick={() => { setDrawerItem(null); nav('/pin-verify') }}>Kiểm tra PIN &amp; Bảo hành →</button>
                <Link to={`/trace?code=${encodeURIComponent(drawerItem.item.serialNo_Actual)}`} className="btn sm" onClick={() => setDrawerItem(null)}>Tra cứu /trace ↗</Link>
              </>
            ) : drawerItem.kind === 'box' ? (
              <Link to={`/trace?code=${encodeURIComponent(drawerItem.item.boxNo)}`} className="btn sm" onClick={() => setDrawerItem(null)}>Tra cứu /trace ↗</Link>
            ) : drawerItem.kind === 'dlc' ? (
              <Link to={`/trace?code=${encodeURIComponent(drawerItem.item.canNo)}`} className="btn sm" onClick={() => setDrawerItem(null)}>Tra cứu /trace ↗</Link>
            ) : null
          }
        >
          {drawerItem.kind === 'secret' && (
            <dl className="dl">
              <dt>ID</dt><dd>{drawerItem.item.id}</dd>
              <dt>Mã Serial</dt><dd className="mono">{drawerItem.item.serialNo_Actual}</dd>
              <dt>Mã PIN bí mật</dt><dd className="mono"><b>{drawerItem.item.secretNo}</b></dd>
              <dt>Ghi chú</dt><dd>{drawerItem.item.remark || '—'}</dd>
              <dt>Cập nhật</dt><dd>{drawerItem.item.logLUDTime || '—'}</dd>
            </dl>
          )}
          {drawerItem.kind === 'box' && (
            <dl className="dl">
              <dt>ID</dt><dd>{drawerItem.item.id}</dd>
              <dt>Mã hộp</dt><dd className="mono">{drawerItem.item.boxNo}</dd>
              <dt>Mã bí mật</dt><dd className="mono">{drawerItem.item.secretNo || '—'}</dd>
              <dt>Ghi chú</dt><dd>{drawerItem.item.remark || '—'}</dd>
              <dt>Cập nhật</dt><dd>{drawerItem.item.logLUDTime || '—'}</dd>
            </dl>
          )}
          {drawerItem.kind === 'dlc' && (
            <dl className="dl">
              <dt>ID</dt><dd>{drawerItem.item.id}</dd>
              <dt>Mã thùng ngoại lệ</dt><dd className="mono">{drawerItem.item.canNo}</dd>
              <dt>Thời gian</dt><dd>{drawerItem.item.logLUDTime || '—'}</dd>
              <dt>Người cập nhật</dt><dd>{drawerItem.item.logLUBy || '—'}</dd>
            </dl>
          )}
          {drawerItem.kind === 'err' && (
            <dl className="dl">
              <dt>Mã lỗi</dt><dd className="mono"><b>{drawerItem.item.errMapCode}</b></dd>
              <dt>Tên / Mô tả lỗi</dt><dd>{drawerItem.item.errMapName}</dd>
              <dt>Ghi chú</dt><dd>{drawerItem.item.remark || '—'}</dd>
            </dl>
          )}
        </DetailDrawer>
      )}
    </>
  )
}

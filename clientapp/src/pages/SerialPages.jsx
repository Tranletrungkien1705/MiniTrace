import React, { useEffect, useState } from 'react'
import { api } from '../api'
import { Badge, Field, Flash, Modal, Pagination, PickerInput, PickerModal, usePagination } from '../components/Ui'

export function SerialBalancePage() {
  const [rows, setRows] = useState([])
  const [parts, setParts] = useState([])
  const [agents, setAgents] = useState([])
  const [invs, setInvs] = useState([])
  const [filters, setFilters] = useState({ partCode: '', serialNo: '', boxNo: '', canNo: '', agentCode: '', invCode: '' })
  const [picker, setPicker] = useState(null) // 'part' | 'agent' | 'inv'
  const [detail, setDetail] = useState(null)
  const [err, setErr] = useState('')

  const load = async (f = filters) => {
    try {
      const [sRes, pRes, aRes, iRes] = await Promise.all([
        api.serialBalances(f),
        api.listMstParts({ pageSize: 200 }),
        api.mstAgents(),
        api.mstInventories()
      ])
      setRows(sRes.data || [])
      setParts(pRes.data?.items || [])
      setAgents(aRes.data || [])
      setInvs(iRes.data || [])
      setErr('')
    } catch (e) {
      setErr(e.message)
    }
  }

  useEffect(() => { load(filters) }, [])

  const pg = usePagination(rows, 15)

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Tồn kho chi tiết Serial (Inv_InventoryBalanceSerial)</h1>
        <div className="sp" />
        <button type="button" className="btn ghost sm" onClick={() => { const empty = { partCode: '', serialNo: '', boxNo: '', canNo: '', agentCode: '', invCode: '' }; setFilters(empty); load(empty) }}>
          Xóa lọc
        </button>
        <button type="button" className="btn sm" onClick={() => load(filters)}>Tìm kiếm</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="card">
        <div className="grid-3">
          <Field label="Mã sản phẩm (PartCode)">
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
          <Field label="Mã hộp (BoxNo)">
            <input value={filters.boxNo} onChange={(e) => setFilters({ ...filters, boxNo: e.target.value })} placeholder="VD: B0001" />
          </Field>
          <Field label="Mã thùng (CanNo)">
            <input value={filters.canNo} onChange={(e) => setFilters({ ...filters, canNo: e.target.value })} placeholder="VD: THU-2026" />
          </Field>
          <Field label="Đại lý (AgentCode)">
            <PickerInput
              value={filters.agentCode}
              onChange={(v) => setFilters({ ...filters, agentCode: v })}
              onOpenPicker={() => setPicker('agent')}
              placeholder="VD: DL-HN01"
            />
          </Field>
          <Field label="Kho hàng (InvCode)">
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
                <th>Đại lý</th>
                <th>Trạng thái</th>
                <th>Phiếu nhập / xuất</th>
                <th className="right">Chi tiết</th>
              </tr>
            </thead>
            <tbody>
              {pg.pagedRows.map((s) => (
                <tr key={s.id} style={{ cursor: 'pointer' }} onClick={() => setDetail(s)}>
                  <td className="mono">{s.invCode}</td>
                  <td className="mono"><b>{s.partCode}</b></td>
                  <td className="mono" style={{ maxWidth: 230, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={s.serialNo_Actual}>
                    {s.serialNo_Actual}
                  </td>
                  <td className="mono" style={{ maxWidth: 160, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={s.boxNo || ''}>
                    {s.boxNo || '—'}
                  </td>
                  <td className="mono">{s.canNo || '—'}</td>
                  <td>{s.agentCode || '—'}</td>
                  <td>
                    <div style={{ display: 'flex', gap: 4, flexWrap: 'wrap' }}>
                      {s.flagSales === '1' ? <Badge text="Đã xuất bán" css="success" /> : <Badge text="Trong kho" css="info" />}
                      {s.flagBox === '1' && <Badge text="Box" css="primary" />}
                      {s.flagCan === '1' && <Badge text="Can" css="dark" />}
                    </div>
                  </td>
                  <td className="mono" style={{ fontSize: 12 }}>
                    {s.iF_InvInFGNo || '—'} / {s.iF_InvOutFGNo || '—'}
                  </td>
                  <td className="right">
                    <button type="button" className="btn xs ghost" onClick={(e) => { e.stopPropagation(); setDetail(s) }}>45 cột</button>
                  </td>
                </tr>
              ))}
              {pg.pagedRows.length === 0 && (
                <tr><td colSpan={9} className="muted center" style={{ padding: 20 }}>Không có serial phù hợp.</td></tr>
              )}
            </tbody>
          </table>
        </div>
        <Pagination page={pg.page} pageSize={pg.pageSize} totalCount={pg.totalCount} onPage={pg.setPage} />
      </div>

      {detail && (
        <Modal title={`Chi tiết Serial #${detail.id} (đủ 45+ cột)`} onClose={() => setDetail(null)} wide>
          <div className="grid-2">
            <dl className="dl">
              <dt>InvCode</dt><dd className="mono">{detail.invCode}</dd>
              <dt>OriginalInvCode</dt><dd className="mono">{detail.originalInvCode || '—'}</dd>
              <dt>DLCode</dt><dd className="mono">{detail.dlCode}</dd>
              <dt>PartCode</dt><dd className="mono">{detail.partCode}</dd>
              <dt>PMType</dt><dd>{detail.pmType}</dd>
              <dt>SerialNo_Actual</dt><dd className="mono">{detail.serialNo_Actual}</dd>
              <dt>SecretNo</dt><dd className="mono">{detail.secretNo || '—'}</dd>
              <dt>BoxNo</dt><dd className="mono">{detail.boxNo || '—'}</dd>
              <dt>CanNo</dt><dd className="mono">{detail.canNo || '—'}</dd>
              <dt>AgentCode</dt><dd className="mono">{detail.agentCode || '—'}</dd>
              <dt>PartLotNo</dt><dd>{detail.partLotNo || '—'}</dd>
            </dl>
            <dl className="dl">
              <dt>FlagMap / UI / NG</dt><dd>{detail.flagMap} / {detail.flagUI} / {detail.flagNG}</dd>
              <dt>FlagBox / Can / Sales</dt><dd>{detail.flagBox} / {detail.flagCan} / {detail.flagSales}</dd>
              <dt>FormInType / InNo</dt><dd>{detail.formInType || '—'} / {detail.iF_InvInFGNo || '—'}</dd>
              <dt>FormOutType / OutNo</dt><dd>{detail.formOutType || '—'} / {detail.iF_InvOutFGNo || '—'}</dd>
              <dt>UserBox / Can / KCS</dt><dd>{detail.userBox || '—'} / {detail.userCan || '—'} / {detail.userKCS || '—'}</dd>
              <dt>ProductionDate</dt><dd>{detail.productionDate || '—'}</dd>
              <dt>PackageDate</dt><dd>{detail.packageDate || '—'}</dd>
              <dt>InvDTime / BoxDTime</dt><dd>{detail.invDTime || '—'} / {detail.boxDTime || '—'}</dd>
              <dt>CanDTime / OutDTime</dt><dd>{detail.canDTime || '—'} / {detail.outDTime || '—'}</dd>
              <dt>RefNo</dt><dd>{detail.refNo_Type || '—'} {detail.refNo_PK || ''}</dd>
              <dt>LogLUDTime / By</dt><dd>{detail.logLUDTime || '—'} · {detail.logLUBy || '—'}</dd>
            </dl>
          </div>
        </Modal>
      )}

      {picker === 'part' && (
        <PickerModal
          title="Chọn Sản phẩm (Mst_Part)"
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
          title="Chọn Đại lý (Mst_Agent)"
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
          title="Chọn Kho hàng (Mst_Inventory)"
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
    source: 'SerialNoPartBoxCan.cshtml',
    desc: 'Thứ tự quét Sen vòi rời: Mã SP -> Serial -> Mã Hộp -> ... -> Mã Thùng (THU|VGC...).',
    needs: ['userBox']
  },
  {
    id: 'serial-box-part',
    label: 'Serial + Hộp + SP',
    source: 'SerialNoBoxPartCode.cshtml',
    desc: 'Thứ tự quét: Mã SP -> Serial -> Mã Hộp (không cần Thùng).',
    needs: ['userBox']
  },
  {
    id: 'serial-can-part',
    label: 'Serial + Thùng + SP',
    source: 'SerialNoCanNoPartCode.cshtml',
    desc: 'Thứ tự quét Sứ: Mã SP -> Serial -> ... -> Mã Thùng (THU|VGC...).',
    needs: ['userCan', 'userKCS']
  },
  {
    id: 'box-can',
    label: 'Hộp → Thùng',
    source: 'BoxNoCanNo.cshtml',
    desc: 'Đóng hộp đã ghép thành thùng: Mã Hộp -> ... -> Mã Thùng (THU|VGC...).',
    needs: ['userCan', 'userKCS']
  },
  {
    id: 'serial-can',
    label: 'Serial → Thùng (bộ)',
    source: 'SerialNoCanNo.cshtml',
    desc: 'Ghép serial đã map SP vào thùng: Serial -> ... -> Mã Thùng.',
    needs: ['userCan', 'userKCS']
  },
  {
    id: 'serial-part',
    label: 'Serial → SP (bộ)',
    source: 'SerialNoPartCode.cshtml',
    desc: 'Gán serial thô với mã sản phẩm: Mã SP -> Serial (-> ...).',
    needs: []
  },
  {
    id: 'out-inv',
    label: 'Xuất kho Sứ → ĐL',
    source: 'CanNoAgentCode.cshtml',
    desc: 'Xuất kho Sứ theo Thùng: Mã Thùng -> ... -> Mã Đại lý (VD: DL-HN01).',
    needs: []
  },
  {
    id: 'out-inv-sv',
    label: 'Xuất kho Sen vòi → ĐL',
    source: 'CanNoAgentCodeSV.cshtml',
    desc: 'Xuất kho Sen vòi theo Thùng/Hộp: Mã Thùng hoặc Hộp -> ... -> Mã Đại lý.',
    needs: []
  },
  {
    id: 'out-inv-dc',
    label: 'Điều chuyển → HUNGYEN',
    source: 'CanNoAgentCodeDC.cshtml',
    desc: 'Xuất điều chuyển 2 pha OutInvMove + InInvMove về HUNGYEN: Mã Thùng -> HUNGYEN.',
    needs: []
  }
]

export function SerialScanWorkspacePage() {
  const [mode, setMode] = useState('part-box-can')
  const [rawText, setRawText] = useState('')
  const [userBox, setUserBox] = useState('kcs01')
  const [userCan, setUserCan] = useState('kcs01')
  const [userKCS, setUserKCS] = useState('kcs01')
  const [rows, setRows] = useState([])
  const [summary, setSummary] = useState(null)
  const [flash, setFlash] = useState(null)
  const [busy, setBusy] = useState(false)

  const curMode = SCAN_MODES.find((m) => m.id === mode)

  const changeMode = (id) => {
    setMode(id)
    setRows([])
    setSummary(null)
    setFlash(null)
  }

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
        // out-inv, out-inv-sv, out-inv-dc flatten details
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
      <h1>Bàn quét ghép Serial · Hộp · Thùng · Xuất kho (9 quy trình InBrand)</h1>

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

      <div className="card">
        <div className="card-header-row">
          <div>
            <b>{curMode.label}</b> <span className="pill mono">{curMode.source}</span>
            <div className="muted" style={{ fontSize: 13, marginTop: 3 }}>{curMode.desc}</div>
          </div>
          <button type="button" className="btn ghost sm" onClick={fillSample}>Điền mẫu từ kho thật</button>
        </div>

        <div className="grid-3" style={{ marginBottom: 10 }}>
          {curMode.needs.includes('userBox') && (
            <Field label="Người đóng hộp (UserBox)">
              <input value={userBox} onChange={(e) => setUserBox(e.target.value)} />
            </Field>
          )}
          {curMode.needs.includes('userCan') && (
            <Field label="Người đóng thùng (UserCan)">
              <input value={userCan} onChange={(e) => setUserCan(e.target.value)} />
            </Field>
          )}
          {curMode.needs.includes('userKCS') && (
            <Field label="Nhân viên KCS (UserKCS)">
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

        <div style={{ marginTop: 12, display: 'flex', gap: 8 }}>
          <button type="button" className="btn ghost" disabled={busy || !rawText.trim()} onClick={doParse}>
            1. Kiểm tra &amp; Phân tích (Parse)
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
          <div style={{ padding: '12px 16px', borderBottom: '1px solid var(--line)', display: 'flex', justifyContent: 'space-between' }}>
            <b>Kết quả kiểm tra dữ liệu quét</b>
            <span className="pill">{summary.validCount} / {summary.count} dòng hợp lệ</span>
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
                  <th>Mã lỗi / Chi tiết</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((r, i) => (
                  <tr key={i}>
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
        </div>
      )}
    </>
  )
}

export function CanBoxReplacePage() {
  const [isSenVoi, setIsSenVoi] = useState(true)
  const [rawText, setRawText] = useState('')
  const [vm, setVm] = useState(null)
  const [logs, setLogs] = useState([])
  const [flash, setFlash] = useState(null)
  const [busy, setBusy] = useState(false)

  const loadLogs = async () => {
    try {
      const r = await api.replaceLogs()
      setLogs(r.data || [])
    } catch { }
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
      <h1>Thay thế Mã thùng / Mã hộp KCS (CanBoxReplace.cshtml)</h1>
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
                  <tr key={i}>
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
                  <tr key={i}>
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
            <thead><tr><th>Đợt import</th><th>Loại</th><th>Mã cũ</th><th>Mã mới</th><th className="right">Số serial ảnh hưởng</th><th>Trạng thái</th><th>Người thực hiện</th></tr></thead>
            <tbody>
              {logs.map((l) => (
                <tr key={l.id}>
                  <td className="mono">{l.dTimeImport}</td>
                  <td><Badge text={l.replaceType} css="info" /></td>
                  <td className="mono">{l.codeCurr}</td>
                  <td className="mono">{l.codeNew}</td>
                  <td className="right">{l.affectedSerialCount}</td>
                  <td><Badge text={l.inputStatus === '1' ? 'Thành công' : l.errMapCode || 'Lỗi'} css={l.inputStatus === '1' ? 'success' : 'danger'} /></td>
                  <td>{l.replacedBy || '—'}</td>
                </tr>
              ))}
              {logs.length === 0 && <tr><td colSpan={7} className="muted center" style={{ padding: 18 }}>Chưa có nhật ký thay thế.</td></tr>}
            </tbody>
          </table>
        </div>
      </div>
    </>
  )
}

export function SecretsAndBoxesPage() {
  const [tab, setTab] = useState('secrets')
  const [secrets, setSecrets] = useState([])
  const [boxes, setBoxes] = useState([])
  const [canDlcs, setCanDlcs] = useState([])
  const [errMaps, setErrMaps] = useState([])
  const [q, setQ] = useState('')
  const [flash, setFlash] = useState(null)

  const [batchForm, setBatchForm] = useState({ prefix: 'http://pms.viglacera.vn/pi?qr=VGC2026', secretPrefix: 'SEC', startNo: 100, count: 5, remark: 'Sinh dải từ SPA' })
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
  const pgBox = usePagination(boxes, 12)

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
      setFlash({ ok: true, text: 'Đã thêm thùng ngoại lệ DLC.' })
      loadAll(q)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  return (
    <>
      <h1>Kho sinh số Serial · Hộp · Thùng ngoại lệ · Mã lỗi</h1>
      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'secrets' ? 'active' : ''}`} onClick={() => setTab('secrets')}>
          Kho sinh số Serial ({secrets.length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'boxes' ? 'active' : ''}`} onClick={() => setTab('boxes')}>
          Kho mã hộp Sen vòi ({boxes.length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'dlcs' ? 'active' : ''}`} onClick={() => setTab('dlcs')}>
          Thùng ngoại lệ DLC ({canDlcs.length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'errs' ? 'active' : ''}`} onClick={() => setTab('errs')}>
          Từ điển mã lỗi ({errMaps.length})
        </button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {tab === 'secrets' && (
        <>
          <div className="card">
            <h2>Sinh dải số Serial &amp; Mã bí mật hàng loạt (Inv_InventorySecret)</h2>
            <div className="grid-4">
              <Field label="Tiền tố Serial">
                <input className="mono" value={batchForm.prefix} onChange={(e) => setBatchForm({ ...batchForm, prefix: e.target.value })} />
              </Field>
              <Field label="Tiền tố SecretNo">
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
              <input style={{ maxWidth: 260 }} placeholder="Tìm serial hoặc secret…" value={q} onChange={(e) => setQ(e.target.value)} onKeyDown={(e) => e.key === 'Enter' && loadAll(q)} />
              <button type="button" className="btn ghost sm" onClick={() => loadAll(q)}>Tìm</button>
            </div>
            <div className="table-scroll">
              <table>
                <thead><tr><th>ID</th><th>SerialNo_Actual</th><th>SecretNo</th><th>Ghi chú</th><th>Cập nhật</th></tr></thead>
                <tbody>
                  {pgSec.pagedRows.map((s) => (
                    <tr key={s.id}>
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
              <Field label="Mã hộp (BoxNo) *"><input className="mono" value={newBox.boxNo} onChange={(e) => setNewBox({ ...newBox, boxNo: e.target.value })} placeholder="http://pms.viglacera.vn/BOX?QR=B0099" /></Field>
              <Field label="Mã bí mật hộp"><input className="mono" value={newBox.secretNo} onChange={(e) => setNewBox({ ...newBox, secretNo: e.target.value })} /></Field>
              <Field label="Ghi chú"><input value={newBox.remark} onChange={(e) => setNewBox({ ...newBox, remark: e.target.value })} /></Field>
              <div style={{ flex: 'none' }}><button type="button" className="btn" onClick={addBox}>+ Thêm hộp</button></div>
            </div>
          </div>
          <div className="card" style={{ padding: 0 }}>
            <div className="table-scroll">
              <table>
                <thead><tr><th>ID</th><th>BoxNo</th><th>SecretNo</th><th>Ghi chú</th><th>LogLUDTime</th></tr></thead>
                <tbody>
                  {pgBox.pagedRows.map((b) => (
                    <tr key={b.id}><td>{b.id}</td><td className="mono">{b.boxNo}</td><td className="mono">{b.secretNo || '—'}</td><td>{b.remark || '—'}</td><td>{b.logLUDTime || '—'}</td></tr>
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
            <Field label="Mã thùng ngoại lệ DLC (CanNo) *"><input className="mono" value={newCanDlc} onChange={(e) => setNewCanDlc(e.target.value)} placeholder="VD: THU-DLC-001" /></Field>
            <div style={{ flex: 'none' }}><button type="button" className="btn" onClick={addCanDlc}>+ Thêm ngoại lệ</button></div>
          </div>
          <table>
            <thead><tr><th>ID</th><th>CanNo</th><th>LogLUDTime</th><th>LogLUBy</th></tr></thead>
            <tbody>
              {canDlcs.map((c) => <tr key={c.id}><td>{c.id}</td><td className="mono">{c.canNo}</td><td>{c.logLUDTime}</td><td>{c.logLUBy || '—'}</td></tr>)}
              {canDlcs.length === 0 && <tr><td colSpan={4} className="muted center">Chưa có mã thùng ngoại lệ.</td></tr>}
            </tbody>
          </table>
        </div>
      )}

      {tab === 'errs' && (
        <div className="card" style={{ padding: 0 }}>
          <div className="table-scroll">
            <table>
              <thead><tr><th>ErrMapCode</th><th>ErrMapName</th><th>Ghi chú</th></tr></thead>
              <tbody>
                {errMaps.map((e) => <tr key={e.id}><td className="mono"><b>{e.errMapCode}</b></td><td>{e.errMapName}</td><td className="muted">{e.remark || '—'}</td></tr>)}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </>
  )
}

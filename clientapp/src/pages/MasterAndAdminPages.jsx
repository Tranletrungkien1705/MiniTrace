import React, { useEffect, useMemo, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { api, fmtNum } from '../api'
import { Badge, DetailDrawer, ExportButtons, Field, Flash, Modal, Pagination, usePagination, ROW, openRowDetail } from '../components/Ui'

export function MstPartPage() {
  const [data, setData] = useState({ items: [], totalCount: 0, totalAll: 0, totalActive: 0, totalInactive: 0, page: 1, pageSize: 15 })
  const [lookups, setLookups] = useState({ partTypes: [], partUnits: [], partMaterialTypes: [], brands: [], warrantyTypes: [] })
  const [filters, setFilters] = useState({ partCode: '', partName: '', partType: '', pmType: '', brandCode: '', flagActive: '', page: 1, pageSize: 15 })
  const [loading, setLoading] = useState(true)
  const [editItem, setEditItem] = useState(null) // null | {} (new) | obj (edit)
  const [detailItem, setDetailItem] = useState(null)
  const [flash, setFlash] = useState(null)

  const load = async (f = filters) => {
    setLoading(true)
    try {
      const [pRes, lRes] = await Promise.all([api.listMstParts(f), api.mstPartLookups()])
      setData(pRes.data)
      setLookups(lRes.data)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => { load(filters) }, [])

  const goPage = (p) => {
    const next = { ...filters, page: p }
    setFilters(next)
    load(next)
  }

  const changePageSize = (ps) => {
    const next = { ...filters, page: 1, pageSize: ps }
    setFilters(next)
    load(next)
  }

  const del = async (partCode) => {
    try {
      const r = await api.deleteMstPart(partCode)
      setFlash({ ok: true, text: r.data.msg })
      load(filters)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Danh mục Hàng hóa &amp; Sản phẩm InBrand</h1>
        <div className="sp" />
        <span className="pill">Tổng: {data.totalAll} · Hoạt động: {data.totalActive} · Ngừng: {data.totalInactive}</span>
        <ExportButtons
          onError={(text) => setFlash({ ok: false, text })}
          getPayload={() => ({
            title: 'Danh mục Hàng hóa Mst_Part',
            fileName: 'MiniTrace-MstPart',
            headers: ['PartCode', 'PartBarCode', 'Tên SP', 'Loại', 'Nhóm VL', 'Thương hiệu', 'Giá nhập', 'Giá xuất', 'Trạng thái'],
            rows: (data.items || []).map((p) => [p.partCode, p.partBarCode, p.partName, p.partTypeName || p.partType, p.pmType, p.brandCode, p.upIn, p.upOut, p.flagActive === '1' ? 'Hoạt động' : 'Ngừng'])
          })}
        />
        <button type="button" className="btn sm" onClick={() => setEditItem({ __isNew: true })} data-testid="btn-open-create-mstpart">
          + Thêm Hàng hóa
        </button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="card">
        <div className="grid-4">
          <Field label="Mã SP"><input value={filters.partCode} onChange={(e) => setFilters({ ...filters, partCode: e.target.value })} /></Field>
          <Field label="Tên SP"><input value={filters.partName} onChange={(e) => setFilters({ ...filters, partName: e.target.value })} /></Field>
          <Field label="Nhóm vật liệu">
            <select value={filters.pmType} onChange={(e) => setFilters({ ...filters, pmType: e.target.value })}>
              <option value="">Tất cả</option>
              {lookups.partMaterialTypes.map((x) => <option key={x.pmType} value={x.pmType}>{x.pmType} — {x.pmTypeName}</option>)}
            </select>
          </Field>
          <div style={{ display: 'flex', gap: 8, alignItems: 'flex-end' }}>
            <button type="button" className="btn sm" onClick={() => goPage(1)}>Tìm kiếm</button>
            <button type="button" className="btn gray sm" onClick={() => { const e = { partCode: '', partName: '', partType: '', pmType: '', brandCode: '', flagActive: '', page: 1, pageSize: 15 }; setFilters(e); load(e) }}>Đặt lại</button>
          </div>
        </div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th>PartCode</th><th>PartBarCode</th><th>Tên sản phẩm</th><th>Loại</th><th>Nhóm</th>
                <th>Thương hiệu</th><th className="right">Giá nhập / xuất</th><th>Trạng thái</th><th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {loading && <tr><td colSpan={9} className="muted center" style={{ padding: 20 }}>Đang tải danh mục hàng hóa…</td></tr>}
              {!loading && (data.items || []).map((p) => (
                <tr key={p.partCode} className="clickable" onClick={() => setDetailItem(p)} onDoubleClick={() => setDetailItem(p)} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                  <td className="mono"><b>{p.partCode}</b></td>
                  <td className="mono">{p.partBarCode}</td>
                  <td>
                    <b>{p.partName}</b>
                    {p.partNameFS && <div className="muted" style={{ fontSize: 12 }}>{p.partNameFS}</div>}
                  </td>
                  <td>{p.partTypeName || p.partType}</td>
                  <td>{p.pmType}</td>
                  <td>{p.brandCode}</td>
                  <td className="right">{fmtNum(p.upIn)} / {fmtNum(p.upOut)}</td>
                  <td><Badge text={p.flagActive === '1' ? 'Hoạt động' : 'Ngừng'} css={p.flagActive === '1' ? 'success' : 'secondary'} /></td>
                  <td className="right" onClick={(e) => e.stopPropagation()}>
                    <button type="button" className="btn xs ghost" onClick={() => setEditItem(p)} style={{ marginRight: 4 }}>Sửa</button>
                    <button type="button" className="btn xs danger" onClick={() => del(p.partCode)}>Xóa</button>
                  </td>
                </tr>
              ))}
              {!loading && (data.items || []).length === 0 && <tr><td colSpan={9} className="muted center" style={{ padding: 20 }}>Chưa có sản phẩm.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pagination page={data.page} pageSize={data.pageSize} totalCount={data.totalCount} onPage={goPage} onPageSize={changePageSize} />
      </div>

      {editItem && (
        <MstPartFormModal
          initial={editItem}
          lookups={lookups}
          onClose={() => setEditItem(null)}
          onSaved={(msg) => { setEditItem(null); setFlash({ ok: true, text: msg }); load(filters) }}
        />
      )}

      {detailItem && (
        <DetailDrawer
          title={`Chi tiết Hàng hóa: ${detailItem.partCode}`}
          subtitle={detailItem.partName}
          badge={<Badge text={detailItem.flagActive === '1' ? 'Hoạt động' : 'Ngừng'} css={detailItem.flagActive === '1' ? 'success' : 'secondary'} />}
          onClose={() => setDetailItem(null)}
          wide
          footer={
            <>
              <button type="button" className="btn danger sm" onClick={() => { del(detailItem.partCode); setDetailItem(null) }}>Xóa sản phẩm</button>
              <button type="button" className="btn sm" onClick={() => { const p = detailItem; setDetailItem(null); setEditItem(p) }}>Chỉnh sửa</button>
            </>
          }
        >
          <div className="grid-2">
            <dl className="dl">
              <dt>Mã sản phẩm</dt><dd className="mono">{detailItem.partCode}</dd>
              <dt>Mã vạch</dt><dd className="mono">{detailItem.partBarCode}</dd>
              <dt>Tên sản phẩm</dt><dd>{detailItem.partName}</dd>
              <dt>Tên tiếng Anh</dt><dd>{detailItem.partNameFS || '—'}</dd>
              <dt>Loại / Nhóm VL</dt><dd>{detailItem.partType} / {detailItem.pmType}</dd>
              <dt>Thương hiệu</dt><dd>{detailItem.brandCode}</dd>
              <dt>ĐVT Chuẩn / Mặc định</dt><dd>{detailItem.partUnitCodeStd} / {detailItem.partUnitCodeDefault}</dd>
              <dt>Gói bảo hành</dt><dd>{detailItem.warrantyType || '—'}</dd>
            </dl>
            <dl className="dl">
              <dt>Tồn Min / Định mức / Max</dt><dd>{detailItem.qtyMinSt} / {detailItem.qtyEffSt} / {detailItem.qtyMaxSt}</dd>
              <dt>Đơn giá nhập / xuất</dt><dd>{fmtNum(detailItem.upIn)} / {fmtNum(detailItem.upOut)}</dd>
              <dt>Hạn SD (tháng)</dt><dd>{detailItem.qtyEffMonth}</dd>
              <dt>Xuất xứ / Quy cách</dt><dd>{detailItem.partOrigin || '—'} / {detailItem.partStyle || '—'}</dd>
              <dt>BOM / Ảo</dt><dd>{detailItem.flagBOM} / {detailItem.flagVirtual}</dd>
              <dt>Theo Lô / Serial</dt><dd>{detailItem.flagInputLot} / {detailItem.flagInputSerial}</dd>
              <dt>Trạng thái</dt><dd>{detailItem.flagActive === '1' ? 'Hoạt động' : 'Ngừng'}</dd>
              <dt>Cập nhật</dt><dd>{detailItem.logLUDTime || '—'} · {detailItem.logLUBy || '—'}</dd>
            </dl>
          </div>
        </DetailDrawer>
      )}
    </>
  )
}

function MstPartFormModal({ initial, lookups, onClose, onSaved }) {
  const isNew = !!initial.__isNew
  const [f, setF] = useState({
    partCode: initial.partCode || '',
    partBarCode: initial.partBarCode || '',
    partName: initial.partName || '',
    partNameFS: initial.partNameFS || '',
    partDesc: initial.partDesc || '',
    partType: initial.partType || lookups.partTypes[0]?.partType || 'SENVOI',
    pmType: initial.pmType || lookups.partMaterialTypes[0]?.pmType || 'SV',
    brandCode: initial.brandCode || lookups.brands[0]?.brandCode || 'VIGLACERA',
    partUnitCodeStd: initial.partUnitCodeStd || lookups.partUnits[0]?.partUnitCode || 'BO',
    partUnitCodeDefault: initial.partUnitCodeDefault || lookups.partUnits[0]?.partUnitCode || 'BO',
    warrantyType: initial.warrantyType || lookups.warrantyTypes[0]?.warrantyType || 'A30',
    qtyMinSt: initial.qtyMinSt ?? 10,
    qtyEffSt: initial.qtyEffSt ?? 50,
    qtyMaxSt: initial.qtyMaxSt ?? 500,
    upIn: initial.upIn ?? 100000,
    upOut: initial.upOut ?? 150000,
    qtyEffMonth: initial.qtyEffMonth ?? 36,
    partOrigin: initial.partOrigin || 'Việt Nam',
    partStyle: initial.partStyle || 'Bộ/Hộp',
    flagInputSerial: initial.flagInputSerial ?? '1',
    flagInputLot: initial.flagInputLot ?? '0',
    flagActive: initial.flagActive ?? '1'
  })
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)

  const save = async () => {
    setBusy(true); setErr('')
    try {
      const payload = {
        ...f,
        partBarCode: f.partBarCode || f.partCode,
        partNameFS: f.partNameFS?.trim() || f.partName?.trim(),
        qtyMinSt: Number(f.qtyMinSt),
        qtyEffSt: Number(f.qtyEffSt),
        qtyMaxSt: Number(f.qtyMaxSt),
        upIn: Number(f.upIn),
        upOut: Number(f.upOut),
        qtyEffMonth: Number(f.qtyEffMonth),
        actor: 'admin'
      }
      const r = isNew ? await api.createMstPart(payload) : await api.updateMstPart(f.partCode, payload)
      onSaved(r.data.msg || 'Đã lưu sản phẩm.')
    } catch (e) {
      setErr(e.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title={isNew ? 'Thêm sản phẩm mới' : `Sửa sản phẩm: ${f.partCode}`} onClose={onClose} wide>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="grid-3">
        <Field label="Mã SP *"><input value={f.partCode} disabled={!isNew} onChange={(e) => setF({ ...f, partCode: e.target.value })} /></Field>
        <Field label="Mã vạch"><input value={f.partBarCode} onChange={(e) => setF({ ...f, partBarCode: e.target.value })} placeholder="Mặc định = PartCode" /></Field>
        <Field label="Tên sản phẩm *"><input value={f.partName} onChange={(e) => setF({ ...f, partName: e.target.value })} /></Field>
        <Field label="Tên tiếng Anh *"><input value={f.partNameFS} onChange={(e) => setF({ ...f, partNameFS: e.target.value })} /></Field>
        <Field label="Loại SP">
          <select value={f.partType} onChange={(e) => setF({ ...f, partType: e.target.value })}>
            {lookups.partTypes.length > 0
              ? lookups.partTypes.map((x) => <option key={x.partType} value={x.partType}>{x.partType} — {x.partTypeName}</option>)
              : <option value={f.partType || 'SANPHAM'}>{f.partType || 'SANPHAM'}</option>}
          </select>
        </Field>
        <Field label="Nhóm vật liệu">
          <select value={f.pmType} onChange={(e) => setF({ ...f, pmType: e.target.value })}>
            {lookups.partMaterialTypes.length > 0
              ? lookups.partMaterialTypes.map((x) => <option key={x.pmType} value={x.pmType}>{x.pmType} — {x.pmTypeName}</option>)
              : <option value={f.pmType || 'SENVOI'}>{f.pmType || 'SENVOI'}</option>}
          </select>
        </Field>
        <Field label="Thương hiệu (Brand)">
          <select value={f.brandCode} onChange={(e) => setF({ ...f, brandCode: e.target.value })}>
            {lookups.brands.length > 0
              ? lookups.brands.map((x) => <option key={x.brandCode} value={x.brandCode}>{x.brandCode} — {x.brandName}</option>)
              : <option value={f.brandCode || 'VIGLACERA'}>{f.brandCode || 'VIGLACERA'}</option>}
          </select>
        </Field>
        <Field label="ĐVT Chuẩn">
          <select value={f.partUnitCodeStd} onChange={(e) => setF({ ...f, partUnitCodeStd: e.target.value })}>
            {lookups.partUnits.length > 0
              ? lookups.partUnits.map((x) => <option key={x.partUnitCode} value={x.partUnitCode}>{x.partUnitCode} — {x.partUnitName}</option>)
              : <option value={f.partUnitCodeStd || 'CAI'}>{f.partUnitCodeStd || 'CAI'}</option>}
          </select>
        </Field>
        <Field label="ĐVT Mặc định">
          <select value={f.partUnitCodeDefault} onChange={(e) => setF({ ...f, partUnitCodeDefault: e.target.value })}>
            {lookups.partUnits.length > 0
              ? lookups.partUnits.map((x) => <option key={x.partUnitCode} value={x.partUnitCode}>{x.partUnitCode} — {x.partUnitName}</option>)
              : <option value={f.partUnitCodeDefault || 'CAI'}>{f.partUnitCodeDefault || 'CAI'}</option>}
          </select>
        </Field>
        <Field label="Tồn tối thiểu"><input type="number" value={f.qtyMinSt} onChange={(e) => setF({ ...f, qtyMinSt: e.target.value })} /></Field>
        <Field label="Tồn định mức"><input type="number" value={f.qtyEffSt} onChange={(e) => setF({ ...f, qtyEffSt: e.target.value })} /></Field>
        <Field label="Tồn tối đa"><input type="number" value={f.qtyMaxSt} onChange={(e) => setF({ ...f, qtyMaxSt: e.target.value })} /></Field>
        <Field label="Đơn giá nhập"><input type="number" value={f.upIn} onChange={(e) => setF({ ...f, upIn: e.target.value })} /></Field>
        <Field label="Đơn giá xuất"><input type="number" value={f.upOut} onChange={(e) => setF({ ...f, upOut: e.target.value })} /></Field>
        <Field label="Bảo hành">
          <select value={f.warrantyType} onChange={(e) => setF({ ...f, warrantyType: e.target.value })}>
            <option value="">Không</option>
            {lookups.warrantyTypes.map((x) => <option key={x.warrantyType} value={x.warrantyType}>{x.warrantyType} — {x.warrantyName}</option>)}
          </select>
        </Field>
        <Field label="Xuất xứ"><input value={f.partOrigin} onChange={(e) => setF({ ...f, partOrigin: e.target.value })} /></Field>
        <Field label="Quy cách"><input value={f.partStyle} onChange={(e) => setF({ ...f, partStyle: e.target.value })} /></Field>
        <Field label="Trạng thái">
          <select value={f.flagActive} onChange={(e) => setF({ ...f, flagActive: e.target.value })}>
            <option value="1">1 — Hoạt động</option>
            <option value="0">0 — Ngừng</option>
          </select>
        </Field>
      </div>
      <div style={{ marginTop: 14, textAlign: 'right' }}>
        <button type="button" className="btn" disabled={busy} onClick={save}>{isNew ? 'Tạo sản phẩm' : 'Lưu cập nhật'}</button>
      </div>
    </Modal>
  )
}

export function MstOrgMasterPage({ initialTab = 'dealers' }) {
  const [searchParams, setSearchParams] = useSearchParams()
  const urlTab = searchParams.get('tab') || initialTab
  const [tab, setTab] = useState(urlTab) // 'dealers' | 'agents' | 'invs' | 'geo'
  const [q, setQ] = useState('')
  const [dealersData, setDealersData] = useState({ items: [], totalCount: 0, page: 1, pageSize: 10 })
  const [agents, setAgents] = useState([])
  const [invs, setInvs] = useState([])
  const [provinces, setProvinces] = useState([])
  const [selectedProv, setSelectedProv] = useState('')
  const [districts, setDistricts] = useState([])
  const [loading, setLoading] = useState(true)
  const [flash, setFlash] = useState(null)

  const [dealerModal, setDealerModal] = useState(null)
  const [orgDrawer, setOrgDrawer] = useState(null)
  const [newAgent, setNewAgent] = useState({ agentCode: '', agentName: '', provinceCode: 'HN', districtCode: 'CG', agentAddress: '' })
  const [newInv, setNewInv] = useState({ invCode: '', invName: '', invLevelType: 'FACTORY', invType: 'FG', invAddress: '' })
  const [newDist, setNewDist] = useState({ districtCode: '', districtName: '', remark: '' })

  const loadAll = async () => {
    setLoading(true)
    try {
      const [dRes, aRes, iRes, pRes] = await Promise.all([
        api.listMstDealers({ page: 1, pageSize: 200 }),
        api.mstAgents(),
        api.mstInventories(),
        api.provinces()
      ])
      setDealersData(dRes.data)
      setAgents(aRes.data || [])
      setInvs(iRes.data || [])
      const provs = pRes.data || []
      setProvinces(provs)
      const firstProv = selectedProv || provs[0]?.provinceCode || ''
      if (firstProv) {
        setSelectedProv(firstProv)
        const distRes = await api.districts(firstProv)
        setDistricts(distRes.data?.items || [])
      }
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => { loadAll() }, [])
  useEffect(() => { setTab(urlTab || initialTab) }, [urlTab, initialTab])

  const switchOrgTab = (t) => {
    setTab(t)
    setSearchParams({ tab: t })
  }

  const filterList = (list) => {
    const t = q.trim().toLowerCase()
    if (!t) return list
    return list.filter((x) => Object.values(x).some((v) => String(v ?? '').toLowerCase().includes(t)))
  }
  const filteredDealers = useMemo(() => filterList(dealersData.items || []), [dealersData.items, q])
  const filteredAgents = useMemo(() => filterList(agents), [agents, q])
  const filteredInvs = useMemo(() => filterList(invs), [invs, q])
  const filteredProvs = useMemo(() => filterList(provinces), [provinces, q])
  const filteredDists = useMemo(() => filterList(districts), [districts, q])
  const pgDealers = usePagination(filteredDealers, 15)
  const pgAgents = usePagination(filteredAgents, 15)
  const pgInvs = usePagination(filteredInvs, 15)
  const pgDists = usePagination(filteredDists, 15)

  const loadDistricts = async (prov) => {
    setSelectedProv(prov)
    try {
      const r = await api.districts(prov)
      setDistricts(r.data?.items || [])
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const addAgent = async () => {
    try {
      await api.createMstAgent(newAgent)
      setNewAgent({ agentCode: '', agentName: '', provinceCode: 'HN', districtCode: 'CG', agentAddress: '' })
      setFlash({ ok: true, text: 'Đã thêm đại lý phân phối.' })
      loadAll()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const addInv = async () => {
    try {
      await api.createMstInventory(newInv)
      setNewInv({ invCode: '', invName: '', invLevelType: 'FACTORY', invType: 'FG', invAddress: '' })
      setFlash({ ok: true, text: 'Đã thêm kho hàng.' })
      loadAll()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const addDistrict = async () => {
    try {
      const r = await api.saveDistrict({ provinceCode: selectedProv, ...newDist, flagActive: '1', actor: 'admin' })
      setNewDist({ districtCode: '', districtName: '', remark: '' })
      setFlash({ ok: true, text: r.data.msg })
      loadDistricts(selectedProv)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Danh mục Đơn vị · Đại lý · Kho hàng · Địa giới Quận/Huyện</h1>
        <div className="sp" />
        <input style={{ maxWidth: 220 }} placeholder="Tìm mã, tên, địa chỉ…" value={q} onChange={(e) => setQ(e.target.value)} />
        <ExportButtons
          onError={(text) => setFlash({ ok: false, text })}
          getPayload={() => tab === 'dealers' ? ({
            title: 'Danh mục Đơn vị Mst_Dealer',
            fileName: 'MiniTrace-Dealers',
            headers: ['DLCode', 'Tên đơn vị', 'ĐV cha', 'Kho', 'PMType', 'Cấp', 'Trạng thái'],
            rows: filteredDealers.map((d) => [d.dlCode, d.dlName, d.dlCodeParent || '', d.invCode || '', d.pmType || '', d.dlLevel, d.flagActive === '1' ? 'Hoạt động' : 'Ngừng'])
          }) : tab === 'agents' ? ({
            title: 'Danh mục Đại lý Mst_Agent',
            fileName: 'MiniTrace-Agents',
            headers: ['Mã ĐL', 'Tên đại lý', 'Tỉnh', 'Quận/Huyện', 'Địa chỉ'],
            rows: filteredAgents.map((a) => [a.agentCode, a.agentName, a.provinceCode, a.districtCode, a.agentAddress || ''])
          }) : tab === 'invs' ? ({
            title: 'Danh mục Kho hàng Mst_Inventory',
            fileName: 'MiniTrace-Inventories',
            headers: ['Mã kho', 'Tên kho', 'Cấp', 'Loại', 'Địa chỉ'],
            rows: filteredInvs.map((i) => [i.invCode, i.invName, i.invLevelType, i.invType, i.invAddress || ''])
          }) : ({
            title: `Danh mục Quận/Huyện (${selectedProv})`,
            fileName: 'MiniTrace-Districts',
            headers: ['Tỉnh', 'Mã Quận/Huyện', 'Tên Quận/Huyện', 'Ghi chú'],
            rows: filteredDists.map((d) => [d.provinceCode || selectedProv, d.districtCode, d.districtName, d.remark || ''])
          })}
        />
      </div>
      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'dealers' ? 'active' : ''}`} onClick={() => switchOrgTab('dealers')}>Đơn vị nội bộ</button>
        <button type="button" className={`tab-btn ${tab === 'agents' ? 'active' : ''}`} onClick={() => switchOrgTab('agents')}>Đại lý phân phối</button>
        <button type="button" className={`tab-btn ${tab === 'invs' ? 'active' : ''}`} onClick={() => switchOrgTab('invs')}>Kho hàng</button>
        <button type="button" className={`tab-btn ${tab === 'geo' ? 'active' : ''}`} onClick={() => switchOrgTab('geo')}>Địa giới Quận/Huyện</button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {tab === 'dealers' && (
        <div className="card" style={{ padding: 0 }}>
          <div style={{ padding: '12px 16px', borderBottom: '1px solid var(--line)', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
            <b>Đơn vị nội bộ ({dealersData.totalCount} đơn vị)</b>
            <button type="button" className="btn sm" onClick={() => setDealerModal({ __isNew: true })}>+ Thêm đơn vị</button>
          </div>
          <div className="table-scroll">
            <table>
              <thead><tr><th>DLCode</th><th>Tên đơn vị</th><th>Đơn vị cha</th><th>Kho</th><th>PMType</th><th>Cấp</th><th>Trạng thái</th><th className="right">Thao tác</th></tr></thead>
              <tbody>
                {loading && <tr><td colSpan={8} className="muted center" style={{ padding: 20 }}>Đang tải dữ liệu đơn vị…</td></tr>}
                {!loading && pgDealers.pagedRows.map((d) => (
                  <tr key={d.dlCode} className="clickable" onClick={() => setOrgDrawer({ kind: 'dealer', item: d })} onDoubleClick={() => setOrgDrawer({ kind: 'dealer', item: d })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                    <td className="mono"><b>{d.dlCode}</b></td><td>{d.dlName}</td><td className="mono">{d.dlCodeParent || '—'}</td>
                    <td className="mono">{d.invCode || '—'}</td><td>{d.pmType || '—'}</td><td>{d.dlLevel}</td>
                    <td><Badge text={d.flagActive === '1' ? 'Hoạt động' : 'Ngừng'} css={d.flagActive === '1' ? 'success' : 'secondary'} /></td>
                    <td className="right" onClick={(e) => e.stopPropagation()}>
                      <button type="button" className="btn xs ghost" onClick={() => setDealerModal(d)} style={{ marginRight: 4 }}>Sửa</button>
                      <button type="button" className="btn xs danger" onClick={async () => { try { const r = await api.deleteMstDealer(d.dlCode); setFlash({ ok: true, text: r.data.msg }); loadAll() } catch (e) { setFlash({ ok: false, text: e.message }) } }}>Xóa</button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pagination page={pgDealers.page} pageSize={pgDealers.pageSize} totalCount={pgDealers.totalCount} onPage={pgDealers.setPage} onPageSize={pgDealers.setPageSize} />
        </div>
      )}

      {tab === 'agents' && (
        <>
          <div className="card">
            <h3>Thêm Đại lý mới</h3>
            <div className="grid-3">
              <Field label="Mã đại lý *"><input className="mono" value={newAgent.agentCode} onChange={(e) => setNewAgent({ ...newAgent, agentCode: e.target.value })} placeholder="VD: DL-DN03" /></Field>
              <Field label="Tên đại lý *"><input value={newAgent.agentName} onChange={(e) => setNewAgent({ ...newAgent, agentName: e.target.value })} /></Field>
              <Field label="Địa chỉ"><input value={newAgent.agentAddress} onChange={(e) => setNewAgent({ ...newAgent, agentAddress: e.target.value })} /></Field>
            </div>
            <div style={{ marginTop: 10, textAlign: 'right' }}><button type="button" className="btn sm" onClick={addAgent}>+ Thêm đại lý</button></div>
          </div>
          <div className="card" style={{ padding: 0 }}>
            <table>
              <thead><tr><th>Mã ĐL</th><th>Tên đại lý</th><th>Tỉnh / Huyện</th><th>Địa chỉ</th><th>Trạng thái</th></tr></thead>
              <tbody>
                {pgAgents.pagedRows.map((a) => (
                  <tr key={a.agentCode} className="clickable" onClick={() => setOrgDrawer({ kind: 'agent', item: a })} onDoubleClick={() => setOrgDrawer({ kind: 'agent', item: a })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                    <td className="mono"><b>{a.agentCode}</b></td><td>{a.agentName}</td><td>{a.provinceCode} / {a.districtCode}</td>
                    <td>{a.agentAddress || '—'}</td><td><Badge text={a.flagActive === '1' ? 'Hoạt động' : 'Ngừng'} css="success" /></td>
                  </tr>
                ))}
              </tbody>
            </table>
            <Pagination page={pgAgents.page} pageSize={pgAgents.pageSize} totalCount={pgAgents.totalCount} onPage={pgAgents.setPage} onPageSize={pgAgents.setPageSize} />
          </div>
        </>
      )}

      {tab === 'invs' && (
        <>
          <div className="card">
            <h3>Thêm Kho hàng mới</h3>
            <div className="grid-4">
              <Field label="Mã kho *"><input className="mono" value={newInv.invCode} onChange={(e) => setNewInv({ ...newInv, invCode: e.target.value })} placeholder="VD: KHO-MN" /></Field>
              <Field label="Tên kho *"><input value={newInv.invName} onChange={(e) => setNewInv({ ...newInv, invName: e.target.value })} /></Field>
              <Field label="Cấp kho">
                <select value={newInv.invLevelType} onChange={(e) => setNewInv({ ...newInv, invLevelType: e.target.value })}>
                  <option value="ROOT">ROOT</option><option value="FACTORY">FACTORY</option><option value="SHELF">SHELF</option>
                </select>
              </Field>
              <Field label="Địa chỉ"><input value={newInv.invAddress} onChange={(e) => setNewInv({ ...newInv, invAddress: e.target.value })} /></Field>
            </div>
            <div style={{ marginTop: 10, textAlign: 'right' }}><button type="button" className="btn sm" onClick={addInv}>+ Thêm kho</button></div>
          </div>
          <div className="card" style={{ padding: 0 }}>
            <table>
              <thead><tr><th>Mã kho</th><th>Tên kho</th><th>Cấp</th><th>Loại</th><th>Địa chỉ</th><th>Liên hệ</th></tr></thead>
              <tbody>
                {pgInvs.pagedRows.map((i) => (
                  <tr key={i.invCode} className="clickable" onClick={() => setOrgDrawer({ kind: 'inv', item: i })} onDoubleClick={() => setOrgDrawer({ kind: 'inv', item: i })} title="Nhấp đúp để xem chi tiết" style={{ cursor: 'pointer' }}>
                    <td className="mono"><b>{i.invCode}</b></td><td>{i.invName}</td><td>{i.invLevelType}</td><td>{i.invType}</td>
                    <td>{i.invAddress || '—'}</td><td>{i.invContactName || '—'} {i.invContactPhone || ''}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <Pagination page={pgInvs.page} pageSize={pgInvs.pageSize} totalCount={pgInvs.totalCount} onPage={pgInvs.setPage} onPageSize={pgInvs.setPageSize} />
          </div>
        </>
      )}

      {tab === 'geo' && (
        <div className="grid-2">
          <div className="card">
            <h3>Tỉnh / Thành phố ({provinces.length})</h3>
            <table>
              <thead><tr><th>Mã</th><th>Tên tỉnh/thành</th></tr></thead>
              <tbody>
                {filteredProvs.map((p) => (
                  <tr key={p.provinceCode} className={selectedProv === p.provinceCode ? 'selected' : ''} style={{ cursor: 'pointer' }} onClick={() => loadDistricts(p.provinceCode)} onDoubleClick={openRowDetail} title="Nhấp đúp để xem chi tiết">
                    <td className="mono"><b>{p.provinceCode}</b></td><td>{p.provinceName}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div className="card">
            <h3>Quận / Huyện thuộc {selectedProv || '—'} ({filteredDists.length})</h3>
            <div className="row" style={{ marginBottom: 12, alignItems: 'flex-end' }}>
              <Field label="Mã quận"><input className="mono" value={newDist.districtCode} onChange={(e) => setNewDist({ ...newDist, districtCode: e.target.value })} /></Field>
              <Field label="Tên quận/huyện"><input value={newDist.districtName} onChange={(e) => setNewDist({ ...newDist, districtName: e.target.value })} /></Field>
              <div style={{ flex: 'none' }}><button type="button" className="btn sm" onClick={addDistrict}>+ Lưu</button></div>
            </div>
            <table>
              <thead><tr><th>Mã</th><th>Tên quận/huyện</th><th>Ghi chú</th></tr></thead>
              <tbody>
                {pgDists.pagedRows.map((d) => <tr key={d.districtCode} {...ROW}><td className="mono">{d.districtCode}</td><td>{d.districtName}</td><td className="muted">{d.remark || '—'}</td></tr>)}
              </tbody>
            </table>
            <Pagination page={pgDists.page} pageSize={pgDists.pageSize} totalCount={pgDists.totalCount} onPage={pgDists.setPage} onPageSize={pgDists.setPageSize} />
          </div>
        </div>
      )}

      {dealerModal && (
        <DealerFormModal
          initial={dealerModal}
          invs={invs}
          onClose={() => setDealerModal(null)}
          onSaved={(msg) => { setDealerModal(null); setFlash({ ok: true, text: msg }); loadAll() }}
        />
      )}

      {orgDrawer && (
        <DetailDrawer
          title={orgDrawer.kind === 'dealer' ? `Đơn vị: ${orgDrawer.item.dlName}` : orgDrawer.kind === 'agent' ? `Đại lý: ${orgDrawer.item.agentName}` : `Kho hàng: ${orgDrawer.item.invName}`}
          onClose={() => setOrgDrawer(null)}
          footer={orgDrawer.kind === 'dealer' && (
            <button type="button" className="btn sm" onClick={() => { const d = orgDrawer.item; setOrgDrawer(null); setDealerModal(d) }}>
              Chỉnh sửa Đơn vị
            </button>
          )}
        >
          {orgDrawer.kind === 'dealer' && (
            <dl className="dl">
              <dt>Mã đơn vị</dt><dd className="mono">{orgDrawer.item.dlCode}</dd>
              <dt>Tên đơn vị</dt><dd><b>{orgDrawer.item.dlName}</b></dd>
              <dt>Đơn vị cha</dt><dd className="mono">{orgDrawer.item.dlCodeParent || '—'}</dd>
              <dt>Kho mặc định</dt><dd className="mono">{orgDrawer.item.invCode || '—'}</dd>
              <dt>Nhóm SP</dt><dd>{orgDrawer.item.pmType || '—'}</dd>
              <dt>Cấp</dt><dd>{orgDrawer.item.dlLevel}</dd>
              <dt>Ghi chú</dt><dd>{orgDrawer.item.remark || '—'}</dd>
            </dl>
          )}
          {orgDrawer.kind === 'agent' && (
            <dl className="dl">
              <dt>Mã đại lý</dt><dd className="mono">{orgDrawer.item.agentCode}</dd>
              <dt>Tên đại lý</dt><dd><b>{orgDrawer.item.agentName}</b></dd>
              <dt>Tỉnh / Huyện</dt><dd>{orgDrawer.item.provinceCode} / {orgDrawer.item.districtCode}</dd>
              <dt>Địa chỉ</dt><dd>{orgDrawer.item.agentAddress || '—'}</dd>
            </dl>
          )}
          {orgDrawer.kind === 'inv' && (
            <dl className="dl">
              <dt>Mã kho</dt><dd className="mono">{orgDrawer.item.invCode}</dd>
              <dt>Tên kho</dt><dd><b>{orgDrawer.item.invName}</b></dd>
              <dt>Cấp / Loại</dt><dd>{orgDrawer.item.invLevelType} / {orgDrawer.item.invType}</dd>
              <dt>Địa chỉ</dt><dd>{orgDrawer.item.invAddress || '—'}</dd>
              <dt>Liên hệ</dt><dd>{orgDrawer.item.invContactName || '—'} {orgDrawer.item.invContactPhone || ''}</dd>
            </dl>
          )}
        </DetailDrawer>
      )}
    </>
  )
}

function DealerFormModal({ initial, invs, onClose, onSaved }) {
  const isNew = !!initial.__isNew
  const [f, setF] = useState({
    dlCode: initial.dlCode || '',
    dlName: initial.dlName || '',
    dlCodeParent: initial.dlCodeParent || 'HUNGYEN',
    invCode: initial.invCode || invs[0]?.invCode || 'HUNGYEN',
    pmType: initial.pmType || 'SV',
    dlLevel: initial.dlLevel ?? 2,
    remark: initial.remark || '',
    flagActive: initial.flagActive ?? '1'
  })
  const [err, setErr] = useState('')

  const save = async () => {
    try {
      const payload = { ...f, dlLevel: Number(f.dlLevel), actor: 'admin' }
      const r = isNew ? await api.createMstDealer(payload) : await api.updateMstDealer(f.dlCode, payload)
      onSaved(r.data.msg || 'Đã lưu đơn vị.')
    } catch (e) {
      setErr(e.message)
    }
  }

  return (
    <Modal title={isNew ? 'Thêm Đơn vị mới' : `Sửa Đơn vị: ${f.dlCode}`} onClose={onClose}>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="grid-2">
        <Field label="Mã đơn vị *"><input value={f.dlCode} disabled={!isNew} onChange={(e) => setF({ ...f, dlCode: e.target.value })} /></Field>
        <Field label="Tên đơn vị *"><input value={f.dlName} onChange={(e) => setF({ ...f, dlName: e.target.value })} /></Field>
        <Field label="Đơn vị cha"><input value={f.dlCodeParent} onChange={(e) => setF({ ...f, dlCodeParent: e.target.value })} /></Field>
        <Field label="Kho mặc định">
          <select value={f.invCode} onChange={(e) => setF({ ...f, invCode: e.target.value })}>
            {invs.length > 0
              ? invs.map((i) => <option key={i.invCode} value={i.invCode}>{i.invCode} — {i.invName}</option>)
              : <option value={f.invCode || 'HUNGYEN'}>{f.invCode || 'HUNGYEN'}</option>}
          </select>
        </Field>
        <Field label="Nhóm SP"><input value={f.pmType} onChange={(e) => setF({ ...f, pmType: e.target.value })} /></Field>
        <Field label="Cấp đơn vị"><input type="number" value={f.dlLevel} onChange={(e) => setF({ ...f, dlLevel: e.target.value })} /></Field>
      </div>
      <Field label="Ghi chú"><input value={f.remark} onChange={(e) => setF({ ...f, remark: e.target.value })} /></Field>
      <div style={{ marginTop: 14, textAlign: 'right' }}>
        <button type="button" className="btn" onClick={save}>{isNew ? 'Tạo đơn vị' : 'Lưu cập nhật'}</button>
      </div>
    </Modal>
  )
}

export function SystemAdminPage({ initialTab = 'groups' }) {
  const [searchParams, setSearchParams] = useSearchParams()
  const urlTab = searchParams.get('tab') || initialTab
  const [tab, setTab] = useState(urlTab) // 'groups' | 'notify' | 'orgs'
  const [q, setQ] = useState('')
  const [statusFilter, setStatusFilter] = useState('all') // 'all' | 'active' | 'inactive'
  const [showCreateForm, setShowCreateForm] = useState(false)
  const [groups, setGroups] = useState([])
  const [allUsers, setAllUsers] = useState([])
  const [notifs, setNotifs] = useState([])
  const [orgsData, setOrgsData] = useState({ currentApiKey: '', items: [] })
  const [promoPopup, setPromoPopup] = useState(null)
  const [flash, setFlash] = useState(null)

  const [newGroup, setNewGroup] = useState({ code: '', dlCode: 'HUNGYEN', description: '', enable: true })
  const [permModal, setPermModal] = useState(null) // { type: 'users' | 'modules', groupCode }
  const [newNotif, setNewNotif] = useState({ notiFSNo: '', notifyDesc: '', effDateStart: '2026-01-01', effDateEnd: '2026-12-31', remark: '' })
  const [newOrgName, setNewOrgName] = useState('')

  const loadAll = async () => {
    try {
      const [gRes, uRes, nRes, oRes] = await Promise.all([
        api.sysGroups(),
        api.sysUsers().catch(() => ({ data: [] })), // chỉ quản trị xem danh sách tài khoản
        api.notifyForSearch(true),
        api.orgs()
      ])
      setGroups(gRes.data || [])
      setAllUsers(uRes.data || [])
      setNotifs(nRes.data?.items || [])
      setOrgsData(oRes.data || { items: [] })
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  useEffect(() => { loadAll() }, [])
  useEffect(() => { setTab(urlTab || initialTab); setStatusFilter('all'); setShowCreateForm(false) }, [urlTab, initialTab])

  const switchSysTab = (t) => {
    setTab(t)
    setSearchParams({ tab: t })
  }

  const filterSys = (list) => {
    const t = q.trim().toLowerCase()
    if (!t) return list
    return list.filter((x) => Object.values(x).some((v) => String(v ?? '').toLowerCase().includes(t)))
  }
  const filteredGroups = useMemo(() => {
    return filterSys(groups).filter((g) => statusFilter === 'all' || (statusFilter === 'active' ? g.enable : !g.enable))
  }, [groups, q, statusFilter])
  const filteredNotifs = useMemo(() => {
    return filterSys(notifs).filter((n) => statusFilter === 'all' || (statusFilter === 'active' ? n.flagActive === '1' : n.flagActive !== '1'))
  }, [notifs, q, statusFilter])
  const filteredOrgs = useMemo(() => filterSys(orgsData.items || []), [orgsData.items, q])
  const pgGroups = usePagination(filteredGroups, 10)
  const pgNotifs = usePagination(filteredNotifs, 10)
  const pgOrgs = usePagination(filteredOrgs, 10)

  const activeNotifsCount = useMemo(() => notifs.filter((n) => n.flagActive === '1').length, [notifs])
  const activeGroupsCount = useMemo(() => groups.filter((g) => g.enable).length, [groups])

  const fmtViDate = (raw) => {
    if (!raw) return '—'
    const m = String(raw).match(/^(\d{4})-(\d{2})-(\d{2})/)
    return m ? `${m[3]}/${m[2]}/${m[1]}` : raw
  }

  const openPromoPopup = async () => {
    try {
      const r = await api.lookupPromotions({ q })
      setPromoPopup(r.data)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const addGroup = async () => {
    try {
      const r = await api.createSysGroup({ ...newGroup, actor: 'admin' })
      setNewGroup({ code: '', dlCode: 'HUNGYEN', description: '', enable: true })
      setShowCreateForm(false)
      setFlash({ ok: true, text: r.data.msg })
      loadAll()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const addNotif = async () => {
    try {
      const r = await api.saveNotifyForSearch({ ...newNotif, flagActive: '1', actor: 'admin' })
      setNewNotif({ notiFSNo: '', notifyDesc: '', effDateStart: '2026-01-01', effDateEnd: '2026-12-31', remark: '' })
      setShowCreateForm(false)
      setFlash({ ok: true, text: r.data.msg })
      loadAll()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const createOrg = async () => {
    try {
      const r = await api.registerOrg(newOrgName)
      setNewOrgName('')
      await api.switchOrg(r.data.orgId)
      setFlash({ ok: true, text: `Đã tạo & chuyển sang tổ chức mới Mã kết nối, chỉ hiện một lần: ${r.data.apiKey}` })
      loadAll()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const heading = tab === 'notify'
    ? { title: 'Chương trình Khuyến mãi khi Quét tem', sub: 'Cấu hình ưu đãi & thông điệp tự động hiển thị trên điện thoại khách hàng ngay khi họ quét mã QR / tem xác thực.' }
    : tab === 'groups'
      ? { title: 'Nhóm người dùng & Phân quyền truy cập', sub: 'Quản lý danh sách nhóm nhân sự, tìm kiếm nhanh và gán thành viên hoặc quyền thao tác từng chức năng.' }
      : { title: 'Quản lý Tổ chức & Chi nhánh', sub: 'Danh sách các đơn vị / tổ chức đang dùng chung hạ tầng truy xuất nguồn gốc.' }

  return (
    <>
      <div className="toolbar">
        <div style={{ minWidth: 0 }}>
          <h1 style={{ margin: 0 }}>{heading.title}</h1>
          <div className="muted" style={{ marginTop: 2 }}>{heading.sub}</div>
        </div>
        <div className="sp" />
        {tab === 'notify' && (
          <button type="button" className="btn ghost sm" onClick={openPromoPopup}>Xem trước trên điện thoại khách</button>
        )}
        <ExportButtons
          onError={(text) => setFlash({ ok: false, text })}
          getPayload={() => tab === 'groups' ? ({
            title: 'Danh sách Nhóm người dùng & Phân quyền',
            fileName: 'MiniTrace-NhomQuyen',
            headers: ['Mã nhóm', 'Đơn vị', 'Mô tả', 'Trạng thái'],
            rows: filteredGroups.map((g) => [g.code, g.dlCode, g.description, g.enable ? 'Kích hoạt' : 'Tắt'])
          }) : tab === 'notify' ? ({
            title: 'Danh sách Chương trình Khuyến mãi Quét tem',
            fileName: 'MiniTrace-KhuyenMai',
            headers: ['Mã chương trình', 'Nội dung khuyến mãi', 'Từ ngày', 'Đến ngày', 'Trạng thái'],
            rows: filteredNotifs.map((n) => [n.notiFSNo, n.notifyDesc, fmtViDate(n.effDateStart), fmtViDate(n.effDateEnd), n.flagActive === '1' ? 'Đang chạy' : 'Tạm tắt'])
          }) : ({
            title: 'Danh sách Tổ chức',
            fileName: 'MiniTrace-Orgs',
            headers: ['Tên tổ chức', 'Mã kết nối', 'Trạng thái'],
            rows: filteredOrgs.map((o) => [o.name, o.apiKey, o.isCurrent ? 'Đang hoạt động' : '—'])
          })}
        />
        {(tab === 'notify' || tab === 'groups') && (
          <button type="button" className="btn sm" onClick={() => setShowCreateForm((v) => !v)}>
            {showCreateForm ? 'Đóng biểu mẫu' : (tab === 'notify' ? '+ Tạo chương trình mới' : '+ Tạo nhóm mới')}
          </button>
        )}
      </div>
      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'notify' ? 'active' : ''}`} onClick={() => switchSysTab('notify')}>Khuyến mãi quét tem ({notifs.length})</button>
        <button type="button" className={`tab-btn ${tab === 'groups' ? 'active' : ''}`} onClick={() => switchSysTab('groups')}>Nhóm người dùng &amp; Phân quyền ({groups.length})</button>
        <button type="button" className={`tab-btn ${tab === 'orgs' ? 'active' : ''}`} onClick={() => switchSysTab('orgs')}>Tổ chức / Chi nhánh ({orgsData.items?.length || 0})</button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      {tab === 'groups' && (
        <>
          <div className="kpi-grid" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(180px, 1fr))' }}>
            <div className="kpi"><div className="kpi-label">Tổng số nhóm quyền</div><div className="kpi-val">{groups.length}</div></div>
            <div className="kpi"><div className="kpi-label">Đang kích hoạt</div><div className="kpi-val" style={{ color: 'var(--ok)' }}>{activeGroupsCount}</div></div>
            <div className="kpi"><div className="kpi-label">Nhân sự toàn hệ thống</div><div className="kpi-val">{allUsers.length}</div></div>
          </div>

          <div className="filter-bar" data-testid="groups-filter-bar">
            <div className="f-item" style={{ flex: 2, minWidth: 220 }}>
              <label htmlFor="groups-search-input">Tìm kiếm nhóm người dùng</label>
              <input
                id="groups-search-input"
                data-testid="groups-search-input"
                value={q}
                onChange={(e) => { setQ(e.target.value); pgGroups.setPage(1) }}
                placeholder="Nhập mã nhóm, mã đơn vị hoặc mô tả (VD: KHO, ADMIN, Kinh doanh)…"
              />
            </div>
            <div className="f-item" style={{ maxWidth: 200 }}>
              <label htmlFor="groups-status-filter">Trạng thái</label>
              <select id="groups-status-filter" value={statusFilter} onChange={(e) => { setStatusFilter(e.target.value); pgGroups.setPage(1) }}>
                <option value="all">Tất cả trạng thái</option>
                <option value="active">Đang kích hoạt</option>
                <option value="inactive">Đang tạm tắt</option>
              </select>
            </div>
            <div style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
              <button type="button" className="btn ghost sm" onClick={() => { setQ(''); setStatusFilter('all'); pgGroups.setPage(1) }}>Đặt lại</button>
              <span className="pill">Hiển thị {filteredGroups.length} / {groups.length} nhóm</span>
            </div>
          </div>

          {showCreateForm && (
            <div className="card">
              <h3>Tạo nhóm người dùng mới</h3>
              <div className="grid-3">
                <Field label="Mã nhóm *"><input className="mono" value={newGroup.code} onChange={(e) => setNewGroup({ ...newGroup, code: e.target.value })} placeholder="VD: KHO_HUNG_YEN" /></Field>
                <Field label="Mã đơn vị áp dụng *"><input className="mono" value={newGroup.dlCode} onChange={(e) => setNewGroup({ ...newGroup, dlCode: e.target.value })} /></Field>
                <Field label="Tên / Mô tả nhóm *"><input value={newGroup.description} onChange={(e) => setNewGroup({ ...newGroup, description: e.target.value })} placeholder="VD: Nhân sự Kho thành phẩm" /></Field>
              </div>
              <div style={{ marginTop: 10, textAlign: 'right' }}><button type="button" className="btn sm" onClick={addGroup}>Lưu nhóm mới</button></div>
            </div>
          )}

          <div className="card" style={{ padding: 0 }}>
            <div className="table-scroll">
              <table>
                <thead><tr><th>Mã nhóm</th><th>Đơn vị</th><th>Mô tả nhóm quyền</th><th>Trạng thái</th><th className="right">Phân quyền</th></tr></thead>
                <tbody>
                  {pgGroups.pagedRows.map((g) => (
                    <tr key={g.code} {...ROW}>
                      <td className="mono"><b>{g.code}</b></td><td className="mono">{g.dlCode}</td><td>{g.description}</td>
                      <td><Badge text={g.enable ? 'Đang kích hoạt' : 'Tạm tắt'} css={g.enable ? 'success' : 'secondary'} /></td>
                      <td className="right">
                        <button type="button" className="btn xs ghost" onClick={() => setPermModal({ type: 'users', groupCode: g.code })} style={{ marginRight: 4 }}>Thành viên</button>
                        <button type="button" className="btn xs ghost" onClick={() => setPermModal({ type: 'modules', groupCode: g.code })} style={{ marginRight: 4 }}>Chức năng / Quyền</button>
                        <button type="button" className="btn xs danger" onClick={async () => { try { const r = await api.deleteSysGroup(g.code); setFlash({ ok: true, text: r.data.msg }); loadAll() } catch (e) { setFlash({ ok: false, text: e.message }) } }}>Xóa</button>
                      </td>
                    </tr>
                  ))}
                  {pgGroups.pagedRows.length === 0 && (
                    <tr><td colSpan={5} className="muted center" style={{ padding: 24 }}>Không tìm thấy nhóm người dùng phù hợp từ khóa.</td></tr>
                  )}
                </tbody>
              </table>
            </div>
            <Pagination page={pgGroups.page} pageSize={pgGroups.pageSize} totalCount={pgGroups.totalCount} onPage={pgGroups.setPage} />
          </div>
        </>
      )}

      {tab === 'notify' && (
        <>
          <div className="kpi-grid" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(180px, 1fr))' }}>
            <div className="kpi"><div className="kpi-label">Tổng chương trình</div><div className="kpi-val">{notifs.length}</div></div>
            <div className="kpi"><div className="kpi-label">Đang hiển thị cho khách</div><div className="kpi-val" style={{ color: 'var(--ok)' }}>{activeNotifsCount}</div></div>
            <div className="kpi"><div className="kpi-label">Tạm tắt / Lưu trữ</div><div className="kpi-val" style={{ color: 'var(--text-muted)' }}>{Math.max(0, notifs.length - activeNotifsCount)}</div></div>
          </div>

          <div className="filter-bar" data-testid="promo-filter-bar">
            <div className="f-item" style={{ flex: 2, minWidth: 220 }}>
              <label htmlFor="promo-search-input">Tìm chương trình khuyến mãi</label>
              <input
                id="promo-search-input"
                value={q}
                onChange={(e) => { setQ(e.target.value); pgNotifs.setPage(1) }}
                placeholder="Tìm theo mã chương trình hoặc nội dung ưu đãi…"
              />
            </div>
            <div className="f-item" style={{ maxWidth: 200 }}>
              <label htmlFor="promo-status-filter">Trạng thái áp dụng</label>
              <select id="promo-status-filter" value={statusFilter} onChange={(e) => { setStatusFilter(e.target.value); pgNotifs.setPage(1) }}>
                <option value="all">Tất cả</option>
                <option value="active">Đang chạy</option>
                <option value="inactive">Tạm tắt</option>
              </select>
            </div>
            <div style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
              <button type="button" className="btn ghost sm" onClick={() => { setQ(''); setStatusFilter('all'); pgNotifs.setPage(1) }}>Đặt lại</button>
              <span className="pill">Hiển thị {filteredNotifs.length} / {notifs.length} chương trình</span>
            </div>
          </div>

          {showCreateForm && (
            <div className="card">
              <h3>Tạo hoặc cập nhật chương trình khuyến mãi quét tem</h3>
              <div className="grid-4">
                <Field label="Mã chương trình *"><input className="mono" value={newNotif.notiFSNo} onChange={(e) => setNewNotif({ ...newNotif, notiFSNo: e.target.value })} placeholder="VD: KM-2026-09" /></Field>
                <Field label="Áp dụng từ ngày"><input type="date" value={newNotif.effDateStart} onChange={(e) => setNewNotif({ ...newNotif, effDateStart: e.target.value })} /></Field>
                <Field label="Đến hết ngày"><input type="date" value={newNotif.effDateEnd} onChange={(e) => setNewNotif({ ...newNotif, effDateEnd: e.target.value })} /></Field>
                <Field label="Điều kiện / Ghi chú"><input value={newNotif.remark} onChange={(e) => setNewNotif({ ...newNotif, remark: e.target.value })} placeholder="VD: Áp dụng toàn quốc" /></Field>
              </div>
              <Field label="Nội dung ưu đãi gửi tới khách hàng *">
                <input value={newNotif.notifyDesc} onChange={(e) => setNewNotif({ ...newNotif, notifyDesc: e.target.value })} placeholder="VD: Tặng phiếu bảo hành mở rộng 12 tháng + giảm 10% khi kích hoạt tem QR" />
              </Field>
              <div style={{ marginTop: 10, textAlign: 'right' }}><button type="button" className="btn sm" onClick={addNotif}>Lưu chương trình</button></div>
            </div>
          )}

          <div className="charts-grid">
            <div className="card" style={{ padding: 0, marginBottom: 0 }}>
              <div className="card-header" style={{ padding: '14px 16px 10px', marginBottom: 0 }}>
                <h2 className="card-title">Danh sách chương trình khuyến mãi</h2>
                <span className="muted">Hiển thị tự động trên màn hình kết quả quét QR</span>
              </div>
              <div className="table-scroll">
                <table>
                  <thead><tr><th>Mã CT</th><th>Nội dung ưu đãi cho khách hàng</th><th>Thời gian áp dụng</th><th>Trạng thái</th></tr></thead>
                  <tbody>
                    {pgNotifs.pagedRows.map((n) => (
                      <tr key={n.notiFSNo} {...ROW}>
                        <td className="mono"><b>{n.notiFSNo}</b></td>
                        <td>
                          <div style={{ fontWeight: 600 }}>{n.notifyDesc}</div>
                          {n.remark && <div className="muted" style={{ fontSize: 12, marginTop: 2 }}>{n.remark}</div>}
                        </td>
                        <td style={{ whiteSpace: 'nowrap' }}>{fmtViDate(n.effDateStart)} → {fmtViDate(n.effDateEnd)}</td>
                        <td><Badge text={n.flagActive === '1' ? 'Đang chạy' : 'Tạm tắt'} css={n.flagActive === '1' ? 'success' : 'secondary'} /></td>
                      </tr>
                    ))}
                    {pgNotifs.pagedRows.length === 0 && (
                      <tr><td colSpan={4} className="muted center" style={{ padding: 24 }}>Chưa có chương trình khuyến mãi nào khớp bộ lọc.</td></tr>
                    )}
                  </tbody>
                </table>
              </div>
              <Pagination page={pgNotifs.page} pageSize={pgNotifs.pageSize} totalCount={pgNotifs.totalCount} onPage={pgNotifs.setPage} />
            </div>

            <div className="card" style={{ marginBottom: 0, background: 'linear-gradient(180deg, #f0fdf4 0%, #ffffff 100%)', borderColor: 'var(--brand-border)' }}>
              <div className="card-header">
                <div>
                  <h2 className="card-title">Xem trước trên điện thoại khách</h2>
                  <div className="muted">Nội dung khách nhìn thấy sau khi quét mã QR tem</div>
                </div>
                <span className="badge success">Trực quan</span>
              </div>
              <div style={{ background: '#fff', border: '1px solid var(--border)', borderRadius: 14, padding: 14, boxShadow: 'var(--shadow-xs)' }}>
                <div style={{ fontSize: 11.5, fontWeight: 700, color: 'var(--brand)', textTransform: 'uppercase', marginBottom: 6 }}>
                  Ưu đãi chính hãng đang áp dụng
                </div>
                {notifs.filter((n) => n.flagActive === '1').slice(0, 3).map((n) => (
                  <div key={n.notiFSNo} className="promo-card" style={{ cursor: 'default' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8, alignItems: 'center' }}>
                      <span className="mono" style={{ fontWeight: 700, fontSize: 12, color: '#854d0e' }}>{n.notiFSNo}</span>
                      <span className="muted" style={{ fontSize: 11 }}>{fmtViDate(n.effDateStart)} – {fmtViDate(n.effDateEnd)}</span>
                    </div>
                    <div style={{ fontWeight: 600, marginTop: 4, color: '#0f172a' }}>{n.notifyDesc}</div>
                  </div>
                ))}
                {activeNotifsCount === 0 && (
                  <div className="muted" style={{ padding: 12, textAlign: 'center' }}>
                    Chưa có chương trình nào đang bật. Bấm <b>+ Tạo chương trình mới</b> để thêm ưu đãi đầu tiên.
                  </div>
                )}
              </div>
            </div>
          </div>
        </>
      )}

      {tab === 'orgs' && (
        <>
          <div className="filter-bar">
            <div className="f-item" style={{ flex: 2, minWidth: 220 }}>
              <label htmlFor="orgs-search-input">Tìm tổ chức / chi nhánh</label>
              <input id="orgs-search-input" value={q} onChange={(e) => { setQ(e.target.value); pgOrgs.setPage(1) }} placeholder="Nhập tên tổ chức…" />
            </div>
            <div className="f-item" style={{ flex: 2, minWidth: 220 }}>
              <label htmlFor="orgs-new-input">Đăng ký Tổ chức mới</label>
              <input id="orgs-new-input" value={newOrgName} onChange={(e) => setNewOrgName(e.target.value)} placeholder="VD: Công ty ABC..." />
            </div>
            <button type="button" className="btn sm" onClick={createOrg}>+ Tạo &amp; Chuyển Tổ chức</button>
          </div>
          <div className="card" style={{ padding: 0 }}>
            <div className="table-scroll">
              <table>
                <thead><tr><th>Tên tổ chức</th><th>Mã kết nối</th><th>Trạng thái</th><th className="right">Chuyển đổi</th></tr></thead>
                <tbody>
                  {pgOrgs.pagedRows.map((o) => (
                    <tr key={o.id} className={o.isCurrent ? 'selected' : ''} {...ROW}>
                      <td><b>{o.name}</b></td>
                      <td className="mono">{o.apiKey}</td>
                      <td>{o.isCurrent ? <Badge text="Đang hoạt động" css="success" /> : <span className="muted">—</span>}</td>
                      <td className="right">
                        <button
                          type="button"
                          className="btn xs ghost"
                          disabled={o.isCurrent || !orgsData.canSwitch}
                          onClick={async () => {
                            const r = await api.switchOrg(o.id)
                            setFlash({ ok: true, text: r.data.msg })
                            loadAll()
                          }}
                        >
                          Chuyển sang Tổ chức này
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination page={pgOrgs.page} pageSize={pgOrgs.pageSize} totalCount={pgOrgs.totalCount} onPage={pgOrgs.setPage} />
          </div>
        </>
      )}

      {permModal && (
        <GroupPermissionModal
          type={permModal.type}
          groupCode={permModal.groupCode}
          allUsers={allUsers}
          onClose={() => setPermModal(null)}
          onSaved={(msg) => { setPermModal(null); setFlash({ ok: true, text: msg }) }}
        />
      )}

      {promoPopup && (
        <Modal title="Thông báo Khuyến mãi" onClose={() => setPromoPopup(null)}>
          <div style={{ textAlign: 'center', padding: '6px 0 12px' }}>
            <div style={{ fontWeight: 700, fontSize: 15, color: 'var(--brand)', marginBottom: 8 }}>{promoPopup.company}</div>
            {(promoPopup.items || []).map((it) => (
              <div key={it.notiFSNo} style={{ padding: 10, borderRadius: 8, background: '#f8fafc', border: '1px solid var(--border)', marginBottom: 8, textAlign: 'left' }}>
                <div className="mono" style={{ fontSize: 12, fontWeight: 700 }}>{it.notiFSNo} ({it.effDateStart} → {it.effDateEnd})</div>
                <div style={{ marginTop: 4 }}>{it.notifyDesc}</div>
              </div>
            ))}
            {(promoPopup.items || []).length === 0 && <div className="muted">Không có chương trình khuyến mãi đang hoạt động.</div>}
          </div>
        </Modal>
      )}
    </>
  )
}

function GroupPermissionModal({ type, groupCode, allUsers, onClose, onSaved }) {
  const [selected, setSelected] = useState(new Set())
  const [modules, setModules] = useState([])
  const [loaded, setLoaded] = useState(false)

  useEffect(() => {
    const load = async () => {
      if (type === 'users') {
        const r = await api.sysGroupUsers(groupCode)
        setSelected(new Set((r.data?.items || []).map((u) => u.code)))
      } else {
        const r = await api.sysGroupModules(groupCode)
        setModules(r.data?.modules || [])
        setSelected(new Set(r.data?.assignedCodes || []))
      }
      setLoaded(true)
    }
    load()
  }, [type, groupCode])

  const toggle = (k) => {
    const next = new Set(selected)
    if (next.has(k)) next.delete(k)
    else next.add(k)
    setSelected(next)
  }

  const save = async () => {
    if (type === 'users') {
      const r = await api.saveSysGroupUsers(groupCode, Array.from(selected))
      onSaved(r.data.msg)
    } else {
      const r = await api.saveSysGroupModules(groupCode, Array.from(selected))
      onSaved(r.data.msg)
    }
  }

  return (
    <Modal title={type === 'users' ? `Thành viên nhóm ${groupCode}` : `Phân quyền Module cho nhóm ${groupCode}`} onClose={onClose} wide>
      {!loaded ? <p className="muted">Đang tải…</p> : (
        <div className="table-scroll" style={{ maxHeight: 360 }}>
          {type === 'users' ? (
            <table>
              <thead><tr><th style={{ width: 40 }}>Chọn</th><th>UserCode</th><th>Họ tên</th><th>Email</th><th>Đơn vị</th></tr></thead>
              <tbody>
                {allUsers.map((u) => (
                  <tr key={u.code} style={{ cursor: 'pointer' }} onClick={() => toggle(u.code)} onDoubleClick={openRowDetail} title="Nhấp đúp để xem chi tiết">
                    <td><input type="checkbox" checked={selected.has(u.code)} onChange={() => toggle(u.code)} onClick={(e) => e.stopPropagation()} /></td>
                    <td className="mono"><b>{u.code}</b></td><td>{u.fullName}</td><td>{u.email}</td><td>{u.dlCode}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          ) : (
            <table>
              <thead><tr><th style={{ width: 40 }}>Chọn</th><th>Mã Module</th><th>Tiêu đề</th><th>Loại</th></tr></thead>
              <tbody>
                {modules.map((m) => (
                  <tr key={m.code} style={{ cursor: 'pointer' }} onClick={() => toggle(m.code)} onDoubleClick={openRowDetail} title="Nhấp đúp để xem chi tiết">
                    <td><input type="checkbox" checked={selected.has(m.code)} onChange={() => toggle(m.code)} onClick={(e) => e.stopPropagation()} /></td>
                    <td className="mono"><b>{m.code}</b></td><td>{m.title}</td><td><Badge text={m.moduleType || 'MENU'} css={m.moduleType === 'BUTTON' ? 'warning' : 'info'} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>
      )}
      <div style={{ marginTop: 14, textAlign: 'right' }}>
        <button type="button" className="btn" onClick={save}>Lưu phân quyền ({selected.size})</button>
      </div>
    </Modal>
  )
}

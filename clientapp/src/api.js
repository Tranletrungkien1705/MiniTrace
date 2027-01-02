const v1 = '/api/v1'

async function req(url, opts = {}) {
  const res = await fetch(url, {
    headers: { 'Content-Type': 'application/json', ...(opts.headers || {}) },
    credentials: 'same-origin',
    ...opts,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined
  })
  const text = await res.text()
  let data = null
  try {
    data = text ? JSON.parse(text) : null
  } catch {
    data = { raw: text }
  }
  if (!res.ok) {
    const msg = data?.error || data?.title || data?.message || `Lỗi HTTP ${res.status}`
    const err = new Error(msg)
    err.status = res.status
    err.errorCode = data?.errorCode
    err.payload = data
    throw err
  }
  return { data, cache: res.headers.get('X-Cache') }
}

const qs = (params = {}) => {
  const sp = new URLSearchParams()
  Object.entries(params).forEach(([k, v]) => {
    if (v !== undefined && v !== null && String(v).trim() !== '') sp.set(k, String(v).trim())
  })
  const s = sp.toString()
  return s ? `?${s}` : ''
}

export const api = {
  // Dashboard & System
  dashboard: () => req(`${v1}/dashboard`),
  systemAbout: () => req(`${v1}/system/about`),

  // Traceability Products & Units & Public Lookup
  products: () => req(`${v1}/products`),
  createProduct: (b) => req(`${v1}/products`, { method: 'POST', body: b }),
  updateProduct: (id, b) => req(`${v1}/products/${id}`, { method: 'PUT', body: b }),
  deleteProduct: (id) => req(`${v1}/products/${id}`, { method: 'DELETE' }),
  importPim: () => req(`${v1}/products/import-pim`, { method: 'POST' }),
  importTraceProducts: (rows) => req('/api/import/products', { method: 'POST', body: rows }),
  importTraceUnits: (rows) => req('/api/import/units', { method: 'POST', body: rows }),

  units: (q) => req(`${v1}/units${qs({ q })}`),
  unitsWorkspace: (q, signal) => req(`${v1}/units${qs({ q })}`, { signal, cache: 'no-store', redirect: 'error', _vcRefreshRetried: true }),
  unitsWorkspaceProducts: signal => req(`${v1}/products`, { signal, cache: 'no-store', redirect: 'error', _vcRefreshRetried: true }),
  unit: (id) => req(`${v1}/units/${id}`),
  createUnit: (b) => req(`${v1}/units`, { method: 'POST', body: b }),
  createUnitsBatch: (b) => req(`${v1}/units/batch`, { method: 'POST', body: b }),
  addEvent: (id, b) => req(`${v1}/units/${id}/events`, { method: 'POST', body: b }),
  addEventsBatch: (id, b) => req(`${v1}/units/${id}/events/batch`, { method: 'POST', body: b }),
  toggleUnitRecall: (id, b) => req(`${v1}/units/${id}/recall`, { method: 'POST', body: b }),
  toggleSerialRecall: (id, b) => req(`${v1}/serial-balance/${id}/recall`, { method: 'POST', body: b }),
  traceSamples: () => req(`${v1}/trace/samples`),
  trace: (code) => req(`${v1}/trace${qs({ code })}`),
  extWhEvent: (b) => req('/api/ext/wh-event', { method: 'POST', body: b }),

  // Serial Balance & Scan Workflows
  serialBalances: (params) => req(`${v1}/serial-balance${qs(params)}`),
  parsePartBoxCan: (b) => req(`${v1}/serial-balance/parse-part-box-can`, { method: 'POST', body: b }),
  savePartBoxCan: (b) => req(`${v1}/serial-balance/map-part-box-can`, { method: 'POST', body: b }),
  parseSerialBoxPart: (b) => req(`${v1}/serial-balance/parse-serial-box-part`, { method: 'POST', body: b }),
  saveSerialBoxPart: (b) => req(`${v1}/serial-balance/map-serial-box-part`, { method: 'POST', body: b }),
  parseSerialCanPart: (b) => req(`${v1}/serial-balance/parse-serial-can-part`, { method: 'POST', body: b }),
  saveSerialCanPart: (b) => req(`${v1}/serial-balance/map-serial-can-part`, { method: 'POST', body: b }),
  parseBoxCan: (b) => req(`${v1}/serial-balance/parse-box-can`, { method: 'POST', body: b }),
  saveBoxCan: (b) => req(`${v1}/serial-balance/map-box-can`, { method: 'POST', body: b }),
  parseSerialCan: (b) => req(`${v1}/serial-balance/parse-serial-can`, { method: 'POST', body: b }),
  saveSerialCan: (b) => req(`${v1}/serial-balance/map-serial-can`, { method: 'POST', body: b }),
  parseSerialPart: (b) => req(`${v1}/serial-balance/parse-serial-part`, { method: 'POST', body: b }),
  saveSerialPart: (b) => req(`${v1}/serial-balance/map-serial-part`, { method: 'POST', body: b }),
  parseOutInv: (b) => req(`${v1}/serial-balance/parse-out-inv`, { method: 'POST', body: b }),
  saveOutInv: (b) => req(`${v1}/serial-balance/out-inv`, { method: 'POST', body: b }),
  parseOutInvSV: (b) => req(`${v1}/serial-balance/parse-out-inv-sv`, { method: 'POST', body: b }),
  saveOutInvSV: (b) => req(`${v1}/serial-balance/out-inv-sv`, { method: 'POST', body: b }),
  parseOutInvDC: (b) => req(`${v1}/serial-balance/parse-out-inv-dc`, { method: 'POST', body: b }),
  saveOutInvDC: (b) => req(`${v1}/serial-balance/out-inv-dc`, { method: 'POST', body: b }),

  // Can / Box Replace & Serial Map History
  parseCanBoxReplace: (b) => req(`${v1}/serial-balance/parse-can-box-replace`, { method: 'POST', body: b }),
  saveCanBoxReplace: (b) => req(`${v1}/serial-balance/can-box-replace`, { method: 'POST', body: b }),
  replaceLogs: () => req(`${v1}/serial-balance/replace-logs`),
  serialMapHistory: (params, signal) => req(`${v1}/serial-balance/map-history${qs(params)}`, { signal, cache: 'no-store', redirect: 'error', _vcRefreshRetried: true }),

  // Secrets, Boxes, CanDlcs, ErrMaps
  invSecrets: (q) => req(`${v1}/inv/secrets${qs({ q })}`),
  createInvSecret: (b) => req(`${v1}/inv/secrets`, { method: 'POST', body: b }),
  batchInvSecrets: (b) => req(`${v1}/inv/secrets/batch`, { method: 'POST', body: b }),
  invBoxes: () => req(`${v1}/inv/boxes`),
  createInvBox: (b) => req(`${v1}/inv/boxes`, { method: 'POST', body: b }),
  invCanDlcs: () => req(`${v1}/inv/can-dlcs`),
  createInvCanDlc: (b) => req(`${v1}/inv/can-dlcs`, { method: 'POST', body: b }),
  errMaps: () => req(`${v1}/inv/err-maps`),

  // Warehouse Docs: InFG & OutFG
  listInvInFG: (params) => req(`${v1}/inv/in-fg${qs(params)}`),
  getInvInFG: (docNo) => req(`${v1}/inv/in-fg/${encodeURIComponent(docNo)}`),
  createInvInFG: (b) => req(`${v1}/inv/in-fg`, { method: 'POST', body: b }),
  updateInvInFG: (docNo, b) => req(`${v1}/inv/in-fg/${encodeURIComponent(docNo)}`, { method: 'PUT', body: b }),
  approveInvInFG: (docNo, actor = 'admin') => req(`${v1}/inv/in-fg/${encodeURIComponent(docNo)}/approve${qs({ actor })}`, { method: 'POST' }),
  deleteInvInFG: (docNo, actor = 'admin') => req(`${v1}/inv/in-fg/${encodeURIComponent(docNo)}${qs({ actor })}`, { method: 'DELETE' }),
  previewInvInFGImport: (rawCsv) => req(`${v1}/inv/in-fg/import-preview`, { method: 'POST', body: { rawCsv } }),
  importInvInFGExcel: (b) => req(`${v1}/inv/in-fg/import-excel`, { method: 'POST', body: b }),
  importInvInFGExcelFile: async (file, invCode = 'HUNGYEN', remark = '', autoApprove = false) => {
    const fd = new FormData()
    fd.append('file', file)
    fd.append('invCode', invCode)
    fd.append('remark', remark)
    fd.append('autoApprove', String(autoApprove))
    fd.append('actor', 'admin')
    const res = await fetch(`${v1}/inv/in-fg/import-excel-file`, { method: 'POST', credentials: 'same-origin', body: fd })
    const data = await res.json()
    if (!res.ok) throw new Error(data?.error || `Lỗi HTTP ${res.status}`)
    return { data }
  },

  listInvOutFG: (params) => req(`${v1}/inv/out-fg${qs(params)}`),
  getInvOutFG: (docNo) => req(`${v1}/inv/out-fg/${encodeURIComponent(docNo)}`),
  createInvOutFGSerial: (b) => req(`${v1}/inv/out-fg`, { method: 'POST', body: b }),
  createInvOutFGNoSerial: (b) => req(`${v1}/inv/out-fg/no-serial`, { method: 'POST', body: b }),
  updateInvOutFG: (docNo, b) => req(`${v1}/inv/out-fg/${encodeURIComponent(docNo)}`, { method: 'PUT', body: b }),
  approveInvOutFG: (docNo, actor = 'admin') => req(`${v1}/inv/out-fg/${encodeURIComponent(docNo)}/approve${qs({ actor })}`, { method: 'POST' }),
  deleteInvOutFG: (docNo, actor = 'admin') => req(`${v1}/inv/out-fg/${encodeURIComponent(docNo)}${qs({ actor })}`, { method: 'DELETE' }),

  // Reports & Transactions & Balance Month
  rptInvBalanceSerial: (params) => req(`${v1}/reports/inv-balance-serial${qs(params)}`),
  balanceWorkspaceReport: (params, signal) => req(`${v1}/reports/inv-balance-serial${qs({ ...params, projection: 'balance-workspace-v1' })}`, { signal, cache: 'no-store', redirect: 'error', _vcRefreshRetried: true }),
  balanceWorkspaceParts: (signal) => req(`${v1}/mst-parts${qs({ page: 1, pageSize: 200, projection: 'balance-workspace-v1' })}`, { signal, cache: 'no-store', redirect: 'error', _vcRefreshRetried: true }),
  balanceWorkspaceInventories: (signal) => req(`${v1}/mst/inventories${qs({ projection: 'balance-workspace-v1' })}`, { signal, cache: 'no-store', redirect: 'error', _vcRefreshRetried: true }),
  rptInvBalanceMonth: (params) => req(`${v1}/reports/inv-balance-month${qs(params)}`),
  rptInvInFGSum: (params) => req(`${v1}/reports/inv-in-fg-sum${qs(params)}`),
  rptInvOutFGSum: (params) => req(`${v1}/reports/inv-out-fg-sum${qs(params)}`),
  invTransactions: (params) => req(`${v1}/inv/transactions${qs(params)}`),
  listBalanceMonth: (params) => req(`${v1}/inv/balance-month${qs(params)}`),
  upsertBalanceMonth: (b) => req(`${v1}/inv/balance-month`, { method: 'POST', body: b }),

  // Master Data: Mst_Part, Mst_Dealer, Mst_Agent, Mst_Inventory, Geo
  mstPartLookups: () => req(`${v1}/mst/part-lookups`),
  listMstParts: (params) => req(`${v1}/mst-parts${qs(params)}`),
  getMstPart: (code) => req(`${v1}/mst-parts/${encodeURIComponent(code)}`),
  createMstPart: (b) => req(`${v1}/mst-parts`, { method: 'POST', body: b }),
  updateMstPart: (code, b) => req(`${v1}/mst-parts/${encodeURIComponent(code)}`, { method: 'PUT', body: b }),
  deleteMstPart: (code, actor = 'admin') => req(`${v1}/mst-parts/${encodeURIComponent(code)}${qs({ actor })}`, { method: 'DELETE' }),

  listMstDealers: (params) => req(`${v1}/mst-dealers${qs(params)}`),
  getMstDealer: (code) => req(`${v1}/mst-dealers/${encodeURIComponent(code)}`),
  createMstDealer: (b) => req(`${v1}/mst-dealers`, { method: 'POST', body: b }),
  updateMstDealer: (code, b) => req(`${v1}/mst-dealers/${encodeURIComponent(code)}`, { method: 'PUT', body: b }),
  deleteMstDealer: (code, actor = 'admin') => req(`${v1}/mst-dealers/${encodeURIComponent(code)}${qs({ actor })}`, { method: 'DELETE' }),

  mstAgents: () => req(`${v1}/mst/agents`),
  createMstAgent: (b) => req(`${v1}/mst/agents`, { method: 'POST', body: b }),
  mstInventories: () => req(`${v1}/mst/inventories`),
  createMstInventory: (b) => req(`${v1}/mst/inventories`, { method: 'POST', body: b }),
  provinces: () => req(`${v1}/mst/provinces`),
  districts: (provinceCode) => req(`${v1}/mst/districts${qs({ provinceCode })}`),
  saveDistrict: (b) => req(`${v1}/mst/districts`, { method: 'POST', body: b }),

  // System Admin: SysGroup, Users, Modules, NotifyForSearch, Orgs
  sysGroups: () => req(`${v1}/sys-groups`),
  createSysGroup: (b) => req(`${v1}/sys-groups`, { method: 'POST', body: b }),
  updateSysGroup: (code, b) => req(`${v1}/sys-groups/${encodeURIComponent(code)}`, { method: 'PUT', body: b }),
  deleteSysGroup: (code) => req(`${v1}/sys-groups/${encodeURIComponent(code)}`, { method: 'DELETE' }),
  sysGroupUsers: (code) => req(`${v1}/sys-groups/${encodeURIComponent(code)}/users`),
  saveSysGroupUsers: (code, userCodes, actor = 'admin') => req(`${v1}/sys-groups/${encodeURIComponent(code)}/users`, { method: 'POST', body: { userCodes, actor } }),
  sysGroupModules: (code) => req(`${v1}/sys-groups/${encodeURIComponent(code)}/modules`),
  saveSysGroupModules: (code, moduleCodes, actor = 'admin') => req(`${v1}/sys-groups/${encodeURIComponent(code)}/modules`, { method: 'POST', body: { moduleCodes, actor } }),
  sysUsers: () => req(`${v1}/sys-users`),
  sysModules: () => req(`${v1}/sys-modules`),

  notifyForSearch: (includeInactive = false) => req(`${v1}/notify-for-search${qs({ includeInactive })}`),
  saveNotifyForSearch: (b) => req(`${v1}/notify-for-search`, { method: 'POST', body: b }),

  orgs: () => req(`${v1}/orgs`),
  registerOrg: (name) => req('/api/orgs/register', { method: 'POST', body: { name } }),
  switchOrg: (orgId) => req(`${v1}/orgs/switch`, { method: 'POST', body: { orgId } }),

  // Media Library
  mediaDirectories: (dlCode) => req(`${v1}/media/directories${qs({ dlCode })}`),
  createMediaDirectory: (b) => req(`${v1}/media/directories`, { method: 'POST', body: b }),
  renameMediaDirectory: (id, b) => req(`${v1}/media/directories/${id}`, { method: 'PUT', body: b }),
  deleteMediaDirectory: (id) => req(`${v1}/media/directories/${id}`, { method: 'DELETE' }),
  mediaFiles: (params) => req(`${v1}/media/files${qs(params)}`),
  saveMediaFile: (b) => req(`${v1}/media/files`, { method: 'POST', body: b }),
  deleteMediaFile: (id) => req(`${v1}/media/files/${id}`, { method: 'DELETE' }),

  // Contact & Support
  contactInfo: (q) => req(`${v1}/system/contact${qs({ q })}`),
  submitContact: (b) => req(`${v1}/system/contact`, { method: 'POST', body: b }),

  // Auth & Session (MiniSSO OIDC + local SysUser fallback)
  ssoSession: () => req('/api/auth/session'),
  ssoLogout: () => req('/api/auth/logout', { method: 'POST' }),
  authMe: () => req(`${v1}/auth/me`),
  authLogin: (b) => req(`${v1}/auth/login`, { method: 'POST', body: b }),
  authLogout: () => req(`${v1}/auth/logout`, { method: 'POST' }),
  authChangePassword: (b) => req(`${v1}/auth/change-password`, { method: 'POST', body: b }),

  // BrandPositioning PIN & Warranty & Khuyen mai
  checkPin: (b) => req(`${v1}/pi/check-pin`, { method: 'POST', body: b }),
  activatePin: (b) => req(`${v1}/pi/activate-pin`, { method: 'POST', body: b }),
  pinActivations: (q) => req(`${v1}/pi/activations${qs({ q })}`),
  lookupPromotions: (params) => req(`${v1}/pi/khuyen-mai${qs(params)}`),

  // GS1/EPCIS Pallet SSCC-18, Recall Impact Simulation & Supply Chain BI
  pallets: (q) => req(`${v1}/pallets${qs({ q })}`),
  palletTree: (sscc) => req(`${v1}/pallets/${encodeURIComponent(sscc)}`),
  packPallet: (b) => req(`${v1}/pallets/pack`, { method: 'POST', body: b }),
  unpackPallet: (sscc, b) => req(`${v1}/pallets/${encodeURIComponent(sscc)}/unpack`, { method: 'POST', body: b }),
  recallImpactTrace: (query) => req(`${v1}/recalls/impact-trace`, { method: 'POST', body: { query } }),
  recallCascadeExecute: (b) => req(`${v1}/recalls/cascade-execute`, { method: 'POST', body: b }),
  traceGenealogyRoots: (q) => req(`${v1}/trace/genealogy${qs({ q })}`),
  traceGenealogy: (lotOrSerial, direction = 'both', depth = 6) => req(`${v1}/trace/genealogy/${encodeURIComponent(lotOrSerial)}${qs({ direction, depth })}`),
  simulateRecallCampaign: (b) => req(`${v1}/recalls/simulate`, { method: 'POST', body: b }),
  quarantineRecallCampaign: (id, b) => req(`${v1}/recalls/${id}/quarantine`, { method: 'POST', body: b || {} }),
  recallCampaigns: (limit = 30) => req(`${v1}/recalls/campaigns${qs({ limit })}`),
  recallCampaignDetail: (id) => req(`${v1}/recalls/campaigns/${id}`),
  traceabilityBi: () => req(`${v1}/reports/traceability-bi`),

  // Export Excel & PDF
  exportTraceExcel: () => downloadFile(`${v1}/export/trace.xlsx`, {}, 'MiniTrace-Report.xlsx'),
  exportTracePdf: () => downloadFile(`${v1}/export/trace.pdf`, {}, 'MiniTrace-Report.pdf'),
  exportTraceabilityBiExcel: () => downloadFile(`${v1}/reports/traceability-bi/export.xlsx`, {}, 'MiniTrace-SupplyChain-BI.xlsx'),
  exportTraceabilityBiPdf: () => downloadFile(`${v1}/reports/traceability-bi/export.pdf`, {}, 'MiniTrace-SupplyChain-BI.pdf'),
  exportTableExcel: (payload) => downloadFile(`${v1}/export/table.xlsx`, { method: 'POST', body: payload }, payload?.fileName || 'minitrace-table.xlsx'),
  exportTablePdf: (payload) => downloadFile(`${v1}/export/table.pdf`, { method: 'POST', body: payload }, payload?.fileName || 'minitrace-table.pdf'),

  // 1. InvInventoryVerifiedID
  verifiedIds: (params) => req(`${v1}/verified-ids${qs(params)}`),
  verifiedIdDetail: (idNo) => req(`${v1}/verified-ids/${encodeURIComponent(idNo)}`),
  saveVerifiedId: (b) => req(`${v1}/verified-ids`, { method: 'POST', body: b }),
  scanCheckVerifiedId: (b) => req(`${v1}/verified-ids/scan-check`, { method: 'POST', body: b }),
  toggleVerifiedIdRecall: (idNo, b) => req(`${v1}/verified-ids/${encodeURIComponent(idNo)}/recall`, { method: 'POST', body: b }),
  toggleVerifiedIdBlock: (idNo, b) => req(`${v1}/verified-ids/${encodeURIComponent(idNo)}/block`, { method: 'POST', body: b }),

  // 2. ELTSSyncManual & 3. QueSync
  eltsSyncCombined: (params) => req(`${v1}/elts-sync${qs(params)}`),
  eltsStatus: () => req(`${v1}/elts-sync/status`),
  eltsLogs: (params) => req(`${v1}/elts-sync/logs${qs(params)}`),
  triggerEltsSync: (b) => req(`${v1}/elts-sync`, { method: 'POST', body: b }),
  queSyncList: (params) => req(`${v1}/que-sync${qs(params)}`),
  enqueueSync: (b) => req(`${v1}/que-sync`, { method: 'POST', body: b }),
  processQueSync: () => req(`${v1}/que-sync/process`, { method: 'POST' }),
  retryQueSync: (id) => req(`${v1}/que-sync/${id}/retry`, { method: 'POST' }),
  deleteQueSync: (id) => req(`${v1}/que-sync/${id}`, { method: 'DELETE' }),

  // 4. MapIDInBox
  mapIdInBoxList: (params) => req(`${v1}/map-id-box${qs(params)}`),
  mapIdInBoxById: (idNo) => req(`${v1}/map-id-box/by-id/${encodeURIComponent(idNo)}`),
  addToBox: (b) => req(`${v1}/map-id-box`, { method: 'POST', body: b }),
  mergeBoxes: (b) => req(`${v1}/map-id-box/merge`, { method: 'POST', body: b }),
  restoreBox: (b) => req(`${v1}/map-id-box/restore`, { method: 'POST', body: b }),
  mapBoxHistory: (params) => req(`${v1}/map-id-box/history${qs(params)}`),

  // 5. ReportServer
  reportServerSummary: () => req(`${v1}/report-server/summary`),
  reportServerVerifiedIds: (params) => req(`${v1}/report-server/verified-ids${qs(params)}`),
  reportServerBalanceSerial: (params) => req(`${v1}/report-server/balance-serial${qs(params)}`),
  reportServerNnt: (q) => req(`${v1}/report-server/nnt${qs({ q })}`),
  reportServerInvoices: (params) => req(`${v1}/report-server/invoices${qs(params)}`),
  reportServerActivatePin: (b) => req(`${v1}/report-server/activate-pin`, { method: 'POST', body: b }),

  // 6. MstNNT
  mstNntList: (params) => req(`${v1}/mst-nnt${qs(params)}`),
  createMstNnt: (b) => req(`${v1}/mst-nnt`, { method: 'POST', body: b }),
  updateMstNnt: (mst, b) => req(`${v1}/mst-nnt/${encodeURIComponent(mst)}`, { method: 'PUT', body: b }),
  deleteMstNnt: (mst) => req(`${v1}/mst-nnt/${encodeURIComponent(mst)}`, { method: 'DELETE' }),
  updateMstNntStatus: (mst, status) => req(`${v1}/mst-nnt/${encodeURIComponent(mst)}/register-status`, { method: 'POST', body: { status } }),
  enqueueMstNntSync: (mst) => req(`${v1}/mst-nnt/${encodeURIComponent(mst)}/que-sync`, { method: 'POST' }),

  // 7. OSInos
  osInosPackages: () => req(`${v1}/os-inos/packages`),
  osInosLicenses: () => req(`${v1}/os-inos/licenses`),
  saveOsInosLicense: (b) => req(`${v1}/os-inos/licenses`, { method: 'POST', body: b }),
  osInosOrders: () => req(`${v1}/os-inos/orders`),
  createOsInosOrder: (b) => req(`${v1}/os-inos/orders`, { method: 'POST', body: b }),
  activateOsInosOrder: (orderNo) => req(`${v1}/os-inos/orders/${encodeURIComponent(orderNo)}/activate`, { method: 'POST' }),

  // P0 Module 1: bizSupplier.web
  supplierSummary: () => req(`${v1}/supplier-portal/summary`),
  suppliers: (params) => req(`${v1}/supplier-portal/suppliers${qs(params)}`),
  createSupplier: (b) => req(`${v1}/supplier-portal/suppliers`, { method: 'POST', body: b }),
  updateSupplier: (code, b) => req(`${v1}/supplier-portal/suppliers/${encodeURIComponent(code)}`, { method: 'PUT', body: b }),
  approveSupplier: (code, suspend = false) => req(`${v1}/supplier-portal/suppliers/${encodeURIComponent(code)}/approve${qs({ suspend })}`, { method: 'POST' }),
  supplierLots: (params) => req(`${v1}/biz-supplier/lots${qs(params)}`),
  submitSupplierLot: (b) => req(`${v1}/biz-supplier/lots`, { method: 'POST', body: b }),
  verifySupplierLot: (id, b) => req(`${v1}/biz-supplier/lots/${id}/verify`, { method: 'POST', body: b }),
  supplierAsns: (params) => req(`${v1}/biz-supplier/deliveries${qs(params)}`),
  createSupplierAsn: (b) => req(`${v1}/biz-supplier/deliveries`, { method: 'POST', body: b }),
  updateSupplierAsnStatus: (id, b) => req(`${v1}/biz-supplier/deliveries/${id}/status`, { method: 'POST', body: b }),
  bizSupplierOrders: (params) => req(`${v1}/biz-supplier/orders${qs(params)}`),
  createBizSupplierOrder: (b) => req(`${v1}/biz-supplier/orders`, { method: 'POST', body: b }),
  supplierRecalls: (params) => req(`${v1}/supplier-portal/recall-responses${qs(params)}`),
  createSupplierRecall: (b) => req(`${v1}/supplier-portal/recall-responses`, { method: 'POST', body: b }),
  respondSupplierRecall: (id, b) => req(`${v1}/supplier-portal/recall-responses/${id}/respond`, { method: 'POST', body: b }),
  exportSupplierExcel: () => downloadFile(`${v1}/supplier-portal/export.xlsx`, {}, 'MiniTrace-SupplierPortal.xlsx'),
  exportSupplierPdf: () => downloadFile(`${v1}/supplier-portal/export.pdf`, {}, 'MiniTrace-SupplierPortal.pdf'),

  // P0 Module 2: ApprInvBal.Console
  apprInvBalPending: () => req(`${v1}/appr-inv-bal/pending`),
  apprInvBalApprove: (id, b, scope) => req(`${v1}/appr-inv-bal/${id}/approve${qs({ scope })}`, { method: 'POST', body: b || {} }),
  apprInvBalReject: (id, b, scope) => req(`${v1}/appr-inv-bal/${id}/reject${qs({ scope })}`, { method: 'POST', body: b || {} }),
  approvalPeriods: () => req(`${v1}/inv-bal-approval/periods`),
  approvalLines: (params) => req(`${v1}/inv-bal-approval/lines${qs(params)}`),
  approvalLogs: (periodCode) => req(`${v1}/inv-bal-approval/logs${qs({ periodCode })}`),
  runReconciliation: (b) => req(`${v1}/inv-bal-approval/reconcile`, { method: 'POST', body: b }),
  resolveApprovalLine: (id, b) => req(`${v1}/inv-bal-approval/lines/${id}/resolve`, { method: 'POST', body: b }),
  approvePeriod: (b) => req(`${v1}/inv-bal-approval/approve`, { method: 'POST', body: b }),
  lockPeriod: (b) => req(`${v1}/inv-bal-approval/lock`, { method: 'POST', body: b }),
  reopenPeriod: (b) => req(`${v1}/inv-bal-approval/reopen`, { method: 'POST', body: b }),
  exportApprovalExcel: (periodCode) => downloadFile(`${v1}/inv-bal-approval/export.xlsx${qs({ periodCode })}`, {}, 'MiniTrace-ApprInvBal.xlsx'),
  exportApprovalPdf: (periodCode) => downloadFile(`${v1}/inv-bal-approval/export.pdf${qs({ periodCode })}`, {}, 'MiniTrace-ApprInvBal.pdf'),

  // Configurable N-Step Approval Matrix & Unified Inbox
  approvalMatrixRules: (params) => req(`${v1}/approval-matrix/rules${qs(params)}`),
  createApprovalMatrixRule: (b) => req(`${v1}/approval-matrix/rules`, { method: 'POST', body: b }),
  updateApprovalMatrixRule: (id, b) => req(`${v1}/approval-matrix/rules/${id}`, { method: 'PUT', body: b }),
  deleteApprovalMatrixRule: (id) => req(`${v1}/approval-matrix/rules/${id}`, { method: 'DELETE' }),
  exportApprovalMatrixExcel: () => downloadFile(`${v1}/approval-matrix/export.xlsx`, {}, 'MiniTrace-ApprovalMatrix.xlsx'),
  exportApprovalMatrixPdf: () => downloadFile(`${v1}/approval-matrix/export.pdf`, {}, 'MiniTrace-ApprovalMatrix.pdf'),
  approvalInbox: (params) => req(`${v1}/approvals/inbox${qs(params)}`),
  approvalInstance: (id) => req(`${v1}/approvals/${id}`),
  submitForApproval: (b) => req(`${v1}/approvals/submit`, { method: 'POST', body: b }),
  decideApproval: (id, b) => req(`${v1}/approvals/${id}/decide`, { method: 'POST', body: b }),
  escalateOverdueApprovals: (b) => req(`${v1}/approvals/escalate-overdue`, { method: 'POST', body: b || {} }),

  // Unified Entity Audit Trail & Field-Level Diff
  auditTrail: (params) => req(`${v1}/audit-trail${qs(params)}`),
  auditTrailDiff: (entryId) => req(`${v1}/audit-trail/${entryId}/diff`),
  auditTrailRestorePreview: (entryId, b) => req(`${v1}/audit-trail/${entryId}/restore-preview`, { method: 'POST', body: b || {} }),
  exportAuditTrailExcel: (params) => downloadFile(`${v1}/audit-trail/export.xlsx${qs(params)}`, {}, 'MiniTrace-AuditTrail.xlsx'),
  exportAuditTrailPdf: (params) => downloadFile(`${v1}/audit-trail/export.pdf${qs(params)}`, {}, 'MiniTrace-AuditTrail.pdf')
}

export const fmtDate = (s) => {
  if (!s) return '—'
  const d = new Date(s)
  return Number.isNaN(d.getTime()) ? String(s) : d.toLocaleDateString('vi-VN')
}

export const fmtDateTime = (s) => {
  if (!s) return '—'
  const d = new Date(s)
  return Number.isNaN(d.getTime()) ? String(s) : d.toLocaleString('vi-VN')
}

export const fmtNum = (n) => Number(n ?? 0).toLocaleString('vi-VN')

export const STAGES = [
  { id: 0, text: 'Sản xuất', css: 'secondary' },
  { id: 1, text: 'Kiểm định', css: 'info' },
  { id: 2, text: 'Đóng gói', css: 'primary' },
  { id: 3, text: 'Nhập kho', css: 'primary' },
  { id: 4, text: 'Vận chuyển', css: 'warning' },
  { id: 5, text: 'Đại lý nhận', css: 'info' },
  { id: 6, text: 'Bày bán', css: 'dark' },
  { id: 7, text: 'Đã bán', css: 'success' }
]

export function downloadCsv(filename, headers, rows) {
  const esc = (v) => {
    const s = String(v ?? '')
    return /[",\n\r]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s
  }
  const lines = [headers.map(esc).join(','), ...rows.map(r => r.map(esc).join(','))]
  const blob = new Blob(['\uFEFF' + lines.join('\r\n')], { type: 'text/csv;charset=utf-8;' })
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = filename
  document.body.appendChild(a)
  a.click()
  a.remove()
  URL.revokeObjectURL(url)
}

export async function downloadFile(url, opts = {}, fallbackName = 'export.bin') {
  const headers = {}
  if (opts.body !== undefined) headers['Content-Type'] = 'application/json'
  const res = await fetch(url, {
    credentials: 'same-origin',
    method: opts.method || 'GET',
    headers,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined
  })
  if (!res.ok) {
    let msg = `Lỗi xuất tệp HTTP ${res.status}`
    try {
      const data = await res.json()
      msg = data?.error || data?.message || msg
    } catch { /* ignore */ }
    throw new Error(msg)
  }
  const blob = await res.blob()
  const cd = res.headers.get('Content-Disposition') || ''
  const match = cd.match(/filename\*=UTF-8''([^;]+)|filename="?([^";]+)"?/i)
  const fileName = decodeURIComponent(match?.[1] || match?.[2] || fallbackName)
  const objUrl = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = objUrl
  a.download = fileName
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(objUrl), 1500)
}

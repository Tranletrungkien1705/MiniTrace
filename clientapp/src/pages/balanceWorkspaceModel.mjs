export const BALANCE_PROJECTION = 'balance-workspace-v1'
export const EMPTY_BALANCE = Object.freeze({ count: 0, totalQtyPlanTotal: 0, items: Object.freeze([]) })
export const balanceTab = tab => ['bi','bal','month','in','out','tx'].includes(tab) ? tab : 'bal'
export const balanceFilters = (partCode, invCode) => ({ partCode: String(partCode || '').trim(), invCode: String(invCode || '').trim() })
export const balanceOwner = (loc, filters) => JSON.stringify([loc.pathname, loc.search, loc.hash, filters.partCode, filters.invCode])
export const balanceRowKey = row => JSON.stringify([row.invCode, row.partCode])
const exactKeys = (v, keys) => v && typeof v === 'object' && !Array.isArray(v) && Object.keys(v).sort().join(',') === keys.slice().sort().join(',')
const code = v => typeof v === 'string' && v.length > 0 && v === v.trim() && !/[\x00-\x1f\x7f]/.test(v)
const name = v => typeof v === 'string'
const n = Number.isFinite
const matches = (actual, requested) => !requested || actual.toUpperCase() === requested.toUpperCase()

export function balanceReceipt(value, filters) {
  if (!exactKeys(value, ['projection','requestedPartCode','requestedInvCode','count','totalQtyPlanTotal','items']) ||
      value.projection !== BALANCE_PROJECTION || value.requestedPartCode !== filters.partCode ||
      value.requestedInvCode !== filters.invCode || !Array.isArray(value.items) || !Number.isInteger(value.count) ||
      value.count !== value.items.length || value.count > 10000 || !n(value.totalQtyPlanTotal)) return null
  if (value.count===0 && value.totalQtyPlanTotal!==0) return null
  const pairs = new Set()
  let sum = 0, magnitude = 0
  for (const row of value.items) {
    if (!exactKeys(row, ['invCode','invName','partCode','partName','partType','qtyTotalOK','qtyAvailOK','qtyPlanTotal']) ||
        !code(row.invCode) || !code(row.partCode) || !name(row.invName) || !name(row.partName) || !name(row.partType) ||
        !n(row.qtyTotalOK) || !n(row.qtyAvailOK) || !n(row.qtyPlanTotal) ||
        !matches(row.invCode, filters.invCode) || !matches(row.partCode, filters.partCode)) return null
    const key = JSON.stringify([row.invCode.toUpperCase(),row.partCode.toUpperCase()])
    if (pairs.has(key)) return null
    pairs.add(key)
    sum += row.qtyPlanTotal
    magnitude += Math.abs(row.qtyPlanTotal)
  }
  const tolerance = Number.EPSILON * Math.max(1, magnitude) * Math.max(1, value.count)
  return Number.isFinite(sum) && Number.isFinite(magnitude) && Math.abs(sum - value.totalQtyPlanTotal) <= tolerance ? value : null
}
export function balancePickerReceipt(value, kind) {
  if (!exactKeys(value,['projection','items']) || value.projection!==BALANCE_PROJECTION || !Array.isArray(value.items)) return null
  const keys = kind === 'part' ? ['partCode','partName'] : kind === 'inv' ? ['invCode','invName'] : null
  if (!keys || value.items.length > (kind === 'part' ? 200 : 20000)) return null
  const seen = new Set()
  for (const row of value.items) {
    if (!exactKeys(row,keys) || !code(row[keys[0]]) || !name(row[keys[1]])) return null
    const k = row[keys[0]].toUpperCase()
    if (seen.has(k)) return null
    seen.add(k)
  }
  return value.items
}
export function selectedBalance(snapshot, selection, owner, visibleRows) {
  if (snapshot?.kind !== 'ready' || snapshot.owner !== owner || selection?.owner !== owner ||
      selection.generation !== snapshot.generation) return null
  return visibleRows.find(row => balanceRowKey(row) === selection.key) || null
}

// Native GET returns the most recent 300 matching journal rows, ordered by Id.
export const HISTORY_LIMIT = 300
export const HISTORY_FLOWS = [
  'SerialNoPartBoxCan', 'SerialNoBoxPartCode', 'SerialNoCanNoPartCode',
  'BoxNoCanNo', 'SerialNoCanNo', 'SerialNoPartCode',
  'CanNoAgentCode', 'CanNoAgentCodeSV', 'CanNoAgentCodeDC', 'CanBoxReplace'
]
const text = value => typeof value === 'string'
const nonblank = value => text(value) && value.trim() !== ''
export function historyActor(session) {
  if (session?.authenticated !== true || session.revoked === true ||
      !nonblank(session.userId) || !nonblank(session.tenant) ||
      !Array.isArray(session.roles) || !session.roles.every(nonblank)) return ''
  // The session key is a UI scope, never a grant or an effective-organization assertion.
  return JSON.stringify([session.userId.trim(), session.tenant.trim(),
    text(session.email) ? session.email.trim() : '', [...new Set(session.roles.map(r => r.trim()))].sort()])
}
export function historyRoute(pathname, search) {
  return /^\/serial-scan\/*$/i.test(pathname) &&
    new URLSearchParams(search).get('mode') === 'history'
}
export function historyFilters(draft) {
  if (!draft || !text(draft.flowCode) || !text(draft.q) ||
      (draft.flowCode && !HISTORY_FLOWS.includes(draft.flowCode))) return null
  return { flowCode: draft.flowCode, q: draft.q.trim() }
}
const guid = value => text(value) && /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(value) &&
  value !== '00000000-0000-0000-0000-000000000000'
const timestamp = value => text(value) && /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d{2}:\d{2})?$/.test(value) &&
  Number.isFinite(Date.parse(value))
const required = ['flowCode', 'screenName', 'invCode', 'actor']
const optional = ['docNo', 'partCode', 'serialNo_Actual', 'boxNo', 'canNo', 'agentCode']
export function historyReceipt(data, filters) {
  if (!filters || !data || !Array.isArray(data.items) ||
      !Number.isInteger(data.count) || data.count !== data.items.length || data.count > HISTORY_LIMIT) return null
  let previousId = Infinity, organization = null
  const items = []
  for (const row of data.items) {
    if (!row || !Number.isSafeInteger(row.id) || row.id <= 0 || row.id >= previousId ||
        !guid(row.orgId) || !timestamp(row.createdAt) ||
        !required.every(field => text(row[field])) ||
        !optional.every(field => row[field] == null || text(row[field])) ||
        (filters.flowCode && row.flowCode.toUpperCase() !== filters.flowCode.toUpperCase())) return null
    const org = row.orgId.toLowerCase()
    if (organization !== null && org !== organization) return null
    organization = org
    previousId = row.id
    // Project only visible native fields; never retain note, error code or OrgId.
    const projected = { id: row.id, createdAt: row.createdAt }
    for (const field of required) projected[field] = row[field]
    for (const field of optional) projected[field] = row[field] ?? ''
    items.push(projected)
  }
  return { count: data.count, items }
}
export function historyTime(value) {
  // Entity uses DateTime.Now; zone may be absent. Preserve what the server recorded.
  return value.replace('T', ' ')
}
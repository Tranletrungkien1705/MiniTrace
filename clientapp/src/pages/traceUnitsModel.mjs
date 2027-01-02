// Native /units is authorized by the server and capped at 500; these keys only isolate UI receipts.
export const UNIT_LIMIT = 500
const knownRoles = new Set(['admin','superadmin','systemtenantadmin','networkadmin','companyadmin','manager','director','hr','sales','accountant','warehouse','kho','dropshipmanager','user','qa/qc','ql ncc'])
const text = v => typeof v === 'string'
const nonblank = v => text(v) && v.trim().length > 0
const nullable = v => v == null || text(v)
const positive = v => Number.isSafeInteger(v) && v > 0
const timestamp = v => text(v) && /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d{2}:\d{2})?$/.test(v) && Number.isFinite(Date.parse(v))
const localActor = user => user && positive(user.id) && nonblank(user.code) && nullable(user.dlCode) && nullable(user.email) && nullable(user.userType) && typeof user.sysAdmin === 'boolean'
  ? [user.id,user.code,user.dlCode??'',user.email??'',user.userType??'',user.sysAdmin] : null
export function unitsActor(session, user) {
  if (session?.revoked === true) return ''
  const local = localActor(user)
  if (session?.authenticated === true) {
    if (!nonblank(session.userId) || !nonblank(session.tenant) || session.tenant.trim().toUpperCase() === 'CHUA-GAN' ||
        !Array.isArray(session.roles) || !session.roles.every(nonblank) || (user && !local)) return ''
    const roles = [...new Set(session.roles.flatMap(r => r.split(',')).map(r => r.trim().toLowerCase()).filter(Boolean))].sort()
    if (!roles.some(r => knownRoles.has(r))) return ''
    return JSON.stringify(['sso',session.userId.trim(),session.tenant.trim(),text(session.email)?session.email.trim():'',roles,local])
  }
  // Native optional local login is an actor key only; /auth/me does not attest its role claims.
  return local ? JSON.stringify(['local',local]) : ''
}
export const unitsRoute = pathname => /^\/units\/*$/i.test(pathname)
export const unitsQuery = q => text(q) ? q.trim() : null
export function unitsReceipt(value, products) {
  if (!Array.isArray(value) || value.length > UNIT_LIMIT || !Array.isArray(products)) return null
  const ids = new Set(), productIds = new Set(), list = [], picker = []
  for (const row of value) {
    if (!row || !positive(row.id) || ids.has(row.id) || !positive(row.productId) || !nonblank(row.code) ||
        !text(row.lotNo) || !nullable(row.productCode) || !nullable(row.product) || !timestamp(row.createdAt) ||
        !['0','1'].includes(row.flagRecall) || !Number.isSafeInteger(row.events) || row.events < 0 ||
        !(row.lastStageIndex == null ? row.lastStage == null : Number.isInteger(row.lastStageIndex) && row.lastStageIndex >= 0 && row.lastStageIndex <= 7 && nonblank(row.lastStage))) return null
    ids.add(row.id)
    // Existing list fields only; recall reason/actor and any unexpected payload are not retained.
    list.push({id:row.id,code:row.code,productId:row.productId,productCode:row.productCode??'',product:row.product??'',lotNo:row.lotNo,createdAt:row.createdAt,flagRecall:row.flagRecall,events:row.events,lastStageIndex:row.lastStageIndex??null,lastStage:row.lastStage??null})
  }
  for (const p of products) {
    if (!p || !positive(p.id) || productIds.has(p.id) || !text(p.code) || !text(p.name) || !nullable(p.origin) || !nullable(p.manufacturer)) return null
    productIds.add(p.id);picker.push({id:p.id,code:p.code,name:p.name,origin:p.origin??'',manufacturer:p.manufacturer??''})
  }
  return {rows:list,products:picker}
}
export const unitsFiltered = (rows, stage, recallOnly) => rows.filter(r => (!stage || String(r.lastStageIndex??'')===stage) && (!recallOnly || r.flagRecall==='1'))
export function unitsActionCurrent(opening, active, snapshot, generation) {
  return !!opening && opening === active && snapshot?.phase === 'ready' && snapshot.number === generation && opening.number === generation
}

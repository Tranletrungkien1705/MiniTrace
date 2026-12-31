import { useEffect, useRef, useState } from 'react'
import { api } from '../api'
import { balanceOwner, balanceReceipt, balancePickerReceipt, EMPTY_BALANCE } from './balanceWorkspaceModel.mjs'

// Own only the bal tab. Legacy reports keep their existing reads.
export function useBalanceWorkspace(active, filters) {
  const current = useRef({ active, filters })
  current.current = { active, filters }
  const epoch = useRef(0), lookupEpoch = useRef(0), flight = useRef(null), lookupFlight = useRef(null)
  const [snapshot, setSnapshot] = useState({ kind: 'dirty' })
  const [lookups, setLookups] = useState({ kind: 'idle' })
  const owner = balanceOwner(window.location, filters)
  const routeOwner = () => balanceOwner(window.location, { partCode: '', invCode: '' })
  const live = () => current.current.active && document.visibilityState !== 'hidden'
  const liveOwner = () => balanceOwner(window.location, current.current.filters)
  const invalidate = (kind='dirty') => {
    epoch.current++; flight.current?.abort(); flight.current = null
    setSnapshot({ kind })
  }
  const clearLookups = () => {
    lookupEpoch.current++; lookupFlight.current?.abort(); lookupFlight.current = null
    setLookups({ kind: 'idle' })
  }
  const invalidateAll = () => { invalidate(); clearLookups() }

  const load = async () => {
    if (!live()) return
    const generation = ++epoch.current, wanted = { ...current.current.filters }, requestOwner = liveOwner()
    flight.current?.abort()
    const controller = new AbortController(); flight.current = controller
    setSnapshot({ kind: 'loading', owner: requestOwner, generation })
    const valid = () => live() && generation === epoch.current && !controller.signal.aborted && liveOwner() === requestOwner
    try {
      const result = await api.balanceWorkspaceReport(wanted, controller.signal)
      if (!valid()) return
      const report = balanceReceipt(result.data, wanted)
      setSnapshot(report ? { kind: 'ready', owner: requestOwner, generation, report } : { kind: 'error', owner: requestOwner, generation })
    } catch { if (valid()) setSnapshot({ kind: 'error', owner: requestOwner, generation }) }
    finally { if (generation === epoch.current) flight.current = null }
  }
  const loadPickers = async () => {
    if (!live()) return
    const generation = ++lookupEpoch.current, requestOwner = routeOwner()
    lookupFlight.current?.abort()
    const controller = new AbortController(); lookupFlight.current = controller
    setLookups({ kind: 'loading', owner: requestOwner, generation })
    const valid = () => live() && generation === lookupEpoch.current && !controller.signal.aborted && routeOwner() === requestOwner
    try {
      const [p,i] = await Promise.all([api.balanceWorkspaceParts(controller.signal),api.balanceWorkspaceInventories(controller.signal)])
      if (!valid()) return
      const parts = balancePickerReceipt(p.data,'part'), inventories = balancePickerReceipt(i.data,'inv')
      setLookups(parts && inventories ? { kind: 'ready', owner: requestOwner, generation, parts, inventories } : { kind: 'error', owner: requestOwner, generation })
    } catch { if (valid()) setLookups({ kind: 'error', owner: requestOwner, generation }) }
    finally { if (generation===lookupEpoch.current) lookupFlight.current=null }
  }

  useEffect(() => {
    if (!active) return
    let lastRoute = routeOwner()
    const clearIfChanged = () => {
      if (lastRoute !== routeOwner()) { lastRoute=routeOwner(); invalidateAll() }
    }
    const hidden = () => { if (document.visibilityState==='hidden') invalidateAll() }
    const authChanged = () => invalidateAll()
    const events = ['storage','vina:auth-changed','pagehide']
    events.forEach(e=>window.addEventListener(e,authChanged))
    window.addEventListener('popstate',clearIfChanged)
    window.addEventListener('hashchange',clearIfChanged)
    document.addEventListener('visibilitychange',hidden)
    const timer=setInterval(clearIfChanged,500)
    load();loadPickers()
    return () => {
      clearInterval(timer)
      events.forEach(e=>window.removeEventListener(e,authChanged))
      window.removeEventListener('popstate',clearIfChanged);window.removeEventListener('hashchange',clearIfChanged)
      document.removeEventListener('visibilitychange',hidden)
      epoch.current++;lookupEpoch.current++;flight.current?.abort();lookupFlight.current?.abort()
      flight.current=null;lookupFlight.current=null
    }
  },[active])

  const same = active && snapshot.owner===owner && snapshot.generation===epoch.current
  const status = same ? snapshot.kind : 'dirty'
  const ready = status==='ready'
  const pickerReady = active && lookups.kind==='ready' && lookups.owner===routeOwner() && lookups.generation===lookupEpoch.current
  const pickerStatus = active && lookups.owner===routeOwner() && lookups.generation===lookupEpoch.current ? lookups.kind : 'idle'
  return { owner, snapshot, status, report:ready?snapshot.report:EMPTY_BALANCE, ready, load, invalidate,
    pickers:{ status:pickerStatus, parts:pickerReady?lookups.parts:[], inventories:pickerReady?lookups.inventories:[], ready:pickerReady }, loadPickers,
    canUseReport: () => ready && live() && snapshot.generation===epoch.current && snapshot.owner===liveOwner() }
}

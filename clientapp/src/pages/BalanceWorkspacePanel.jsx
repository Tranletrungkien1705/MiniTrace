import React, { useEffect, useRef } from 'react'
import { fmtNum } from '../api'
import { Pagination } from '../components/Ui'
import { balanceRowKey } from './balanceWorkspaceModel.mjs'
import './balanceWorkspace.css'

const headers = ['Kho','Tên kho','Mã SP','Tên SP','Loại','Tổng OK','Khả dụng OK','Tồn kế hoạch','Chi tiết']

export default function BalanceWorkspacePanel({ status, report, page, selected, onSelect, onClear, onSerial, onLedger, onApply }) {
  const heading = useRef(null)
  useEffect(() => {
    if (!selected) return
    heading.current?.focus({ preventScroll: true })
    if (window.matchMedia('(max-width:1100px)').matches) heading.current?.scrollIntoView({ block:'nearest', behavior:window.matchMedia('(prefers-reduced-motion:reduce)').matches?'auto':'smooth' })
  }, [selected])
  const open = row => { onSelect(row) }
  return <section className="tbw-surface" aria-label="Báo cáo tồn kho hiện tại" data-state={status}>
    <header className="tbw-summary">
      <div><span className="tbw-kicker">TỒN KHO HIỆN TẠI</span><h2>Kết quả theo kho và sản phẩm</h2>
        <p>Số lượng đã lưu trong tồn kho; không suy ra giá trị tiền hoặc tình trạng thực tế ngoài hệ thống.</p></div>
      {status === 'ready' && <div className="tbw-totals"><span><strong>{fmtNum(report.count)}</strong> dòng tồn kho</span>
        <span><strong>{fmtNum(report.totalQtyPlanTotal)}</strong> tổng tồn kế hoạch</span></div>}
    </header>
    {status !== 'ready' ? <div className="tbw-state" role={status==='error'?'alert':'status'} aria-live="polite">
      <h3>{status==='loading'?'Đang đọc báo cáo':status==='error'?'Chưa xác định được báo cáo hợp lệ':'Bộ lọc chưa áp dụng'}</h3>
      <p>{status==='loading'?'Vui lòng chờ đúng dữ liệu bộ lọc hiện tại.':status==='error'?'Không hiển thị số liệu cũ hoặc kết quả không đủ điều kiện.':'Chọn “Xem báo cáo” để lấy dữ liệu với bộ lọc mới.'}</p>
      {status!=='loading' && <button type="button" className="btn ghost sm" onClick={onApply}>Xem báo cáo</button>}
    </div> : <div className="tbw-body">
      <div className="tbw-grid">
        <div className="tbw-table-wrap"><table aria-label="Dòng tồn kho">
          <thead><tr>{headers.map(h=><th key={h}>{h}</th>)}</tr></thead>
          <tbody>{page.pagedRows.map(row => {
            const key=balanceRowKey(row),active=selected&&balanceRowKey(selected)===key
            const cells=[row.invCode,row.invName,row.partCode,row.partName,row.partType,fmtNum(row.qtyTotalOK),fmtNum(row.qtyAvailOK),fmtNum(row.qtyPlanTotal)]
            return <tr key={key} data-no-row-detail="true" data-selected={active?'true':'false'} onClick={()=>open(row)} onDoubleClick={()=>open(row)}>
              {cells.map((v,i)=><td key={i} data-label={headers[i]} className={i===0||i===2?'mono':i>=5?'right':''}>{v===''?'—':v}</td>)}
              <td data-label="Chi tiết"><button type="button" className="btn ghost sm" aria-pressed={!!active} aria-label={`Chi tiết ${row.invCode} / ${row.partCode}`} onClick={e=>{e.stopPropagation();open(row)}}>Chi tiết</button></td>
            </tr>
          })}</tbody>
        </table>{page.totalCount===0&&<div className="tbw-state" role="status">{report.count===0?'Không có bản ghi phù hợp với bộ lọc đã áp dụng.':'Không có bản ghi khớp tìm nhanh.'}</div>}</div>
        <Pagination page={page.page} pageSize={page.pageSize} totalCount={page.totalCount} onPage={v=>{onClear();page.setPage(v)}} onPageSize={v=>{onClear();page.setPageSize(v)}} />
      </div>
      <aside className="tbw-inspector" aria-label="Chi tiết dòng tồn kho">
        <div className="tbw-inspector-head"><div><span className="tbw-kicker">CHI TIẾT</span><h3 ref={heading} tabIndex={-1}>{selected?selected.partCode:'Chọn một dòng'}</h3></div>
          {selected&&<button type="button" className="btn ghost sm" onClick={onClear}>Đóng</button>}</div>
        {selected?<><p>{selected.partName||'—'}</p>
          <dl><dt>Kho</dt><dd>{selected.invCode} · {selected.invName||'—'}</dd><dt>Loại sản phẩm</dt><dd>{selected.partType||'—'}</dd>
            <dt>Tổng OK</dt><dd>{fmtNum(selected.qtyTotalOK)}</dd><dt>Khả dụng OK</dt><dd>{fmtNum(selected.qtyAvailOK)}</dd><dt>Tồn kế hoạch</dt><dd>{fmtNum(selected.qtyPlanTotal)}</dd></dl>
          <div className="tbw-inspector-actions"><button type="button" className="btn ghost sm" onClick={onSerial}>Xem tồn kho Serial</button><button type="button" className="btn sm" onClick={()=>onLedger(selected.partCode)}>Lọc sổ cái SP này</button></div>
        </>:<p>Đối chiếu số lượng tại đúng kho/sản phẩm khi chọn một dòng. Không cần tải thêm dữ liệu.</p>}
      </aside>
    </div>}
  </section>
}

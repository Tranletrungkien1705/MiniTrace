(function (w) {
  async function apiFetch(url, opts = {}) {
    const res = await fetch(url, {
      credentials: 'same-origin',
      headers: opts.isForm ? {} : { 'Content-Type': 'application/json', ...(opts.headers || {}) },
      method: opts.method || 'GET',
      body: opts.isForm ? opts.body : (opts.body !== undefined ? JSON.stringify(opts.body) : undefined)
    });
    const txt = await res.text();
    let data = null;
    try { data = txt ? JSON.parse(txt) : null; } catch { data = { raw: txt }; }
    if (!res.ok) throw new Error(data?.error || data?.message || ('HTTP ' + res.status));
    return data;
  }

  async function exportTable(kind, payload) {
    const res = await fetch(`/api/v1/export/table.${kind}`, {
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload)
    });
    if (!res.ok) throw new Error(`Lỗi xuất ${kind.toUpperCase()} HTTP ${res.status}`);
    const blob = await res.blob();
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = (payload.fileName || 'minitrace-export') + '.' + kind;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(a.href), 1500);
  }

  function showFlash(id, ok, text) {
    const el = document.getElementById(id || 'flash');
    if (!el) return;
    if (!text) { el.innerHTML = ''; return; }
    el.innerHTML = `<div class="flash ${ok ? 'ok' : 'err'}">${esc(text)}</div>`;
  }

  function esc(v) {
    return String(v ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  }

  function renderPagedTable(opts) {
    const { containerId, pagerId, headers, rows, pageSize = 10, state } = opts;
    const total = rows.length;
    const totalPages = Math.max(1, Math.ceil(total / pageSize));
    if (state.page > totalPages) state.page = totalPages;
    if (state.page < 1) state.page = 1;
    const start = (state.page - 1) * pageSize;
    const slice = rows.slice(start, start + pageSize);

    const wrap = document.getElementById(containerId);
    if (wrap) {
      let html = '<table><thead><tr>' + headers.map((h) => `<th>${esc(h)}</th>`).join('') + '</tr></thead><tbody>';
      if (slice.length === 0) {
        html += `<tr><td colspan="${headers.length}" class="muted" style="text-align:center;padding:18px;">Không có dữ liệu phù hợp.</td></tr>`;
      } else {
        for (const r of slice) {
          html += '<tr>' + r.map((c) => `<td>${c && c.__html ? c.__html : esc(c)}</td>`).join('') + '</tr>';
        }
      }
      html += '</tbody></table>';
      wrap.innerHTML = html;
    }
    const pEl = document.getElementById(pagerId);
    if (pEl) {
      pEl.innerHTML = `
        <span class="muted">Trang <b>${state.page}</b> / <b>${totalPages}</b> · Tổng <b>${total}</b> dòng</span>
        <div style="display:flex;gap:6px;">
          <button type="button" class="btn ghost sm" ${state.page <= 1 ? 'disabled' : ''} data-p="1">« Đầu</button>
          <button type="button" class="btn ghost sm" ${state.page <= 1 ? 'disabled' : ''} data-p="${state.page - 1}">‹ Trước</button>
          <button type="button" class="btn ghost sm" ${state.page >= totalPages ? 'disabled' : ''} data-p="${state.page + 1}">Sau ›</button>
          <button type="button" class="btn ghost sm" ${state.page >= totalPages ? 'disabled' : ''} data-p="${totalPages}">Cuối »</button>
        </div>`;
      pEl.querySelectorAll('button[data-p]').forEach((b) => {
        b.addEventListener('click', () => {
          state.page = Number(b.getAttribute('data-p'));
          renderPagedTable(opts);
        });
      });
    }
  }

  w.MT = { apiFetch, exportTable, showFlash, esc, renderPagedTable };
})(window);

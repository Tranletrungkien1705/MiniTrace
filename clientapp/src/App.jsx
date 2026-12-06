import React, { useMemo, useState } from 'react'
import { Routes, Route, NavLink, Outlet } from 'react-router-dom'
import DashboardPage from './pages/DashboardPage'
import { TraceUnitsPage, TraceProductsPage, PublicTracePage } from './pages/TracePages'
import { SerialBalancePage, SerialScanWorkspacePage, CanBoxReplacePage, SecretsAndBoxesPage } from './pages/SerialPages'
import { InvInFGPage, InvOutFGPage } from './pages/InventoryDocsPages'
import ReportsPage from './pages/ReportsPage'
import { MstPartPage, MstOrgMasterPage, SystemAdminPage } from './pages/MasterAndAdminPages'

const NAV_GROUPS = [
  {
    group: 'Tổng quan & Truy xuất',
    items: [
      { to: '/', label: 'Tổng quan hệ thống', icon: '📊', end: true },
      { to: '/units', label: 'Đơn vị & Lô truy xuất', icon: '🏷️' },
      { to: '/products', label: 'Sản phẩm GS1 & PIM', icon: '📦' },
      { to: '/trace', label: 'Tra cứu QR công khai', icon: '🔍' }
    ]
  },
  {
    group: 'Kho Serial & Đóng gói',
    items: [
      { to: '/serial-balance', label: 'Tồn kho Serial (45 cột)', icon: '🧾' },
      { to: '/serial-scan', label: 'Quét ghép & Xuất kho', icon: '📷' },
      { to: '/can-box-replace', label: 'Thay thế Thùng / Hộp KCS', icon: '🔄' },
      { to: '/secrets-boxes', label: 'Kho sinh số & Mã hộp', icon: '🔐' }
    ]
  },
  {
    group: 'Chứng từ Kho Thành phẩm',
    items: [
      { to: '/inv-in', label: 'Phiếu nhập kho TP & Import', icon: '📥' },
      { to: '/inv-out', label: 'Phiếu xuất kho TP & Duyệt', icon: '📤' }
    ]
  },
  {
    group: 'Báo cáo & Sổ cái',
    items: [
      { to: '/reports', label: 'Báo cáo Tồn kho & XNT', icon: '📈' }
    ]
  },
  {
    group: 'Danh mục & Quản trị',
    items: [
      { to: '/mst-part', label: 'Danh mục Mst_Part', icon: '🗂️' },
      { to: '/mst-org', label: 'Đơn vị · Đại lý · Kho · Địa bàn', icon: '🏢' },
      { to: '/sys-admin', label: 'Phân quyền · KM · Tenant', icon: '⚙️' }
    ]
  }
]

function Layout() {
  const [navFilter, setNavFilter] = useState('')

  const filteredGroups = useMemo(() => {
    const q = navFilter.trim().toLowerCase()
    if (!q) return NAV_GROUPS
    return NAV_GROUPS
      .map((g) => ({
        ...g,
        items: g.items.filter((it) => it.label.toLowerCase().includes(q) || g.group.toLowerCase().includes(q))
      }))
      .filter((g) => g.items.length > 0)
  }, [navFilter])

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="sidebar-head">
          <div className="sidebar-brand">
            <span className="logo-dot">🔗</span>
            <span>MiniTrace</span>
          </div>
          <div className="sidebar-sub">GS1 Traceability × iNOS InBrand</div>
        </div>

        <div className="sidebar-search">
          <input
            value={navFilter}
            onChange={(e) => setNavFilter(e.target.value)}
            placeholder="Tìm chức năng menu…"
            aria-label="Tìm chức năng menu"
          />
        </div>

        <nav className="nav-groups">
          {filteredGroups.map((g) => (
            <div key={g.group}>
              <div className="nav-group-title">{g.group}</div>
              {g.items.map((it) => (
                <NavLink
                  key={it.to}
                  to={it.to}
                  end={it.end}
                  className={({ isActive }) => `nav-link-item ${isActive ? 'active' : ''}`}
                >
                  <span className="nav-icon">{it.icon}</span>
                  <span>{it.label}</span>
                </NavLink>
              ))}
            </div>
          ))}
        </nav>
      </aside>

      <div className="main-area">
        <header className="topbar">
          <span className="topbar-title">Nền tảng Truy xuất nguồn gốc &amp; Chống giả InBrand</span>
          <div className="topbar-spacer" />
          <a href="/Trace" target="_blank" rel="noreferrer" className="pill">Trang tra cứu NTD ↗</a>
          <a href="/swagger" target="_blank" rel="noreferrer" className="pill">API Swagger ↗</a>
        </header>
        <main className="wrap">
          <Outlet />
        </main>
      </div>
    </div>
  )
}

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<Layout />}>
        <Route index element={<DashboardPage />} />
        <Route path="units" element={<TraceUnitsPage />} />
        <Route path="products" element={<TraceProductsPage />} />
        <Route path="trace" element={<PublicTracePage />} />
        <Route path="serial-balance" element={<SerialBalancePage />} />
        <Route path="serial-scan" element={<SerialScanWorkspacePage />} />
        <Route path="can-box-replace" element={<CanBoxReplacePage />} />
        <Route path="secrets-boxes" element={<SecretsAndBoxesPage />} />
        <Route path="inv-in" element={<InvInFGPage />} />
        <Route path="inv-out" element={<InvOutFGPage />} />
        <Route path="reports" element={<ReportsPage />} />
        <Route path="mst-part" element={<MstPartPage />} />
        <Route path="mst-org" element={<MstOrgMasterPage />} />
        <Route path="sys-admin" element={<SystemAdminPage />} />
      </Route>
    </Routes>
  )
}

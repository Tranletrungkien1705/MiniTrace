/**
 * App.jsx — Khung ứng dụng SPA thương mại InBrand GS1 Trace Pro.
 * Bao gồm Sidebar phân nhóm, Sticky Topbar với Breadcrumb động, hộp tìm nhanh Ctrl+K Command Palette,
 * badge phiên người dùng và định tuyến toàn bộ 18 phân hệ 1:1.
 */
import React, { useEffect, useMemo, useState } from 'react'
import { Routes, Route, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import DashboardPage from './pages/DashboardPage'
import { TraceUnitsPage, TraceProductsPage, PublicTracePage } from './pages/TracePages'
import { SerialBalancePage, SerialScanWorkspacePage, CanBoxReplacePage, SecretsAndBoxesPage } from './pages/SerialPages'
import { InvInFGPage, InvOutFGPage } from './pages/InventoryDocsPages'
import ReportsPage from './pages/ReportsPage'
import { MstPartPage, MstOrgMasterPage, SystemAdminPage } from './pages/MasterAndAdminPages'
import { MediaLibraryPage, BrandPinPage, ContactSupportPage, AccountLoginPage } from './pages/BrandPortalPages'
import { CommandPalette, Icon } from './components/EnterprisePrimitives'
import { api } from './api'

const NAV_GROUPS = [
  {
    group: 'Tổng quan & Truy xuất GS1',
    items: [
      { to: '/', label: 'Tổng quan điều hành', icon: 'dashboard', end: true },
      { to: '/units', label: 'Đơn vị & Lô truy xuất', icon: 'layers' },
      { to: '/products', label: 'Sản phẩm GS1 & PIM', icon: 'package' },
      { to: '/trace', label: 'Tra cứu QR công khai', icon: 'qr' },
      { to: '/pin-verify', label: 'Xác thực PIN & Bảo hành', icon: 'shield' }
    ]
  },
  {
    group: 'Kho Serial & Đóng gói',
    items: [
      { to: '/serial-balance', label: 'Tồn kho Serial (45 cột)', icon: 'order' },
      { to: '/serial-scan', label: 'Quét ghép & Xuất kho', icon: 'search' },
      { to: '/can-box-replace', label: 'Thay thế Thùng / Hộp KCS', icon: 'wrench' },
      { to: '/secrets-boxes', label: 'Kho sinh số & Mã hộp', icon: 'lock' }
    ]
  },
  {
    group: 'Chứng từ Kho Thành phẩm',
    items: [
      { to: '/inv-in', label: 'Phiếu nhập kho TP & Import', icon: 'inbox' },
      { to: '/inv-out', label: 'Phiếu xuất kho TP & Duyệt', icon: 'car' }
    ]
  },
  {
    group: 'Báo cáo & Sổ cái',
    items: [
      { to: '/reports', label: 'Báo cáo Tồn kho & XNT', icon: 'chart' }
    ]
  },
  {
    group: 'Danh mục, Media & Hệ thống',
    items: [
      { to: '/mst-part', label: 'Danh mục Mst_Part', icon: 'warehouse' },
      { to: '/mst-org', label: 'Đơn vị · Đại lý · Kho · Địa bàn', icon: 'building' },
      { to: '/media-library', label: 'Thư viện ảnh (Pickup)', icon: 'image' },
      { to: '/sys-admin', label: 'Phân quyền · KM · Tenant', icon: 'settings' },
      { to: '/contact', label: 'Liên hệ & Hỗ trợ (Contact)', icon: 'phone' },
      { to: '/login', label: 'Tài khoản & Đăng nhập', icon: 'users' }
    ]
  }
]

/**
 * Khung giao diện chính (Sidebar + Topbar + Breadcrumb + Command Palette).
 * @param {{ currentUser: any, onAuthChanged: (u:any)=>void }} props
 * @returns {JSX.Element}
 */
function Layout({ currentUser }) {
  const [navFilter, setNavFilter] = useState('')
  const [cmdOpen, setCmdOpen] = useState(false)
  const location = useLocation()
  const navigate = useNavigate()

  useEffect(() => {
    const onKey = (e) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault()
        setCmdOpen((v) => !v)
      }
      if (e.key === 'Escape') setCmdOpen(false)
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [])

  const flatItems = useMemo(
    () => NAV_GROUPS.flatMap((g) => g.items.map((it) => ({ ...it, path: it.to, group: g.group }))),
    []
  )

  const currentMeta = useMemo(() => {
    const hit = flatItems.find((it) => (it.to === '/' ? location.pathname === '/' : location.pathname.startsWith(it.to)))
    return hit || { label: 'Tổng quan điều hành', group: 'InBrand GS1 Trace Pro' }
  }, [flatItems, location.pathname])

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
        <div className="sidebar-brand">
          <div className="brand-mark">IB</div>
          <div className="brand-info">
            <div className="brand-title">InBrand GS1 Trace Pro</div>
            <div className="brand-sub">Deep Forest Traceability · 1:1</div>
          </div>
        </div>

        <div className="sidebar-search">
          <input
            value={navFilter}
            onChange={(e) => setNavFilter(e.target.value)}
            placeholder="Lọc menu phân hệ…"
            aria-label="Lọc menu phân hệ"
          />
        </div>

        <nav className="sidebar-nav">
          {filteredGroups.map((g) => (
            <div key={g.group} className="nav-group">
              <div className="nav-group-btn">{g.group}</div>
              {g.items.map((it) => (
                <NavLink
                  key={it.to}
                  to={it.to}
                  end={it.end}
                  className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}
                >
                  <Icon name={it.icon} size={15} />
                  <span>{it.label}</span>
                </NavLink>
              ))}
            </div>
          ))}
        </nav>

        <div className="sidebar-footer">
          <span style={{ color: '#a7f3d0', fontWeight: 600 }}>
            {currentUser ? `@${currentUser.code}` : 'Phiên mở (Guest)'}
          </span>
          <button type="button" className="btn xs ghost" onClick={() => navigate('/login')}>
            {currentUser ? 'Hồ sơ' : 'Đăng nhập'}
          </button>
        </div>
      </aside>

      <div className="main-area">
        <header className="topbar">
          <div className="topbar-left">
            <div className="breadcrumb">
              <span>{currentMeta.group}</span>
              <span>›</span>
              <strong>{currentMeta.label}</strong>
            </div>
          </div>
          <div className="topbar-right">
            <button type="button" className="cmd-trigger" onClick={() => setCmdOpen(true)}>
              <Icon name="search" size={14} />
              <span>Tìm nhanh chức năng…</span>
              <span className="kbd">Ctrl+K</span>
            </button>
            <a href="/Trace" target="_blank" rel="noreferrer" className="pill">Tra cứu NTD ↗</a>
            <a href="/swagger" target="_blank" rel="noreferrer" className="pill">Swagger ↗</a>
          </div>
        </header>

        <main className="content-body">
          <Outlet />
        </main>
      </div>

      <CommandPalette
        open={cmdOpen}
        onClose={() => setCmdOpen(false)}
        items={flatItems}
        onNavigate={(path) => navigate(path)}
      />
    </div>
  )
}

/**
 * Thành phần gốc điều phối router của ứng dụng InBrand GS1 Trace Pro.
 * @returns {JSX.Element}
 */
export default function App() {
  const [currentUser, setCurrentUser] = useState(null)

  useEffect(() => {
    api.authMe().then((r) => {
      if (r.data?.authenticated) setCurrentUser(r.data.user)
    }).catch(() => {})
  }, [])

  return (
    <Routes>
      <Route path="/" element={<Layout currentUser={currentUser} />}>
        <Route index element={<DashboardPage />} />
        <Route path="units" element={<TraceUnitsPage />} />
        <Route path="products" element={<TraceProductsPage />} />
        <Route path="trace" element={<PublicTracePage />} />
        <Route path="pin-verify" element={<BrandPinPage />} />
        <Route path="serial-balance" element={<SerialBalancePage />} />
        <Route path="serial-scan" element={<SerialScanWorkspacePage />} />
        <Route path="can-box-replace" element={<CanBoxReplacePage />} />
        <Route path="secrets-boxes" element={<SecretsAndBoxesPage />} />
        <Route path="inv-in" element={<InvInFGPage />} />
        <Route path="inv-out" element={<InvOutFGPage />} />
        <Route path="reports" element={<ReportsPage />} />
        <Route path="mst-part" element={<MstPartPage />} />
        <Route path="mst-org" element={<MstOrgMasterPage />} />
        <Route path="media-library" element={<MediaLibraryPage />} />
        <Route path="sys-admin" element={<SystemAdminPage />} />
        <Route path="contact" element={<ContactSupportPage />} />
        <Route path="login" element={<AccountLoginPage onAuthChanged={setCurrentUser} />} />
      </Route>
    </Routes>
  )
}

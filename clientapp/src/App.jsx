/**
 * App.jsx — Khung ứng dụng SPA Single Collapsible Left Sidebar + Topbar Hub (VinaCore UI/UX Pro Max) cho MiniTrace.
 * - Topbar trắng sticky 56px: VinaAppSwitcherButton + Brand + Breadcrumb (trái) | Tìm nhanh + VinaNotifBell + VinaLanguageSwitcher + Phiên MiniSSO (phải).
 * - 1 Left Sidebar duy nhất (mặc định thu gọn các nhóm) + Mobile Slide-Over Drawer (390×844).
 * - Định tuyến đầy đủ 26 routes, VinaRowDetailHost toàn cục & export ngữ cảnh từng màn hình qua VinaPageExportContext.
 */
import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { Routes, Route, NavLink, Link, Outlet, useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import DashboardPage from './pages/DashboardPage'
import { TraceUnitsPage, TraceProductsPage, PublicTracePage } from './pages/TracePages'
import { SerialBalancePage, SerialScanWorkspacePage, CanBoxReplacePage, SecretsAndBoxesPage } from './pages/SerialPages'
import PalletHierarchyPage from './pages/PalletHierarchyPage'
import PalletDetailPage from './pages/PalletDetailPage'
import RecallImpactPage from './pages/RecallImpactPage'
import { InvInFGPage, InvOutFGPage } from './pages/InventoryDocsPages'
import InventoryFgDetailPage from './pages/InventoryFgDetailPage'
import ReportsPage from './pages/ReportsPage'
import { MstPartPage, MstOrgMasterPage, SystemAdminPage } from './pages/MasterAndAdminPages'
import { MediaLibraryPage, BrandPinPage, ContactSupportPage, AccountLoginPage } from './pages/BrandPortalPages'
import SupplierPortalPage from './pages/SupplierPortalPage'
import SupplierPortalDetailPage from './pages/SupplierPortalDetailPage'
import InvBalApprovalPage from './pages/InvBalApprovalPage'
import EnterpriseOpsPage from './pages/EnterpriseOpsPage'
import { CommandPalette, Icon } from './components/EnterprisePrimitives'
import { Badge, Modal, RowDetailHost } from './components/Ui'
import {
  VinaAppSwitcherButton,
  VinaNotifBell,
  VinaRowDetailHost,
  VinaLanguageSwitcher,
  VinaCopilotDrawer,
  VinaPageExportProvider,
  useVinaPageExportContext
} from './vinacore-ui/index.js'
import { api } from './api'

// URL SSO lấy từ /api/auth/session (ssoPortalUrl / ssoRegisterUrl), không hardcode host.

const SSO_ERROR_MESSAGES = {
  access_denied: 'Bạn đã hủy yêu cầu đăng nhập trên MiniSSO.',
  invalid_callback: 'Phiên phản hồi MiniSSO không hợp lệ hoặc thiếu tham số xác thực.',
  state_expired: 'Phiên đăng nhập MiniSSO đã hết hạn, vui lòng thử lại.',
  token_exchange_failed: 'Không đổi được mã xác thực với máy chủ MiniSSO. Vui lòng thử lại.',
  missing_token: 'MiniSSO không trả về token truy cập hợp lệ.'
}

const NAV_MODULES = [
  {
    id: 'overview',
    label: 'Chuỗi cung ứng (4 giai đoạn)',
    icon: 'dashboard',
    items: [
      { to: '/', label: 'Tổng quan Điều hành', icon: 'dashboard', end: true, section: 'Giai đoạn 1 · Nguồn hàng & Tạo lô' },
      { to: '/supplier-portal', label: 'B1. Cổng NCC & Vùng NL', icon: 'building', section: 'Giai đoạn 1 · Nguồn hàng & Tạo lô' },
      { to: '/units', label: 'B2. Tạo Lô & Đơn vị truy xuất', icon: 'layers', section: 'Giai đoạn 1 · Nguồn hàng & Tạo lô' },
      { to: '/products', label: 'Sản phẩm', icon: 'package', section: 'Giai đoạn 1 · Nguồn hàng & Tạo lô' },
      { to: '/secrets-boxes', label: 'Kho mã & Mã hộp', icon: 'lock', section: 'Giai đoạn 1 · Nguồn hàng & Tạo lô' },

      { to: '/inv-bal-approval', label: 'B3. Kiểm tra chất lượng & Chốt tồn', icon: 'shield', section: 'Giai đoạn 2 · Kiểm tra & Đóng gói' },
      { to: '/pallets', label: 'B4. Đóng gói Pallet', icon: 'package', section: 'Giai đoạn 2 · Kiểm tra & Đóng gói' },
      { to: '/serial-scan?mode=part-box-can', label: 'B4. Quét ghép Serial · Hộp · Thùng', icon: 'search', section: 'Giai đoạn 2 · Kiểm tra & Đóng gói' },
      { to: '/inv-in', label: 'Nhập kho Thành phẩm FG', icon: 'inbox', section: 'Giai đoạn 2 · Kiểm tra & Đóng gói' },

      { to: '/inv-out', label: 'B5. Xuất hàng đến Đại lý', icon: 'car', section: 'Giai đoạn 3 · Xuất đại lý & Thu hồi' },
      { to: '/recalls', label: 'B5. Chặn Lô NG & Thu hồi', icon: 'alert', section: 'Giai đoạn 3 · Xuất đại lý & Thu hồi' },
      { to: '/pin-verify', label: 'B6. Xác thực PIN & Bảo hành', icon: 'key', section: 'Giai đoạn 3 · Xuất đại lý & Thu hồi' },
      { to: '/enterprise-ops?tab=verified', label: 'Tem xác thực & Quét', icon: 'qr', section: 'Giai đoạn 3 · Xuất đại lý & Thu hồi' },

      { to: '/trace', label: 'B7. Truy xuất 8 chặng Công khai', icon: 'qr', section: 'Giai đoạn 4 · Truy xuất & Báo cáo' },
      { to: '/reports?tab=bi', label: 'B7. BI Chuỗi cung ứng & 5 Báo cáo', icon: 'chart', section: 'Giai đoạn 4 · Truy xuất & Báo cáo' },
      { to: '/mst-part', label: 'Danh mục Master Hàng hóa', icon: 'warehouse', section: 'Giai đoạn 4 · Truy xuất & Báo cáo' },
      { to: '/sys-group', label: 'Quản trị & Hệ thống', icon: 'settings', section: 'Giai đoạn 4 · Truy xuất & Báo cáo' }
    ]
  },
  {
    id: 'master',
    label: 'Danh mục Master',
    icon: 'layers',
    items: [
      { to: '/mst-part', label: 'Hàng hóa', icon: 'warehouse' },
      { to: '/mst-org', label: 'Đơn vị · Đại lý · Kho', icon: 'building' },
      { to: '/supplier-portal', label: 'Cổng Nhà cung cấp', icon: 'building' },
      { to: '/enterprise-ops?tab=nnt', label: 'Người nộp thuế', icon: 'building' },
      { to: '/mst-district', label: 'Địa giới Quận/Huyện', icon: 'building' },
      { to: '/sys-group', label: 'Nhóm quyền', icon: 'settings' },
      { to: '/khuyen-mai', label: 'Khuyến mãi', icon: 'tag' },
      { to: '/units', label: 'Đơn vị & Lô truy xuất', icon: 'layers' },
      { to: '/products', label: 'Sản phẩm', icon: 'package' }
    ]
  },
  {
    id: 'supply',
    label: 'Ghép Tem & Kho FG',
    icon: 'warehouse',
    items: [
      { to: '/serial-balance', label: 'Tồn kho Serial', icon: 'order' },
      { to: '/pallets', label: 'Đóng gói Pallet', icon: 'package' },
      { to: '/enterprise-ops?tab=mapbox', label: 'Đóng hộp', icon: 'package' },
      { to: '/serial-scan?mode=part-box-can', label: '1. SP + Serial + Hộp + Thùng', icon: 'search' },
      { to: '/serial-scan?mode=serial-box-part', label: '2. Serial + Hộp + SP', icon: 'search' },
      { to: '/serial-scan?mode=serial-can-part', label: '3. Serial + Thùng + SP', icon: 'search' },
      { to: '/serial-scan?mode=box-can', label: '4. Ghép Hộp → Thùng', icon: 'search' },
      { to: '/serial-scan?mode=serial-can', label: '5. Ghép Serial → Thùng', icon: 'search' },
      { to: '/serial-scan?mode=serial-part', label: '6. Ghép Serial → SP', icon: 'search' },
      { to: '/serial-scan?mode=out-inv', label: '7. Xuất kho Sứ → ĐL', icon: 'car' },
      { to: '/serial-scan?mode=out-inv-sv', label: '8. Xuất kho Sen vòi → ĐL', icon: 'car' },
      { to: '/serial-scan?mode=out-inv-dc', label: '9. Điều chuyển → HUNGYEN', icon: 'car' },
      { to: '/can-box-replace', label: '10. Thay thế Thùng/Hộp KCS', icon: 'wrench' },
      { to: '/serial-scan?mode=history', label: 'Lịch sử Quét & Ghép Tem', icon: 'order' },
      { to: '/inv-in', label: 'Nhập kho Thành phẩm FG', icon: 'inbox' },
      { to: '/inv-in?tab=import', label: 'Nhập Excel Thành phẩm FG', icon: 'inbox' },
      { to: '/inv-out', label: 'Xuất kho Thành phẩm FG', icon: 'car' }
    ]
  },
  {
    id: 'qr',
    label: 'QR & Kiểm định',
    icon: 'qr',
    items: [
      { to: '/trace', label: 'Tra cứu QR công khai', icon: 'qr' },
      { to: '/enterprise-ops?tab=verified', label: 'Tem xác thực & Quét', icon: 'qr' },
      { to: '/recalls', label: 'Mô phỏng Thu hồi & Phạm vi', icon: 'alert' },
      { to: '/pin-verify', label: 'Xác thực PIN & Bảo hành', icon: 'key' },
      { to: '/secrets-boxes', label: 'Kho mã & Mã hộp', icon: 'lock' },
      { to: '/media-library', label: 'Thư viện Ảnh & Tài liệu', icon: 'image' }
    ]
  },
  {
    id: 'admin',
    label: 'Quản trị & Hệ thống',
    icon: 'settings',
    items: [
      { to: '/sys-group', label: 'Nhóm quyền', icon: 'settings' },
      { to: '/enterprise-ops?tab=sync', label: 'Đồng bộ dữ liệu', icon: 'layers' },
      { to: '/enterprise-ops?tab=osinos', label: 'Gói & Bản quyền', icon: 'key' },
      { to: '/khuyen-mai', label: 'Khuyến mãi quét tem', icon: 'tag' },
      { to: '/sys-admin?tab=orgs', label: 'Tổ chức', icon: 'building' },
      { to: '/login', label: 'Tài khoản & Đăng nhập', icon: 'users' }
    ]
  }
]

function matchItem(loc, it) {
  const path = loc.pathname || '/'
  const search = loc.search || ''
  const [itPath, itQuery] = it.to.split('?')
  if (itQuery) {
    return path === itPath && search === `?${itQuery}`
  }
  if (itPath === '/') return path === '/'
  return (path === itPath && !search) || (path === itPath && itPath === '/inv-in' && !search.includes('tab=import')) || path.startsWith(`${itPath}/`)
}

/**
 * Khung giao diện 2-level Enterprise (Top Navbar phân hệ + Sub-Sidebar thu gọn + Breadcrumb + Ctrl+K).
 * @param {{ currentUser: any }} props
 * @returns {JSX.Element}
 */
function buildSsoLoginUrl() {
  const rt = `${window.location.pathname || '/'}${window.location.search || ''}${window.location.hash || ''}`
  return `/api/auth/sso/login?returnTo=${encodeURIComponent(rt)}`
}

function SessionModal({ ssoSession, currentUser, onLogout, onClose }) {
  return (
    <Modal
      title="Phiên đăng nhập MiniSSO"
      onClose={onClose}
      footer={
        <>
          {ssoSession?.ssoPortalUrl && (
            <a href={ssoSession.ssoPortalUrl} target="_blank" rel="noreferrer" className="btn ghost sm">
              Mở Cổng thông tin ↗
            </a>
          )}
          <button type="button" className="btn danger sm" onClick={onLogout}>
            Đăng xuất MiniSSO
          </button>
        </>
      }
    >
      {(() => {
        const name = ssoSession?.name || currentUser?.fullName || currentUser?.code || '—'
        const roles = ssoSession?.roles?.length ? ssoSession.roles : currentUser?.roles || ['User']
        return (
          <div className="sso-card">
            <div className="sso-hero">
              <div className="sso-ava">{String(name).trim().charAt(0).toUpperCase() || '?'}</div>
              <div style={{ minWidth: 0 }}>
                <div className="sso-name">{name}</div>
                <div className="muted mono" style={{ fontSize: 12.5, overflowWrap: 'anywhere' }}>{ssoSession?.email || currentUser?.email || '—'}</div>
                <div style={{ marginTop: 6, display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                  {roles.map((r) => <Badge key={r} text={r} css="primary" />)}
                </div>
              </div>
            </div>
            <dl className="dl" style={{ marginBottom: 0 }}>
              <dt>Trạng thái phiên</dt>
              <dd>{ssoSession?.authenticated ? <Badge text="● Đang hoạt động · MiniSSO" css="success" /> : <Badge text="Phiên cục bộ" css="info" />}</dd>
              <dt>Đơn vị</dt>
              <dd className="mono"><b>{ssoSession?.tenant || currentUser?.dlCode || '—'}</b></dd>
            </dl>
          </div>
        )
      })()}
    </Modal>
  )
}

function Layout({ currentUser, ssoSession, ssoError, onDismissSsoError, onLogout }) {
  const [sidebarCollapsed, setSidebarCollapsed] = useState(false)
  const [mobileNavOpen, setMobileNavOpen] = useState(false)
  const [showSessionModal, setShowSessionModal] = useState(false)
  const [navFilter, setNavFilter] = useState('')
  const [cmdOpen, setCmdOpen] = useState(false)
  const [exportBusy, setExportBusy] = useState(false)
  const [exportErr, setExportErr] = useState('')
  const location = useLocation()
  const navigate = useNavigate()
  const { exportConfig } = useVinaPageExportContext()

  const matched = useMemo(() => {
    if (location.pathname.startsWith('/inv-in-fg')) {
      return { mod: NAV_MODULES[2], item: { label: location.pathname === '/inv-in-fg/new' ? 'Lập Phiếu nhập kho TP mới' : 'Chi tiết Phiếu nhập kho TP' } }
    }
    if (location.pathname.startsWith('/inv-out-fg')) {
      return { mod: NAV_MODULES[2], item: { label: location.pathname === '/inv-out-fg/new' ? 'Lập Phiếu xuất kho TP mới' : 'Chi tiết Phiếu xuất kho TP' } }
    }
    if (location.pathname.startsWith('/supplier-portal/')) {
      return { mod: NAV_MODULES[0], item: { label: 'Chi tiết Hồ sơ Cổng Nhà cung cấp' } }
    }
    if (location.pathname.startsWith('/pallets/')) {
      return { mod: NAV_MODULES[2], item: { label: 'Chi tiết Cây Pallet & QR SSCC-18' } }
    }
    for (const mod of NAV_MODULES) {
      const hit = mod.items.find((it) => matchItem(location, it))
      if (hit) return { mod, item: hit }
    }
    for (const mod of NAV_MODULES) {
      const hit = mod.items.find((it) => it.to.split('?')[0] === location.pathname)
      if (hit) return { mod, item: hit }
    }
    return { mod: NAV_MODULES[0], item: NAV_MODULES[0].items[0] }
  }, [location.pathname, location.search])

  // Mặc định ĐÓNG tất cả nhóm menu khi mới vào; người dùng tự mở.
  const [openGroups, setOpenGroups] = useState({})

  const [openSections, setOpenSections] = useState({})

  useEffect(() => {
    setNavFilter('')
    setMobileNavOpen(false)
    setExportErr('')
  }, [matched.mod.id, location.pathname, location.search])

  useEffect(() => {
    const onKey = (e) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault()
        setCmdOpen((v) => !v)
      }
      if (e.key === 'Escape') {
        setCmdOpen(false)
        setMobileNavOpen(false)
      }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [])

  const filteredModules = useMemo(() => {
    const q = navFilter.trim().toLowerCase()
    return NAV_MODULES.map((mod) => ({
      ...mod,
      items: q
        ? mod.items.filter((it) => it.label.toLowerCase().includes(q) || it.to.toLowerCase().includes(q) || mod.label.toLowerCase().includes(q))
        : mod.items
    })).filter((mod) => !q || mod.items.length > 0)
  }, [navFilter])

  const flatItems = useMemo(
    () => NAV_MODULES.flatMap((m) => m.items.map((it) => ({ ...it, path: it.to, group: m.label }))),
    []
  )

  const toggleGroup = (id) => {
    setOpenGroups((prev) => ({ ...prev, [id]: !prev[id] }))
  }

  const toggleSection = (key) => {
    setOpenSections((prev) => ({ ...prev, [key]: !prev[key] }))
  }

  // Màn hình không phải dạng bảng/báo cáo: tuyệt đẹp KHÔNG hiển thị nút xuất.
  const NO_EXPORT_PATHS = ['/login', '/sys-admin', '/sys-group', '/khuyen-mai', '/contact', '/pin-verify', '/trace', '/recalls', '/', '/serial-scan', '/can-box-replace']
  const exportAllowed = !NO_EXPORT_PATHS.includes(location.pathname)
  const excelFn = exportAllowed ? (exportConfig?.onExportExcel || exportConfig?.onExcel) : null
  const pdfFn = exportAllowed ? (exportConfig?.onExportPdf || exportConfig?.onPdf) : null

  const runPageExport = async (kind) => {
    const fn = kind === 'excel' ? excelFn : pdfFn
    if (!fn) {
      setExportErr('Màn hình này chưa sẵn sàng xuất dữ liệu. Vui lòng đợi dữ liệu tải xong.')
      return
    }
    setExportBusy(true)
    setExportErr('')
    try {
      await fn()
    } catch (e) {
      setExportErr(e?.message || 'Lỗi xuất tệp.')
    } finally {
      setExportBusy(false)
    }
  }

  const ssoDisplayName = ssoSession?.authenticated
    ? `[${ssoSession.tenant || '—'}] ${ssoSession.name || ssoSession.email || 'Tài khoản'}`
    : null

  const copilotRoles = ssoSession?.authenticated && ssoSession?.roles?.length
    ? ssoSession.roles.join(', ')
    : currentUser
      ? (currentUser.sysAdmin ? 'Quản trị, QA/QC' : currentUser.code?.startsWith('kcs') ? 'QA/QC' : 'QL NCC')
      : 'Khách (Truy xuất công khai)'

  return (
    <div className="mt-shell">
      <header className="mt-topbar">
        <div className="mt-top-left">
          <button
            type="button"
            className="vc-hamburger-btn"
            onClick={() => setMobileNavOpen((v) => !v)}
            aria-label="Mở menu điều hướng"
            aria-expanded={mobileNavOpen}
          >
            <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <line x1="4" x2="20" y1="6" y2="6" />
              <line x1="4" x2="20" y1="12" y2="12" />
              <line x1="4" x2="20" y1="18" y2="18" />
            </svg>
          </button>
          <button
            type="button"
            className="vc-tb-btn vc-tb-icon mt-desktop-toggle"
            onClick={() => setSidebarCollapsed((v) => !v)}
            aria-label={sidebarCollapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
            title={sidebarCollapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
          >
            {sidebarCollapsed ? (
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.85" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <rect width="18" height="18" x="3" y="3" rx="2" />
                <path d="M9 3v18" />
                <path d="m14 9 3 3-3 3" />
              </svg>
            ) : (
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.85" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <rect width="18" height="18" x="3" y="3" rx="2" />
                <path d="M9 3v18" />
                <path d="m16 15-3-3 3-3" />
              </svg>
            )}
          </button>
          <VinaAppSwitcherButton />
          <Link to="/" className="mt-brand" aria-label="Trang chủ MiniTrace" onClick={() => setMobileNavOpen(false)}>
            <div className="mt-brand-mark">MT</div>
            <div className="mt-brand-text">
              <div className="mt-brand-name">MiniTrace</div>
              <div className="mt-brand-sub">VinaCore GS1 Trace</div>
            </div>
          </Link>

          <div className="mt-top-context" aria-label="Ngữ cảnh màn hình hiện tại">
            <span className="mt-top-crumb-group">{matched.mod.label}</span>
            <span className="mt-top-crumb-sep">›</span>
            <span className="mt-top-crumb-page">{matched.item.label}</span>
          </div>
        </div>

        <div className="mt-top-right">
          <button type="button" className="vc-tb-btn mt-search-btn" onClick={() => setCmdOpen(true)} title="Tìm nhanh chức năng (Ctrl+K)" aria-label="Tìm nhanh chức năng">
            <Icon name="search" size={15} />
            <span className="mt-search-label">Tìm nhanh</span>
            <span className="mt-kbd">Ctrl+K</span>
          </button>
          <VinaNotifBell />
          <VinaLanguageSwitcher />
          {ssoDisplayName ? (
            <button
              type="button"
              className="mt-sso-user-btn"
              onClick={() => setShowSessionModal(true)}
              title="Xem phiên MiniSSO & Đăng xuất"
            >
              <span className="mt-user-ava" aria-hidden="true">
                {String(ssoSession?.name || ssoSession?.email || 'U').trim().charAt(0).toUpperCase()}
              </span>
              <span className="mt-sso-user-label">{ssoDisplayName}</span>
            </button>
          ) : currentUser ? (
            <button
              type="button"
              className="mt-sso-user-btn"
              onClick={() => setShowSessionModal(true)}
              title="Xem phiên tài khoản & Đăng xuất"
            >
              <span className="mt-user-ava" aria-hidden="true">
                {String(currentUser.fullName || currentUser.code || 'U').trim().charAt(0).toUpperCase()}
              </span>
              <span className="mt-sso-user-label">{currentUser.fullName || `@${currentUser.code}`}</span>
            </button>
          ) : (
            <a href={buildSsoLoginUrl()} className="vc-tb-btn mt-sso-login-btn" title="Đăng nhập một lần qua MiniSSO">
              <Icon name="lock" size={14} />
              <span className="mt-sso-login-label">Đăng nhập MiniSSO</span>
            </a>
          )}
          {(ssoSession?.authenticated || currentUser) && (
            <button
              type="button"
              className="vc-tb-btn mt-logout-btn"
              onClick={onLogout}
              title="Đăng xuất"
              aria-label="Đăng xuất"
            >
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.85" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4" />
                <polyline points="16 17 21 12 16 7" />
                <line x1="21" x2="9" y1="12" y2="12" />
              </svg>
              <span className="mt-logout-label">Đăng xuất</span>
            </button>
          )}
        </div>
      </header>

      <div className="mt-body">
        {mobileNavOpen && (
          <div
            className="mobile-nav-backdrop vc-mobile-backdrop"
            onClick={() => setMobileNavOpen(false)}
            aria-hidden="true"
          />
        )}
        <aside className={`mt-sidebar ${sidebarCollapsed ? 'collapsed' : ''} ${mobileNavOpen ? 'mobile-open' : ''}`} aria-label="Menu điều hướng chính">
          <div className="mt-sidebar-head">
            <span className="mt-sidebar-title">Phân hệ MiniTrace</span>
            <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
              <button
                type="button"
                className="vc-sidebar-close"
                onClick={() => setMobileNavOpen(false)}
                aria-label="Đóng menu"
                style={{ background: '#f1f5f9', color: '#0f172a', border: '1px solid var(--border)' }}
              >
                ✕
              </button>
            </div>
          </div>

          <div className="mt-sidebar-search">
            <input
              value={navFilter}
              onChange={(e) => setNavFilter(e.target.value)}
              placeholder="Lọc màn hình, Master…"
              aria-label="Lọc màn hình điều hướng"
            />
          </div>

          <nav className="mt-subnav">
            {filteredModules.map((mod) => {
              const isFiltering = Boolean(navFilter.trim())
              const isOpen = isFiltering || Boolean(openGroups[mod.id])
              const hasActiveItem = mod.items.some((it) => matchItem(location, it))
              return (
                <div key={mod.id} style={{ marginBottom: 4 }}>
                  <button
                    type="button"
                    className={`mt-nav-group-btn ${hasActiveItem ? 'active' : ''}`}
                    onClick={() => toggleGroup(mod.id)}
                    aria-expanded={isOpen}
                    title={mod.label}
                  >
                    <span className="mt-nav-group-meta">
                      <Icon name={mod.icon} size={14} />
                      <span className="mt-nav-group-label">{mod.label}</span>
                    </span>
                    <span style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                      <span className="mt-nav-group-count">{mod.items.length}</span>
                      <span className="mt-nav-group-chevron">{isOpen ? '▾' : '▸'}</span>
                    </span>
                  </button>
                  {isOpen && mod.items.map((it, idx) => {
                    const prevSec = idx > 0 ? mod.items[idx - 1].section : null
                    const showSection = Boolean(it.section && it.section !== prevSec)
                    const secKey = `${mod.id}:${it.section}`
                    const secOpen = !it.section || isFiltering || Boolean(openSections[secKey])
                    return (
                      <React.Fragment key={`${mod.id}:${it.to}`}>
                        {showSection && (
                          <button
                            type="button"
                            className="mt-subnav-group mt-subnav-group-btn"
                            aria-expanded={secOpen}
                            onClick={() => toggleSection(secKey)}
                          >
                            <span>{it.section}</span>
                            <span style={{ fontSize: 10 }}>{secOpen ? '▾' : '▸'}</span>
                          </button>
                        )}
                        {secOpen && <NavLink
                          to={it.to}
                          end={it.end}
                          title={it.label}
                          onClick={() => setMobileNavOpen(false)}
                          className={() => `mt-sublink ${matchItem(location, it) ? 'active' : ''}`}
                        >
                          <Icon name={it.icon} size={15} />
                          <span>{it.label}</span>
                        </NavLink>}
                      </React.Fragment>
                    )
                  })}
                </div>
              )
            })}
            {filteredModules.length === 0 && (
              <div className="muted center" style={{ padding: '14px 8px', fontSize: 12 }}>
                Không tìm thấy mục phù hợp.
              </div>
            )}
          </nav>

          <div className="mt-sidebar-foot">
            {ssoSession?.ssoRegisterUrl && (
              <a href={ssoSession.ssoRegisterUrl} target="_blank" rel="noreferrer" style={{ color: 'var(--brand)', fontWeight: 600, fontSize: 11.5 }}>
                Đăng ký MiniSSO ↗
              </a>
            )}
            {ssoSession?.authenticated ? (
              <button type="button" className="btn xs ghost" onClick={() => { setShowSessionModal(true); setMobileNavOpen(false) }}>
                Tài khoản
              </button>
            ) : (
              <button type="button" className="btn xs ghost" onClick={() => { navigate('/login'); setMobileNavOpen(false) }}>
                {currentUser ? `@${currentUser.code}` : 'Đăng nhập'}
              </button>
            )}
          </div>
        </aside>

        <div className="mt-main">
          <div className="mt-subbar">
            <div className="breadcrumb">
              <span>MiniTrace</span>
              <span>›</span>
              <span>{matched.mod.label}</span>
              <span>›</span>
              <strong>{matched.item.label}</strong>
            </div>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              <Link to="/trace" className="pill">Cổng Tra cứu NTD ↗</Link>
            </div>
          </div>

          <main className="content-body">
            {(excelFn || pdfFn) && (
              <div className="mt-page-export-bar" style={{ display: 'flex', justifyContent: 'flex-end', gap: 8, flexWrap: 'wrap', marginBottom: 12 }}>
                {excelFn && (
                  <button type="button" className="btn ghost sm" disabled={exportBusy} onClick={() => runPageExport('excel')} title="Xuất Excel theo dữ liệu màn hình hiện tại">
                    <Icon name="order" size={14} /> Xuất Excel (.xlsx)
                  </button>
                )}
                {pdfFn && (
                  <button type="button" className="btn ghost sm" disabled={exportBusy} onClick={() => runPageExport('pdf')} title="In / Tải PDF theo dữ liệu màn hình hiện tại">
                    <Icon name="printer" size={14} /> In / Tải PDF
                  </button>
                )}
              </div>
            )}
            {ssoError && (
              <div className="flash err" style={{ marginBottom: 14 }}>
                <span><b>Lỗi đăng nhập MiniSSO:</b> {SSO_ERROR_MESSAGES[ssoError] || ssoError}</span>
                <button type="button" className="btn xs gray" onClick={onDismissSsoError}>×</button>
              </div>
            )}
            {exportErr && (
              <div className="flash err" style={{ marginBottom: 14 }}>
                <span>{exportErr}</span>
                <button type="button" className="btn xs gray" onClick={() => setExportErr('')}>×</button>
              </div>
            )}
            <Outlet />
          </main>
        </div>
      </div>

      <CommandPalette
        open={cmdOpen}
        onClose={() => setCmdOpen(false)}
        items={flatItems}
        onNavigate={(path) => navigate(path)}
      />
      {showSessionModal && (
        <SessionModal
          ssoSession={ssoSession}
          currentUser={currentUser}
          onLogout={async () => {
            setShowSessionModal(false)
            await onLogout()
          }}
          onClose={() => setShowSessionModal(false)}
        />
      )}
      <VinaCopilotDrawer
        key={ssoSession?.email || currentUser?.code || 'guest'}
        botName="TraceCopilot"
        providerLabel="Gemini 3.5 Flash"
        roleLabel={copilotRoles}
        welcomeMessage="Xin chào! Tôi là TraceCopilot (Gemini 3.5 Flash AI v1.3.0) — trợ lý truy xuất GS1, kiểm soát chất lượng QA/QC & đối soát tồn kho ApprInvBal."
        suggestedPrompts={[
          'Truy xuất nguồn gốc mã tem hoặc lô hàng',
          'Xem danh sách lô nhà cung cấp chờ duyệt bizSupplier',
          'Mô phỏng thu hồi lô hàng lỗi',
          'Chạy đối soát cân đối tồn kho kỳ hiện tại'
        ]}
      />
    </div>
  )
}

function EnterpriseOpsRouter() {
  const [sp] = useSearchParams()
  return <EnterpriseOpsPage initialTab={sp.get('tab') || 'verified'} />
}

/**
 * Thành phần gốc điều phối router và MiniSSO OIDC cho ứng dụng MiniTrace.
 * @returns {JSX.Element}
 */
export default function App() {
  const [currentUser, setCurrentUser] = useState(null)
  const [ssoSession, setSsoSession] = useState(null)
  const [ssoError, setSsoError] = useState('')
  const [checked, setChecked] = useState(false)
  const location = useLocation()
  const pathname = location.pathname || '/'
  const isPublicRoute = pathname.startsWith('/public') || pathname.startsWith('/trace-public') || pathname === '/trace' || pathname.startsWith('/trace/')
  const authenticated = Boolean(ssoSession?.authenticated || currentUser)

  const startSsoLogin = useCallback(() => {
    window.location.assign(
      `${ssoSession?.ssoLoginUrl || '/api/auth/sso/login'}?returnTo=${encodeURIComponent(window.location.pathname + window.location.search + window.location.hash)}`
    )
  }, [ssoSession])

  const refreshAuth = useCallback(async () => {
    const [ssoRes, localRes] = await Promise.allSettled([api.ssoSession(), api.authMe()])
    if (ssoRes.status === 'fulfilled') setSsoSession(ssoRes.value.data)
    if (localRes.status === 'fulfilled') {
      setCurrentUser(localRes.value.data?.authenticated ? localRes.value.data.user : null)
    }
    setChecked(true)
  }, [])

  const ssoRetrying = Boolean(
    ssoError &&
      (() => {
        try {
          return sessionStorage.getItem('vc_sso_retried') !== '1'
        } catch {
          return false
        }
      })()
  )

  useEffect(() => {
    if (authenticated) {
      try { sessionStorage.removeItem('vc_sso_retried') } catch {}
      return
    }
    if (isPublicRoute || !checked) return
    if (!ssoError) {
      startSsoLogin()
      return
    }
    try {
      if (sessionStorage.getItem('vc_sso_retried') !== '1') {
        const t = setTimeout(() => {
          try { sessionStorage.setItem('vc_sso_retried', '1') } catch {}
          startSsoLogin()
        }, 1200)
        return () => clearTimeout(t)
      }
    } catch {}
  }, [isPublicRoute, checked, authenticated, ssoError, startSsoLogin])

  useEffect(() => {
    const sp = new URLSearchParams(window.location.search)
    const errCode = sp.get('sso_error')
    if (errCode) {
      setSsoError(errCode)
      sp.delete('sso_error')
      const qs = sp.toString()
      window.history.replaceState(null, '', `${window.location.pathname}${qs ? `?${qs}` : ''}${window.location.hash}`)
    }
    refreshAuth()
  }, [refreshAuth])

  const handleLogout = useCallback(async () => {
    const wasSso = Boolean(ssoSession?.authenticated)
    await api.authLogout().catch(() => {})
    const res = await api.ssoLogout().catch(() => null)
    setCurrentUser(null)
    setSsoSession((prev) => (prev ? { ...prev, authenticated: false, name: null, email: null, roles: [] } : null))
    if (wasSso && res?.data?.ssoLogoutUrl) {
      window.location.assign(res.data.ssoLogoutUrl)
    }
  }, [ssoSession])

  if (!isPublicRoute && (!checked || (!authenticated && (!ssoError || ssoRetrying)))) {
    return (
      <div style={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', color: '#e2e8f0', fontSize: 15, padding: 24, textAlign: 'center' }}>
        Đang đồng bộ phiên đăng nhập tập trung MiniSSO...
      </div>
    )
  }

  if (!isPublicRoute && !authenticated) {
    return (
      <div style={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', padding: 24 }}>
        <div className="card" style={{ maxWidth: 420, width: '100%', textAlign: 'center' }}>
          <h2>MiniTrace</h2>
          <div className="flash err" style={{ justifyContent: 'center' }}>
            {SSO_ERROR_MESSAGES[ssoError] || ssoError}
          </div>
          <button type="button" className="btn" style={{ width: '100%' }} onClick={startSsoLogin}>
            Đăng nhập qua MiniSSO
          </button>
        </div>
      </div>
    )
  }

  return (
    <VinaPageExportProvider>
      <VinaRowDetailHost />
      <RowDetailHost />
      <Routes>
        <Route
          path="/"
          element={
            <Layout
              currentUser={currentUser}
              ssoSession={ssoSession}
              ssoError={ssoError}
              onDismissSsoError={() => setSsoError('')}
              onLogout={handleLogout}
            />
          }
        >
          <Route index element={<DashboardPage />} />
          <Route path="units" element={<TraceUnitsPage />} />
          <Route path="products" element={<TraceProductsPage />} />
          <Route path="trace" element={<PublicTracePage />} />
          <Route path="recalls" element={<RecallImpactPage />} />
          <Route path="pallets" element={<PalletHierarchyPage />} />
          <Route path="pallets/:sscc" element={<PalletDetailPage />} />
          <Route path="pin-verify" element={<BrandPinPage />} />
          <Route path="serial-balance" element={<SerialBalancePage />} />
          <Route path="serial-scan" element={<SerialScanWorkspacePage />} />
          <Route path="can-box-replace" element={<CanBoxReplacePage />} />
          <Route path="secrets-boxes" element={<SecretsAndBoxesPage />} />
          <Route path="inv-in" element={<InvInFGPage />} />
          <Route path="inv-in-fg/new" element={<InventoryFgDetailPage mode="in" />} />
          <Route path="inv-in-fg/:docNo" element={<InventoryFgDetailPage mode="in" />} />
          <Route path="inv-out" element={<InvOutFGPage />} />
          <Route path="inv-out-fg/new" element={<InventoryFgDetailPage mode="out" />} />
          <Route path="inv-out-fg/:docNo" element={<InventoryFgDetailPage mode="out" />} />
          <Route path="reports" element={<ReportsPage />} />
          <Route path="mst-part" element={<MstPartPage />} />
          <Route path="mst-org" element={<MstOrgMasterPage />} />
          <Route path="mst-district" element={<MstOrgMasterPage initialTab="geo" />} />
          <Route path="media-library" element={<MediaLibraryPage />} />
          <Route path="sys-admin" element={<SystemAdminPage />} />
          <Route path="sys-group" element={<SystemAdminPage initialTab="groups" />} />
          <Route path="khuyen-mai" element={<SystemAdminPage initialTab="notify" />} />
          <Route path="supplier-portal" element={<SupplierPortalPage />} />
          <Route path="supplier-portal/lots/:id" element={<SupplierPortalDetailPage kind="lot" />} />
          <Route path="supplier-portal/asn/:id" element={<SupplierPortalDetailPage kind="asn" />} />
          <Route path="supplier-portal/recalls/:id" element={<SupplierPortalDetailPage kind="recall" />} />
          <Route path="inv-bal-approval" element={<InvBalApprovalPage />} />
          <Route path="enterprise-ops" element={<EnterpriseOpsRouter />} />
          <Route path="contact" element={<ContactSupportPage />} />
          <Route
            path="login"
            element={
              <AccountLoginPage
                ssoSession={ssoSession}
                onLogout={handleLogout}
                onAuthChanged={async (u) => {
                  setCurrentUser(u)
                  await refreshAuth()
                }}
              />
            }
          />
        </Route>
      </Routes>
    </VinaPageExportProvider>
  )
}

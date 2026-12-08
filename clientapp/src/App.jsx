/**
 * App.jsx — Khung ứng dụng SPA 2-level Enterprise cho MiniTrace (InBrand GS1 Trace Pro).
 * - Top Navbar 56px (#065f46) với 5 phân hệ cấp 1 + Ctrl+K + Portal.
 * - Sub-Sidebar trắng sáng thu gọn được, chỉ hiển thị các màn hình thuộc phân hệ đang chọn.
 * - Định tuyến đầy đủ toàn bộ 18 màn hình nghiệp vụ 1:1.
 */
import React, { useEffect, useMemo, useState } from 'react'
import { Routes, Route, NavLink, Link, Outlet, useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import DashboardPage from './pages/DashboardPage'
import { TraceUnitsPage, TraceProductsPage, PublicTracePage } from './pages/TracePages'
import { SerialBalancePage, SerialScanWorkspacePage, CanBoxReplacePage, SecretsAndBoxesPage } from './pages/SerialPages'
import PalletHierarchyPage from './pages/PalletHierarchyPage'
import RecallImpactPage from './pages/RecallImpactPage'
import { InvInFGPage, InvOutFGPage } from './pages/InventoryDocsPages'
import ReportsPage from './pages/ReportsPage'
import { MstPartPage, MstOrgMasterPage, SystemAdminPage } from './pages/MasterAndAdminPages'
import { MediaLibraryPage, BrandPinPage, ContactSupportPage, AccountLoginPage } from './pages/BrandPortalPages'
import SupplierPortalPage from './pages/SupplierPortalPage'
import InvBalApprovalPage from './pages/InvBalApprovalPage'
import EnterpriseOpsPage from './pages/EnterpriseOpsPage'
import { CommandPalette, Icon } from './components/EnterprisePrimitives'
import { Modal } from './components/Ui'
import { VinaConsentCheckbox, VinaCopilotDrawer, submitVinaConsent } from './vinacore-ui/index.js'
import { api } from './api'

const PORTAL_URL = 'https://minisso.onrender.com/portal'

const NAV_MODULES = [
  {
    id: 'overview',
    label: 'Chuỗi GS1 (4 Tầng)',
    icon: 'dashboard',
    items: [
      { to: '/', label: 'Tổng quan Điều hành', icon: 'dashboard', end: true, section: 'Tầng 1 · NCC, Vùng NL & Tạo Lô/Serial (B1–B2)' },
      { to: '/supplier-portal', label: 'B1. Cổng NCC & Vùng NL', icon: 'building', section: 'Tầng 1 · NCC, Vùng NL & Tạo Lô/Serial (B1–B2)' },
      { to: '/units', label: 'B2. Tạo Lô & Đơn vị GS1', icon: 'layers', section: 'Tầng 1 · NCC, Vùng NL & Tạo Lô/Serial (B1–B2)' },
      { to: '/products', label: 'Sản phẩm GS1 & PIM', icon: 'package', section: 'Tầng 1 · NCC, Vùng NL & Tạo Lô/Serial (B1–B2)' },
      { to: '/secrets-boxes', label: 'Kho Sinh số & Mã hộp', icon: 'lock', section: 'Tầng 1 · NCC, Vùng NL & Tạo Lô/Serial (B1–B2)' },

      { to: '/inv-bal-approval', label: 'B3. QA/QC & Chốt Tồn (ApprInvBal)', icon: 'shield', section: 'Tầng 2 · QA/QC, Đóng gói & Lưu ký (B3–B4)' },
      { to: '/pallets', label: 'B4. Đóng gói Pallet SSCC-18', icon: 'package', section: 'Tầng 2 · QA/QC, Đóng gói & Lưu ký (B3–B4)' },
      { to: '/serial-scan?mode=part-box-can', label: 'B4. Quét ghép Serial · Hộp · Thùng', icon: 'search', section: 'Tầng 2 · QA/QC, Đóng gói & Lưu ký (B3–B4)' },
      { to: '/inv-in', label: 'Nhập kho Thành phẩm FG', icon: 'inbox', section: 'Tầng 2 · QA/QC, Đóng gói & Lưu ký (B3–B4)' },

      { to: '/inv-out', label: 'B5. Xuất hàng đến Đại lý', icon: 'car', section: 'Tầng 3 · Xuất Đại lý, Recall & CSKH (B5–B6)' },
      { to: '/recalls', label: 'B5. Chặn Lô NG & Thu hồi', icon: 'shield', section: 'Tầng 3 · Xuất Đại lý, Recall & CSKH (B5–B6)' },
      { to: '/pin-verify', label: 'B6. Xác thực PIN & Bảo hành', icon: 'shield', section: 'Tầng 3 · Xuất Đại lý, Recall & CSKH (B5–B6)' },
      { to: '/enterprise-ops?tab=verified', label: 'Tem VerifiedID & Scan', icon: 'qr', section: 'Tầng 3 · Xuất Đại lý, Recall & CSKH (B5–B6)' },

      { to: '/trace', label: 'B7. Truy xuất 8 chặng Công khai', icon: 'qr', section: 'Tầng 4 · Truy xuất 8 chặng, BI & Master (B7)' },
      { to: '/reports?tab=bi', label: 'B7. BI Chuỗi cung ứng & 5 Báo cáo', icon: 'chart', section: 'Tầng 4 · Truy xuất 8 chặng, BI & Master (B7)' },
      { to: '/mst-part', label: 'Danh mục Master Hàng hóa', icon: 'warehouse', section: 'Tầng 4 · Truy xuất 8 chặng, BI & Master (B7)' },
      { to: '/sys-group', label: 'Quản trị & Hệ thống', icon: 'settings', section: 'Tầng 4 · Truy xuất 8 chặng, BI & Master (B7)' }
    ]
  },
  {
    id: 'master',
    label: 'Danh mục Master',
    icon: 'layers',
    items: [
      { to: '/mst-part', label: 'Hàng hóa (Mst_Part)', icon: 'warehouse' },
      { to: '/mst-org', label: 'Đơn vị · Đại lý · Kho', icon: 'building' },
      { to: '/supplier-portal', label: 'Cổng Nhà Cung Cấp (bizSupplier)', icon: 'building' },
      { to: '/enterprise-ops?tab=nnt', label: 'Người nộp thuế (Mst_NNT)', icon: 'building' },
      { to: '/mst-district', label: 'Địa giới Quận/Huyện', icon: 'building' },
      { to: '/sys-group', label: 'Nhóm quyền SysGroup', icon: 'settings' },
      { to: '/khuyen-mai', label: 'Khuyến mãi (Popup KM)', icon: 'shield' },
      { to: '/units', label: 'Đơn vị & Lô truy xuất', icon: 'layers' },
      { to: '/products', label: 'Sản phẩm GS1 & PIM', icon: 'package' }
    ]
  },
  {
    id: 'supply',
    label: 'Ghép Tem & Kho FG',
    icon: 'warehouse',
    items: [
      { to: '/serial-balance', label: 'Tồn kho Serial (45 cột)', icon: 'order' },
      { to: '/pallets', label: 'Đóng gói Pallet SSCC-18', icon: 'package' },
      { to: '/enterprise-ops?tab=mapbox', label: 'Đóng hộp MapIDInBox', icon: 'package' },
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
      { to: '/inv-in?tab=import', label: 'Import Excel Nhập FG', icon: 'inbox' },
      { to: '/inv-out', label: 'Xuất kho Thành phẩm FG', icon: 'car' }
    ]
  },
  {
    id: 'qr',
    label: 'QR & Kiểm định',
    icon: 'qr',
    items: [
      { to: '/trace', label: 'Tra cứu QR công khai', icon: 'qr' },
      { to: '/enterprise-ops?tab=verified', label: 'Tem VerifiedID & Scan', icon: 'qr' },
      { to: '/recalls', label: 'Mô phỏng Thu hồi & Phạm vi', icon: 'shield' },
      { to: '/pin-verify', label: 'Xác thực PIN & Bảo hành', icon: 'shield' },
      { to: '/secrets-boxes', label: 'Kho sinh số & Mã hộp', icon: 'lock' },
      { to: '/media-library', label: 'Thư viện Ảnh & Tài liệu', icon: 'image' }
    ]
  },
  {
    id: 'admin',
    label: 'Quản trị & Hệ thống',
    icon: 'settings',
    items: [
      { to: '/sys-group', label: 'Nhóm quyền SysGroup', icon: 'settings' },
      { to: '/enterprise-ops?tab=sync', label: 'ELTS & Hàng đợi QueSync', icon: 'layers' },
      { to: '/enterprise-ops?tab=osinos', label: 'Gói & Bản quyền OSInos', icon: 'key' },
      { to: '/khuyen-mai', label: 'Khuyến mãi quét tem', icon: 'shield' },
      { to: '/sys-admin?tab=orgs', label: 'Tổ chức / Tenant', icon: 'building' },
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
function ConsentModal({ currentUser, onClose }) {
  const [tier1, setTier1] = useState(true)
  const [tier2, setTier2] = useState(true)
  const [email, setEmail] = useState(currentUser?.email || (currentUser?.code ? `${currentUser.code}@minitrace.vn` : 'qa@minitrace.vn'))
  const [fullName, setFullName] = useState(currentUser?.fullName || 'Chuyên viên QA/QC MiniTrace')
  const [flash, setFlash] = useState(null)
  const [busy, setBusy] = useState(false)

  const save = async (e) => {
    e.preventDefault(); setFlash(null); setBusy(true)
    try {
      const saved = await submitVinaConsent('', {
        userId: currentUser?.code || email.trim(),
        email: email.trim(),
        fullName: fullName.trim(),
        role: (currentUser?.roles || [])[0] || 'QA/QC',
        systemCode: 'MiniTrace',
        consentProfileAndLogin: tier1,
        consentPreferencesAndAiHistory: tier2
      })
      setFlash({ ok: true, text: `Đã lưu đồng thuận NĐ 13/2023 (v${saved.policyVersion || '2026.1'}).` })
    } catch (ex) {
      setFlash({ ok: false, text: ex.message })
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title="Quyền riêng tư & Đồng thuận Dữ liệu (NĐ 13/2023)" onClose={onClose}>
      <form onSubmit={save}>
        {flash && (
          <div className={`flash ${flash.ok ? 'ok' : 'err'}`} style={{ marginBottom: 10 }}>
            <span>{flash.text}</span>
          </div>
        )}
        <div className="grid-2" style={{ marginBottom: 10 }}>
          <div><label>Họ và tên *</label><input value={fullName} onChange={(e) => setFullName(e.target.value)} required /></div>
          <div><label>Email *</label><input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required /></div>
        </div>
        <VinaConsentCheckbox
          consentProfileAndLogin={tier1}
          consentPreferencesAndAiHistory={tier2}
          onChangeTier1={setTier1}
          onChangeTier2={setTier2}
          showError={!tier1}
        />
        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 14 }}>
          <button type="button" className="btn gray" onClick={onClose}>Đóng</button>
          <button type="submit" className="btn" disabled={busy || !tier1}>{busy ? 'Đang lưu...' : 'Lưu đồng thuận'}</button>
        </div>
      </form>
    </Modal>
  )
}

function Layout({ currentUser }) {
  const [collapsed, setCollapsed] = useState(false)
  const [mobileNavOpen, setMobileNavOpen] = useState(false)
  const [showConsent, setShowConsent] = useState(false)
  const [navFilter, setNavFilter] = useState('')
  const [cmdOpen, setCmdOpen] = useState(false)
  const location = useLocation()
  const navigate = useNavigate()

  const matched = useMemo(() => {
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

  const [activeModId, setActiveModId] = useState(matched.mod.id)

  useEffect(() => {
    setActiveModId((prev) => {
      const current = NAV_MODULES.find((m) => m.id === prev)
      if (current && current.items.some((it) => matchItem(location, it) || it.to.split('?')[0] === location.pathname)) {
        return prev
      }
      return matched.mod.id
    })
    setNavFilter('')
    setMobileNavOpen(false)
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

  const activeModule = useMemo(
    () => NAV_MODULES.find((m) => m.id === activeModId) || NAV_MODULES[0],
    [activeModId]
  )

  const filteredSubItems = useMemo(() => {
    const q = navFilter.trim().toLowerCase()
    if (!q) return activeModule.items
    return activeModule.items.filter((it) => it.label.toLowerCase().includes(q) || it.to.toLowerCase().includes(q))
  }, [activeModule, navFilter])

  const flatItems = useMemo(
    () => NAV_MODULES.flatMap((m) => m.items.map((it) => ({ ...it, path: it.to, group: m.label }))),
    []
  )

  const handleSelectModule = (mod) => {
    setActiveModId(mod.id)
    setNavFilter('')
    setMobileNavOpen(false)
    const staysInModule = mod.items.some((it) => matchItem(location, it))
    if (!staysInModule && mod.items.length > 0) {
      navigate(mod.items[0].to)
    }
  }

  return (
    <div className="mt-shell">
      <header className="mt-topbar">
        <button
          type="button"
          className="vc-hamburger-btn"
          onClick={() => setMobileNavOpen((v) => !v)}
          aria-label="Mở menu điều hướng"
          aria-expanded={mobileNavOpen}
        >
          ☰
        </button>
        <Link to="/" className="mt-brand" aria-label="Trang chủ MiniTrace" onClick={() => setMobileNavOpen(false)}>
          <div className="mt-brand-mark">MT</div>
          <div>
            <div className="mt-brand-name">MiniTrace</div>
            <div className="mt-brand-sub">InBrand GS1 Trace</div>
          </div>
        </Link>

        <nav className="mt-top-tabs" aria-label="Phân hệ chính">
          {NAV_MODULES.map((mod) => (
            <button
              key={mod.id}
              type="button"
              className={`mt-top-tab ${activeModule.id === mod.id ? 'active' : ''}`}
              onClick={() => handleSelectModule(mod)}
              data-module={mod.id}
            >
              <Icon name={mod.icon} size={15} />
              <span>{mod.label}</span>
            </button>
          ))}
        </nav>

        <div className="mt-top-right">
          <button type="button" className="mt-top-btn" onClick={() => setCmdOpen(true)} title="Tìm nhanh chức năng (Ctrl+K)">
            <Icon name="search" size={14} />
            <span>Tìm nhanh</span>
            <span className="mt-kbd">Ctrl+K</span>
          </button>
          <a href={PORTAL_URL} target="_blank" rel="noreferrer" className="mt-top-btn">
            <span>Portal</span>
            <Icon name="external" size={13} />
          </a>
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
        <aside className={`mt-sidebar ${collapsed ? 'collapsed' : ''} ${mobileNavOpen ? 'mobile-open' : ''}`} aria-label="Menu phân hệ đang chọn">
          <div className="mt-sidebar-head">
            <span className="mt-sidebar-title" title={activeModule.label}>{activeModule.label}</span>
            <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
              <button
                type="button"
                className="mt-collapse-btn"
                onClick={() => setCollapsed((v) => !v)}
                aria-label={collapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
                title={collapsed ? 'Mở rộng' : 'Thu gọn'}
              >
                <Icon name={collapsed ? 'chevron-right' : 'chevron-left'} size={15} />
              </button>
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
              placeholder="Lọc màn hình…"
              aria-label="Lọc màn hình trong phân hệ"
            />
          </div>

          <nav className="mt-subnav">
            {filteredSubItems.map((it, idx) => {
              const prevSec = idx > 0 ? filteredSubItems[idx - 1].section : null
              const showSection = Boolean(it.section && it.section !== prevSec)
              return (
                <React.Fragment key={it.to}>
                  {showSection && <div className="mt-subnav-group">{it.section}</div>}
                  <NavLink
                    to={it.to}
                    end={it.end}
                    title={it.label}
                    onClick={() => setMobileNavOpen(false)}
                    className={() => `mt-sublink ${matchItem(location, it) ? 'active' : ''}`}
                  >
                    <Icon name={it.icon} size={15} />
                    <span>{it.label}</span>
                  </NavLink>
                </React.Fragment>
              )
            })}
            {filteredSubItems.length === 0 && (
              <div className="muted center" style={{ padding: '14px 8px', fontSize: 12 }}>
                Không tìm thấy mục phù hợp.
              </div>
            )}
          </nav>

          <div className="mt-sidebar-foot">
            <button
              type="button"
              onClick={() => { setShowConsent(true); setMobileNavOpen(false) }}
              style={{ background: 'none', border: 'none', padding: 0, color: 'var(--brand)', fontWeight: 600, fontSize: 11.5, cursor: 'pointer' }}
            >
              NĐ 13/2023
            </button>
            <button type="button" className="btn xs ghost" onClick={() => { navigate('/login'); setMobileNavOpen(false) }}>
              {currentUser ? `@${currentUser.code}` : 'Đăng nhập'}
            </button>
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
              <button
                type="button"
                className="btn ghost sm"
                onClick={() => api.exportTraceExcel().catch(e => alert(e.message))}
              >
                <Icon name="order" size={14} /> Xuất Excel (.xlsx)
              </button>
              <button
                type="button"
                className="btn ghost sm"
                onClick={() => api.exportTracePdf().catch(e => alert(e.message))}
              >
                <Icon name="printer" size={14} /> In / Tải PDF
              </button>
              <Link to="/trace" className="pill">Cổng Tra cứu NTD ↗</Link>
            </div>
          </div>

          <main className="content-body">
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
      {showConsent && <ConsentModal currentUser={currentUser} onClose={() => setShowConsent(false)} />}
      <VinaCopilotDrawer
        key={currentUser?.code || 'guest'}
        botName="TraceCopilot"
        providerLabel="Gemini 3.5 Flash"
        roleLabel={currentUser ? (currentUser.sysAdmin ? 'Admin, QA/QC' : currentUser.code?.startsWith('kcs') ? 'QA/QC' : 'QL NCC') : 'Guest (Truy xuất công khai)'}
        welcomeMessage="Xin chào! Tôi là TraceCopilot (Gemini 3.5 Flash AI v1.2.0) — trợ lý truy xuất GS1, kiểm soát chất lượng QA/QC & đối soát tồn kho ApprInvBal."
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
 * Thành phần gốc điều phối router của ứng dụng MiniTrace.
 * @returns {JSX.Element}
 */
export default function App() {
  const [currentUser, setCurrentUser] = useState(null)

  useEffect(() => {
    api.authMe().then((r) => {
      if (r.data?.authenticated) setCurrentUser(r.data.user)
    }).catch((err) => { console.warn('authMe skipped:', err?.message || err) })
  }, [])

  return (
    <Routes>
      <Route path="/" element={<Layout currentUser={currentUser} />}>
        <Route index element={<DashboardPage />} />
        <Route path="units" element={<TraceUnitsPage />} />
        <Route path="products" element={<TraceProductsPage />} />
        <Route path="trace" element={<PublicTracePage />} />
        <Route path="recalls" element={<RecallImpactPage />} />
        <Route path="pallets" element={<PalletHierarchyPage />} />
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
        <Route path="mst-district" element={<MstOrgMasterPage initialTab="geo" />} />
        <Route path="media-library" element={<MediaLibraryPage />} />
        <Route path="sys-admin" element={<SystemAdminPage />} />
        <Route path="sys-group" element={<SystemAdminPage initialTab="groups" />} />
        <Route path="khuyen-mai" element={<SystemAdminPage initialTab="notify" />} />
        <Route path="supplier-portal" element={<SupplierPortalPage />} />
        <Route path="inv-bal-approval" element={<InvBalApprovalPage />} />
        <Route path="enterprise-ops" element={<EnterpriseOpsRouter />} />
        <Route path="contact" element={<ContactSupportPage />} />
        <Route path="login" element={<AccountLoginPage onAuthChanged={setCurrentUser} />} />
      </Route>
    </Routes>
  )
}

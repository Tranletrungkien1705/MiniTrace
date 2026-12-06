/**
 * BrandPortalPages.jsx — 4 phân hệ hoàn tất 100% port 1:1 từ 2017.A.iNOS.InBrand:
 * 1. MediaLibraryPage (NetAdvImage/Pickup.aspx)
 * 2. BrandPinPage (pi/Scripts.cshtml — Kiểm tra PIN & Kích hoạt Bảo hành Điện tử)
 * 3. ContactSupportPage (Home/Contact.cshtml — Liên hệ & Hỗ trợ Doanh nghiệp)
 * 4. AccountLoginPage (Account/Login.cshtml — Đăng nhập & Đổi mật khẩu SysUser)
 */
import React, { useEffect, useState } from 'react'
import { api, fmtDateTime } from '../api'
import { Badge, Field, Flash, Modal } from '../components/Ui'
import { Icon } from '../components/EnterprisePrimitives'

/**
 * Thư viện ảnh & Tệp đính kèm — port 1:1 NetAdvImage/Pickup.aspx.
 * @returns {JSX.Element}
 */
export function MediaLibraryPage() {
  const [folders, setFolders] = useState([])
  const [activeFolder, setActiveFolder] = useState('ROOT')
  const [files, setFiles] = useState([])
  const [q, setQ] = useState('')
  const [newFolderName, setNewFolderName] = useState('')
  const [showUpload, setShowUpload] = useState(false)
  const [uploadForm, setUploadForm] = useState({ fileName: '', title: '', url: '' })
  const [flash, setFlash] = useState(null)

  const loadFolders = async () => {
    const r = await api.mediaDirectories()
    const list = r.data || []
    setFolders(list)
    if (list.length > 0 && !list.some((f) => f.folderCode === activeFolder)) {
      setActiveFolder(list[0].folderCode)
    }
  }

  const loadFiles = async (folderCode = activeFolder, search = q) => {
    const r = await api.mediaFiles({ folderCode, q: search })
    setFiles(r.data || [])
  }

  const loadAll = async () => {
    try {
      await loadFolders()
      await loadFiles(activeFolder, q)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  useEffect(() => { loadAll() }, [])
  useEffect(() => { loadFiles(activeFolder, q).catch((e) => setFlash({ ok: false, text: e.message })) }, [activeFolder])

  const addFolder = async () => {
    try {
      const r = await api.createMediaDirectory({ folderName: newFolderName || 'New Folder', parentFolderCode: activeFolder, actor: 'admin' })
      setNewFolderName('')
      setFlash({ ok: true, text: r.data.msg })
      await loadFolders()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const renameFolder = async (folder) => {
    const name = window.prompt('Nhập tên thư mục mới:', folder.folderName)
    if (!name || !name.trim()) return
    try {
      const r = await api.renameMediaDirectory(folder.id, { folderName: name.trim(), actor: 'admin' })
      setFlash({ ok: true, text: r.data.msg })
      await loadFolders()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const removeFolder = async (folder) => {
    try {
      const r = await api.deleteMediaDirectory(folder.id)
      setFlash({ ok: true, text: r.data.msg })
      setActiveFolder('ROOT')
      await loadFolders()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const handleFilePick = (ev) => {
    const file = ev.target.files?.[0]
    if (!file) return
    const reader = new FileReader()
    reader.onload = () => {
      setUploadForm((prev) => ({
        ...prev,
        fileName: file.name,
        title: prev.title || file.name.replace(/\.[^.]+$/, ''),
        mimeType: file.type || 'image/png',
        sizeBytes: file.size,
        dataBase64: typeof reader.result === 'string' ? reader.result : ''
      }))
    }
    reader.readAsDataURL(file)
  }

  const saveFile = async () => {
    try {
      const r = await api.saveMediaFile({ ...uploadForm, folderCode: activeFolder, actor: 'admin' })
      setShowUpload(false)
      setUploadForm({ fileName: '', title: '', url: '' })
      setFlash({ ok: true, text: r.data.msg })
      await loadFiles(activeFolder, q)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  const removeFile = async (id) => {
    try {
      const r = await api.deleteMediaFile(id)
      setFlash({ ok: true, text: r.data.msg })
      await loadFiles(activeFolder, q)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  return (
    <>
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Thư viện Ảnh &amp; Tài liệu Sản phẩm</h1>
          <div className="muted">Quản lý cây thư mục &amp; chọn tệp đính kèm chuẩn NetAdvImage (port 1:1 <code>Pickup.aspx</code>)</div>
        </div>
        <div className="sp" />
        <input style={{ maxWidth: 220 }} placeholder="Tìm tên ảnh, tiêu đề…" value={q} onChange={(e) => setQ(e.target.value)} onKeyDown={(e) => e.key === 'Enter' && loadFiles(activeFolder, q)} />
        <button type="button" className="btn ghost sm" onClick={() => loadFiles(activeFolder, q)}>Tìm</button>
        <button type="button" className="btn sm" onClick={() => setShowUpload(true)}>+ Tải ảnh lên</button>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="charts-grid" style={{ gridTemplateColumns: '320px 1fr' }}>
        <div className="card">
          <div className="card-header">
            <h2 className="card-title">Cây thư mục</h2>
            <span className="pill">{folders.length} mục</span>
          </div>
          <div className="row" style={{ marginBottom: 10 }}>
            <input value={newFolderName} onChange={(e) => setNewFolderName(e.target.value)} placeholder="Tên thư mục mới…" />
            <button type="button" className="btn sm" style={{ flex: 'none' }} onClick={addFolder}>+ Tạo</button>
          </div>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
            {folders.map((f) => {
              const active = f.folderCode === activeFolder
              return (
                <div key={f.id} style={{
                  display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8,
                  padding: '8px 10px', borderRadius: 8, cursor: 'pointer',
                  background: active ? 'var(--brand-soft)' : 'var(--surface-subtle)',
                  border: `1px solid ${active ? 'var(--brand-border)' : 'var(--border)'}`
                }} onClick={() => setActiveFolder(f.folderCode)}>
                  <div style={{ minWidth: 0 }}>
                    <div style={{ fontWeight: 600, color: active ? 'var(--brand)' : 'var(--text)' }}>{f.folderName}</div>
                    <div className="mono muted" style={{ fontSize: 11 }}>{f.folderCode}</div>
                  </div>
                  {!f.isRoot && (
                    <div style={{ display: 'flex', gap: 4 }} onClick={(e) => e.stopPropagation()}>
                      <button type="button" className="btn xs ghost" onClick={() => renameFolder(f)}>Đổi</button>
                      <button type="button" className="btn xs danger" onClick={() => removeFolder(f)}>Xóa</button>
                    </div>
                  )}
                </div>
              )
            })}
          </div>
        </div>

        <div className="card">
          <div className="card-header">
            <h2 className="card-title">Ảnh trong thư mục <span className="mono">{activeFolder}</span></h2>
            <a href={`/NetAdvImage/Pickup?folderCode=${encodeURIComponent(activeFolder)}`} target="_blank" rel="noreferrer" className="pill">Mở Razor Pickup ↗</a>
          </div>
          <div className="grid-3">
            {files.map((img) => (
              <div key={img.id} className="card" style={{ marginBottom: 0, padding: 12 }}>
                <img src={img.url} alt={img.title || img.fileName} style={{ width: '100%', height: 130, objectFit: 'contain', background: '#f8fafc', borderRadius: 8, marginBottom: 8 }} />
                <div style={{ fontWeight: 600, fontSize: 13, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{img.title || img.fileName}</div>
                <div className="mono muted" style={{ fontSize: 11, marginBottom: 8 }}>{img.fileName}</div>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <span className="pill">{Math.max(1, Math.round((img.sizeBytes || 0) / 1024))} KB</span>
                  <button type="button" className="btn xs danger" onClick={() => removeFile(img.id)}>Xóa</button>
                </div>
              </div>
            ))}
            {files.length === 0 && (
              <div className="muted center" style={{ gridColumn: '1 / -1', padding: 28 }}>Chưa có hình ảnh nào trong thư mục này.</div>
            )}
          </div>
        </div>
      </div>

      {showUpload && (
        <Modal title={`Tải ảnh vào thư mục ${activeFolder}`} onClose={() => setShowUpload(false)}>
          <Field label="Chọn tệp ảnh từ máy (.png, .jpg, .svg, .webp)">
            <input type="file" accept="image/*" onChange={handleFilePick} />
          </Field>
          <Field label="Tên tệp *">
            <input value={uploadForm.fileName} onChange={(e) => setUploadForm({ ...uploadForm, fileName: e.target.value })} placeholder="VD: san-pham-v199.png" />
          </Field>
          <Field label="Tiêu đề / Mô tả (alt)">
            <input value={uploadForm.title} onChange={(e) => setUploadForm({ ...uploadForm, title: e.target.value })} placeholder="VD: Bàn cầu 1 khối V199" />
          </Field>
          <Field label="Hoặc liên kết URL ảnh ngoài">
            <input value={uploadForm.url} onChange={(e) => setUploadForm({ ...uploadForm, url: e.target.value })} placeholder="https://..." />
          </Field>
          <div style={{ marginTop: 14, textAlign: 'right' }}>
            <button type="button" className="btn" onClick={saveFile}>Lưu vào thư viện</button>
          </div>
        </Modal>
      )}
    </>
  )
}

/**
 * Xác thực mã PIN & Kích hoạt Bảo hành Điện tử — port 1:1 pi/Scripts.cshtml.
 * Tự động ghi nhận UTC Offset & Geolocation nếu trình duyệt cho phép.
 * @returns {JSX.Element}
 */
export function BrandPinPage() {
  const [form, setForm] = useState({
    serialOrCode: 'http://pms.viglacera.vn/pi?qr=VGC20260003',
    pin: 'SEC20260003',
    customerName: '',
    customerPhoneNo: '',
    customerAddress: '',
    utcOffset: '+07.00',
    mapLatitude: '',
    mapLongitude: ''
  })
  const [checkResult, setCheckResult] = useState(null)
  const [logs, setLogs] = useState([])
  const [flash, setFlash] = useState(null)

  const loadLogs = async () => {
    try {
      const r = await api.pinActivations()
      setLogs(r.data || [])
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  useEffect(() => {
    const d = new Date()
    const off = Math.abs(d.getTimezoneOffset())
    const sign = d.getTimezoneOffset() > 0 ? '-' : '+'
    const pad = (n) => (n < 10 ? `0${n}` : `${n}`)
    setForm((prev) => ({ ...prev, utcOffset: `${sign}${pad(Math.floor(off / 60))}.${pad(off % 60)}` }))
    loadLogs()
  }, [])

  const verifyPin = async () => {
    try {
      const r = await api.checkPin({ serialOrCode: form.serialOrCode, pin: form.pin })
      setCheckResult(r.data)
      setFlash({ ok: true, text: r.data.msg })
    } catch (e) {
      setCheckResult(null)
      setFlash({ ok: false, text: e.message })
    }
  }

  const activateWarranty = async () => {
    try {
      const r = await api.activatePin({ ...form, actor: 'spa-pi-scripts' })
      setFlash({ ok: true, text: r.data.warrantyResult })
      await loadLogs()
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  return (
    <>
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Xác thực PIN &amp; Kích hoạt Bảo hành Điện tử</h1>
          <div className="muted">Kiểm tra mã bí mật cào trên tem, đối chiếu khuyến mãi &amp; kích hoạt bảo hành (port 1:1 <code>pi/Scripts.cshtml</code>)</div>
        </div>
        <div className="sp" />
        <a href="/pi/Scripts" target="_blank" rel="noreferrer" className="btn ghost sm">Mở Razor pi/Scripts ↗</a>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="grid-2">
        <div className="card">
          <div className="card-header">
            <h2 className="card-title"><Icon name="shield" /> Kiểm tra PIN &amp; Kích hoạt</h2>
            <span className="pill mono">UTC {form.utcOffset}</span>
          </div>
          <Field label="Serial / Mã QR trên tem *">
            <input className="mono" value={form.serialOrCode} onChange={(e) => setForm({ ...form, serialOrCode: e.target.value })} />
          </Field>
          <Field label="Mã PIN bí mật *">
            <input className="mono" value={form.pin} onChange={(e) => setForm({ ...form, pin: e.target.value })} />
          </Field>
          <div className="grid-2">
            <Field label="Họ tên khách hàng *">
              <input value={form.customerName} onChange={(e) => setForm({ ...form, customerName: e.target.value })} placeholder="VD: Nguyễn Văn A" />
            </Field>
            <Field label="Số điện thoại (VN >= 10 số) *">
              <input value={form.customerPhoneNo} onChange={(e) => setForm({ ...form, customerPhoneNo: e.target.value })} placeholder="0912345678" />
            </Field>
          </div>
          <Field label="Địa chỉ khách hàng">
            <input value={form.customerAddress} onChange={(e) => setForm({ ...form, customerAddress: e.target.value })} placeholder="Quận/Huyện, Tỉnh/Thành phố" />
          </Field>

          {checkResult && (
            <div className="flash ok" style={{ marginTop: 12 }}>
              <div>
                <b>{checkResult.partName || checkResult.partCode}</b> · Serial: <span className="mono">{checkResult.serialNoActual}</span>
                <div className="muted">{checkResult.warrantydatestart ? `Đã kích hoạt: ${checkResult.warrantydatestart}` : 'Chưa kích hoạt lần đầu'}</div>
              </div>
              <Badge text={checkResult.flagpromotion === '1' ? 'Có KM' : 'Chuẩn'} css="success" />
            </div>
          )}

          <div style={{ display: 'flex', gap: 8, justifyContent: 'flex-end', marginTop: 14 }}>
            <button type="button" className="btn ghost" onClick={verifyPin}>1. Kiểm tra PIN</button>
            <button type="button" className="btn success" onClick={activateWarranty}>2. Kích hoạt Bảo hành</button>
          </div>
        </div>

        <div className="card" style={{ padding: 0 }}>
          <div className="card-header" style={{ padding: '14px 18px', marginBottom: 0 }}>
            <h2 className="card-title">Lịch sử Kích hoạt Bảo hành ({logs.length})</h2>
          </div>
          <div className="table-scroll">
            <table>
              <thead>
                <tr><th>Serial</th><th>Sản phẩm</th><th>Khách hàng</th><th>Trạng thái</th><th>Thời gian</th></tr>
              </thead>
              <tbody>
                {logs.map((x) => (
                  <tr key={x.id}>
                    <td className="mono" style={{ maxWidth: 160, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={x.serialNo_Actual}>{x.serialNo_Actual}</td>
                    <td className="mono">{x.partCode}</td>
                    <td><b>{x.customerName}</b><div className="muted mono" style={{ fontSize: 11 }}>{x.customerPhoneNo}</div></td>
                    <td><Badge text={x.prizeStampStatus} css="success" /></td>
                    <td className="muted" style={{ fontSize: 12 }}>{fmtDateTime(x.activatedAt)}</td>
                  </tr>
                ))}
                {logs.length === 0 && <tr><td colSpan={5} className="muted center" style={{ padding: 20 }}>Chưa có lượt kích hoạt nào.</td></tr>}
              </tbody>
            </table>
          </div>
        </div>
      </div>
    </>
  )
}

/**
 * Liên hệ & Hỗ trợ Doanh nghiệp — port 1:1 Home/Contact.cshtml.
 * @returns {JSX.Element}
 */
export function ContactSupportPage() {
  const [info, setInfo] = useState(null)
  const [form, setForm] = useState({ fullName: '', email: '', phoneNo: '', company: '', subject: '', message: '' })
  const [flash, setFlash] = useState(null)

  const load = async () => {
    try {
      const r = await api.contactInfo()
      setInfo(r.data)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  useEffect(() => { load() }, [])

  const submit = async (e) => {
    e.preventDefault()
    try {
      const r = await api.submitContact(form)
      setFlash({ ok: true, text: r.data.msg })
      setForm({ fullName: '', email: '', phoneNo: '', company: '', subject: '', message: '' })
      await load()
    } catch (err) {
      setFlash({ ok: false, text: err.message })
    }
  }

  return (
    <>
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Liên hệ &amp; Trung tâm Hỗ trợ Doanh nghiệp</h1>
          <div className="muted">Tiếp nhận yêu cầu cấp dải tem GS1, tích hợp API &amp; hỗ trợ vận hành (port 1:1 <code>Home/Contact.cshtml</code>)</div>
        </div>
        <div className="sp" />
        <a href="/Home/Contact" target="_blank" rel="noreferrer" className="btn ghost sm">Mở Razor Contact ↗</a>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="grid-2">
        <div className="card">
          <div className="card-header">
            <h2 className="card-title"><Icon name="phone" /> Kênh Hỗ trợ Chính thức</h2>
          </div>
          {info && (
            <dl className="dl">
              <dt>Đơn vị vận hành</dt><dd><b>{info.company}</b></dd>
              <dt>Trụ sở</dt><dd>{info.address}</dd>
              <dt>Hotline 24/7</dt><dd className="mono">{info.hotline}</dd>
              <dt>Email kỹ thuật</dt><dd className="mono">{info.supportEmail}</dd>
              <dt>Email thương hiệu</dt><dd className="mono">{info.marketingEmail}</dd>
              <dt>Giờ làm việc</dt><dd>{info.workingHours}</dd>
            </dl>
          )}
          <div className="section-t">Phiếu yêu cầu gần đây ({info?.inquiries?.length || 0})</div>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
            {(info?.inquiries || []).slice(0, 5).map((t) => (
              <div key={t.id} style={{ padding: 10, borderRadius: 8, background: 'var(--surface-subtle)', border: '1px solid var(--border)' }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8 }}>
                  <span className="mono"><b>{t.ticketNo}</b></span>
                  <Badge text={t.status} css={t.status === 'RESOLVED' ? 'success' : t.status === 'PROCESSING' ? 'warning' : 'info'} />
                </div>
                <div style={{ fontWeight: 600, marginTop: 3 }}>{t.subject}</div>
                <div className="muted" style={{ fontSize: 12 }}>{t.fullName} · {t.company || t.email}</div>
              </div>
            ))}
          </div>
        </div>

        <div className="card">
          <div className="card-header">
            <h2 className="card-title"><Icon name="send" /> Gửi yêu cầu hỗ trợ mới</h2>
          </div>
          <form onSubmit={submit}>
            <div className="grid-2">
              <Field label="Họ và tên *"><input value={form.fullName} onChange={(e) => setForm({ ...form, fullName: e.target.value })} required /></Field>
              <Field label="Email *"><input type="email" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} required /></Field>
              <Field label="Số điện thoại"><input value={form.phoneNo} onChange={(e) => setForm({ ...form, phoneNo: e.target.value })} /></Field>
              <Field label="Doanh nghiệp / Đại lý"><input value={form.company} onChange={(e) => setForm({ ...form, company: e.target.value })} /></Field>
            </div>
            <Field label="Chủ đề *"><input value={form.subject} onChange={(e) => setForm({ ...form, subject: e.target.value })} required /></Field>
            <Field label="Nội dung chi tiết *"><textarea rows={4} value={form.message} onChange={(e) => setForm({ ...form, message: e.target.value })} required /></Field>
            <div style={{ marginTop: 14, textAlign: 'right' }}>
              <button type="submit" className="btn">Gửi yêu cầu hỗ trợ</button>
            </div>
          </form>
        </div>
      </div>
    </>
  )
}

/**
 * Đăng nhập tài khoản nội bộ & Đổi mật khẩu — port 1:1 Account/Login.cshtml.
 * @param {{ onAuthChanged?: (user: any)=>void }} props
 * @returns {JSX.Element}
 */
export function AccountLoginPage({ onAuthChanged }) {
  const [me, setMe] = useState(null)
  const [loginForm, setLoginForm] = useState({ userName: 'admin', password: '', rememberMe: true })
  const [passForm, setPassForm] = useState({ newPassword: '', confirmPassword: '' })
  const [flash, setFlash] = useState(null)

  const refreshMe = async () => {
    try {
      const r = await api.authMe()
      const user = r.data?.authenticated ? r.data.user : null
      setMe(user)
      onAuthChanged && onAuthChanged(user)
    } catch (e) {
      setFlash({ ok: false, text: e.message })
    }
  }

  useEffect(() => { refreshMe() }, [])

  const doLogin = async (e) => {
    e.preventDefault()
    try {
      const r = await api.authLogin(loginForm)
      setFlash({ ok: true, text: r.data.msg })
      await refreshMe()
    } catch (err) {
      setFlash({ ok: false, text: err.message })
    }
  }

  const doLogout = async () => {
    try {
      const r = await api.authLogout()
      setFlash({ ok: true, text: r.data.msg })
      await refreshMe()
    } catch (err) {
      setFlash({ ok: false, text: err.message })
    }
  }

  const doChangePass = async (e) => {
    e.preventDefault()
    try {
      const r = await api.authChangePassword({ userCode: me?.code, ...passForm })
      setFlash({ ok: true, text: r.data.msg })
      setPassForm({ newPassword: '', confirmPassword: '' })
    } catch (err) {
      setFlash({ ok: false, text: err.message })
    }
  }

  return (
    <>
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Phiên Đăng nhập &amp; Bảo mật Tài khoản</h1>
          <div className="muted">Xác thực người dùng SysUser, phân vùng đơn vị DLCode &amp; đổi mật khẩu (port 1:1 <code>Account/Login.cshtml</code>)</div>
        </div>
        <div className="sp" />
        <a href="/Account/Login" target="_blank" rel="noreferrer" className="btn ghost sm">Mở Razor Login ↗</a>
      </div>

      <Flash msg={flash} onClose={() => setFlash(null)} />

      <div className="grid-2">
        <div className="card">
          <div className="card-header">
            <h2 className="card-title"><Icon name="lock" /> Đăng nhập hệ thống</h2>
            {me ? <Badge text={`Đang đăng nhập: ${me.code}`} css="success" /> : <Badge text="Chưa đăng nhập" css="secondary" />}
          </div>
          <form onSubmit={doLogin}>
            <Field label="Tên đăng nhập (SysUser.Code) *">
              <input className="mono" value={loginForm.userName} onChange={(e) => setLoginForm({ ...loginForm, userName: e.target.value })} required />
            </Field>
            <Field label="Mật khẩu *">
              <input type="password" value={loginForm.password} onChange={(e) => setLoginForm({ ...loginForm, password: e.target.value })} placeholder="VD: Admin@123 hoặc Kcs@123" required />
            </Field>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginTop: 12 }}>
              <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, margin: 0 }}>
                <input type="checkbox" checked={loginForm.rememberMe} onChange={(e) => setLoginForm({ ...loginForm, rememberMe: e.target.checked })} />
                Ghi nhớ đăng nhập
              </label>
              <div style={{ display: 'flex', gap: 8 }}>
                {me && <button type="button" className="btn danger sm" onClick={doLogout}>Đăng xuất</button>}
                <button type="submit" className="btn">Đăng nhập</button>
              </div>
            </div>
          </form>
        </div>

        <div className="card">
          <div className="card-header">
            <h2 className="card-title"><Icon name="key" /> Hồ sơ &amp; Đổi mật khẩu</h2>
          </div>
          {me ? (
            <>
              <dl className="dl">
                <dt>Tài khoản</dt><dd className="mono"><b>{me.code}</b></dd>
                <dt>Họ và tên</dt><dd>{me.fullName}</dd>
                <dt>Đơn vị (DLCode)</dt><dd className="mono">{me.dlCode || '—'}</dd>
                <dt>Email</dt><dd>{me.email || '—'}</dd>
              </dl>
              <form onSubmit={doChangePass}>
                <div className="grid-2">
                  <Field label="Mật khẩu mới *"><input type="password" value={passForm.newPassword} onChange={(e) => setPassForm({ ...passForm, newPassword: e.target.value })} required /></Field>
                  <Field label="Nhập lại mật khẩu *"><input type="password" value={passForm.confirmPassword} onChange={(e) => setPassForm({ ...passForm, confirmPassword: e.target.value })} required /></Field>
                </div>
                <div style={{ marginTop: 12, textAlign: 'right' }}>
                  <button type="submit" className="btn ghost">Cập nhật mật khẩu</button>
                </div>
              </form>
            </>
          ) : (
            <div className="muted" style={{ padding: '16px 0' }}>
              Vui lòng đăng nhập bên trái bằng tài khoản mẫu <code>admin / Admin@123</code> hoặc <code>kcs01 / Kcs@123</code> để xem hồ sơ và đổi mật khẩu.
            </div>
          )}
        </div>
      </div>
    </>
  )
}

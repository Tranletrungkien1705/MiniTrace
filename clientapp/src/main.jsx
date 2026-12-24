import React from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import App from './App.jsx'
import { VinaI18nProvider } from './vinacore-ui/index.js'
import './styles.css'
import './vinacore-ui/styles/vinacore-responsive.css'
import './brand.css'

if (window.location.hash && window.location.hash.startsWith('#/')) {
  const target = window.location.hash.slice(1)
  window.history.replaceState(null, '', target)
} else if (window.location.pathname === '/Trace') {
  window.history.replaceState(null, '', `/trace${window.location.search}`)
} else if (window.location.pathname === '/pi' || window.location.pathname === '/pi/Scripts') {
  window.history.replaceState(null, '', '/pin-verify')
} else if (window.location.pathname === '/Home/Contact') {
  window.history.replaceState(null, '', '/contact')
}

createRoot(document.getElementById('root')).render(
  <VinaI18nProvider>
    <BrowserRouter>
      <App />
    </BrowserRouter>
  </VinaI18nProvider>
)

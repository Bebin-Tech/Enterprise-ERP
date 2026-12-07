import { useState } from 'react';
import { Activity, ChevronLeft, ChevronRight, Menu, PanelLeftClose, X } from 'lucide-react';
import { Link, NavLink, Outlet, useLocation } from 'react-router-dom';
import { useAuth } from '../../lib/auth/auth-context';

export function WorkspaceLayout() {
  const auth = useAuth();
  const location = useLocation();
  const [collapsed, setCollapsed] = useState(false);
  const [mobileOpen, setMobileOpen] = useState(false);
  return (
    <div className={`workspace ${collapsed ? 'sidebar-collapsed' : ''}`}>
      <a className="skip-link" href="#main-content">
        Skip to content
      </a>
      {mobileOpen && (
        <button
          className="nav-backdrop"
          aria-label="Close navigation"
          onClick={() => setMobileOpen(false)}
        />
      )}
      <aside className={`sidebar ${mobileOpen ? 'mobile-open' : ''}`} aria-label="Main navigation">
        <div className="brand">
          <div className="brand-monogram">
            BE
            <span />
          </div>
          <div className="brand-text">
            BEBIN<span>ENTERPRISE</span>
          </div>
          <button
            className="mobile-close icon-button"
            aria-label="Close navigation"
            onClick={() => setMobileOpen(false)}
          >
            <X size={20} />
          </button>
        </div>
        <p className="nav-label">WORKSPACE</p>
        <nav>
          <NavLink to="/workspace/status" onClick={() => setMobileOpen(false)}>
            <Activity size={19} />
            <span>Workspace status</span>
          </NavLink>
          {auth.account && (
            <NavLink to="/account" onClick={() => setMobileOpen(false)}>
              <Activity size={19} />
              <span>Account & access</span>
            </NavLink>
          )}
        </nav>
        <div className="sidebar-bottom">
          <div className="workspace-label">
            <span className="workspace-mark">B</span>
            <div className="brand-text">
              BEBIN ENTERPRISE<small>Business management platform</small>
            </div>
          </div>
          <button
            className="collapse-button"
            onClick={() => setCollapsed((value) => !value)}
            aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
          >
            <PanelLeftClose size={17} />
            <span>Collapse sidebar</span>
            {collapsed ? <ChevronRight size={14} /> : <ChevronLeft size={14} />}
          </button>
        </div>
      </aside>
      <div className="workspace-body">
        <header className="topbar">
          <div className="breadcrumb">
            <button
              className="mobile-menu icon-button"
              aria-label="Open navigation"
              aria-expanded={mobileOpen}
              onClick={() => setMobileOpen(true)}
            >
              <Menu size={21} />
            </button>
            <span>Workspace</span>
            <ChevronRight size={13} />
            <strong>
              {location.pathname === '/account' ? 'Account & access' : 'Service status'}
            </strong>
          </div>
          <Link className="account-link" to={auth.account ? '/account' : '/auth/login'}>
            {auth.account ? auth.account.email : 'Sign in'}
          </Link>
        </header>
        <main id="main-content" tabIndex={-1}>
          <Outlet />
        </main>
        <footer>
          © {new Date().getFullYear()} BEBIN ENTERPRISE <span>Built for the way you work.</span>
        </footer>
      </div>
    </div>
  );
}

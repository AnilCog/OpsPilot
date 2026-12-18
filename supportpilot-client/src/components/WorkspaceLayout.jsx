import { Outlet, useLocation } from 'react-router-dom';
import WorkspaceSidebar from './WorkspaceSidebar';
import '../App.css';

export default function WorkspaceLayout() {
  const { pathname } = useLocation();
  const active = pathname.startsWith('/projects') ? '/projects' : pathname;
  return <div className="app-shell"><a className="skip-link" href="#page-content">Skip to page content</a><WorkspaceSidebar active={active} /><div className="workspace-content" id="workspace-content" tabIndex={-1}><Outlet /></div></div>;
}

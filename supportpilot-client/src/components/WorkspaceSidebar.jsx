import { Link } from 'react-router-dom';

const destinations = [
  ['/dashboard', 'Dashboard', 'M3 3h7v7H3z M14 3h7v7h-7z M3 14h7v7H3z M14 14h7v7h-7z'],
  ['/projects', 'Projects', 'M3 7h18v13H3z M3 7V4h7l2 3 M9 11v5 M15 11v5'],
  ['/tasks', 'Tasks', 'M9 5h12 M9 12h12 M9 19h12 M3 5l1 1 2-3 M3 12l1 1 2-3 M3 19l1 1 2-3'],
  ['/issues', 'Issues', 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18 M12 7v6 M12 16v1'],
  ['/risks', 'Risks', 'M12 3 2 21h20L12 3z M12 9v5 M12 17v1'],
  ['/governance', 'Governance', 'M12 2 3 6v6c0 5 9 10 9 10s9-5 9-10V6l-9-4z M8 12l3 3 5-6'],
  ['/releases', 'Releases', 'M12 3 3 8l9 5 9-5-9-5z M3 8v9l9 5 9-5V8 M12 13v9'],
  ['/learning', 'React learning', 'M12 5C9 3 5 3 2 4v15c3-1 7-1 10 1 3-2 7-2 10-1V4c-3-1-7-1-10 1z M12 5v15'],
];

export default function WorkspaceSidebar({ active }) {
  return <aside className="sidebar">
    <div className="brand"><span className="brand-mark">O</span><span>OpsPilot</span></div>
    <p className="nav-caption">WORKSPACE</p>
    <nav aria-label="Workspace navigation">
      {destinations.map(([path, label, icon]) => <Link key={path} to={path} aria-current={active === path ? 'page' : undefined} className={`nav-link${active === path ? ' active' : ''}`}>
        <svg className="nav-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" focusable="false"><path d={icon} /></svg>
        <span className="nav-label">{label}</span>
      </Link>)}
    </nav>
    <div className="sidebar-bottom"><span className="avatar">OP</span><div><strong>Learning workspace</strong><small>Project operations</small></div></div>
  </aside>;
}

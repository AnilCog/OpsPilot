// @vitest-environment jsdom
import { afterEach, expect, test } from 'vitest';
import { cleanup, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import '@testing-library/jest-dom/vitest';
import WorkspaceLayout from './WorkspaceLayout';

afterEach(cleanup);
const pages = [['Dashboard', '/dashboard'], ['Projects', '/projects'], ['Tasks', '/tasks'], ['Issues', '/issues'], ['Risks', '/risks'], ['Governance', '/governance'], ['Releases', '/releases'], ['React learning', '/learning']];
function Page() {
  const location = useLocation();
  return <main><h1>{location.pathname}</h1></main>;
}
test('all workspace links navigate inside the router and retain the same sidebar', async () => {
  render(<MemoryRouter initialEntries={['/projects']}><Routes><Route element={<WorkspaceLayout />}><Route path="*" element={<Page />} /></Route></Routes></MemoryRouter>);
  const nav = screen.getByRole('navigation', { name: 'Workspace navigation' });
  for (const [name, path] of pages) {
    const link = within(nav).getByRole('link', { name: new RegExp(`${name}$`) });
    let prevented = false;
    const observe = event => { prevented = event.defaultPrevented; };
    document.addEventListener('click', observe);
    await userEvent.click(link);
    document.removeEventListener('click', observe);
    expect(prevented).toBe(true);
    expect(screen.getByRole('heading', { name: path })).toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Workspace navigation' })).toBe(nav);
    expect(link).toHaveAttribute('aria-current', 'page');
    expect(link.querySelector('svg')).toHaveAttribute('aria-hidden', 'true');
    expect(link.querySelector('svg')).toHaveAttribute('viewBox', '0 0 24 24');
    expect(within(nav).getAllByRole('link').filter(item => item.getAttribute('aria-current') === 'page')).toHaveLength(1);
  }
});
test('project membership and admin pages also retain workspace navigation', () => {
  const view = render(<MemoryRouter initialEntries={['/projects/7/members']}><Routes><Route element={<WorkspaceLayout />}><Route path="*" element={<Page />} /></Route></Routes></MemoryRouter>);
  expect(screen.getByRole('navigation', { name: 'Workspace navigation' })).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /Projects$/ })).toHaveAttribute('aria-current', 'page');
  view.unmount();
  render(<MemoryRouter initialEntries={['/admin/users']}><Routes><Route element={<WorkspaceLayout />}><Route path="*" element={<Page />} /></Route></Routes></MemoryRouter>);
  expect(screen.getByRole('heading', { name: '/admin/users' })).toBeInTheDocument();
  expect(screen.getByRole('navigation', { name: 'Workspace navigation' })).toBeInTheDocument();
});

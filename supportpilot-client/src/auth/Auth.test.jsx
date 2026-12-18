// @vitest-environment jsdom
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, useLocation } from 'react-router-dom';
import '@testing-library/jest-dom/vitest';
import { AuthProvider } from './AuthContext';
import { AppRoutes } from '../Root';
import * as auth from '../services/authService';
import * as projects from '../services/projectService';
import { request } from '../services/apiClient';
vi.mock('../services/authService');
vi.mock('../services/projectService');
const session = (role = 'Admin', expiresAtUtc = new Date(Date.now() + 60000).toISOString()) => ({ user: { id: '1', email: 'user@example.test', roles: [role] }, expiresAtUtc });
function open(path = '/projects') { return render(<MemoryRouter initialEntries={[path]}><AuthProvider><AppRoutes /></AuthProvider></MemoryRouter>); }
beforeEach(() => {
  vi.resetAllMocks();
  vi.spyOn(window, 'scrollTo').mockImplementation(() => {});
  auth.getSession.mockRejectedValue(Object.assign(new Error('Unauthorized'), { status: 401 }));
  auth.login.mockResolvedValue(session());
  auth.logout.mockResolvedValue(null);
  projects.getProjects.mockResolvedValue([]);
});
afterEach(() => { cleanup(); vi.restoreAllMocks(); vi.unstubAllGlobals(); vi.unstubAllEnvs(); });
test('anonymous visitors reach login without fetching protected projects', async () => {
  open();
  await screen.findByRole('heading', { name: 'Sign in' });
  expect(projects.getProjects).not.toHaveBeenCalled();
});
test('login opens protected projects and logout clears the authenticated screen', async () => {
  open();
  await screen.findByRole('heading', { name: 'Sign in' });
  await userEvent.type(screen.getByLabelText('Email'), 'user@example.test');
  await userEvent.type(screen.getByLabelText('Password'), 'Entered-password-123!');
  await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));
  await screen.findByRole('heading', { name: 'Workspace overview' });
  expect(auth.login).toHaveBeenCalledWith('user@example.test', 'Entered-password-123!');
  await userEvent.click(screen.getByRole('button', { name: 'Sign out' }));
  await screen.findByRole('heading', { name: 'Sign in' });
  expect(screen.queryByRole('heading', { name: 'Workspace overview' })).not.toBeInTheDocument();
});
test('invalid credentials remain on login with a useful error', async () => {
  auth.login.mockRejectedValue(new Error('Email or password is incorrect.'));
  open('/login');
  await screen.findByRole('heading', { name: 'Sign in' });
  await userEvent.type(screen.getByLabelText('Email'), 'user@example.test');
  await userEvent.type(screen.getByLabelText('Password'), 'wrong');
  await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('Email or password is incorrect.');
  expect(screen.getByLabelText('Password')).toHaveValue('');
  expect(projects.getProjects).not.toHaveBeenCalled();
});
test.each(['Developer', 'Tester'])('%s cannot open the admin route', async role => {
  auth.getSession.mockResolvedValue(session(role));
  open('/admin/users');
  await screen.findByRole('heading', { name: 'Access denied' });
  expect(auth.createUser).not.toHaveBeenCalled();
});
test('Developer sees projects with no mutation controls', async () => {
  auth.getSession.mockResolvedValue(session('Developer'));
  projects.getProjects.mockResolvedValue([{ id: 1, name: 'Visible project', ownerName: 'Owner', status: 'Active' }]);
  open();
  await screen.findByText('Visible project');
  expect(screen.queryByRole('button', { name: 'Edit' })).not.toBeInTheDocument();
  expect(screen.queryByRole('button', { name: /Create project/ })).not.toBeInTheDocument();
  expect(screen.getByRole('status')).toHaveTextContent('read-only');
});
test('Project Manager retains project mutation controls without user provisioning', async () => {
  auth.getSession.mockResolvedValue(session('Project Manager'));
  open();
  await screen.findByRole('heading', { name: 'Workspace overview' });
  expect(screen.getByRole('button', { name: /Create project/ })).toBeInTheDocument();
  expect(screen.queryByRole('link', { name: 'Create user' })).not.toBeInTheDocument();
});
test('expired session redirects to login', async () => {
  auth.getSession.mockResolvedValue(session('Admin', new Date(Date.now() - 1000).toISOString()));
  open();
  await screen.findByRole('heading', { name: 'Sign in' });
  expect(screen.getByRole('status')).toHaveTextContent('session has ended');
});
test('a protected API 401 clears auth state and returns to login', async () => {
  auth.getSession.mockResolvedValue(session());
  open();
  await screen.findByRole('heading', { name: 'Workspace overview' });
  vi.stubEnv('VITE_API_BASE_URL', '/api');
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: false, status: 401, json: async () => ({}) }));
  await expect(request('/projects')).rejects.toMatchObject({ status: 401 });
  await screen.findByRole('heading', { name: 'Sign in' });
});
test('failed logout shows an error and permits retry without claiming revocation', async () => {
  auth.getSession.mockResolvedValue(session());
  auth.logout.mockRejectedValueOnce(new Error('Network unavailable'));
  open();
  await screen.findByRole('heading', { name: 'Workspace overview' });
  await userEvent.click(screen.getByRole('button', { name: 'Sign out' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('Could not sign out');
  expect(screen.getByRole('heading', { name: 'Workspace overview' })).toBeInTheDocument();
  await userEvent.click(screen.getByRole('button', { name: 'Sign out' }));
  await screen.findByRole('heading', { name: 'Sign in' });
});
test('Admin can provision a user and the form clears the password', async () => {
  auth.getSession.mockResolvedValue(session()); auth.createUser.mockResolvedValue({});
  open('/admin/users');
  await screen.findByRole('heading', { name: 'Create a user' });
  await userEvent.type(screen.getByLabelText('Email'), 'new@example.test');
  await userEvent.type(screen.getByLabelText('Initial password'), 'New-user-password-123!');
  await userEvent.selectOptions(screen.getByLabelText('Role'), 'Tester');
  await userEvent.click(screen.getByRole('button', { name: 'Create user' }));
  expect(await screen.findByRole('status')).toHaveTextContent('User created');
  expect(auth.createUser).toHaveBeenCalledWith({ email: 'new@example.test', password: 'New-user-password-123!', role: 'Tester' });
  expect(screen.getByLabelText('Initial password')).toHaveValue('');
});

test('login restores the requested learning page with query and fragment', async () => {
  function LocationReadout() { const location = useLocation(); return <output data-testid="route">{location.pathname + location.search + location.hash}</output>; }
  render(<MemoryRouter initialEntries={['/learning?topic=14#practice']}><AuthProvider><AppRoutes /><LocationReadout /></AuthProvider></MemoryRouter>);
  await screen.findByRole('heading', { name: 'Sign in' });
  await userEvent.type(screen.getByLabelText('Email'), 'user@example.test');
  await userEvent.type(screen.getByLabelText('Password'), 'Entered-password-123!');
  await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));
  await screen.findByRole('heading', { name: 'React learning workspace' });
  expect(screen.getByTestId('route')).toHaveTextContent('/learning?topic=14#practice');
});

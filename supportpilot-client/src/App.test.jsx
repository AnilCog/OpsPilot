import { MemoryRouter } from 'react-router-dom';
// @vitest-environment jsdom
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import '@testing-library/jest-dom/vitest';
import App from './App';
import * as api from './services/projectService';
vi.mock('./services/projectService');
vi.mock('./auth/AuthContext', () => ({ useAuth: () => ({ user: { email: 'admin@example.test', roles: ['Admin'] }, signOut: vi.fn() }), canManageProjects: () => true }));
const project = { id: 7, name: 'Portal', description: 'Delivery', ownerName: 'Anil', status: 'Active', createdAtUtc: '2026-10-27T10:00:00Z' };
beforeEach(() => { vi.resetAllMocks(); api.getProjects.mockResolvedValue([project]); });
afterEach(cleanup);
test('loads real service data and edits the selected project instead of creating another', async () => {
  api.updateProject.mockResolvedValue({ ...project, name: 'Updated portal' });
  render(<MemoryRouter><App /></MemoryRouter>);
  await screen.findByText('Portal');
  await userEvent.click(screen.getByRole('button', { name: 'Edit' }));
  const name = screen.getByLabelText(/Project name/);
  expect(name).toHaveFocus();
  await userEvent.clear(name);
  await userEvent.type(name, 'Updated portal');
  await userEvent.click(screen.getByRole('button', { name: /Save changes/ }));
  await screen.findByText('Updated portal');
  expect(api.updateProject).toHaveBeenCalledWith(7, expect.objectContaining({ name: 'Updated portal' }));
  expect(api.createProject).not.toHaveBeenCalled();
});
test('shows an API failure and permits refresh', async () => {
  api.getProjects.mockRejectedValueOnce(new Error('Database unavailable'));
  render(<MemoryRouter><App /></MemoryRouter>);
  expect(await screen.findByRole('alert')).toHaveTextContent('Database unavailable');
  await userEvent.click(screen.getByRole('button', { name: 'Refresh' }));
  await screen.findByText('Portal');
  await waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument());
});
test('preserves the entered form when saving fails', async () => {
  api.createProject.mockRejectedValue(new Error('Invalid project'));
  render(<MemoryRouter><App /></MemoryRouter>);
  await screen.findByText('Portal');
  await userEvent.type(screen.getByLabelText(/Project name/), 'New project');
  await userEvent.type(screen.getByLabelText(/Project owner/), 'Owner');
  await userEvent.click(screen.getByRole('button', { name: /Create project/ }));
  expect(await screen.findByRole('alert')).toHaveTextContent('Invalid project');
  expect(screen.getByLabelText(/Project name/)).toHaveValue('New project');
});



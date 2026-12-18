// @vitest-environment jsdom
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { act, cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import '@testing-library/jest-dom/vitest';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import TasksPage from './TasksPage';
import ProjectMembers from './ProjectMembers';
import * as api from '../services/taskService';
import * as projectApi from '../services/projectService';
const identity = vi.hoisted(() => ({ role: 'Admin' }));
vi.mock('../auth/AuthContext', () => ({ useAuth: () => ({ user: { id: 'current-user', roles: [identity.role], email: 'user@example.test' } }) }));
vi.mock('../services/taskService');
vi.mock('../services/projectService');
const base = { id: 12, projectItemId: 2, projectName: 'Delivery', title: 'Deliver login', description: 'Build the screen', status: 'To Do', priority: 'Medium', dueDate: '2026-12-01', assigneeId: 'dev', assigneeEmail: 'dev@example.test', creatorEmail: 'manager@example.test', createdAtUtc: '2026-10-27T10:00:00Z', updatedAtUtc: '2026-10-27T10:00:00Z', testingNotes: '', isArchived: false, rowVersion: 'AAAAAAAAAAE=', permissions: { canManage: true, canEditContent: true, canTest: true, allowedStatuses: ['To Do','In Progress','Ready for Test','Testing','Done'] } };
beforeEach(() => {
  vi.resetAllMocks(); identity.role = 'Admin';
  projectApi.getProjects.mockResolvedValue([{ id: 2, name: 'Delivery', status: 'Active', canManage: true }]);
  api.getTasks.mockResolvedValue([base]); api.getTask.mockResolvedValue(base);
  api.getMembers.mockResolvedValue([{ userId: 'dev', email: 'dev@example.test', assignable: true, canManage: false }]);
  api.createTask.mockResolvedValue(base); api.updateTask.mockResolvedValue(base);
});
afterEach(cleanup);
async function details() { await screen.findByText('Deliver login'); await userEvent.click(screen.getByRole('button', { name: 'View task: Deliver login' })); await screen.findByLabelText('Title'); await waitFor(() => expect(screen.getByRole('button', { name: 'Save task' })).toBeEnabled()); }
test('creates a controlled task with valid member assignment and a date', async () => {
  render(<MemoryRouter><TasksPage /></MemoryRouter>); await waitFor(() => expect(screen.getByRole('button', { name: 'New task' })).toBeEnabled());
  await userEvent.click(screen.getByRole('button', { name: 'New task' }));
  await userEvent.type(screen.getByLabelText('Title'), 'New task');
  await userEvent.selectOptions(screen.getByLabelText('Assignee'), await screen.findByRole('option', { name: 'dev@example.test', exact: true }));
  await userEvent.type(screen.getByLabelText('Due date'), '2026-12-03');
  await userEvent.click(screen.getByRole('button', { name: 'Create task', exact: true }));
  await screen.findByText('Task created.');
  expect(api.createTask).toHaveBeenCalledWith(expect.objectContaining({ projectItemId: 2, title: 'New task', assigneeId: 'dev', dueDate: '2026-12-03' }));
});
test('views details and edits with the loaded row version', async () => {
  api.updateTask.mockResolvedValue({ ...base, title: 'Updated task', rowVersion: 'AAAAAAAAAAI=' });
  render(<MemoryRouter><TasksPage /></MemoryRouter>); await details();
  expect(screen.getByText(/Created by manager@example.test/)).toBeInTheDocument();
  await userEvent.clear(screen.getByLabelText('Title')); await userEvent.type(screen.getByLabelText('Title'), 'Updated task');
  await userEvent.click(screen.getByRole('button', { name: 'Save task' }));
  await screen.findByText('Task updated.');
  expect(api.updateTask).toHaveBeenCalledWith(12, expect.objectContaining({ title: 'Updated task', rowVersion: base.rowVersion }));
});
test('archives using the current row version and makes detail read-only', async () => {
  api.archiveTask.mockResolvedValue({ ...base, isArchived: true, permissions: { canManage: false, canEditContent: false, canTest: false, allowedStatuses: ['To Do'] } });
  render(<MemoryRouter><TasksPage /></MemoryRouter>); await details();
  await userEvent.click(screen.getByRole('button', { name: 'Archive task' }));
  await screen.findByText('Task archived.');
  expect(api.archiveTask).toHaveBeenCalledWith(12, base.rowVersion);
  expect(screen.queryByRole('button', { name: 'Save task' })).not.toBeInTheDocument();
});
test('filters by project, member, status, priority and archived flag', async () => {
  render(<MemoryRouter><TasksPage /></MemoryRouter>); await screen.findByText('Deliver login');
  await userEvent.selectOptions(screen.getByLabelText('Filter by project'), '2');
  await userEvent.selectOptions(screen.getByLabelText('Filter by assignee'), await screen.findByRole('option', { name: 'dev@example.test' }));
  await userEvent.selectOptions(screen.getByLabelText('Filter by status'), 'Testing');
  await userEvent.selectOptions(screen.getByLabelText('Filter by priority'), 'High');
  await userEvent.click(screen.getByLabelText('Include archived'));
  await waitFor(() => expect(api.getTasks).toHaveBeenLastCalledWith({ projectId: '2', assigneeId: 'dev', status: 'Testing', priority: 'High', includeArchived: true }));
});
test('keeps a draft after 409 and only reloads when requested', async () => {
  api.updateTask.mockRejectedValue(Object.assign(new Error('The record changed.'), { status: 409 }));
  render(<MemoryRouter><TasksPage /></MemoryRouter>); await details();
  await userEvent.clear(screen.getByLabelText('Title')); await userEvent.type(screen.getByLabelText('Title'), 'My draft');
  await userEvent.click(screen.getByRole('button', { name: 'Save task' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('Your draft is kept');
  expect(screen.getByLabelText('Title')).toHaveValue('My draft');
  api.getTask.mockResolvedValue({ ...base, title: 'Current server title', rowVersion: 'AAAAAAAAAAM=' });
  await userEvent.click(screen.getByRole('button', { name: 'Reload task' }));
  await waitFor(() => expect(screen.getByLabelText('Title')).toHaveValue('Current server title'));
});
test('rejects whitespace titles before a network write', async () => {
  render(<MemoryRouter><TasksPage /></MemoryRouter>); await waitFor(() => expect(screen.getByRole('button', { name: 'New task' })).toBeEnabled());
  await userEvent.click(screen.getByRole('button', { name: 'New task' }));
  await userEvent.type(screen.getByLabelText('Title'), '   ');
  await userEvent.click(screen.getByRole('button', { name: 'Create task', exact: true }));
  expect(await screen.findByRole('alert')).toHaveTextContent('cannot be blank'); expect(api.createTask).not.toHaveBeenCalled();
});
test('Developer controls follow server permissions and omit reassignment/archive', async () => {
  identity.role = 'Developer'; projectApi.getProjects.mockResolvedValue([{ id: 2, name: 'Delivery', status: 'Active', canManage: false }]);
  api.getTask.mockResolvedValue({ ...base, permissions: { canManage: false, canEditContent: true, canTest: false, allowedStatuses: ['To Do', 'In Progress'] } });
  render(<MemoryRouter><TasksPage /></MemoryRouter>); await details();
  expect(screen.getByLabelText('Title')).toBeEnabled(); expect(screen.getByLabelText('Priority')).toBeDisabled();
  expect(screen.getByLabelText('Assignee')).toBeDisabled(); expect(screen.getByLabelText('Testing notes')).toBeDisabled();
  expect(screen.queryByRole('button', { name: 'Archive task' })).not.toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'New task' })).toBeDisabled();
  expect(Array.from(screen.getByLabelText('Status').options, option => option.value)).toEqual(['To Do', 'In Progress']);
});
test('Tester can update testing notes and testing status while content stays disabled', async () => {
  identity.role = 'Tester';
  api.getTask.mockResolvedValue({ ...base, status: 'Ready for Test', permissions: { canManage: false, canEditContent: false, canTest: true, allowedStatuses: ['Ready for Test','Testing'] } });
  render(<MemoryRouter><TasksPage /></MemoryRouter>); await details();
  expect(screen.getByLabelText('Title')).toBeDisabled();
  await userEvent.type(screen.getByLabelText('Testing notes'), 'Tests started'); await userEvent.selectOptions(screen.getByLabelText('Status'), 'Testing');
  await userEvent.click(screen.getByRole('button', { name: 'Save task' }));
  await screen.findByText('Task updated.');
  expect(api.updateTask).toHaveBeenCalledWith(12, expect.objectContaining({ testingNotes: 'Tests started', status: 'Testing', title: base.title }));
});
test('missing or inaccessible detail shows an error without showing stale data', async () => {
  api.getTask.mockRejectedValue(new Error('Request failed (404)'));
  render(<MemoryRouter><TasksPage /></MemoryRouter>); await screen.findByText('Deliver login'); await userEvent.click(screen.getByRole('button', { name: 'View task: Deliver login' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('404'); expect(screen.queryByLabelText('Title')).not.toBeInTheDocument();
});
test('load error can recover to an empty state', async () => {
  api.getTasks.mockRejectedValueOnce(new Error('API unavailable')).mockResolvedValue([]);
  render(<MemoryRouter><TasksPage /></MemoryRouter>); expect(await screen.findByRole('alert')).toHaveTextContent('API unavailable');
  await userEvent.click(screen.getByRole('button', { name: 'Refresh tasks' }));
  await screen.findByText('No tasks match these filters.');
});
test('Admin adds membership and blocked removal explains active assignments', async () => {
  api.getUsers.mockResolvedValue([{ id: 'dev', email: 'dev@example.test', roles: ['Developer'] }]);
  api.saveMember.mockResolvedValue(null); api.removeMember.mockRejectedValue(new Error('Reassign or archive active tasks before removal.'));
  render(<MemoryRouter initialEntries={['/projects/2/members']}><Routes><Route path="/projects/:projectId/members" element={<ProjectMembers />} /></Routes></MemoryRouter>);
  await screen.findByRole('heading', { name: 'Current members' });
  await userEvent.selectOptions(screen.getByLabelText('User'), 'dev'); expect(screen.getByLabelText('Can manage this project')).toBeDisabled();
  await userEvent.click(screen.getByRole('button', { name: 'Save membership' })); await screen.findByText('Membership saved.');
  expect(api.saveMember).toHaveBeenCalledWith('2', 'dev', false);
  await userEvent.click(screen.getByRole('button', { name: 'Remove dev@example.test' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('Reassign or archive');
});

test('member-load failure blocks saving and can be retried without losing the draft', async () => {
  api.getMembers.mockRejectedValueOnce(new Error('Roster unavailable')).mockResolvedValue([{ userId: 'dev', email: 'dev@example.test', assignable: true }]);
  render(<MemoryRouter><TasksPage /></MemoryRouter>); await waitFor(() => expect(screen.getByRole('button', { name: 'New task' })).toBeEnabled());
  await userEvent.click(screen.getByRole('button', { name: 'New task' }));
  await userEvent.type(screen.getByLabelText('Title'), 'Kept draft');
  expect(await screen.findByRole('alert')).toHaveTextContent('Roster unavailable');
  expect(screen.getByRole('button', { name: 'Create task', exact: true })).toBeDisabled();
  await userEvent.click(screen.getByRole('button', { name: 'Retry members' }));
  await waitFor(() => expect(screen.getByRole('button', { name: 'Create task', exact: true })).toBeEnabled());
  expect(screen.getByLabelText('Title')).toHaveValue('Kept draft');
});

test.each([
  [400, 'Assignee must be an eligible member of this project.'],
  [404, 'This project is no longer available.'],
])('server reference rejection %s is shown and preserves the create draft', async (status, message) => {
  api.createTask.mockRejectedValue(Object.assign(new Error(message), { status }));
  render(<MemoryRouter><TasksPage /></MemoryRouter>); await waitFor(() => expect(screen.getByRole('button', { name: 'New task' })).toBeEnabled());
  await userEvent.click(screen.getByRole('button', { name: 'New task' }));
  await userEvent.type(screen.getByLabelText('Title'), 'Draft after stale reference');
  await userEvent.selectOptions(screen.getByLabelText('Assignee'), await screen.findByRole('option', { name: 'dev@example.test', exact: true }));
  await userEvent.click(screen.getByRole('button', { name: 'Create task', exact: true }));
  expect(await screen.findByRole('alert')).toHaveTextContent(message);
  expect(screen.getByLabelText('Title')).toHaveValue('Draft after stale reference');
  expect(screen.getByLabelText('Assignee')).toHaveValue('dev');
});


test('a mutation finishing after filter changes reloads the current filters', async () => {
  let finishCreate;
  api.createTask.mockImplementation(() => new Promise(resolve => { finishCreate = resolve; }));
  render(<MemoryRouter><TasksPage /></MemoryRouter>); await waitFor(() => expect(screen.getByRole('button', { name: 'New task' })).toBeEnabled());
  await userEvent.click(screen.getByRole('button', { name: 'New task' }));
  await userEvent.type(screen.getByLabelText('Title'), 'Pending creation');
  await waitFor(() => expect(screen.getByRole('button', { name: 'Create task', exact: true })).toBeEnabled());
  await userEvent.click(screen.getByRole('button', { name: 'Create task', exact: true }));
  await userEvent.selectOptions(screen.getByLabelText('Filter by priority'), 'High');
  await act(async () => { finishCreate(base); });
  await screen.findByText('Task created.');
  expect(api.getTasks).toHaveBeenLastCalledWith(expect.objectContaining({ priority: 'High' }));
});

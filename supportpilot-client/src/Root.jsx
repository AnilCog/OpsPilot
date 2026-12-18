import WorkspaceLayout from './components/WorkspaceLayout';
import ProtectedRoute from './auth/ProtectedRoute';
import { lazy } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider } from './auth/AuthContext';
import FeatureRoute from './FeatureRoute';
import Login from './auth/Login';
import App from './App';
const DashboardPage = lazy(() => import('./dashboard/DashboardPage'));
const ReleasesPage = lazy(() => import('./releases/ReleasesPage'));
const GovernancePage = lazy(() => import('./governance/GovernancePage'));
const RecordWorkspace = lazy(() => import('./records/RecordWorkspace'));
const TasksPage = lazy(() => import('./tasks/TasksPage'));
const ProjectMembers = lazy(() => import('./tasks/ProjectMembers'));
const UserProvisioning = lazy(() => import('./auth/UserProvisioning'));
const LearningPage = lazy(() => import('./learning/LearningPage'));
const workspaceRoles = ['Admin', 'Project Manager', 'Developer', 'Tester'];
export function AppRoutes() {
  return <Routes>
    <Route path="/login" element={<Login />} />
    <Route element={<ProtectedRoute roles={workspaceRoles}><WorkspaceLayout /></ProtectedRoute>}>
    <Route path="/projects" element={<FeatureRoute roles={workspaceRoles} label="projects"><App /></FeatureRoute>} />
    <Route path="/issues" element={<FeatureRoute roles={workspaceRoles} label="issues"><RecordWorkspace key="issues" kind="issues" /></FeatureRoute>} />
    <Route path="/risks" element={<FeatureRoute roles={workspaceRoles} label="risks"><RecordWorkspace key="risks" kind="risks" /></FeatureRoute>} />
    <Route path="/governance" element={<FeatureRoute roles={workspaceRoles} label="governance"><GovernancePage /></FeatureRoute>} />
    <Route path="/releases" element={<FeatureRoute roles={workspaceRoles} label="releases"><ReleasesPage /></FeatureRoute>} />
    <Route path="/dashboard" element={<FeatureRoute roles={workspaceRoles} label="dashboard"><DashboardPage /></FeatureRoute>} />
    <Route path="/tasks" element={<FeatureRoute roles={workspaceRoles} label="tasks"><TasksPage /></FeatureRoute>} />
    <Route path="/projects/:projectId/members" element={<FeatureRoute roles={['Admin']} label="project members"><ProjectMembers /></FeatureRoute>} />
    <Route path="/admin/users" element={<FeatureRoute roles={['Admin']} label="user provisioning"><UserProvisioning /></FeatureRoute>} />
    <Route path="/learning" element={<FeatureRoute roles={workspaceRoles} label="learning workspace"><LearningPage /></FeatureRoute>} />
    </Route>
    <Route path="*" element={<Navigate to="/projects" replace />} />
  </Routes>;
}
export default function Root() { return <BrowserRouter><AuthProvider><AppRoutes /></AuthProvider></BrowserRouter>; }

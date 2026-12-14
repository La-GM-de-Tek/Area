import { Navigate, Route, Routes } from "react-router";
import Layout from "./components/Layout";
import ConfirmPage from "./features/auth/ConfirmPage";
import LoginPage from "./features/auth/LoginPage";
import { OIDC_CALLBACK_PATH } from "./features/auth/oidc";
import OidcCallbackPage from "./features/auth/OidcCallbackPage";
import RegisterPage from "./features/auth/RegisterPage";
import ConnectionCallbackPage from "./features/connections/ConnectionCallbackPage";
import { CONNECTION_CALLBACK_PATH } from "./features/connections/connections";
import ConnectionsPage from "./features/connections/ConnectionsPage";
import RunsPage from "./features/runs/RunsPage";
import WorkflowBuilderPage from "./features/workflows/WorkflowBuilderPage";
import WorkflowsPage from "./features/workflows/WorkflowsPage";

export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/register" element={<RegisterPage />} />
      <Route path="/confirm" element={<ConfirmPage />} />
      <Route path={OIDC_CALLBACK_PATH} element={<OidcCallbackPage />} />
      <Route element={<Layout />}>
        <Route path="/" element={<Navigate to="/workflows" replace />} />
        <Route path="/workflows" element={<WorkflowsPage />} />
        <Route path="/workflows/new" element={<WorkflowBuilderPage />} />
        <Route path="/workflows/:id" element={<WorkflowBuilderPage />} />
        <Route path="/connections" element={<ConnectionsPage />} />
        <Route path={CONNECTION_CALLBACK_PATH} element={<ConnectionCallbackPage />} />
        <Route path="/runs" element={<RunsPage />} />
      </Route>
    </Routes>
  );
}

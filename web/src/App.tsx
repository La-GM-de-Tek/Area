import { Navigate, Route, Routes } from "react-router";
import Layout from "./components/Layout";
import LoginPage from "./features/auth/LoginPage";
import RegisterPage from "./features/auth/RegisterPage";
import ConnectionsPage from "./features/connections/ConnectionsPage";
import RunsPage from "./features/runs/RunsPage";
import WorkflowBuilderPage from "./features/workflows/WorkflowBuilderPage";
import WorkflowsPage from "./features/workflows/WorkflowsPage";

export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/register" element={<RegisterPage />} />
      <Route element={<Layout />}>
        <Route path="/" element={<Navigate to="/workflows" replace />} />
        <Route path="/workflows" element={<WorkflowsPage />} />
        <Route path="/workflows/new" element={<WorkflowBuilderPage />} />
        <Route path="/connections" element={<ConnectionsPage />} />
        <Route path="/runs" element={<RunsPage />} />
      </Route>
    </Routes>
  );
}

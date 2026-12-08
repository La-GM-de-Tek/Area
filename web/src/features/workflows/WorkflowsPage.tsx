import { Link } from "react-router";

export default function WorkflowsPage() {
  return (
    <>
      <h1>Workflows</h1>
      <Link to="/workflows/new" className="button">New workflow</Link>
      <p>No workflow yet.</p>
    </>
  );
}

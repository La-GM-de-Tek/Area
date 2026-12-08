import { Link } from "react-router";

export default function LoginPage() {
  return (
    <main className="auth">
      <h1>Log in</h1>
      <form>
        <label>
          Username <input name="username" autoComplete="username" />
        </label>
        <label>
          Password <input name="password" type="password" autoComplete="current-password" />
        </label>
        <button type="submit">Log in</button>
      </form>
      <button type="button" className="secondary">Log in with an external provider</button>
      <p>
        No account? <Link to="/register">Register</Link>
      </p>
    </main>
  );
}

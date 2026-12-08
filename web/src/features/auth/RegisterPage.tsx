import { Link } from "react-router";

export default function RegisterPage() {
  return (
    <main className="auth">
      <h1>Register</h1>
      <form>
        <label>
          Username <input name="username" autoComplete="username" />
        </label>
        <label>
          Password <input name="password" type="password" autoComplete="new-password" />
        </label>
        <button type="submit">Create account</button>
      </form>
      <p>
        Already registered? <Link to="/login">Log in</Link>
      </p>
    </main>
  );
}

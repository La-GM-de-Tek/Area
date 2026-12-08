import { NavLink, Outlet } from "react-router";

export default function Layout() {
  return (
    <>
      <header>
        <nav aria-label="Main">
          <NavLink to="/workflows">Workflows</NavLink>
          <NavLink to="/connections">Services</NavLink>
          <NavLink to="/runs">Runs</NavLink>
          <NavLink to="/login">Log out</NavLink>
        </nav>
      </header>
      <main>
        <Outlet />
      </main>
    </>
  );
}

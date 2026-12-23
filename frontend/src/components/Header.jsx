import { LogOut, Plus, ShieldCheck, User } from 'lucide-react';
import { NavLink } from 'react-router-dom';

export default function Header({
  subtitle = 'Manage and track internal service requests',
  user,
  onLogout,
  onNewRequest,
  isFormOpen,
}) {
  const isAdmin = user?.role === 'Admin';

  const navLinkClass = ({ isActive }) =>
    `rounded-md px-3 py-1.5 text-sm font-medium transition-colors ${
      isActive
        ? 'bg-blue-50 text-blue-700 ring-1 ring-inset ring-blue-200'
        : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900'
    }`;

  return (
    <header className="border-b border-slate-200 bg-white">
      <div className="mx-auto flex max-w-7xl flex-col gap-4 px-4 py-4 sm:flex-row sm:items-center sm:justify-between sm:px-6 lg:px-8">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:gap-6">
          <div>
            <h1 className="text-xl font-semibold tracking-tight text-slate-900 sm:text-2xl">
              Service Request Tracker
            </h1>
            <p className="mt-0.5 text-sm text-slate-500">{subtitle}</p>
          </div>

          {isAdmin && (
            <nav aria-label="Admin navigation" className="flex items-center gap-1.5">
              <NavLink to="/admin" end className={navLinkClass}>
                Requests
              </NavLink>
              <NavLink to="/admin/categories" className={navLinkClass}>
                Categories
              </NavLink>
            </nav>
          )}
        </div>

        <div className="flex flex-wrap items-center gap-3">
          {user && (
            <div className="flex items-center gap-2 rounded-md border border-slate-200 bg-slate-50 px-3 py-1.5 text-sm">
              {isAdmin ? (
                <ShieldCheck className="h-4 w-4 text-blue-600" aria-hidden="true" />
              ) : (
                <User className="h-4 w-4 text-slate-500" aria-hidden="true" />
              )}
              <span className="font-medium text-slate-800">{user.fullName}</span>
              <span
                className={`inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium ring-1 ring-inset ${
                  isAdmin
                    ? 'bg-blue-50 text-blue-700 ring-blue-200'
                    : 'bg-slate-100 text-slate-700 ring-slate-200'
                }`}
              >
                {user.role}
              </span>
            </div>
          )}

          {onNewRequest && (
            <button
              type="button"
              onClick={onNewRequest}
              className="inline-flex items-center justify-center gap-2 rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white shadow-sm transition-colors hover:bg-blue-700 focus:outline-none focus:ring-2 focus:ring-blue-500 focus:ring-offset-2"
            >
              <Plus className="h-4 w-4" aria-hidden="true" />
              {isFormOpen ? 'Close Form' : 'New Request'}
            </button>
          )}

          {onLogout && (
            <button
              type="button"
              onClick={onLogout}
              className="inline-flex items-center justify-center gap-1.5 rounded-md border border-slate-300 bg-white px-3 py-2 text-sm font-medium text-slate-700 shadow-sm transition-colors hover:bg-slate-50 focus:outline-none focus:ring-2 focus:ring-slate-300"
            >
              <LogOut className="h-4 w-4" aria-hidden="true" />
              Logout
            </button>
          )}
        </div>
      </div>
    </header>
  );
}

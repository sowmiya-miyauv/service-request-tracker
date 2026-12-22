import { ShieldAlert } from 'lucide-react';
import { useSelector } from 'react-redux';
import { Link } from 'react-router-dom';

export default function UnauthorizedPage() {
  const { user } = useSelector((state) => state.auth);
  const homePath = user ? (user.role === 'Admin' ? '/admin' : '/employee') : '/login';

  return (
    <div className="flex min-h-screen flex-col items-center justify-center bg-slate-50 px-4">
      <div className="w-full max-w-md rounded-lg border border-slate-200 bg-white p-8 text-center shadow-sm">
        <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-red-50 text-red-600">
          <ShieldAlert className="h-6 w-6" aria-hidden="true" />
        </div>
        <h1 className="mt-4 text-xl font-semibold text-slate-900">Access Denied</h1>
        <p className="mt-2 text-sm text-slate-500">
          You do not have permission to view this page with your current role
          {user ? ` (${user.role})` : ''}.
        </p>
        <Link
          to={homePath}
          className="mt-6 inline-flex items-center justify-center rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white hover:bg-blue-700"
        >
          {user ? 'Go to My Dashboard' : 'Go to Sign In'}
        </Link>
      </div>
    </div>
  );
}

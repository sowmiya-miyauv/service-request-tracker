import { useEffect, useState } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import { useNavigate } from 'react-router-dom';
import { CheckCircle2, RefreshCw, X } from 'lucide-react';
import Header from '../components/Header';
import SummaryCards from '../components/SummaryCards';
import RequestFilters from '../components/RequestFilters';
import RequestTable from '../components/RequestTable';
import ErrorMessage from '../components/ErrorMessage';
import { logout } from '../features/auth/authSlice';
import { fetchAdminCategories } from '../features/categories/categoriesSlice';
import {
  clearMessages,
  fetchRequests,
  updateServiceRequestStatus,
} from '../features/requests/requestsSlice';

export default function AdminDashboard() {
  const dispatch = useDispatch();
  const navigate = useNavigate();
  const { user } = useSelector((state) => state.auth);
  const {
    items,
    summary,
    selectedFilter,
    selectedCategoryId,
    searchQuery,
    loading,
    updatingIds,
    error,
    successMessage,
  } = useSelector((state) => state.requests);
  const { adminItems: allCategories } = useSelector((state) => state.categories);

  const [searchInput, setSearchInput] = useState(searchQuery);

  useEffect(() => {
    dispatch(fetchRequests({ status: 'All', categoryId: 'All', search: '' }));
    dispatch(fetchAdminCategories());
  }, [dispatch]);

  // Debounce backend ticket number search to avoid firing on every keystroke.
  useEffect(() => {
    const trimmed = searchInput.trim();
    if (trimmed === searchQuery.trim()) return undefined;

    const timer = setTimeout(() => {
      dispatch(
        fetchRequests({
          status: selectedFilter,
          categoryId: selectedCategoryId,
          search: trimmed,
        }),
      );
    }, 300);

    return () => clearTimeout(timer);
  }, [searchInput, searchQuery, selectedFilter, selectedCategoryId, dispatch]);

  const handleFilterChange = (filter) => {
    dispatch(clearMessages());
    dispatch(
      fetchRequests({
        status: filter,
        categoryId: selectedCategoryId,
        search: searchInput.trim(),
      }),
    );
  };

  const handleCategoryFilterChange = (categoryId) => {
    dispatch(clearMessages());
    dispatch(
      fetchRequests({
        status: selectedFilter,
        categoryId,
        search: searchInput.trim(),
      }),
    );
  };

  const handleUpdateStatus = (id, status) => {
    dispatch(updateServiceRequestStatus({ id, status }));
  };

  const handleRefresh = () => {
    dispatch(
      fetchRequests({
        status: selectedFilter,
        categoryId: selectedCategoryId,
        search: searchInput.trim(),
      }),
    );
    dispatch(fetchAdminCategories());
  };

  const handleLogout = () => {
    dispatch(logout());
    navigate('/login', { replace: true });
  };

  return (
    <div className="min-h-screen bg-slate-50">
      <Header
        subtitle="Admin console — review employee requests and manage status transitions"
        user={user}
        onLogout={handleLogout}
      />

      <main className="mx-auto max-w-7xl space-y-6 px-4 py-6 sm:px-6 lg:px-8">
        {successMessage && (
          <div
            role="status"
            className="flex items-center justify-between gap-3 rounded-lg border border-green-200 bg-green-50 px-4 py-3 text-sm text-green-800"
          >
            <div className="flex items-center gap-2.5">
              <CheckCircle2 className="h-4 w-4 shrink-0 text-green-600" aria-hidden="true" />
              <span>{successMessage}</span>
            </div>
            <button
              type="button"
              onClick={() => dispatch(clearMessages())}
              aria-label="Dismiss notification"
              className="rounded p-1 text-green-600 hover:bg-green-100 hover:text-green-800"
            >
              <X className="h-4 w-4" aria-hidden="true" />
            </button>
          </div>
        )}

        <ErrorMessage
          message={error}
          onRetry={handleRefresh}
          onDismiss={() => dispatch(clearMessages())}
        />

        <SummaryCards summary={summary} />

        <section className="rounded-lg border border-slate-200 bg-white shadow-sm">
          <div className="flex flex-col gap-3 border-b border-slate-200 px-4 py-4 xl:flex-row xl:items-center xl:justify-between xl:px-5">
            <RequestFilters
              selectedFilter={selectedFilter}
              onChange={handleFilterChange}
              categories={allCategories}
              selectedCategoryId={selectedCategoryId}
              onCategoryChange={handleCategoryFilterChange}
              searchQuery={searchInput}
              onSearchChange={setSearchInput}
              disabled={loading}
            />

            <button
              type="button"
              onClick={handleRefresh}
              disabled={loading}
              className="inline-flex items-center justify-center gap-1.5 rounded-md border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 shadow-sm hover:bg-slate-50 focus:outline-none focus:ring-2 focus:ring-blue-500 disabled:cursor-not-allowed disabled:opacity-60"
            >
              <RefreshCw
                className={`h-3.5 w-3.5 ${loading ? 'animate-spin' : ''}`}
                aria-hidden="true"
              />
              Refresh
            </button>
          </div>

          <RequestTable
            requests={items}
            loading={loading}
            selectedFilter={selectedFilter}
            selectedCategoryId={selectedCategoryId}
            searchQuery={searchQuery}
            updatingIds={updatingIds}
            onUpdateStatus={handleUpdateStatus}
            totalCount={summary.total}
            isAdmin
          />
        </section>
      </main>
    </div>
  );
}

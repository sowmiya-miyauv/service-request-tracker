import { useEffect } from 'react';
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
import { clearMessages, updateServiceRequestStatus } from '../features/requests/requestsSlice';
import useRequestSearch from '../hooks/useRequestSearch';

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

  const {
    searchInput,
    handleSearchChange,
    handleSearchSubmit,
    handleClearSearch,
    handleStatusChange,
    handleCategoryChange,
    handleRefresh: refreshRequests,
  } = useRequestSearch();

  useEffect(() => {
    dispatch(fetchAdminCategories());
  }, [dispatch]);

  const handleUpdateStatus = (id, status) => {
    dispatch(updateServiceRequestStatus({ id, status }));
  };

  const handleRefresh = () => {
    refreshRequests();
    dispatch(fetchAdminCategories());
  };

  const handleLogout = () => {
    dispatch(logout());
    navigate('/login', { replace: true });
  };

  const hasActiveSearch = Boolean(searchQuery.trim());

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
              onChange={handleStatusChange}
              categories={allCategories}
              selectedCategoryId={selectedCategoryId}
              onCategoryChange={handleCategoryChange}
              searchQuery={searchInput}
              onSearchChange={handleSearchChange}
              onSearchClear={handleClearSearch}
              onSearchSubmit={handleSearchSubmit}
              searchPlaceholder="Search by ticket, title, description, or employee..."
              searchLoading={loading && (hasActiveSearch || Boolean(searchInput.trim()))}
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

          {hasActiveSearch && !loading && items.length > 0 && (
            <div className="flex items-center justify-between border-b border-slate-100 bg-slate-50/70 px-4 py-2 text-xs text-slate-600 sm:px-5">
              <span>
                Showing {items.length} matching {items.length === 1 ? 'request' : 'requests'}.
              </span>
              <button
                type="button"
                onClick={handleClearSearch}
                className="font-medium text-blue-600 hover:text-blue-700"
              >
                Clear search
              </button>
            </div>
          )}

          <RequestTable
            requests={items}
            loading={loading}
            selectedFilter={selectedFilter}
            selectedCategoryId={selectedCategoryId}
            searchQuery={searchQuery}
            onClearSearch={handleClearSearch}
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

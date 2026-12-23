import { useEffect, useState } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import { useNavigate } from 'react-router-dom';
import { CheckCircle2, FolderKanban, Loader2, Pencil, Plus, Power, RefreshCw, X } from 'lucide-react';
import Header from '../components/Header';
import ErrorMessage from '../components/ErrorMessage';
import CategoryFormModal from '../components/CategoryFormModal';
import ConfirmDialog from '../components/ConfirmDialog';
import { logout } from '../features/auth/authSlice';
import {
  clearCategoryMessages,
  clearCategorySaveErrors,
  createCategory,
  fetchAdminCategories,
  toggleCategoryStatus,
  updateCategory,
} from '../features/categories/categoriesSlice';

function formatTimestamp(value) {
  if (!value) return '—';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '—';

  return new Intl.DateTimeFormat(undefined, {
    year: 'numeric',
    month: 'short',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  }).format(date);
}

export default function AdminCategoriesPage() {
  const dispatch = useDispatch();
  const navigate = useNavigate();
  const { user } = useSelector((state) => state.auth);
  const {
    adminItems,
    loadingAdmin,
    saving,
    togglingIds,
    error,
    saveError,
    saveFieldErrors,
    successMessage,
  } = useSelector((state) => state.categories);

  const [modalOpen, setModalOpen] = useState(false);
  const [modalMode, setModalMode] = useState('create');
  const [editingCategory, setEditingCategory] = useState(null);
  const [categoryToDeactivate, setCategoryToDeactivate] = useState(null);

  useEffect(() => {
    dispatch(fetchAdminCategories());
  }, [dispatch]);

  const handleOpenCreate = () => {
    dispatch(clearCategorySaveErrors());
    setEditingCategory(null);
    setModalMode('create');
    setModalOpen(true);
  };

  const handleOpenEdit = (category) => {
    dispatch(clearCategorySaveErrors());
    setEditingCategory(category);
    setModalMode('edit');
    setModalOpen(true);
  };

  const handleCloseModal = () => {
    dispatch(clearCategorySaveErrors());
    setModalOpen(false);
    setEditingCategory(null);
  };

  const handleSaveCategory = async (payload) => {
    const action =
      modalMode === 'edit' && editingCategory
        ? updateCategory({ id: editingCategory.id, payload })
        : createCategory(payload);

    const result = await dispatch(action);
    const succeeded =
      modalMode === 'edit'
        ? updateCategory.fulfilled.match(result)
        : createCategory.fulfilled.match(result);

    if (succeeded) {
      setModalOpen(false);
      setEditingCategory(null);
    }
  };

  const handleToggleClick = (category) => {
    if (category.isActive) {
      setCategoryToDeactivate(category);
    } else {
      dispatch(toggleCategoryStatus({ id: category.id, isActive: true }));
    }
  };

  const handleConfirmDeactivate = async () => {
    if (!categoryToDeactivate) return;
    await dispatch(toggleCategoryStatus({ id: categoryToDeactivate.id, isActive: false }));
    setCategoryToDeactivate(null);
  };

  const handleRefresh = () => {
    dispatch(fetchAdminCategories());
  };

  const handleLogout = () => {
    dispatch(logout());
    navigate('/login', { replace: true });
  };

  return (
    <div className="min-h-screen bg-slate-50">
      <Header
        subtitle="Admin console — manage request categories"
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
              onClick={() => dispatch(clearCategoryMessages())}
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
          onDismiss={() => dispatch(clearCategoryMessages())}
        />

        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <h2 className="text-lg font-semibold text-slate-900">Request Categories</h2>
            <p className="mt-0.5 text-sm text-slate-500">
              Active categories are available to employees when submitting new requests. Deactivating
              a category keeps all historical requests intact.
            </p>
          </div>

          <div className="flex items-center gap-2.5">
            <button
              type="button"
              onClick={handleRefresh}
              disabled={loadingAdmin}
              className="inline-flex items-center gap-1.5 rounded-md border border-slate-300 bg-white px-3 py-2 text-sm font-medium text-slate-700 shadow-sm hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-60"
            >
              <RefreshCw
                className={`h-3.5 w-3.5 ${loadingAdmin ? 'animate-spin' : ''}`}
                aria-hidden="true"
              />
              Refresh
            </button>
            <button
              type="button"
              onClick={handleOpenCreate}
              className="inline-flex items-center gap-2 rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white shadow-sm transition-colors hover:bg-blue-700 focus:outline-none focus:ring-2 focus:ring-blue-500 focus:ring-offset-2"
            >
              <Plus className="h-4 w-4" aria-hidden="true" />
              Add Category
            </button>
          </div>
        </div>

        <section className="rounded-lg border border-slate-200 bg-white shadow-sm">
          {loadingAdmin && adminItems.length === 0 ? (
            <div className="flex flex-col items-center justify-center px-6 py-16 text-slate-500">
              <Loader2 className="h-6 w-6 animate-spin text-blue-600" aria-hidden="true" />
              <p className="mt-3 text-sm">Loading categories...</p>
            </div>
          ) : adminItems.length === 0 ? (
            <div className="flex flex-col items-center justify-center px-6 py-16 text-center">
              <div className="flex h-12 w-12 items-center justify-center rounded-full bg-slate-100 text-slate-400">
                <FolderKanban className="h-6 w-6" aria-hidden="true" />
              </div>
              <h3 className="mt-3 text-sm font-semibold text-slate-900">No categories found</h3>
              <p className="mt-1 max-w-sm text-sm text-slate-500">
                Click &quot;Add Category&quot; to create the first request category.
              </p>
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="min-w-full divide-y divide-slate-200 text-left text-sm">
                <thead className="bg-slate-50">
                  <tr>
                    <th scope="col" className="min-w-[180px] px-4 py-3 font-medium text-slate-600">
                      Name
                    </th>
                    <th scope="col" className="min-w-[260px] px-4 py-3 font-medium text-slate-600">
                      Description
                    </th>
                    <th scope="col" className="whitespace-nowrap px-4 py-3 font-medium text-slate-600">
                      Status
                    </th>
                    <th scope="col" className="whitespace-nowrap px-4 py-3 font-medium text-slate-600">
                      Updated
                    </th>
                    <th
                      scope="col"
                      className="whitespace-nowrap px-4 py-3 text-right font-medium text-slate-600"
                    >
                      Actions
                    </th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-200 bg-white">
                  {adminItems.map((category) => {
                    const isToggling = Boolean(togglingIds[category.id]);

                    return (
                      <tr key={category.id} className="align-top transition-colors hover:bg-slate-50/70">
                        <td className="px-4 py-3.5 font-medium text-slate-900">{category.name}</td>
                        <td className="px-4 py-3.5 text-slate-600">
                          {category.description ? (
                            <p className="line-clamp-2 break-words">{category.description}</p>
                          ) : (
                            <span className="italic text-slate-400">No description</span>
                          )}
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5">
                          <span
                            className={`inline-flex items-center rounded-full px-2.5 py-0.5 text-xs font-medium ring-1 ring-inset ${
                              category.isActive
                                ? 'bg-green-50 text-green-700 ring-green-200'
                                : 'bg-slate-100 text-slate-600 ring-slate-200'
                            }`}
                          >
                            {category.isActive ? 'Active' : 'Inactive'}
                          </span>
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5 text-xs text-slate-500">
                          {formatTimestamp(category.updatedAt)}
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5 text-right">
                          <div className="inline-flex items-center gap-2">
                            <button
                              type="button"
                              onClick={() => handleOpenEdit(category)}
                              disabled={isToggling}
                              className="inline-flex items-center gap-1 rounded-md border border-slate-300 bg-white px-2.5 py-1.5 text-xs font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-50"
                            >
                              <Pencil className="h-3.5 w-3.5" aria-hidden="true" />
                              Edit
                            </button>
                            <button
                              type="button"
                              onClick={() => handleToggleClick(category)}
                              disabled={isToggling}
                              className={`inline-flex items-center gap-1 rounded-md border px-2.5 py-1.5 text-xs font-medium transition-colors disabled:cursor-not-allowed disabled:opacity-60 ${
                                category.isActive
                                  ? 'border-amber-200 bg-amber-50 text-amber-700 hover:bg-amber-100'
                                  : 'border-green-200 bg-green-50 text-green-700 hover:bg-green-100'
                              }`}
                            >
                              {isToggling ? (
                                <Loader2 className="h-3.5 w-3.5 animate-spin" aria-hidden="true" />
                              ) : (
                                <Power className="h-3.5 w-3.5" aria-hidden="true" />
                              )}
                              {category.isActive ? 'Deactivate' : 'Activate'}
                            </button>
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          )}
        </section>
      </main>

      <CategoryFormModal
        isOpen={modalOpen}
        mode={modalMode}
        initialCategory={editingCategory}
        saving={saving}
        serverError={saveError}
        serverFieldErrors={saveFieldErrors}
        onSubmit={handleSaveCategory}
        onClose={handleCloseModal}
      />

      <ConfirmDialog
        isOpen={Boolean(categoryToDeactivate)}
        title="Deactivate category?"
        message={
          categoryToDeactivate
            ? `Are you sure you want to deactivate "${categoryToDeactivate.name}"? Employees will no longer be able to select it for new requests, but existing requests will keep this category.`
            : ''
        }
        confirmLabel="Deactivate"
        loading={
          categoryToDeactivate ? Boolean(togglingIds[categoryToDeactivate.id]) : false
        }
        onConfirm={handleConfirmDeactivate}
        onCancel={() => setCategoryToDeactivate(null)}
      />
    </div>
  );
}

import { useEffect, useState } from 'react';
import { Loader2, X } from 'lucide-react';

const MAX_NAME_LENGTH = 100;
const MAX_DESCRIPTION_LENGTH = 500;

export default function CategoryFormModal({
  isOpen,
  mode = 'create',
  initialCategory = null,
  saving = false,
  serverError = null,
  serverFieldErrors = {},
  onSubmit,
  onClose,
}) {
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [localErrors, setLocalErrors] = useState({});

  useEffect(() => {
    if (isOpen) {
      setName(initialCategory?.name || '');
      setDescription(initialCategory?.description || '');
      setLocalErrors({});
    }
  }, [isOpen, initialCategory]);

  useEffect(() => {
    if (serverFieldErrors && Object.keys(serverFieldErrors).length > 0) {
      setLocalErrors(serverFieldErrors);
    }
  }, [serverFieldErrors]);

  if (!isOpen) return null;

  const isEdit = mode === 'edit';

  const validate = () => {
    const errors = {};
    const trimmedName = name.trim();
    const trimmedDescription = description.trim();

    if (!trimmedName) {
      errors.name = 'Category name is required.';
    } else if (trimmedName.length > MAX_NAME_LENGTH) {
      errors.name = `Category name cannot exceed ${MAX_NAME_LENGTH} characters.`;
    }

    if (trimmedDescription.length > MAX_DESCRIPTION_LENGTH) {
      errors.description = `Description cannot exceed ${MAX_DESCRIPTION_LENGTH} characters.`;
    }

    return errors;
  };

  const handleSubmit = async (event) => {
    event.preventDefault();
    if (saving) return;

    const errors = validate();
    if (Object.keys(errors).length > 0) {
      setLocalErrors(errors);
      return;
    }

    setLocalErrors({});

    await onSubmit({
      name: name.trim(),
      description: description.trim() || null,
    });
  };

  const clearFieldError = (field) => {
    if (localErrors[field]) {
      setLocalErrors((prev) => {
        const next = { ...prev };
        delete next[field];
        return next;
      });
    }
  };

  const fieldErrorMessage = (field) => localErrors[field] || serverFieldErrors?.[field] || null;
  const showGenericServerError =
    serverError && (!serverFieldErrors || Object.keys(serverFieldErrors).length === 0);

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4"
      role="dialog"
      aria-modal="true"
      aria-labelledby="category-modal-title"
    >
      <div className="w-full max-w-lg rounded-lg border border-slate-200 bg-white shadow-xl">
        <div className="flex items-center justify-between border-b border-slate-200 px-5 py-4">
          <div>
            <h2 id="category-modal-title" className="text-base font-semibold text-slate-900">
              {isEdit ? 'Edit Category' : 'Add Category'}
            </h2>
            <p className="mt-0.5 text-xs text-slate-500">
              {isEdit
                ? 'Update the category name or description.'
                : 'Create a new request category available to employees.'}
            </p>
          </div>
          <button
            type="button"
            onClick={onClose}
            disabled={saving}
            aria-label="Close modal"
            className="rounded-md p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-600 disabled:opacity-50"
          >
            <X className="h-4 w-4" aria-hidden="true" />
          </button>
        </div>

        <form onSubmit={handleSubmit} noValidate className="space-y-4 px-5 py-4">
          {showGenericServerError && (
            <div
              role="alert"
              className="rounded-md border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-700"
            >
              {serverError}
            </div>
          )}

          <div>
            <div className="flex items-center justify-between">
              <label htmlFor="category-name" className="block text-sm font-medium text-slate-700">
                Name <span className="text-red-500">*</span>
              </label>
              <span className="text-xs text-slate-400 tabular-nums">
                {name.length} / {MAX_NAME_LENGTH}
              </span>
            </div>
            <input
              id="category-name"
              name="name"
              type="text"
              maxLength={MAX_NAME_LENGTH}
              value={name}
              disabled={saving}
              onChange={(e) => {
                setName(e.target.value);
                clearFieldError('name');
              }}
              placeholder="e.g., Facilities"
              autoFocus
              aria-invalid={Boolean(fieldErrorMessage('name'))}
              className={`mt-1 block w-full rounded-md border px-3 py-2 text-sm shadow-sm placeholder:text-slate-400 focus:outline-none focus:ring-2 disabled:bg-slate-50 ${
                fieldErrorMessage('name')
                  ? 'border-red-300 focus:border-red-500 focus:ring-red-200'
                  : 'border-slate-300 focus:border-blue-500 focus:ring-blue-200'
              }`}
            />
            {fieldErrorMessage('name') && (
              <p className="mt-1 text-xs text-red-600">{fieldErrorMessage('name')}</p>
            )}
          </div>

          <div>
            <div className="flex items-center justify-between">
              <label
                htmlFor="category-description"
                className="block text-sm font-medium text-slate-700"
              >
                Description <span className="text-xs font-normal text-slate-400">(optional)</span>
              </label>
              <span className="text-xs text-slate-400 tabular-nums">
                {description.length} / {MAX_DESCRIPTION_LENGTH}
              </span>
            </div>
            <textarea
              id="category-description"
              name="description"
              rows={3}
              maxLength={MAX_DESCRIPTION_LENGTH}
              value={description}
              disabled={saving}
              onChange={(e) => {
                setDescription(e.target.value);
                clearFieldError('description');
              }}
              placeholder="Describe what types of requests belong in this category..."
              aria-invalid={Boolean(fieldErrorMessage('description'))}
              className={`mt-1 block w-full rounded-md border px-3 py-2 text-sm shadow-sm placeholder:text-slate-400 focus:outline-none focus:ring-2 disabled:bg-slate-50 ${
                fieldErrorMessage('description')
                  ? 'border-red-300 focus:border-red-500 focus:ring-red-200'
                  : 'border-slate-300 focus:border-blue-500 focus:ring-blue-200'
              }`}
            />
            {fieldErrorMessage('description') && (
              <p className="mt-1 text-xs text-red-600">{fieldErrorMessage('description')}</p>
            )}
          </div>

          <div className="flex items-center justify-end gap-2.5 border-t border-slate-100 pt-4">
            <button
              type="button"
              onClick={onClose}
              disabled={saving}
              className="rounded-md border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 shadow-sm hover:bg-slate-50 disabled:opacity-50"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={saving}
              className="inline-flex items-center gap-2 rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white shadow-sm hover:bg-blue-700 focus:outline-none focus:ring-2 focus:ring-blue-500 focus:ring-offset-2 disabled:cursor-not-allowed disabled:bg-blue-400"
            >
              {saving && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />}
              {saving ? 'Saving...' : isEdit ? 'Save Changes' : 'Create Category'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}

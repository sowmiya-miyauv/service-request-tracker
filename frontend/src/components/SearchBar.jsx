import { Loader2, Search, X } from 'lucide-react';

export default function SearchBar({
  value,
  onChange,
  onClear,
  onSubmit,
  placeholder = 'Search service requests...',
  label = 'Search service requests',
  loading = false,
  maxLength = 150,
}) {
  const handleKeyDown = (event) => {
    if (event.key === 'Enter') {
      event.preventDefault();
      onSubmit?.(value);
    }
  };

  return (
    <div className="relative flex-1 min-w-[240px] sm:flex-initial sm:w-80">
      <label htmlFor="request-search-input" className="sr-only">
        {label}
      </label>
      <Search
        className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400"
        aria-hidden="true"
      />
      <input
        id="request-search-input"
        type="text"
        value={value}
        maxLength={maxLength}
        onChange={(e) => onChange(e.target.value)}
        onKeyDown={handleKeyDown}
        placeholder={placeholder}
        aria-label={label}
        className="w-full rounded-md border border-slate-300 bg-white py-1.5 pl-9 pr-14 text-sm text-slate-700 shadow-sm placeholder:text-slate-400 focus:border-blue-500 focus:outline-none focus:ring-2 focus:ring-blue-200"
      />
      <div className="absolute right-2 top-1/2 flex -translate-y-1/2 items-center gap-1">
        {loading && (
          <Loader2
            className="h-3.5 w-3.5 animate-spin text-blue-600"
            aria-label="Searching requests"
          />
        )}
        {value && (
          <button
            type="button"
            onClick={onClear}
            aria-label="Clear search"
            className="rounded p-0.5 text-slate-400 hover:bg-slate-100 hover:text-slate-600"
          >
            <X className="h-3.5 w-3.5" aria-hidden="true" />
          </button>
        )}
      </div>
    </div>
  );
}


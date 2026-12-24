import { useCallback, useEffect, useRef, useState } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import { clearMessages, fetchRequests } from '../features/requests/requestsSlice';

const DEBOUNCE_DELAY_MS = 400;

export default function useRequestSearch() {
  const dispatch = useDispatch();
  const { selectedFilter, selectedCategoryId, searchQuery } = useSelector((state) => state.requests);

  const [searchInput, setSearchInput] = useState(searchQuery);
  const timerRef = useRef(null);
  const activeFetchPromiseRef = useRef(null);
  const isInitialMountRef = useRef(true);

  const clearPendingDebounce = useCallback(() => {
    if (timerRef.current) {
      clearTimeout(timerRef.current);
      timerRef.current = null;
    }
  }, []);

  const executeFetch = useCallback(
    ({ status, categoryId, search }) => {
      clearPendingDebounce();
      if (activeFetchPromiseRef.current?.abort) {
        activeFetchPromiseRef.current.abort();
      }
      const promise = dispatch(fetchRequests({ status, categoryId, search }));
      activeFetchPromiseRef.current = promise;
      return promise;
    },
    [clearPendingDebounce, dispatch],
  );

  // Trigger initial load on mount and abort pending timers/requests on unmount.
  useEffect(() => {
    executeFetch({ status: 'All', categoryId: 'All', search: '' });

    return () => {
      clearPendingDebounce();
      if (activeFetchPromiseRef.current?.abort) {
        activeFetchPromiseRef.current.abort();
      }
    };
  }, [clearPendingDebounce, executeFetch]);

  // Debounce backend search whenever searchInput changes after initial mount.
  useEffect(() => {
    if (isInitialMountRef.current) {
      isInitialMountRef.current = false;
      return undefined;
    }

    const trimmed = searchInput.trim();
    if (trimmed === searchQuery) {
      return undefined;
    }

    clearPendingDebounce();
    timerRef.current = setTimeout(() => {
      executeFetch({
        status: selectedFilter,
        categoryId: selectedCategoryId,
        search: trimmed,
      });
    }, DEBOUNCE_DELAY_MS);

    return () => {
      clearPendingDebounce();
    };
  }, [searchInput, searchQuery, selectedFilter, selectedCategoryId, clearPendingDebounce, executeFetch]);

  const handleSearchChange = useCallback((nextValue) => {
    setSearchInput(nextValue);
  }, []);

  const handleSearchSubmit = useCallback(
    (submittedValue) => {
      const target = (submittedValue ?? searchInput).trim();
      dispatch(clearMessages());
      executeFetch({
        status: selectedFilter,
        categoryId: selectedCategoryId,
        search: target,
      });
    },
    [dispatch, executeFetch, searchInput, selectedCategoryId, selectedFilter],
  );

  const handleClearSearch = useCallback(() => {
    setSearchInput('');
    dispatch(clearMessages());
    executeFetch({
      status: selectedFilter,
      categoryId: selectedCategoryId,
      search: '',
    });
  }, [dispatch, executeFetch, selectedCategoryId, selectedFilter]);

  const handleStatusChange = useCallback(
    (nextStatus) => {
      dispatch(clearMessages());
      executeFetch({
        status: nextStatus,
        categoryId: selectedCategoryId,
        search: searchInput.trim(),
      });
    },
    [dispatch, executeFetch, searchInput, selectedCategoryId],
  );

  const handleCategoryChange = useCallback(
    (nextCategoryId) => {
      dispatch(clearMessages());
      executeFetch({
        status: selectedFilter,
        categoryId: nextCategoryId,
        search: searchInput.trim(),
      });
    },
    [dispatch, executeFetch, searchInput, selectedFilter],
  );

  const handleRefresh = useCallback(() => {
    executeFetch({
      status: selectedFilter,
      categoryId: selectedCategoryId,
      search: searchInput.trim(),
    });
  }, [executeFetch, searchInput, selectedCategoryId, selectedFilter]);

  return {
    searchInput,
    handleSearchChange,
    handleSearchSubmit,
    handleClearSearch,
    handleStatusChange,
    handleCategoryChange,
    handleRefresh,
  };
}


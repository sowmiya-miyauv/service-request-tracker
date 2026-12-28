import { act, fireEvent, render, screen } from '@testing-library/react';
import { configureStore } from '@reduxjs/toolkit';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import authReducer from '../features/auth/authSlice';
import categoriesReducer from '../features/categories/categoriesSlice';
import requestsReducer from '../features/requests/requestsSlice';
import SearchBar from '../components/SearchBar';
import EmployeeDashboard from '../pages/EmployeeDashboard';
import AdminDashboard from '../pages/AdminDashboard';
import * as requestApi from '../services/requestApi';
import * as categoryApi from '../services/categoryApi';

vi.mock('../services/requestApi', async () => {
  const actual = await vi.importActual('../services/requestApi');
  return {
    ...actual,
    getRequests: vi.fn(),
    createRequest: vi.fn(),
    updateRequestStatus: vi.fn(),
  };
});

vi.mock('../services/categoryApi', async () => {
  const actual = await vi.importActual('../services/categoryApi');
  return {
    ...actual,
    getActiveCategories: vi.fn(),
    getAllCategoriesAdmin: vi.fn(),
  };
});

function createTestStore(role = 'Employee') {
  return configureStore({
    reducer: {
      auth: authReducer,
      categories: categoriesReducer,
      requests: requestsReducer,
    },
    preloadedState: {
      auth: {
        user: {
          id: 'user-1',
          fullName: role === 'Admin' ? 'System Administrator' : 'Rajesh Kumar',
          email: role === 'Admin' ? 'admin@example.com' : 'kumar@example.com',
          role,
        },
        token: 'fake-token',
        initialized: true,
        loading: false,
        error: null,
        fieldErrors: {},
        sessionMessage: null,
      },
    },
  });
}

function renderWithStore(ui, role = 'Employee') {
  const store = createTestStore(role);
  return {
    store,
    ...render(
      <Provider store={store}>
        <MemoryRouter>{ui}</MemoryRouter>
      </Provider>,
    ),
  };
}

const SAMPLE_REQUESTS = [
  {
    id: 1,
    ticketNumber: 'SR-2026-0001',
    title: 'Broken laptop screen',
    description: 'Blank screen.',
    priority: 'High',
    status: 'Open',
    categoryId: 1,
    categoryName: 'Hardware',
    createdByUserId: 'user-1',
    createdByName: 'Rajesh Kumar',
    createdByEmail: 'kumar@example.com',
    createdAt: '2026-12-23T10:00:00Z',
    updatedAt: '2026-12-23T10:00:00Z',
  },
  {
    id: 2,
    ticketNumber: 'SR-2026-0002',
    title: 'Office network down',
    description: 'Wi-Fi offline.',
    priority: 'Medium',
    status: 'InProgress',
    categoryId: 3,
    categoryName: 'Network',
    createdByUserId: 'user-2',
    createdByName: 'Priya Sharma',
    createdByEmail: 'priya@example.com',
    createdAt: '2026-12-23T09:00:00Z',
    updatedAt: '2026-12-23T09:30:00Z',
  },
];

describe('SearchBar and Dashboard Search', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.clearAllMocks();
    categoryApi.getActiveCategories.mockResolvedValue([
      { id: 1, name: 'Hardware', isActive: true },
      { id: 3, name: 'Network', isActive: true },
    ]);
    categoryApi.getAllCategoriesAdmin.mockResolvedValue([
      { id: 1, name: 'Hardware', isActive: true },
      { id: 3, name: 'Network', isActive: true },
    ]);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('renders SearchBar with clear button and Enter submit', () => {
    const onChange = vi.fn();
    const onClear = vi.fn();
    const onSubmit = vi.fn();

    render(
      <SearchBar
        value="laptop"
        onChange={onChange}
        onClear={onClear}
        onSubmit={onSubmit}
        placeholder="Search by ticket, title, or description..."
        loading
      />,
    );

    const input = screen.getByPlaceholderText('Search by ticket, title, or description...');
    expect(input).toHaveValue('laptop');
    expect(screen.getByLabelText('Searching requests')).toBeInTheDocument();

    fireEvent.keyDown(input, { key: 'Enter', code: 'Enter' });
    expect(onSubmit).toHaveBeenCalledWith('laptop');

    fireEvent.click(screen.getByRole('button', { name: 'Clear search' }));
    expect(onClear).toHaveBeenCalledTimes(1);
  });

  it('debounces typing for 400ms and avoids firing on every keystroke', async () => {
    requestApi.getRequests.mockResolvedValue(SAMPLE_REQUESTS);

    renderWithStore(<EmployeeDashboard />, 'Employee');
    await act(async () => {
      await Promise.resolve();
    });

    expect(requestApi.getRequests).toHaveBeenCalledTimes(1);

    const input = screen.getByPlaceholderText('Search by ticket, title, or description...');
    fireEvent.change(input, { target: { value: 'l' } });
    fireEvent.change(input, { target: { value: 'la' } });
    fireEvent.change(input, { target: { value: 'laptop' } });

    // Before 400ms elapses, no search request should be sent.
    await act(async () => {
      vi.advanceTimersByTime(350);
    });
    expect(requestApi.getRequests).toHaveBeenCalledTimes(1);

    // After 400ms, one search request + summary request fires.
    requestApi.getRequests.mockResolvedValueOnce([SAMPLE_REQUESTS[0]]).mockResolvedValueOnce(SAMPLE_REQUESTS);
    await act(async () => {
      vi.advanceTimersByTime(60);
      await Promise.resolve();
    });

    expect(requestApi.getRequests).toHaveBeenCalledWith(
      { status: 'All', categoryId: 'All', search: 'laptop' },
      expect.objectContaining({ signal: expect.any(AbortSignal) }),
    );
    expect(screen.getByText('Showing 1 matching request.')).toBeInTheDocument();
  });

  it('preserves active status filter when clearing search from empty state', async () => {
    requestApi.getRequests.mockResolvedValue(SAMPLE_REQUESTS);

    renderWithStore(<AdminDashboard />, 'Admin');
    await act(async () => {
      await Promise.resolve();
    });

    // Switch status filter to Open
    requestApi.getRequests
      .mockResolvedValueOnce([SAMPLE_REQUESTS[0]])
      .mockResolvedValueOnce(SAMPLE_REQUESTS);
    fireEvent.click(screen.getByRole('tab', { name: 'Open' }));
    await act(async () => {
      await Promise.resolve();
    });

    // Enter a search that yields 0 matches
    requestApi.getRequests.mockResolvedValueOnce([]).mockResolvedValueOnce(SAMPLE_REQUESTS);
    const input = screen.getByPlaceholderText('Search by ticket, title, description, or employee...');
    fireEvent.change(input, { target: { value: 'nonexistent' } });
    fireEvent.keyDown(input, { key: 'Enter', code: 'Enter' });

    await act(async () => {
      await Promise.resolve();
    });

    expect(screen.getByText('No service requests match your search.')).toBeInTheDocument();

    // Clear search button from empty state preserves Open status filter
    requestApi.getRequests
      .mockResolvedValueOnce([SAMPLE_REQUESTS[0]])
      .mockResolvedValueOnce(SAMPLE_REQUESTS);
    const clearButtons = screen.getAllByRole('button', { name: 'Clear search' });
    fireEvent.click(clearButtons[clearButtons.length - 1]);

    await act(async () => {
      await Promise.resolve();
    });

    expect(input).toHaveValue('');
    // The filtered call before summary refresh must have preserved status: 'Open'
    expect(requestApi.getRequests).toHaveBeenCalledWith(
      { status: 'Open', categoryId: 'All', search: '' },
      expect.any(Object),
    );
  });

  it('prevents stale responses from overwriting newer search results', async () => {
    requestApi.getRequests.mockResolvedValueOnce(SAMPLE_REQUESTS);

    renderWithStore(<EmployeeDashboard />, 'Employee');
    await act(async () => {
      await Promise.resolve();
    });

    let resolveFirstFiltered;
    let resolveFirstSummary;
    const firstFilteredPromise = new Promise((resolve) => {
      resolveFirstFiltered = resolve;
    });
    const firstSummaryPromise = new Promise((resolve) => {
      resolveFirstSummary = resolve;
    });

    let abortedSignalFirst = null;
    requestApi.getRequests.mockImplementation((filters, options) => {
      if (filters.search === 'old') {
        abortedSignalFirst = options.signal;
        return firstFilteredPromise;
      }
      if (filters.search === '' && abortedSignalFirst === options.signal) {
        return firstSummaryPromise;
      }
      if (filters.search === 'network') {
        return Promise.resolve([SAMPLE_REQUESTS[1]]);
      }
      return Promise.resolve(SAMPLE_REQUESTS);
    });

    const input = screen.getByPlaceholderText('Search by ticket, title, or description...');

    // Trigger first slow search immediately via Enter and allow it to enter flight
    fireEvent.change(input, { target: { value: 'old' } });
    fireEvent.keyDown(input, { key: 'Enter', code: 'Enter' });
    await act(async () => {
      await Promise.resolve();
    });

    // Trigger newer search immediately via Enter before first resolves
    fireEvent.change(input, { target: { value: 'network' } });
    fireEvent.keyDown(input, { key: 'Enter', code: 'Enter' });

    await act(async () => {
      await Promise.resolve();
    });

    // First request's AbortSignal must have been aborted
    expect(abortedSignalFirst?.aborted).toBe(true);
    expect(screen.getByText('Office network down')).toBeInTheDocument();

    // Even if the stale promise resolves late with old data, it must NOT overwrite newer results
    await act(async () => {
      resolveFirstFiltered([SAMPLE_REQUESTS[0]]);
      resolveFirstSummary(SAMPLE_REQUESTS);
      await Promise.resolve();
    });

    expect(screen.getByText('Office network down')).toBeInTheDocument();
    expect(screen.queryByText('Broken laptop screen')).not.toBeInTheDocument();
  });
});

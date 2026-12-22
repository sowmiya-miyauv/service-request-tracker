import { createAsyncThunk, createSlice } from '@reduxjs/toolkit';
import {
  createRequest as createRequestApi,
  extractApiError,
  getRequests as getRequestsApi,
  updateRequestStatus as updateRequestStatusApi,
} from '../../services/requestApi';
import { expireSession, logout } from '../auth/authSlice';

function computeSummary(allRequests) {
  return allRequests.reduce(
    (acc, item) => {
      acc.total += 1;
      if (item.status === 'Open') acc.open += 1;
      else if (item.status === 'InProgress') acc.inProgress += 1;
      else if (item.status === 'Resolved') acc.resolved += 1;
      return acc;
    },
    { total: 0, open: 0, inProgress: 0, resolved: 0 },
  );
}

export const fetchRequests = createAsyncThunk(
  'requests/fetchRequests',
  async (statusFilter, { getState, rejectWithValue }) => {
    const activeFilter = statusFilter ?? getState().requests.selectedFilter;

    try {
      const items = await getRequestsApi(activeFilter);
      // Keep summary counts accurate across all requests regardless of the active filter.
      const allItems = activeFilter === 'All' ? items : await getRequestsApi('All');

      return {
        items,
        summary: computeSummary(allItems),
        filter: activeFilter,
      };
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Failed to load service requests.'));
    }
  },
);

export const createServiceRequest = createAsyncThunk(
  'requests/createServiceRequest',
  async (payload, { dispatch, getState, rejectWithValue }) => {
    try {
      const created = await createRequestApi(payload);
      const activeFilter = getState().requests.selectedFilter;
      await dispatch(fetchRequests(activeFilter));
      return created;
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Failed to create service request.'));
    }
  },
);

export const updateServiceRequestStatus = createAsyncThunk(
  'requests/updateServiceRequestStatus',
  async ({ id, status }, { dispatch, getState, rejectWithValue }) => {
    try {
      const updated = await updateRequestStatusApi(id, status);
      const activeFilter = getState().requests.selectedFilter;
      await dispatch(fetchRequests(activeFilter));
      return updated;
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Failed to update request status.'));
    }
  },
);

const initialState = {
  items: [],
  summary: {
    total: 0,
    open: 0,
    inProgress: 0,
    resolved: 0,
  },
  selectedFilter: 'All',
  loading: false,
  creating: false,
  updatingIds: {},
  error: null,
  createError: null,
  createFieldErrors: {},
  successMessage: null,
};

const requestsSlice = createSlice({
  name: 'requests',
  initialState,
  reducers: {
    setSelectedFilter(state, action) {
      state.selectedFilter = action.payload;
    },
    clearMessages(state) {
      state.error = null;
      state.successMessage = null;
    },
    clearCreateErrors(state) {
      state.createError = null;
      state.createFieldErrors = {};
    },
  },
  extraReducers: (builder) => {
    builder
      .addCase(fetchRequests.pending, (state) => {
        state.loading = true;
        state.error = null;
      })
      .addCase(fetchRequests.fulfilled, (state, action) => {
        state.loading = false;
        state.items = action.payload.items;
        state.summary = action.payload.summary;
        state.selectedFilter = action.payload.filter;
      })
      .addCase(fetchRequests.rejected, (state, action) => {
        state.loading = false;
        state.error = action.payload?.message || 'Failed to load service requests.';
      })
      .addCase(createServiceRequest.pending, (state) => {
        state.creating = true;
        state.createError = null;
        state.createFieldErrors = {};
        state.error = null;
        state.successMessage = null;
      })
      .addCase(createServiceRequest.fulfilled, (state, action) => {
        state.creating = false;
        state.successMessage = `Request #${action.payload.id} ("${action.payload.title}") was created with status Open.`;
      })
      .addCase(createServiceRequest.rejected, (state, action) => {
        state.creating = false;
        state.createError = action.payload?.message || 'Failed to create service request.';
        state.createFieldErrors = action.payload?.fieldErrors || {};
      })
      .addCase(updateServiceRequestStatus.pending, (state, action) => {
        state.updatingIds[action.meta.arg.id] = true;
        state.error = null;
        state.successMessage = null;
      })
      .addCase(updateServiceRequestStatus.fulfilled, (state, action) => {
        delete state.updatingIds[action.meta.arg.id];
        const statusLabel =
          action.payload.status === 'InProgress' ? 'In Progress' : action.payload.status;
        state.successMessage = `Request #${action.payload.id} moved to ${statusLabel}.`;
      })
      .addCase(updateServiceRequestStatus.rejected, (state, action) => {
        delete state.updatingIds[action.meta.arg.id];
        state.error = action.payload?.message || 'Failed to update request status.';
      })
      .addCase(logout, () => initialState)
      .addCase(expireSession, () => initialState);
  },
});

export const { setSelectedFilter, clearMessages, clearCreateErrors } = requestsSlice.actions;
export default requestsSlice.reducer;

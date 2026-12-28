import axios from 'axios';
import { createAsyncThunk, createSlice } from '@reduxjs/toolkit';
import {
  addRequestComment as addRequestCommentApi,
  createRequest as createRequestApi,
  extractApiError,
  getRequestComments as getRequestCommentsApi,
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

function extractHistoricalCategories(allRequests) {
  const seen = new Map();
  for (const item of allRequests) {
    if (item.categoryId && item.categoryName && !seen.has(item.categoryId)) {
      seen.set(item.categoryId, { id: item.categoryId, name: item.categoryName });
    }
  }
  return Array.from(seen.values());
}

export const fetchRequests = createAsyncThunk(
  'requests/fetchRequests',
  async (filters, { getState, rejectWithValue, signal }) => {
    const state = getState().requests;
    const activeStatus =
      typeof filters === 'string'
        ? filters
        : filters?.status ?? state.selectedFilter;
    const activeCategoryId =
      typeof filters === 'object' && filters !== null && 'categoryId' in filters
        ? filters.categoryId
        : state.selectedCategoryId;
    const activeSearch =
      typeof filters === 'object' && filters !== null && 'search' in filters
        ? filters.search
        : state.searchQuery;

    const trimmedSearch = typeof activeSearch === 'string' ? activeSearch.trim() : '';
    const isUnfiltered =
      activeStatus === 'All' && activeCategoryId === 'All' && trimmedSearch === '';

    try {
      const items = await getRequestsApi(
        {
          status: activeStatus,
          categoryId: activeCategoryId,
          search: trimmedSearch,
        },
        { signal },
      );
      // Keep summary counts and historical category references accurate across all visible requests.
      const allItems = isUnfiltered
        ? items
        : await getRequestsApi({ status: 'All', categoryId: 'All', search: '' }, { signal });

      return {
        items,
        summary: computeSummary(allItems),
        historicalCategories: extractHistoricalCategories(allItems),
        filter: activeStatus,
        categoryId: activeCategoryId,
        search: trimmedSearch,
      };
    } catch (error) {
      if (axios.isCancel(error) || error?.name === 'AbortError' || signal.aborted) {
        return rejectWithValue({ aborted: true });
      }
      return rejectWithValue(extractApiError(error, 'Failed to load service requests.'));
    }
  },
);

export const createServiceRequest = createAsyncThunk(
  'requests/createServiceRequest',
  async (payload, { dispatch, getState, rejectWithValue }) => {
    try {
      const created = await createRequestApi(payload);
      const { selectedFilter, selectedCategoryId, searchQuery } = getState().requests;
      await dispatch(
        fetchRequests({
          status: selectedFilter,
          categoryId: selectedCategoryId,
          search: searchQuery,
        }),
      );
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
      const { selectedFilter, selectedCategoryId, searchQuery } = getState().requests;
      await dispatch(
        fetchRequests({
          status: selectedFilter,
          categoryId: selectedCategoryId,
          search: searchQuery,
        }),
      );
      return updated;
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Failed to update request status.'));
    }
  },
);

export const fetchRequestComments = createAsyncThunk(
  'requests/fetchRequestComments',
  async (requestId, { rejectWithValue }) => {
    try {
      const comments = await getRequestCommentsApi(requestId);
      return { requestId: String(requestId), comments };
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Failed to load comments.'));
    }
  },
);

export const addRequestComment = createAsyncThunk(
  'requests/addRequestComment',
  async ({ requestId, content }, { rejectWithValue }) => {
    try {
      const comment = await addRequestCommentApi(requestId, content);
      return { requestId: String(requestId), comment };
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Failed to post comment.'));
    }
  },
);

const initialState = {
  items: [],
  historicalCategories: [],
  summary: {
    total: 0,
    open: 0,
    inProgress: 0,
    resolved: 0,
  },
  selectedFilter: 'All',
  selectedCategoryId: 'All',
  searchQuery: '',
  activeFetchRequestId: null,
  loading: false,
  creating: false,
  updatingIds: {},
  error: null,
  createError: null,
  createFieldErrors: {},
  successMessage: null,
  comments: [],
  commentsRequestId: null,
  commentsLoading: false,
  commentsError: null,
  addingComment: false,
  commentSubmitError: null,
  commentFieldErrors: {},
};

const requestsSlice = createSlice({
  name: 'requests',
  initialState,
  reducers: {
    setSelectedFilter(state, action) {
      state.selectedFilter = action.payload;
    },
    setSelectedCategoryId(state, action) {
      state.selectedCategoryId = action.payload;
    },
    setSearchQuery(state, action) {
      state.searchQuery = action.payload;
    },
    clearMessages(state) {
      state.error = null;
      state.successMessage = null;
    },
    clearCreateErrors(state) {
      state.createError = null;
      state.createFieldErrors = {};
    },
    clearComments(state) {
      state.comments = [];
      state.commentsRequestId = null;
      state.commentsLoading = false;
      state.commentsError = null;
      state.addingComment = false;
      state.commentSubmitError = null;
      state.commentFieldErrors = {};
    },
    clearCommentErrors(state) {
      state.commentSubmitError = null;
      state.commentFieldErrors = {};
    },
  },
  extraReducers: (builder) => {
    builder
      .addCase(fetchRequests.pending, (state, action) => {
        state.loading = true;
        state.error = null;
        state.activeFetchRequestId = action.meta.requestId;
      })
      .addCase(fetchRequests.fulfilled, (state, action) => {
        // Ignore stale responses that completed out of order after a newer request started.
        if (state.activeFetchRequestId && state.activeFetchRequestId !== action.meta.requestId) {
          return;
        }
        state.loading = false;
        state.activeFetchRequestId = null;
        state.items = action.payload.items;
        state.summary = action.payload.summary;
        state.historicalCategories = action.payload.historicalCategories;
        state.selectedFilter = action.payload.filter;
        state.selectedCategoryId = action.payload.categoryId;
        state.searchQuery = action.payload.search;
      })
      .addCase(fetchRequests.rejected, (state, action) => {
        if (
          action.meta.aborted ||
          action.payload?.aborted ||
          (state.activeFetchRequestId && state.activeFetchRequestId !== action.meta.requestId)
        ) {
          if (state.activeFetchRequestId === action.meta.requestId) {
            state.loading = false;
            state.activeFetchRequestId = null;
          }
          return;
        }
        state.loading = false;
        state.activeFetchRequestId = null;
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
        state.successMessage = `Your service request ${action.payload.ticketNumber} has been created successfully.`;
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
        state.successMessage = `Request ${action.payload.ticketNumber} moved to ${statusLabel}.`;
      })
      .addCase(updateServiceRequestStatus.rejected, (state, action) => {
        delete state.updatingIds[action.meta.arg.id];
        state.error = action.payload?.message || 'Failed to update request status.';
      })
      .addCase(fetchRequestComments.pending, (state, action) => {
        state.commentsLoading = true;
        state.commentsError = null;
        state.commentsRequestId = String(action.meta.arg);
      })
      .addCase(fetchRequestComments.fulfilled, (state, action) => {
        if (state.commentsRequestId !== action.payload.requestId) {
          return;
        }
        state.commentsLoading = false;
        state.comments = action.payload.comments;
      })
      .addCase(fetchRequestComments.rejected, (state, action) => {
        if (state.commentsRequestId !== String(action.meta.arg)) {
          return;
        }
        state.commentsLoading = false;
        state.commentsError = action.payload?.message || 'Failed to load comments.';
      })
      .addCase(addRequestComment.pending, (state) => {
        state.addingComment = true;
        state.commentSubmitError = null;
        state.commentFieldErrors = {};
      })
      .addCase(addRequestComment.fulfilled, (state, action) => {
        state.addingComment = false;
        if (state.commentsRequestId === action.payload.requestId) {
          state.comments.push(action.payload.comment);
        }
      })
      .addCase(addRequestComment.rejected, (state, action) => {
        state.addingComment = false;
        state.commentSubmitError = action.payload?.message || 'Failed to post comment.';
        state.commentFieldErrors = action.payload?.fieldErrors || {};
      })
      .addCase(logout, () => initialState)
      .addCase(expireSession, () => initialState);
  },
});

export const {
  setSelectedFilter,
  setSelectedCategoryId,
  setSearchQuery,
  clearMessages,
  clearCreateErrors,
  clearComments,
  clearCommentErrors,
} = requestsSlice.actions;
export default requestsSlice.reducer;

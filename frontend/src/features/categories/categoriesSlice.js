import { createAsyncThunk, createSlice } from '@reduxjs/toolkit';
import {
  createCategory as createCategoryApi,
  extractApiError,
  getActiveCategories as getActiveCategoriesApi,
  getAllCategoriesAdmin as getAllCategoriesAdminApi,
  updateCategory as updateCategoryApi,
  updateCategoryStatus as updateCategoryStatusApi,
} from '../../services/categoryApi';
import { expireSession, logout } from '../auth/authSlice';

export const fetchActiveCategories = createAsyncThunk(
  'categories/fetchActiveCategories',
  async (_, { rejectWithValue }) => {
    try {
      return await getActiveCategoriesApi();
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Failed to load request categories.'));
    }
  },
);

export const fetchAdminCategories = createAsyncThunk(
  'categories/fetchAdminCategories',
  async (_, { rejectWithValue }) => {
    try {
      return await getAllCategoriesAdminApi();
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Failed to load categories.'));
    }
  },
);

export const createCategory = createAsyncThunk(
  'categories/createCategory',
  async (payload, { dispatch, rejectWithValue }) => {
    try {
      const created = await createCategoryApi(payload);
      await dispatch(fetchAdminCategories());
      await dispatch(fetchActiveCategories());
      return created;
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Failed to create category.'));
    }
  },
);

export const updateCategory = createAsyncThunk(
  'categories/updateCategory',
  async ({ id, payload }, { dispatch, rejectWithValue }) => {
    try {
      const updated = await updateCategoryApi(id, payload);
      await dispatch(fetchAdminCategories());
      await dispatch(fetchActiveCategories());
      return updated;
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Failed to update category.'));
    }
  },
);

export const toggleCategoryStatus = createAsyncThunk(
  'categories/toggleCategoryStatus',
  async ({ id, isActive }, { dispatch, rejectWithValue }) => {
    try {
      const updated = await updateCategoryStatusApi(id, isActive);
      await dispatch(fetchAdminCategories());
      await dispatch(fetchActiveCategories());
      return updated;
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Failed to update category status.'));
    }
  },
);

const initialState = {
  activeItems: [],
  adminItems: [],
  loadingActive: false,
  loadingAdmin: false,
  saving: false,
  togglingIds: {},
  activeError: null,
  error: null,
  saveError: null,
  saveFieldErrors: {},
  successMessage: null,
};

const categoriesSlice = createSlice({
  name: 'categories',
  initialState,
  reducers: {
    clearCategoryMessages(state) {
      state.error = null;
      state.successMessage = null;
    },
    clearCategorySaveErrors(state) {
      state.saveError = null;
      state.saveFieldErrors = {};
    },
  },
  extraReducers: (builder) => {
    builder
      .addCase(fetchActiveCategories.pending, (state) => {
        state.loadingActive = true;
        state.activeError = null;
      })
      .addCase(fetchActiveCategories.fulfilled, (state, action) => {
        state.loadingActive = false;
        state.activeItems = action.payload;
      })
      .addCase(fetchActiveCategories.rejected, (state, action) => {
        state.loadingActive = false;
        state.activeError = action.payload?.message || 'Failed to load request categories.';
      })
      .addCase(fetchAdminCategories.pending, (state) => {
        state.loadingAdmin = true;
        state.error = null;
      })
      .addCase(fetchAdminCategories.fulfilled, (state, action) => {
        state.loadingAdmin = false;
        state.adminItems = action.payload;
      })
      .addCase(fetchAdminCategories.rejected, (state, action) => {
        state.loadingAdmin = false;
        state.error = action.payload?.message || 'Failed to load categories.';
      })
      .addCase(createCategory.pending, (state) => {
        state.saving = true;
        state.saveError = null;
        state.saveFieldErrors = {};
        state.error = null;
        state.successMessage = null;
      })
      .addCase(createCategory.fulfilled, (state, action) => {
        state.saving = false;
        state.successMessage = `Category "${action.payload.name}" was created.`;
      })
      .addCase(createCategory.rejected, (state, action) => {
        state.saving = false;
        state.saveError = action.payload?.message || 'Failed to create category.';
        state.saveFieldErrors = action.payload?.fieldErrors || {};
      })
      .addCase(updateCategory.pending, (state) => {
        state.saving = true;
        state.saveError = null;
        state.saveFieldErrors = {};
        state.error = null;
        state.successMessage = null;
      })
      .addCase(updateCategory.fulfilled, (state, action) => {
        state.saving = false;
        state.successMessage = `Category "${action.payload.name}" was updated.`;
      })
      .addCase(updateCategory.rejected, (state, action) => {
        state.saving = false;
        state.saveError = action.payload?.message || 'Failed to update category.';
        state.saveFieldErrors = action.payload?.fieldErrors || {};
      })
      .addCase(toggleCategoryStatus.pending, (state, action) => {
        state.togglingIds[action.meta.arg.id] = true;
        state.error = null;
        state.successMessage = null;
      })
      .addCase(toggleCategoryStatus.fulfilled, (state, action) => {
        delete state.togglingIds[action.meta.arg.id];
        const statusLabel = action.payload.isActive ? 'activated' : 'deactivated';
        state.successMessage = `Category "${action.payload.name}" was ${statusLabel}.`;
      })
      .addCase(toggleCategoryStatus.rejected, (state, action) => {
        delete state.togglingIds[action.meta.arg.id];
        state.error = action.payload?.message || 'Failed to update category status.';
      })
      .addCase(logout, () => initialState)
      .addCase(expireSession, () => initialState);
  },
});

export const { clearCategoryMessages, clearCategorySaveErrors } = categoriesSlice.actions;
export default categoriesSlice.reducer;

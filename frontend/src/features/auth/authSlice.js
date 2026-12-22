import { createAsyncThunk, createSlice } from '@reduxjs/toolkit';
import { extractApiError, TOKEN_STORAGE_KEY } from '../../services/apiClient';
import {
  getCurrentUser as getCurrentUserApi,
  login as loginApi,
  register as registerApi,
} from '../../services/authApi';

function saveToken(token) {
  localStorage.setItem(TOKEN_STORAGE_KEY, token);
}

function clearToken() {
  localStorage.removeItem(TOKEN_STORAGE_KEY);
}

export const restoreSession = createAsyncThunk(
  'auth/restoreSession',
  async (_, { rejectWithValue }) => {
    const token = localStorage.getItem(TOKEN_STORAGE_KEY);
    if (!token) {
      return null;
    }

    try {
      const user = await getCurrentUserApi();
      return { token, user };
    } catch (error) {
      clearToken();
      return rejectWithValue(
        extractApiError(error, 'Your session has expired. Please sign in again.'),
      );
    }
  },
);

export const loginUser = createAsyncThunk(
  'auth/loginUser',
  async (credentials, { rejectWithValue }) => {
    try {
      const data = await loginApi(credentials);
      saveToken(data.accessToken);
      return data;
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Invalid email or password.'));
    }
  },
);

export const registerUser = createAsyncThunk(
  'auth/registerUser',
  async (payload, { rejectWithValue }) => {
    try {
      const data = await registerApi(payload);
      saveToken(data.accessToken);
      return data;
    } catch (error) {
      return rejectWithValue(extractApiError(error, 'Unable to create your account.'));
    }
  },
);

const initialState = {
  user: null,
  token: localStorage.getItem(TOKEN_STORAGE_KEY),
  initialized: false,
  loading: false,
  error: null,
  fieldErrors: {},
  sessionMessage: null,
};

const authSlice = createSlice({
  name: 'auth',
  initialState,
  reducers: {
    logout(state) {
      clearToken();
      state.user = null;
      state.token = null;
      state.error = null;
      state.fieldErrors = {};
      state.sessionMessage = null;
    },
    expireSession(state, action) {
      clearToken();
      state.user = null;
      state.token = null;
      state.initialized = true;
      state.sessionMessage =
        action.payload || 'Your session has expired. Please sign in again.';
    },
    clearAuthErrors(state) {
      state.error = null;
      state.fieldErrors = {};
    },
    clearSessionMessage(state) {
      state.sessionMessage = null;
    },
  },
  extraReducers: (builder) => {
    builder
      .addCase(restoreSession.pending, (state) => {
        state.loading = true;
      })
      .addCase(restoreSession.fulfilled, (state, action) => {
        state.loading = false;
        state.initialized = true;
        if (action.payload) {
          state.token = action.payload.token;
          state.user = action.payload.user;
        } else {
          state.token = null;
          state.user = null;
        }
      })
      .addCase(restoreSession.rejected, (state, action) => {
        state.loading = false;
        state.initialized = true;
        state.token = null;
        state.user = null;
        if (action.payload?.status === 401) {
          state.sessionMessage = action.payload.message;
        }
      })
      .addCase(loginUser.pending, (state) => {
        state.loading = true;
        state.error = null;
        state.fieldErrors = {};
        state.sessionMessage = null;
      })
      .addCase(loginUser.fulfilled, (state, action) => {
        state.loading = false;
        state.initialized = true;
        state.token = action.payload.accessToken;
        state.user = action.payload.user;
      })
      .addCase(loginUser.rejected, (state, action) => {
        state.loading = false;
        state.error = action.payload?.message || 'Unable to sign in.';
        state.fieldErrors = action.payload?.fieldErrors || {};
      })
      .addCase(registerUser.pending, (state) => {
        state.loading = true;
        state.error = null;
        state.fieldErrors = {};
        state.sessionMessage = null;
      })
      .addCase(registerUser.fulfilled, (state, action) => {
        state.loading = false;
        state.initialized = true;
        state.token = action.payload.accessToken;
        state.user = action.payload.user;
      })
      .addCase(registerUser.rejected, (state, action) => {
        state.loading = false;
        state.error = action.payload?.message || 'Unable to create your account.';
        state.fieldErrors = action.payload?.fieldErrors || {};
      });
  },
});

export const { logout, expireSession, clearAuthErrors, clearSessionMessage } = authSlice.actions;
export default authSlice.reducer;

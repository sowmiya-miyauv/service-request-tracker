import axios from 'axios';

const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL || 'http://localhost:5050/api').replace(
  /\/+$/,
  '',
);

export const TOKEN_STORAGE_KEY = 'srt_access_token';

const apiClient = axios.create({
  baseURL: API_BASE_URL,
  headers: {
    'Content-Type': 'application/json',
  },
  timeout: 15000,
});

let onUnauthorizedHandler = null;

export function setUnauthorizedHandler(handler) {
  onUnauthorizedHandler = handler;
}

apiClient.interceptors.request.use((config) => {
  const token = localStorage.getItem(TOKEN_STORAGE_KEY);
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

apiClient.interceptors.response.use(
  (response) => response,
  (error) => {
    const status = error?.response?.status;
    const requestUrl = error?.config?.url || '';
    const isAuthAttempt =
      requestUrl.includes('/auth/login') || requestUrl.includes('/auth/register');

    if (status === 401 && !isAuthAttempt && typeof onUnauthorizedHandler === 'function') {
      const detail = error?.response?.data?.detail;
      onUnauthorizedHandler(detail || 'Your session has expired. Please sign in again.');
    }

    return Promise.reject(error);
  },
);

export function extractApiError(error, fallbackMessage = 'Something went wrong. Please try again.') {
  if (!error?.response) {
    if (error?.code === 'ECONNABORTED') {
      return {
        message: 'The request timed out. Please verify the backend API is running and try again.',
        fieldErrors: {},
        status: null,
      };
    }

    return {
      message:
        'Unable to reach the backend server. Please confirm the API is running and try again.',
      fieldErrors: {},
      status: null,
    };
  }

  const data = error.response.data;
  const fieldErrors = {};

  if (data && typeof data === 'object' && data.errors && typeof data.errors === 'object') {
    for (const [key, messages] of Object.entries(data.errors)) {
      const normalizedKey = key.charAt(0).toLowerCase() + key.slice(1);
      if (Array.isArray(messages) && messages.length > 0) {
        fieldErrors[normalizedKey] = messages[0];
      }
    }
  }

  const firstFieldMessage = Object.values(fieldErrors)[0];
  const message =
    (typeof data?.detail === 'string' && data.detail) ||
    firstFieldMessage ||
    (typeof data?.title === 'string' && data.title) ||
    fallbackMessage;

  return { message, fieldErrors, status: error.response.status };
}

export default apiClient;

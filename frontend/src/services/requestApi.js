import axios from 'axios';

const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL || 'http://localhost:5050/api').replace(
  /\/+$/,
  '',
);

const apiClient = axios.create({
  baseURL: API_BASE_URL,
  headers: {
    'Content-Type': 'application/json',
  },
  timeout: 15000,
});

export function extractApiError(error, fallbackMessage = 'Something went wrong. Please try again.') {
  if (!error?.response) {
    if (error?.code === 'ECONNABORTED') {
      return {
        message: 'The request timed out. Please verify the backend API is running and try again.',
        fieldErrors: {},
      };
    }

    return {
      message:
        'Unable to reach the backend server. Please confirm the API is running and try again.',
      fieldErrors: {},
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

  return { message, fieldErrors };
}

export async function getRequests(status) {
  const params = status && status !== 'All' ? { status } : undefined;
  const response = await apiClient.get('/requests', { params });
  return response.data;
}

export async function getRequestById(id) {
  const response = await apiClient.get(`/requests/${id}`);
  return response.data;
}

export async function createRequest(payload) {
  const response = await apiClient.post('/requests', payload);
  return response.data;
}

export async function updateRequestStatus(id, status) {
  const response = await apiClient.patch(`/requests/${id}/status`, { status });
  return response.data;
}

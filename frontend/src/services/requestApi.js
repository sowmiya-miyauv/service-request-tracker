import apiClient, { extractApiError } from './apiClient';

export { extractApiError };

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

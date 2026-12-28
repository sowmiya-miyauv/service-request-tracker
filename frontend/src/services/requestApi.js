import apiClient, { extractApiError } from './apiClient';

export { extractApiError };

export async function getRequests(filters = {}, options = {}) {
  const status = typeof filters === 'string' ? filters : filters.status;
  const categoryId = typeof filters === 'object' && filters !== null ? filters.categoryId : null;
  const search = typeof filters === 'object' && filters !== null ? filters.search : null;

  const params = {};
  if (status && status !== 'All') {
    params.status = status;
  }
  if (categoryId && categoryId !== 'All') {
    params.categoryId = categoryId;
  }
  if (typeof search === 'string' && search.trim()) {
    params.search = search.trim();
  }

  const response = await apiClient.get('/requests', {
    params: Object.keys(params).length > 0 ? params : undefined,
    signal: options.signal,
  });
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

export async function getRequestComments(requestId) {
  const response = await apiClient.get(`/requests/${requestId}/comments`);
  return response.data;
}

export async function addRequestComment(requestId, content) {
  const response = await apiClient.post(`/requests/${requestId}/comments`, { content });
  return response.data;
}

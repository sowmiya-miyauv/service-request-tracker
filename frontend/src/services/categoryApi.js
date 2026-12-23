import apiClient, { extractApiError } from './apiClient';

export { extractApiError };

export async function getActiveCategories() {
  const response = await apiClient.get('/categories');
  return response.data;
}

export async function getAllCategoriesAdmin() {
  const response = await apiClient.get('/categories/admin');
  return response.data;
}

export async function createCategory(payload) {
  const response = await apiClient.post('/categories', payload);
  return response.data;
}

export async function updateCategory(id, payload) {
  const response = await apiClient.put(`/categories/${id}`, payload);
  return response.data;
}

export async function updateCategoryStatus(id, isActive) {
  const response = await apiClient.patch(`/categories/${id}/status`, { isActive });
  return response.data;
}

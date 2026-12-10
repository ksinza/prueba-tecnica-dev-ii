import api from './api';

// GET /Category: lista [{ id, name }] ordenada por nombre (para el select del filtro).
export async function getCategories() {
  const response = await api.get('/Category');
  return response.data;
}

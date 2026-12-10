import api from './api';

// GET /Products. Recibe un objeto con los parámetros (page, pageSize, search, categoryId, ...) y
// OMITE los vacíos: Axios omite null y undefined, pero un "" lo enviaría como ?search= y la API
// lo interpretaría como un valor, no como "sin filtro".
export async function getProducts(params) {
  const cleanParams = Object.fromEntries(
    Object.entries(params).filter(([, value]) => value !== '' && value !== null && value !== undefined),
  );
  const response = await api.get('/Products', { params: cleanParams });
  return response.data; // { items, page, pageSize, totalCount, totalPages }
}

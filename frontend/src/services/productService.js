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

// GET /Products/{id}: detalle (con la categoría). Si no existe, Axios lanza un error con response.status 404.
export async function getProduct(id) {
  const response = await api.get(`/Products/${id}`);
  return response.data;
}

// POST /Product/single: crea un producto (la ruta /Product sin "single" es la carga masiva).
export async function createProduct(payload) {
  const response = await api.post('/Product/single', payload);
  return response.data;
}

// PUT /Products/{id}: actualiza. La API responde 204 sin cuerpo.
export async function updateProduct(id, payload) {
  await api.put(`/Products/${id}`, payload);
}

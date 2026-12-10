import api from './api';

// POST /Auth/login. Devuelve solo el token (string); si las credenciales son incorrectas Axios lanza un error 401.
export async function login(username, password) {
  const response = await api.post('/Auth/login', { username, password });
  return response.data.token;
}

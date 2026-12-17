import axios from 'axios';

// Clave bajo la que se guarda el JWT en localStorage (la usan este archivo y AuthContext).
export const TOKEN_KEY = 'token';

// Una única instancia de Axios para toda la app: así la dirección de la API y los interceptores
// se configuran en un solo lugar. Vite expone las variables que empiezan por VITE_ en import.meta.env.
const api = axios.create({
  baseURL: import.meta.env.VITE_API_URL ?? 'http://localhost:8080',
});

// Interceptor de petición: se ejecuta antes de CADA petición y agrega el token si existe.
api.interceptors.request.use((config) => {
  const token = localStorage.getItem(TOKEN_KEY);
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});
 
// Interceptor de respuesta: si la API contesta 401 (token vencido o inválido) se cierra la sesión.
// Se exceptúa el login: allí un 401 significa "credenciales incorrectas" y lo muestra el formulario.
api.interceptors.response.use(
  (response) => response,
  (error) => {
    const isLogin = error.config?.url === '/Auth/login';
    if (error.response?.status === 401 && !isLogin) {
      localStorage.removeItem(TOKEN_KEY);
      // Fuera de React no hay hooks de router; una navegación completa también reinicia el estado en memoria.
      window.location.assign('/login');
    }
    return Promise.reject(error);
  },
);

export default api;

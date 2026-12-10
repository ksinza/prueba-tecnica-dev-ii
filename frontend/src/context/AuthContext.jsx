import { createContext, useContext, useState } from 'react';
import { TOKEN_KEY } from '../services/api';
import * as authService from '../services/authService';

const AuthContext = createContext(null);

// Provider: guarda el estado de la sesión y lo ofrece a todo el árbol de componentes que envuelve.
export function AuthProvider({ children }) {
  // Al iniciar, el estado se llena leyendo localStorage: así la sesión sobrevive a recargar la página.
  // Se pasa una función a useState para que la lectura ocurra solo en el primer render.
  const [token, setToken] = useState(() => localStorage.getItem(TOKEN_KEY));

  async function login(username, password) {
    const newToken = await authService.login(username, password);
    localStorage.setItem(TOKEN_KEY, newToken);
    setToken(newToken);
  }

  function logout() {
    localStorage.removeItem(TOKEN_KEY);
    setToken(null);
  }

  const value = { token, isAuthenticated: Boolean(token), login, logout };
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

// Provider y hook conviven aquí a propósito (un solo archivo para toda la autenticación). La regla de lint
// avisa de que, al editar este archivo, el recargado en caliente de desarrollo recarga la página completa; es inofensivo.
// Hook propio para consumir el contexto con una sola línea: const { isAuthenticated } = useAuth();
// oxlint-disable-next-line react/only-export-components
export function useAuth() {
  const context = useContext(AuthContext);
  if (context === null) {
    throw new Error('useAuth debe usarse dentro de <AuthProvider>.');
  }
  return context;
}

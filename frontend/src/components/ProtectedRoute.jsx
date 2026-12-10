import { Navigate, Outlet } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';

// Guard de rutas: envuelve las rutas privadas. Sin token redirige al login; con token deja pasar
// y <Outlet /> dibuja la ruta hija que corresponda.
export default function ProtectedRoute() {
  const { isAuthenticated } = useAuth();
  return isAuthenticated ? <Outlet /> : <Navigate to="/login" replace />;
}

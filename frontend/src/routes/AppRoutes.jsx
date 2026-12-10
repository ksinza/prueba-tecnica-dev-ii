import { Navigate, Route, Routes } from 'react-router-dom';
import ProtectedRoute from '../components/ProtectedRoute';
import LoginPage from '../pages/LoginPage';
import ProductFormPage from '../pages/ProductFormPage';
import ProductsPage from '../pages/ProductsPage';

// Todas las rutas de la app en un solo archivo. Las futuras páginas privadas se agregan dentro de ProtectedRoute.
export default function AppRoutes() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />

      {/* Ruta "de layout" sin path: solo aplica el guard a las rutas que contiene. */}
      <Route element={<ProtectedRoute />}>
        <Route path="/products" element={<ProductsPage />} />
        <Route path="/products/new" element={<ProductFormPage />} />
        <Route path="/products/:id/edit" element={<ProductFormPage />} />
      </Route>

      {/* "/" y cualquier ruta desconocida llevan al listado (que a su vez pide login si hace falta). */}
      <Route path="*" element={<Navigate to="/products" replace />} />
    </Routes>
  );
}

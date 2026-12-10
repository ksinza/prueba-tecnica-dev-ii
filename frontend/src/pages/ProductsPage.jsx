import { useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';

// Página mínima por ahora: el listado real llega en el siguiente bloque.
export default function ProductsPage() {
  const { logout } = useAuth();
  const navigate = useNavigate();

  function handleLogout() {
    logout();
    navigate('/login', { replace: true });
  }

  return (
    <main className="page">
      <header className="page-header">
        <h1>Productos</h1>
        <button type="button" className="button secondary" onClick={handleLogout}>
          Cerrar sesión
        </button>
      </header>
    </main>
  );
}

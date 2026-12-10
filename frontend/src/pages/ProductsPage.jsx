import { useEffect, useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import Pagination from '../components/Pagination';
import ProductFilters from '../components/ProductFilters';
import ProductTable from '../components/ProductTable';
import { DEFAULT_PAGE_SIZE, EMPTY_FILTERS } from '../constants/products';
import { useAuth } from '../context/AuthContext';
import { getCategories } from '../services/categoryService';
import { getProducts } from '../services/productService';

const ERROR_MESSAGES = {
  network: 'No se pudo conectar con el servidor. Verifique que la API esté en ejecución.',
  server: 'El servidor respondió con un error. Intente de nuevo.',
};

export default function ProductsPage() {
  const { logout } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  // Mensaje de éxito que deja el formulario al guardar (llega en el estado de navegación del router).
  const [successMessage, setSuccessMessage] = useState(location.state?.message ?? null);

  // Filtros YA APLICADOS (los que se enviaron con "Buscar"); los que se están escribiendo viven en ProductFilters.
  const [filters, setFilters] = useState(EMPTY_FILTERS);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE);

  const [data, setData] = useState(null); // { items, totalCount, totalPages, ... } o null si aún no hay datos
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null); // null, 'network' o 'server'
  const [reloadCount, setReloadCount] = useState(0); // subirlo vuelve a ejecutar el efecto (Reintentar)

  const [categories, setCategories] = useState([]);
  const [categoriesError, setCategoriesError] = useState(false);

  // Al llegar con un mensaje: se borra del historial (si no, reaparecería al recargar la página)
  // y se oculta solo a los 4 segundos. La función de limpieza cancela el temporizador al salir.
  useEffect(() => {
    if (!successMessage) return undefined;
    navigate(location.pathname, { replace: true, state: null });
    const timer = setTimeout(() => setSuccessMessage(null), 4000);
    return () => clearTimeout(timer);
  }, [successMessage, navigate, location.pathname]);

  // Las categorías se piden una sola vez, al montar la página ([] = sin dependencias).
  useEffect(() => {
    let ignore = false;
    getCategories()
      .then((result) => {
        if (!ignore) setCategories(result);
      })
      .catch(() => {
        if (!ignore) setCategoriesError(true);
      });
    return () => {
      ignore = true;
    };
  }, []);

  // Carga de productos: se vuelve a ejecutar cuando cambia cualquier valor del arreglo de dependencias.
  useEffect(() => {
    // Condición de carrera: si el usuario cambia de página (o filtra) antes de que llegue la respuesta anterior,
    // hay dos peticiones en vuelo y NO se garantiza que lleguen en orden. Si la vieja llegara última,
    // pisaría con datos obsoletos a la nueva. React ejecuta la función de limpieza (el return) antes de
    // repetir el efecto o al desmontar: ahí se marca esta ejecución como "ignore" y su respuesta se descarta.
    let ignore = false;

    // Aquí sí se sincroniza con un sistema externo (la API): al empezar una consulta se muestra "Cargando".
    // oxlint-disable-next-line react/set-state-in-effect
    setLoading(true);
    setError(null);
    getProducts({ ...filters, page, pageSize })
      .then((result) => {
        if (!ignore) setData(result);
      })
      .catch((err) => {
        // Con response: el servidor contestó con un error (4xx/5xx). Sin response: no hubo conexión.
        if (!ignore) setError(err.response ? 'server' : 'network');
      })
      .finally(() => {
        if (!ignore) setLoading(false);
      });

    return () => {
      ignore = true;
    };
  }, [filters, page, pageSize, reloadCount]);

  // Un objeto nuevo en setFilters siempre cuenta como cambio, así que "Buscar" también repite la consulta
  // aunque los filtros sean iguales (útil para reintentar tras un error).
  function handleSearch(newFilters) {
    setFilters(newFilters);
    setPage(1); // un filtro nuevo siempre empieza en la primera página
  }

  function handleClear() {
    setFilters(EMPTY_FILTERS);
    setPage(1);
  }

  function handlePageSizeChange(newSize) {
    setPageSize(newSize);
    setPage(1);
  }

  function handleLogout() {
    logout();
    navigate('/login', { replace: true });
  }

  const hasItems = data !== null && data.items.length > 0;

  return (
    <main className="page">
      <header className="page-header">
        <h1>Productos</h1>
        <div className="header-actions">
          <Link to="/products/new" className="button link-button">
            Nuevo producto
          </Link>
          <button type="button" className="button secondary" onClick={handleLogout}>
            Cerrar sesión
          </button>
        </div>
      </header>

      {successMessage && (
        <p className="success" role="status">
          {successMessage}
        </p>
      )}

      <ProductFilters
        categories={categories}
        categoriesError={categoriesError}
        onSearch={handleSearch}
        onClear={handleClear}
      />

      {/* "Cargando..." se muestra siempre que haya una consulta en curso. */}
      {loading && <p className="status">Cargando...</p>}

      {!loading && error && (
        <div className="status status-error" role="alert">
          <p>{ERROR_MESSAGES[error]}</p>
          <button type="button" className="button secondary" onClick={() => setReloadCount((count) => count + 1)}>
            Reintentar
          </button>
        </div>
      )}

      {!loading && !error && data !== null && !hasItems && <p className="status">Sin resultados.</p>}

      {/* La tabla y la paginación NO se desmontan mientras carga: se atenúan y los botones se deshabilitan.
          Así los controles no parpadean y no se pueden lanzar dos consultas con doble clic. */}
      {!error && hasItems && (
        <div className={loading ? 'results loading' : 'results'} aria-busy={loading}>
          <ProductTable products={data.items} />
          <Pagination
            page={page}
            pageSize={pageSize}
            totalCount={data.totalCount}
            totalPages={data.totalPages}
            disabled={loading}
            onPageChange={setPage}
            onPageSizeChange={handlePageSizeChange}
          />
        </div>
      )}
    </main>
  );
}

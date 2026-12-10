import { useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import ProductForm from '../components/ProductForm';
import { getCategories } from '../services/categoryService';
import { createProduct, getProduct, updateProduct } from '../services/productService';
import { EMPTY_PRODUCT, toFormValues } from '../validation/productValidation';

// UNA sola página para crear y editar: la ruta decide el modo. /products/new no tiene :id; /products/:id/edit sí.
export default function ProductFormPage() {
  const { id } = useParams(); // undefined en /products/new
  const isEdit = id !== undefined;
  const navigate = useNavigate();

  // status: 'loading' | 'ready' | 'notFound' | 'error'
  const [status, setStatus] = useState('loading');
  const [categories, setCategories] = useState([]);
  const [initialValues, setInitialValues] = useState(EMPTY_PRODUCT);
  const [reloadCount, setReloadCount] = useState(0);

  // Carga lo que el formulario necesita: las categorías y, al editar, el producto.
  useEffect(() => {
    let ignore = false; // misma idea que en el listado: descartar respuestas de una ejecución anterior del efecto

    // Un id que no es un entero positivo (por ejemplo /products/abc/edit) no se manda a la API.
    if (isEdit && !/^\d+$/.test(id)) {
      // oxlint-disable-next-line react/set-state-in-effect
      setStatus('notFound');
      return undefined;
    }

    setStatus('loading');
    Promise.all([getCategories(), isEdit ? getProduct(id) : Promise.resolve(null)])
      .then(([categoryList, product]) => {
        if (ignore) return;
        setCategories(categoryList);
        setInitialValues(product ? toFormValues(product) : EMPTY_PRODUCT);
        setStatus('ready');
      })
      .catch((error) => {
        if (ignore) return;
        // 404 del producto = no existe. Cualquier otra cosa (sin conexión, 500) se puede reintentar.
        setStatus(error.response?.status === 404 ? 'notFound' : 'error');
      });

    return () => {
      ignore = true;
    };
  }, [id, isEdit, reloadCount]);

  // Guarda con POST (crear) o PUT (editar) y vuelve al listado. Si la llamada falla, el error sube al formulario.
  async function handleSubmit(payload) {
    if (isEdit) {
      await updateProduct(id, payload);
    } else {
      await createProduct(payload);
    }
    // El mensaje viaja en el "estado de navegación" del router: no se ve en la URL ni necesita librerías.
    navigate('/products', { state: { message: isEdit ? 'Producto actualizado.' : 'Producto creado.' } });
  }

  return (
    <main className="page">
      <header className="page-header">
        <h1>{isEdit ? 'Editar producto' : 'Nuevo producto'}</h1>
      </header>

      {status === 'loading' && <p className="status">Cargando...</p>}

      {status === 'notFound' && (
        <div className="status">
          <p>Producto no encontrado.</p>
          <Link to="/products">Volver al listado</Link>
        </div>
      )}

      {status === 'error' && (
        <div className="status status-error" role="alert">
          <p>No se pudo conectar con el servidor o ocurrió un error. Intente de nuevo.</p>
          <button type="button" className="button secondary" onClick={() => setReloadCount((count) => count + 1)}>
            Reintentar
          </button>
        </div>
      )}

      {/* Se monta cuando los datos ya están: el formulario toma initialValues solo al montarse (useState inicial). */}
      {status === 'ready' && (
        <ProductForm
          initialValues={initialValues}
          categories={categories}
          submitLabel={isEdit ? 'Guardar cambios' : 'Crear producto'}
          onSubmit={handleSubmit}
        />
      )}
    </main>
  );
}

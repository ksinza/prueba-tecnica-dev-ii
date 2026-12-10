import { Link } from 'react-router-dom';

// Componente "de presentación": solo dibuja las filas que recibe, no sabe de dónde vienen.
const priceFormat = new Intl.NumberFormat('es', {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
  useGrouping: 'always', // sin esto el locale "es" no separa los miles de 4 cifras (4964,11 en vez de 4.964,11)
});

export default function ProductTable({ products }) {
  return (
    <div className="table-wrapper">
      <table className="table">
        <thead>
          <tr>
            <th>Id</th>
            <th>Nombre</th>
            <th>Categoría</th>
            <th className="number">Precio</th>
            <th className="number">Stock</th>
            <th>Estado</th>
            <th>Acciones</th>
          </tr>
        </thead>
        <tbody>
          {/* key: identifica cada fila de forma estable para que React actualice solo lo que cambió */}
          {products.map((product) => (
            <tr key={product.id}>
              <td>{product.id}</td>
              <td>{product.name}</td>
              <td>{product.categoryName}</td>
              <td className="number">{priceFormat.format(product.unitPrice)}</td>
              <td className="number">{product.unitsInStock}</td>
              <td>
                <span className={product.discontinued ? 'badge badge-off' : 'badge badge-on'}>
                  {product.discontinued ? 'Descontinuado' : 'Activo'}
                </span>
              </td>
              <td>
                <Link to={`/products/${product.id}/edit`}>Editar</Link>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

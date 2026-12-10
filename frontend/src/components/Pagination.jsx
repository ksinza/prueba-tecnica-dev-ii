import { PAGE_SIZES } from '../constants/products';

const countFormat = new Intl.NumberFormat('es', { useGrouping: 'always' });

// Controles de paginación. No guarda estado: recibe la página actual y avisa con callbacks.
export default function Pagination({ page, pageSize, totalCount, totalPages, disabled, onPageChange, onPageSizeChange }) {
  return (
    <div className="pagination">
      <span>
        {countFormat.format(totalCount)} {totalCount === 1 ? 'resultado' : 'resultados'}
      </span>

      <div className="pagination-controls">
        <label htmlFor="pageSize">Por página</label>
        <select id="pageSize" value={pageSize} disabled={disabled} onChange={(event) => onPageSizeChange(Number(event.target.value))}>
          {PAGE_SIZES.map((size) => (
            <option key={size} value={size}>
              {size}
            </option>
          ))}
        </select>

        {/* Los botones se deshabilitan en los extremos (y mientras se carga, para no lanzar dos peticiones a la vez). */}
        <button type="button" className="button secondary" disabled={disabled || page <= 1} onClick={() => onPageChange(page - 1)}>
          Anterior
        </button>
        <span>
          Página {page} de {totalPages}
        </span>
        <button
          type="button"
          className="button secondary"
          disabled={disabled || page >= totalPages}
          onClick={() => onPageChange(page + 1)}
        >
          Siguiente
        </button>
      </div>
    </div>
  );
}

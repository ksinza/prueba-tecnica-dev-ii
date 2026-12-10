import { useState } from 'react';
import { EMPTY_FILTERS } from '../constants/products';
import { normalizeDecimal, validateDecimal } from '../validation/productValidation';

// Los precios del filtro usan la misma validación que el formulario de producto (src/validation).
// Aquí un precio vacío es válido: significa "sin filtro".
function validatePrice(value) {
  return value.trim() === '' ? null : validateDecimal(value);
}

function validate({ minPrice, maxPrice }) {
  const errors = {};
  const minError = validatePrice(minPrice);
  const maxError = validatePrice(maxPrice);
  if (minError) errors.minPrice = minError;
  if (maxError) errors.maxPrice = maxError;
  if (!minError && !maxError && minPrice.trim() !== '' && maxPrice.trim() !== '') {
    if (Number(normalizeDecimal(minPrice)) > Number(normalizeDecimal(maxPrice))) {
      errors.minPrice = 'El mínimo no puede ser mayor que el máximo.';
    }
  }
  return errors;
}

// Formulario de filtros. Los valores que el usuario va escribiendo viven AQUÍ (estado local, "borrador");
// la página solo se entera cuando se pulsa "Buscar" (onSearch) o "Limpiar" (onClear).
// Así escribir no dispara una petición por cada tecla (no hace falta debounce).
export default function ProductFilters({ categories, categoriesError, onSearch, onClear }) {
  const [form, setForm] = useState(EMPTY_FILTERS);
  const [errors, setErrors] = useState({});

  function handleChange(event) {
    const { name, value } = event.target;
    setForm((current) => ({ ...current, [name]: value }));
  }

  function handleSubmit(event) {
    event.preventDefault();
    const validationErrors = validate(form);
    setErrors(validationErrors);
    if (Object.keys(validationErrors).length > 0) return; // no se llama a la API con precios inválidos
    // Los precios se envían con punto decimal aunque se hayan escrito con coma.
    onSearch({
      ...form,
      search: form.search.trim(),
      minPrice: normalizeDecimal(form.minPrice),
      maxPrice: normalizeDecimal(form.maxPrice),
    });
  }

  function handleClear() {
    setForm(EMPTY_FILTERS);
    setErrors({});
    onClear();
  }

  return (
    <form className="filters" onSubmit={handleSubmit} noValidate>
      <div className="field">
        <label htmlFor="search">Buscar por nombre</label>
        <input id="search" name="search" type="text" value={form.search} onChange={handleChange} />
      </div>

      <div className="field">
        <label htmlFor="categoryId">Categoría</label>
        <select id="categoryId" name="categoryId" value={form.categoryId} onChange={handleChange}>
          <option value="">Todas</option>
          {categories.map((category) => (
            <option key={category.id} value={category.id}>
              {category.name}
            </option>
          ))}
        </select>
        {categoriesError && <span className="field-error">No se pudieron cargar las categorías.</span>}
      </div>

      <div className="field">
        <label htmlFor="discontinued">Estado</label>
        <select id="discontinued" name="discontinued" value={form.discontinued} onChange={handleChange}>
          <option value="">Todos</option>
          <option value="false">Activos</option>
          <option value="true">Descontinuados</option>
        </select>
      </div>

      <div className="field">
        <label htmlFor="minPrice">Precio mínimo</label>
        <input
          id="minPrice"
          name="minPrice"
          type="text"
          inputMode="decimal"
          value={form.minPrice}
          onChange={handleChange}
          aria-invalid={Boolean(errors.minPrice)}
        />
        {errors.minPrice && <span className="field-error">{errors.minPrice}</span>}
      </div>

      <div className="field">
        <label htmlFor="maxPrice">Precio máximo</label>
        <input
          id="maxPrice"
          name="maxPrice"
          type="text"
          inputMode="decimal"
          value={form.maxPrice}
          onChange={handleChange}
          aria-invalid={Boolean(errors.maxPrice)}
        />
        {errors.maxPrice && <span className="field-error">{errors.maxPrice}</span>}
      </div>

      <div className="filter-actions">
        <button type="submit" className="button">
          Buscar
        </button>
        <button type="button" className="button secondary" onClick={handleClear}>
          Limpiar
        </button>
      </div>
    </form>
  );
}

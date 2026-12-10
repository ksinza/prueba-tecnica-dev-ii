import { useState } from 'react';
import { Link } from 'react-router-dom';
import { parseServerError } from '../validation/serverErrors';
import { toPayload, validateProduct } from '../validation/productValidation';

// Campo de texto con su label y su mensaje de error. htmlFor/id asocian el label al input
// (leer el label en voz alta, y hacer clic en él enfoca el campo).
function TextField({ label, name, value, error, onChange, onBlur, ...inputProps }) {
  return (
    <div className="field">
      <label htmlFor={name}>{label}</label>
      <input
        id={name}
        name={name}
        value={value}
        onChange={onChange}
        onBlur={onBlur}
        aria-invalid={Boolean(error)}
        aria-describedby={error ? `${name}-error` : undefined}
        {...inputProps}
      />
      {error && (
        <span id={`${name}-error`} className="field-error">
          {error}
        </span>
      )}
    </div>
  );
}

// Formulario compartido por "crear" y "editar". No sabe cuál de los dos es: recibe los valores iniciales
// y una función onSubmit(payload) que hace la llamada a la API (y lanza el error si falla).
export default function ProductForm({ initialValues, categories, submitLabel, onSubmit }) {
  // Un solo estado con un objeto para todos los campos; handleChange usa el atributo name del input.
  const [values, setValues] = useState(initialValues);
  const [touched, setTouched] = useState({}); // campos que el usuario ya visitó (salió de ellos)
  const [submitted, setSubmitted] = useState(false); // ya se intentó enviar al menos una vez
  const [saving, setSaving] = useState(false);
  const [serverErrors, setServerErrors] = useState({}); // errores por campo devueltos por la API
  const [generalError, setGeneralError] = useState(null);

  // Los errores del cliente se CALCULAN en cada render a partir de los valores: no hace falta guardarlos
  // (un dato que se puede derivar de otro no debería ser un estado aparte).
  const clientErrors = validateProduct(values);

  // Un error se muestra si el campo ya fue visitado o se intentó enviar; el del servidor tiene prioridad.
  function errorFor(name) {
    if (serverErrors[name]) return serverErrors[name];
    return touched[name] || submitted ? clientErrors[name] : undefined;
  }

  function handleChange(event) {
    const { name, value, type, checked } = event.target;
    setValues((current) => ({ ...current, [name]: type === 'checkbox' ? checked : value }));
    // Al editar un campo, su error del servidor deja de ser vigente.
    setServerErrors((current) => ({ ...current, [name]: undefined }));
  }

  function handleBlur(event) {
    const { name } = event.target;
    setTouched((current) => ({ ...current, [name]: true }));
  }

  async function handleSubmit(event) {
    event.preventDefault(); // evita la recarga de página del envío nativo
    if (saving) return; // segunda barrera contra el doble envío (además del botón deshabilitado)

    setSubmitted(true);
    setGeneralError(null);
    if (Object.keys(clientErrors).length > 0) return; // hay errores: no se llama a la API

    setSaving(true);
    try {
      await onSubmit(toPayload(values)); // si va bien, la página navega al listado
    } catch (error) {
      const { fieldErrors, general } = parseServerError(error);
      setServerErrors(fieldErrors);
      setGeneralError(general);
      setSaving(false); // el formulario sigue en pantalla con lo escrito, listo para reintentar
    }
    // No hay setSaving(false) tras el éxito: la página ya navegó y este componente se desmontó.
  }

  return (
    <form className="card form-card" onSubmit={handleSubmit} noValidate>
      <div className="form-grid">
        <TextField
          label="Nombre"
          name="name"
          value={values.name}
          error={errorFor('name')}
          onChange={handleChange}
          onBlur={handleBlur}
          type="text"
          autoComplete="off"
        />

        <div className="field">
          <label htmlFor="categoryId">Categoría</label>
          <select
            id="categoryId"
            name="categoryId"
            value={values.categoryId}
            onChange={handleChange}
            onBlur={handleBlur}
            aria-invalid={Boolean(errorFor('categoryId'))}
          >
            <option value="">Seleccione...</option>
            {categories.map((category) => (
              <option key={category.id} value={category.id}>
                {category.name}
              </option>
            ))}
          </select>
          {errorFor('categoryId') && <span className="field-error">{errorFor('categoryId')}</span>}
        </div>

        <TextField
          label="Cantidad por unidad"
          name="quantityPerUnit"
          value={values.quantityPerUnit}
          error={errorFor('quantityPerUnit')}
          onChange={handleChange}
          onBlur={handleBlur}
          type="text"
          autoComplete="off"
        />

        <TextField
          label="Precio unitario"
          name="unitPrice"
          value={values.unitPrice}
          error={errorFor('unitPrice')}
          onChange={handleChange}
          onBlur={handleBlur}
          type="text"
          inputMode="decimal"
          autoComplete="off"
        />

        <TextField
          label="Stock"
          name="unitsInStock"
          value={values.unitsInStock}
          error={errorFor('unitsInStock')}
          onChange={handleChange}
          onBlur={handleBlur}
          type="text"
          inputMode="numeric"
          autoComplete="off"
        />

        <TextField
          label="En pedido"
          name="unitsOnOrder"
          value={values.unitsOnOrder}
          error={errorFor('unitsOnOrder')}
          onChange={handleChange}
          onBlur={handleBlur}
          type="text"
          inputMode="numeric"
          autoComplete="off"
        />

        <TextField
          label="Nivel de reorden"
          name="reorderLevel"
          value={values.reorderLevel}
          error={errorFor('reorderLevel')}
          onChange={handleChange}
          onBlur={handleBlur}
          type="text"
          inputMode="numeric"
          autoComplete="off"
        />

        {/* Checkbox: su valor está en "checked" (booleano), no en "value"; por eso handleChange mira el type. */}
        <div className="field checkbox-field">
          <label htmlFor="discontinued">
            <input id="discontinued" name="discontinued" type="checkbox" checked={values.discontinued} onChange={handleChange} />
            Descontinuado
          </label>
        </div>
      </div>

      {generalError && (
        <p className="form-error" role="alert">
          {generalError}
        </p>
      )}

      <div className="form-actions">
        <button type="submit" className="button" disabled={saving}>
          {saving ? 'Guardando...' : submitLabel}
        </button>
        <Link to="/products" className="button secondary link-button">
          Cancelar
        </Link>
      </div>
    </form>
  );
}

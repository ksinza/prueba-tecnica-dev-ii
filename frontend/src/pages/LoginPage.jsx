import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';

// Reglas de validación en una función pura: recibe los valores y devuelve un objeto { campo: mensaje }.
// Si el objeto queda vacío, el formulario es válido.
function validate({ username, password }) {
  const errors = {};
  if (!username.trim()) errors.username = 'El usuario es obligatorio.';
  if (!password) errors.password = 'La contraseña es obligatoria.';
  return errors;
}

export default function LoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();

  // Formulario CONTROLADO: el valor de cada input vive en el estado de React (value + onChange),
  // así el componente siempre sabe qué hay escrito y puede validarlo.
  const [form, setForm] = useState({ username: '', password: '' });
  const [errors, setErrors] = useState({});
  const [submitError, setSubmitError] = useState('');
  const [loading, setLoading] = useState(false);

  function handleChange(event) {
    const { name, value } = event.target;
    setForm((current) => ({ ...current, [name]: value }));
  }

  async function handleSubmit(event) {
    event.preventDefault(); // evita que el navegador recargue la página al enviar el formulario
    setSubmitError('');

    const validationErrors = validate(form);
    setErrors(validationErrors);
    if (Object.keys(validationErrors).length > 0) return; // hay errores: no se llama a la API

    setLoading(true);
    try {
      await login(form.username.trim(), form.password);
      navigate('/products', { replace: true });
    } catch (error) {
      if (error.response?.status === 401) {
        setSubmitError('Usuario o contraseña incorrectos');
      } else if (!error.response) {
        setSubmitError('No se pudo conectar con el servidor.');
      } else {
        setSubmitError('Ocurrió un error inesperado. Intente de nuevo.');
      }
    } finally {
      setLoading(false); // se ejecuta siempre, con éxito o con error
    }
  }

  return (
    <main className="login-page">
      {/* noValidate: desactiva la validación nativa del navegador para mostrar nuestros propios mensajes */}
      <form className="card" onSubmit={handleSubmit} noValidate>
        <h1>Iniciar sesión</h1>

        <div className="field">
          <label htmlFor="username">Usuario</label>
          <input
            id="username"
            name="username"
            type="text"
            autoComplete="username"
            value={form.username}
            onChange={handleChange}
            aria-invalid={Boolean(errors.username)}
          />
          {errors.username && <span className="field-error">{errors.username}</span>}
        </div>

        <div className="field">
          <label htmlFor="password">Contraseña</label>
          <input
            id="password"
            name="password"
            type="password"
            autoComplete="current-password"
            value={form.password}
            onChange={handleChange}
            aria-invalid={Boolean(errors.password)}
          />
          {errors.password && <span className="field-error">{errors.password}</span>}
        </div>

        {submitError && (
          <p className="form-error" role="alert">
            {submitError}
          </p>
        )}

        <button type="submit" className="button" disabled={loading}>
          {loading ? 'Ingresando...' : 'Ingresar'}
        </button>
      </form>
    </main>
  );
}

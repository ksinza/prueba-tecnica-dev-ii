// Interpreta un error de Axios al guardar un producto y lo convierte en lo que el formulario sabe mostrar:
//   { fieldErrors: { campo: mensaje }, general: 'texto' | null }

const FIELDS = [
  'name',
  'categoryId',
  'quantityPerUnit',
  'unitPrice',
  'unitsInStock',
  'unitsOnOrder',
  'reorderLevel',
  'discontinued',
];

// ASP.NET manda las claves como "Name" o "UnitPrice" (PascalCase) y, cuando el JSON no se puede convertir
// (por ejemplo un decimal en un entero), como "$.unitsInStock". Se normalizan a los nombres de los campos del formulario.
function toFieldName(key) {
  const withoutPrefix = key.replace(/^\$\./, '');
  return withoutPrefix.charAt(0).toLowerCase() + withoutPrefix.slice(1);
}

export function parseServerError(error) {
  // Sin respuesta: nunca llegó al servidor (API caída, sin red). El formulario conserva lo escrito.
  if (!error.response) {
    return {
      fieldErrors: {},
      general: 'No se pudo conectar con el servidor. Lo escrito se conservó: intente guardar de nuevo.',
    };
  }

  const { status, data } = error.response;

  // 400 con el formato de validación de ASP.NET: { errors: { Campo: ["mensaje", ...] } }
  if (status === 400 && data?.errors && typeof data.errors === 'object') {
    const fieldErrors = {};
    const unmatched = [];
    for (const [key, messages] of Object.entries(data.errors)) {
      const field = toFieldName(key);
      const text = [].concat(messages).join(' ');
      if (FIELDS.includes(field)) fieldErrors[field] = text;
      else unmatched.push(text); // errores que no son de un campo (por ejemplo "request")
    }
    return {
      fieldErrors,
      general: unmatched.length > 0 || Object.keys(fieldErrors).length === 0 ? 'La solicitud no es válida. Revise los datos.' : null,
    };
  }

  // Cualquier otro error con ProblemDetails (400 de negocio, 404, 409, 500): detail o title.
  return { fieldErrors: {}, general: data?.detail || data?.title || 'Ocurrió un error inesperado. Intente de nuevo.' };
}

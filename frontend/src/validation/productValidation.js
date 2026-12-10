// Validación del formulario de producto como FUNCIONES PURAS: reciben datos y devuelven un resultado,
// sin tocar React ni la red (por eso son fáciles de explicar y de probar).
//
// Los límites salen de las DataAnnotations de CreateProductRequest / UpdateProductRequest de la API:
//   Name            [Required, MaxLength(100)]       CategoryId   [Range(1, int.MaxValue)]
//   QuantityPerUnit [MaxLength(50)]                  UnitPrice    [Range(0, 99999999.99)]
//   UnitsInStock, UnitsOnOrder, ReorderLevel  [Range(0, int.MaxValue)]
// Así, lo que el cliente rechaza es lo mismo que rechazaría el servidor.
export const LIMITS = {
  nameMax: 100,
  quantityPerUnitMax: 50,
  priceMax: 99999999.99,
  intMax: 2147483647, // int.MaxValue de C#
};

// Valores iniciales de un producto nuevo. Todo es texto (menos el checkbox) para que los inputs sean controlados.
// La API toma 0 cuando un número no viene, por eso los numéricos empiezan en "0".
export const EMPTY_PRODUCT = {
  name: '',
  categoryId: '',
  quantityPerUnit: '',
  unitPrice: '0',
  unitsInStock: '0',
  unitsOnOrder: '0',
  reorderLevel: '0',
  discontinued: false,
};

// Acepta punto o coma como separador decimal ("12,5" y "12.5") y lo deja con punto, que es lo que entiende la API.
export function normalizeDecimal(text) {
  return text.trim().replace(',', '.');
}

// Valida un decimal escrito como texto NO vacío (quien llama decide si vacío es válido). Devuelve el mensaje o null.
// Se usa con una expresión regular en lugar de solo Number(): Number acepta cosas como "1e3" o "0x10".
export function validateDecimal(text, max = LIMITS.priceMax) {
  const normalized = normalizeDecimal(text);
  if (!/^-?\d+(\.\d+)?$/.test(normalized)) return 'Ingrese un número válido.';
  const number = Number(normalized);
  if (number < 0) return 'No puede ser negativo.';
  if (number > max) return `No puede ser mayor que ${max}.`;
  return null;
}

// Igual para enteros (stock, en pedido, reorden): sin decimales.
export function validateInteger(text, max = LIMITS.intMax) {
  const trimmed = text.trim();
  if (!/^-?\d+$/.test(trimmed)) return 'Ingrese un número entero.';
  const number = Number(trimmed);
  if (number < 0) return 'No puede ser negativo.';
  if (number > max) return `No puede ser mayor que ${max}.`;
  return null;
}

// Devuelve { campo: mensaje } con los errores del formulario; un objeto vacío significa "válido".
export function validateProduct(values) {
  const errors = {};

  const name = values.name.trim(); // se valida lo mismo que se envía (el nombre se envía sin espacios sobrantes)
  if (!name) errors.name = 'El nombre es obligatorio.';
  else if (name.length > LIMITS.nameMax) errors.name = `Máximo ${LIMITS.nameMax} caracteres.`;

  if (values.categoryId === '') errors.categoryId = 'Seleccione una categoría.';

  if (values.quantityPerUnit.trim().length > LIMITS.quantityPerUnitMax) {
    errors.quantityPerUnit = `Máximo ${LIMITS.quantityPerUnitMax} caracteres.`;
  }

  // Los números no pueden quedar vacíos: no se puede enviar "" como número.
  const priceError = values.unitPrice.trim() === '' ? 'Ingrese un número.' : validateDecimal(values.unitPrice);
  if (priceError) errors.unitPrice = priceError;

  for (const field of ['unitsInStock', 'unitsOnOrder', 'reorderLevel']) {
    const error = values[field].trim() === '' ? 'Ingrese un número.' : validateInteger(values[field]);
    if (error) errors[field] = error;
  }

  return errors;
}

// Convierte los valores del formulario (texto) en el cuerpo JSON que espera la API (con tipos).
// Solo se llama con valores ya validados.
export function toPayload(values) {
  return {
    name: values.name.trim(),
    categoryId: Number(values.categoryId),
    quantityPerUnit: values.quantityPerUnit.trim() || null, // vacío = sin dato
    unitPrice: Number(normalizeDecimal(values.unitPrice)),
    unitsInStock: Number(values.unitsInStock),
    unitsOnOrder: Number(values.unitsOnOrder),
    reorderLevel: Number(values.reorderLevel),
    discontinued: values.discontinued,
  };
}

// Convierte un producto de la API (GET /Products/{id}) en valores de formulario (todo texto).
export function toFormValues(product) {
  return {
    name: product.name,
    categoryId: String(product.categoryId),
    quantityPerUnit: product.quantityPerUnit ?? '',
    unitPrice: String(product.unitPrice),
    unitsInStock: String(product.unitsInStock),
    unitsOnOrder: String(product.unitsOnOrder),
    reorderLevel: String(product.reorderLevel),
    discontinued: product.discontinued,
  };
}

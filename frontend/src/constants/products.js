// Constantes compartidas por el listado de productos (en su propio archivo para que los componentes
// exporten solo componentes).

// Valores de un formulario de filtros vacío (todo texto: así los inputs siempre son "controlados").
export const EMPTY_FILTERS = {
  search: '',
  categoryId: '',
  discontinued: '',
  minPrice: '',
  maxPrice: '',
};

export const PAGE_SIZES = [10, 20, 50];
export const DEFAULT_PAGE_SIZE = 20;

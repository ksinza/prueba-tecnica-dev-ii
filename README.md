# prueba-tecnica-dev-ii

Prueba técnica Desarrollador II — API REST (.NET 8 + MySQL 8) y SPA (React).
Modelo tipo Northwind reducido a dos tablas: `Categories` y `Products`.

> **Estado:** en construcción, por bloques. Las secciones marcadas con 🚧 se completan
> en el bloque indicado. Lo que no está marcado ya funciona.

## Estructura de la solución

```
PruebaTecnica.sln
global.json                  SDK 8.0.401 fijado
src/
  Domain/                    Entidades. Sin dependencias.
  Application/               DTOs, interfaces (servicios, repositorios, caché, tokens), servicios, mapeo explícito.
  Infrastructure/            EF Core + MySQL, carga masiva, caché en memoria, JWT, hash de contraseñas.
  Api/                       Controllers, Program.cs, Swagger.
tests/PruebaTecnica.Tests/   xUnit (+ Moq e integración con Testcontainers en bloques posteriores).
```

Dependencias entre capas: `Api → Application`, `Api → Infrastructure` (solo para registrar servicios en
`Program.cs`), `Infrastructure → Application → Domain`. Application define las interfaces
(`ICacheService`, `ITokenService`, `IProductBulkWriter`, repositorios) y Infrastructure las implementa;
así Application no conoce EF, MySQL ni la caché concreta. Los controllers solo usan DTOs.

## Cómo clonar, construir y ejecutar

Requisitos: SDK de .NET 8.0.401 (lo fija `global.json`), Docker (MySQL 8).

```bash
git clone https://github.com/ksinza/prueba-tecnica-dev-ii.git
cd prueba-tecnica-dev-ii

# 1. Variables de la base (copiar y, si se quiere, cambiar las contraseñas)
cp .env.example .env

# 2. MySQL 8 en Docker (puerto 3307 del host, volumen persistente, local_infile activo)
docker compose up -d
docker compose ps          # esperar a que el servicio mysql figure como "healthy"

# 3. Cadena de conexión de la API (por variable de entorno; usar las mismas credenciales del .env)
export ConnectionStrings__Default="Server=127.0.0.1;Port=3307;Database=pruebatecnica;User=app;Password=app_dev_pwd;AllowLoadLocalInfile=true"

# 4. Construir y ejecutar (al arrancar aplica las migraciones y crea las tablas)
dotnet build PruebaTecnica.sln
dotnet run --project src/Api
```

Swagger queda en la URL que imprime `dotnet run` + `/swagger` (en Development:
`export ASPNETCORE_ENVIRONMENT=Development`). Si falta `ConnectionStrings__Default`, la API no arranca y lo dice.

El puerto del host es 3307 (y no 3306) para no chocar con un MySQL local que ya use el 3306.

### Migraciones (herramienta `dotnet-ef` local)

`dotnet-ef` 8.x va como herramienta local del repositorio (`.config/dotnet-tools.json`), no global:

```bash
dotnet tool restore
dotnet ef migrations add <Nombre> --project src/Infrastructure --startup-project src/Api --output-dir Persistence/Migrations
```

🚧 Login y flujo completo con `curl` (bloque 5); `docker-compose` con api y frontend (bloque de DevOps).

## Endpoints

Hasta el bloque 5 los endpoints no exigen token; el JWT y `[Authorize]` llegan en ese bloque.
Los ejemplos suponen la API en `http://localhost:5099` (`dotnet run --project src/Api --urls http://localhost:5099`).

| Método y ruta | Qué hace | Bloque |
|---|---|---|
| `POST /Category` | Crea una categoría (se crean "SERVIDORES" y "CLOUD"). 201 con `Location`; nombre duplicado: 409 | 3 |
| `POST /Product` | **Carga masiva**: recibe `{ "count": N }` (100000 por defecto), genera productos aleatorios y los inserta | 4 |
| `POST /Product/single` | Crea un producto (lo usa el formulario del frontend). 201; categoría inexistente: 400 | 3 |
| `GET /Products` | Listado paginado con filtros y búsqueda por nombre | 3 |
| `GET /Products/{id}` | Detalle con la categoría y su foto en base64. No existe: 404 | 3 |
| `PUT /Products/{id}` | Actualiza. 204; no existe: 404; categoría inexistente: 400 | 3 |
| `DELETE /Products/{id}` | Borra. 204; no existe: 404 | 3 |
| Login | Emite el JWT; el resto de endpoints exige token | 5 |

### Flujo de arranque: crear las categorías y un producto

Las categorías no vienen sembradas: se crean por la API.

```bash
curl -X POST http://localhost:5099/Category -H 'Content-Type: application/json' \
  -d '{"name":"SERVIDORES","description":"Equipos físicos"}'

curl -X POST http://localhost:5099/Category -H 'Content-Type: application/json' \
  -d '{"name":"CLOUD","description":"Servicios en la nube"}'

curl -X POST http://localhost:5099/Product/single -H 'Content-Type: application/json' \
  -d '{"name":"Servidor Dell R750","categoryId":1,"unitPrice":4500.50,"unitsInStock":10}'
```

`pictureBase64` es opcional en la categoría; si se envía, el detalle del producto la devuelve en `category.pictureBase64`.

### Listado: `GET /Products`

| Parámetro | Por defecto | Notas |
|---|---|---|
| `page` | 1 | Mínimo 1 |
| `pageSize` | 20 | Entre 1 y 100 |
| `search` | | El nombre contiene el texto (sin distinguir mayúsculas) |
| `categoryId` | | |
| `minPrice`, `maxPrice` | | `minPrice` mayor que `maxPrice`: 400 |
| `discontinued` | | `true` o `false`; sin valor, trae ambos |

El orden es fijo, por `ProductId`: así la paginación es determinista (sin un orden estable, `Skip/Take` puede repetir u omitir filas entre páginas).

```bash
curl 'http://localhost:5099/Products?search=servidor&categoryId=1&discontinued=false&minPrice=3000&page=1&pageSize=10'
```

```json
{ "items": [ { "id": 1, "name": "Servidor Dell R750", "categoryId": 1, "categoryName": "SERVIDORES", "unitPrice": 4500.50, "...": "..." } ],
  "page": 1, "pageSize": 10, "totalCount": 2, "totalPages": 1 }
```

**Sobre la búsqueda por nombre:** EF genera `ProductName LIKE '%texto%'`. Con el comodín al inicio MySQL
no puede usar el índice de `ProductName`: recorre la tabla. Con 100.000 filas es aceptable; a mayor
escala se usaría un índice `FULLTEXT` con `MATCH ... AGAINST` (o un motor de búsqueda).
El índice sí ayuda al filtro por `categoryId` y a la búsqueda por prefijo.

### Errores

Todos los errores salen como `ProblemDetails` (`application/problem+json`):

| Caso | Código |
|---|---|
| Datos inválidos (campo obligatorio, longitud, rango, categoría inexistente, base64 inválido) | 400 |
| Producto no encontrado | 404 |
| Categoría con nombre repetido | 409 |
| Error inesperado | 500, con mensaje genérico; el detalle va solo al log del servidor |

```json
{ "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5", "title": "Recurso no encontrado", "status": 404, "detail": "No existe el producto 999." }
```

### Pruebas unitarias

```bash
dotnet test PruebaTecnica.sln
```

xUnit + Moq sobre los servicios de Application (casos felices y errores: duplicado, categoría inexistente,
no encontrado, paginación y filtros). La prueba de integración con Testcontainers llega en el bloque 7.

## Decisiones arquitectónicas

Se actualiza en cada bloque.

| Decisión | Alternativa descartada | Por qué |
|---|---|---|
| MySQL 8 | PostgreSQL | Cubre el requisito, el autor domina el motor y la carga masiva con MySqlBulkCopy se midió ~14 veces más rápida que EF por lotes. |
| EF Core 8 + Pomelo 8.0.3 | Pomelo 9.x | 8.0.3 es la versión alineada con EF Core 8 / .NET 8. |
| `POST /Product` es la carga masiva y `POST /Product/single` crea uno | `POST /Product/generate` | El enunciado define `POST /Product` como la carga masiva; el alta individual necesita otra ruta. |
| Carga masiva con `MySqlBulkCopy` detrás de `IProductBulkWriter` | Inserts por lotes con EF | Medido con 100.000 filas: ~0,6 s contra ~8 s. Requiere `local_infile` (ver más abajo). |
| Categorías "SERVIDORES" y "CLOUD" no se siembran; se crean con `POST /Category` | Seed en migraciones | El flujo de uso las crea por API. `POST /Product` responde 400 si no existen. |
| Capas Domain / Application / Infrastructure / Api, DTOs y mapeo explícito | AutoMapper, entidades expuestas | Menos magia que explicar; las entidades nunca salen de la API. |
| Esquema por Fluent API, una clase `IEntityTypeConfiguration` por entidad | Atributos (`[MaxLength]`, etc.) en las entidades | Domain queda sin referencias a EF; todo el detalle de la base vive en Infrastructure. |
| Migraciones aplicadas al arrancar la API (`Database.Migrate`) | Ejecutar `dotnet ef database update` a mano | Quien clone el repo solo levanta MySQL y ejecuta la API. En producción multi-instancia convendría un paso de despliegue aparte (ver escalado). |
| Datos semilla (usuario) fuera de la migración | `HasData` en migraciones | El usuario se crea al arrancar si no existe, con credenciales de configuración; una migración dejaría la contraseña (aunque sea su hash) en el repositorio. Llega en el bloque 5. |
| FK `Products → Categories` con `Restrict` | `Cascade` | Borrar una categoría no debe borrar sus productos en silencio. |
| Índices en `Products(CategoryId)` y `Products(ProductName)`; únicos en `CategoryName` y `Username` | Sin índices | Cubren el filtro por categoría y la búsqueda por nombre; los únicos garantizan integridad en la base. |
| `dotnet-ef` como herramienta local con versión fijada (8.0.34) | Herramienta global | La global del equipo es la 10; la local queda versionada con el repo. |
| Puerto 3307 en el host | 3306 | Evita choque con un MySQL local. |
| Servicios con las reglas en Application; repositorios (interfaz en Application, EF en Infrastructure) que llaman a `SaveChanges` | Controllers hablando con el `DbContext` | Las reglas (duplicado, categoría existente) se prueban con Moq sin base de datos; los controllers quedan delgados y sin tipos de Domain. |
| Excepciones de aplicación (`NotFound`, `Conflict`, `Validation`) traducidas a 404/409/400 por un `IExceptionHandler` | `try/catch` en cada controller; códigos de estado devueltos por los servicios | Un único punto de traducción, mismas respuestas `ProblemDetails` siempre y un 500 genérico sin stack trace. |
| Validación de forma con DataAnnotations en los DTOs de entrada; reglas de negocio en el servicio | Librería de validación (FluentValidation) | Sin dependencias nuevas; `[ApiController]` ya responde 400 automáticamente. |
| Listado con `AsNoTracking` y proyección directa al DTO (`Select`), orden fijo por `ProductId` | Cargar entidades y mapear en memoria; orden configurable | Solo se leen las columnas necesarias; la paginación es determinista. |
| `Contains` para la búsqueda por nombre | `FULLTEXT` | Suficiente para el volumen del ejercicio; la nota está en la sección del listado. |
| La unicidad del nombre de categoría se comprueba en el servicio y además la garantiza el índice único; si dos peticiones chocan, el repositorio convierte el error de MySQL en 409 | Solo comprobar antes de insertar | La comprobación previa no es atómica. |
| Application define `ICacheService` e `ITokenService`; Infrastructure las implementa | Usar `IMemoryCache` / JWT directo en servicios | Application no depende de tecnología concreta; se puede cambiar la caché sin tocar la lógica. |

### Carga masiva y `local_infile`

`MySqlBulkCopy` usa `LOAD DATA LOCAL INFILE`, que MySQL 8 trae desactivado. Debe activarse en el
servidor (`--local-infile=1`, ya incluido en el `docker-compose` y en Testcontainers cuando existan) y en
la conexión (`AllowLoadLocalInfile=true`). Sin eso falla con
`Loading local data is disabled; this must be enabled on both the client and server sides`.
Si un despliegue no permite `local_infile`, la alternativa es inserts por lotes con EF Core
(~8 s para 100.000 filas en el spike). Detalle y números en `AI_NOTES.md`; código del spike en
`docs/spike-bulk-insert/`.

## Escalado horizontal en la nube

- **API sin estado:** la autenticación es JWT, no hay sesión en servidor; se pueden poner N réplicas detrás de un balanceador.
- **Caché:** `IMemoryCache` es por instancia; a escala se reemplaza por una caché distribuida (por ejemplo Redis) implementando `ICacheService` de otra forma. Es solo una idea: no se implementa aquí ni va en el compose.
- **Base de datos:** réplicas de lectura para `GET /Products`; escritura en la instancia principal.
- **Carga masiva:** a gran escala se encolaría el trabajo y un worker lo procesaría fuera del request (idea, no implementada).

## Mejoras futuras

- Rate limiter en el login (no se incluye por no estar en el alcance).

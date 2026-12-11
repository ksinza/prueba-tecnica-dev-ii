# prueba-tecnica-dev-ii

[![CI](https://github.com/ksinza/prueba-tecnica-dev-ii/actions/workflows/ci.yml/badge.svg)](https://github.com/ksinza/prueba-tecnica-dev-ii/actions/workflows/ci.yml)

Prueba técnica Desarrollador II — API REST (.NET 8 + MySQL 8) y SPA (React).
Modelo tipo Northwind reducido a dos tablas de negocio: `Categories` y `Products` (más `Users`, solo para el login con JWT). El diagrama del enunciado incluye otras seis entidades (`Suppliers`, `Customers`, `Employees`, `Orders`, `Order Details` y `Shippers`), pero los endpoints, el frontend y la carga masiva que se piden solo involucran productos y categorías, así que no se modelaron: serían tablas sin endpoint, sin pantalla y sin pruebas. La separación en capas permite sumarlas después sin tocar lo existente: entidad, configuración de EF, repositorio, servicio, controlador y una migración nueva.

## Arranque rápido

Requisitos: Docker con Compose, `curl` y `python3` (solo para extraer el token del JSON). No hace falta .NET ni Node.
Los valores de `.env.example` son de desarrollo.

```bash
git clone https://github.com/ksinza/prueba-tecnica-dev-ii.git
cd prueba-tecnica-dev-ii

# 1. Variables (contraseñas, clave JWT, usuario semilla)
cp .env.example .env

# 2. Construir y levantar MySQL + API + frontend (la primera vez descarga las imágenes base y compila: depende de la conexión).
docker compose up --build -d
#    La API migra la base y crea el usuario semilla al arrancar: esperar a que responda.
until curl -sf -o /dev/null http://localhost:8080/swagger/index.html; do sleep 2; done

# 3. Login: guarda el token en una variable
set -a; source .env; set +a
TOKEN=$(curl -s -X POST http://localhost:8080/Auth/login -H 'Content-Type: application/json' \
  -d "{\"username\":\"$Seed__Username\",\"password\":\"$Seed__Password\"}" \
  | python3 -c "import sys,json;print(json.load(sys.stdin)['token'])")

# 4. Crear las dos categorías (no vienen sembradas)
curl -X POST http://localhost:8080/Category -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"name":"SERVIDORES","description":"Equipos físicos"}'
curl -X POST http://localhost:8080/Category -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"name":"CLOUD","description":"Servicios en la nube"}'

# 5. (Opcional) Carga masiva de 100.000 productos repartidos entre esas dos categorías
curl -X POST http://localhost:8080/Product -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"count":100000}'
```

Después:

- **La aplicación: http://localhost:3000.** Iniciar sesión con el usuario y la contraseña de `Seed__Username` / `Seed__Password`
  de su `.env` (los de `.env.example`: `admin` / `dev-password-cambiar`).
- **Swagger: http://localhost:8080/swagger.** Pulsar **Authorize**, pegar el token (`echo $TOKEN`) y probar los endpoints.
- **Apagar:** `docker compose down` (conserva los datos) o `docker compose down -v` (los borra).

## Cumplimiento de requisitos

Índice para quien evalúe: qué se pedía, dónde está y cómo comprobarlo.

| Requisito | Dónde se cumple | Cómo comprobarlo |
|---|---|---|
| Clonar, construir y ejecutar en local | [Arranque rápido](#arranque-rápido) y [Cómo clonar, construir y ejecutar](#cómo-clonar-construir-y-ejecutar) | Seguir el arranque rápido en un clon limpio: `docker compose ps` muestra `mysql` (healthy), `api` y `frontend`, y http://localhost:3000 abre el login |
| Decisiones arquitectónicas documentadas | [Decisiones arquitectónicas](#decisiones-arquitectónicas): decisión, alternativa descartada y motivo; más [`local_infile`](#carga-masiva-y-local_infile) y [rendimiento](#rendimiento-referencia) | Leer la tabla: cada fila dice qué se eligió y por qué |
| Escalado horizontal en la nube | [Escalado horizontal en la nube](#escalado-horizontal-en-la-nube) | Leer la sección: API sin estado, caché distribuida, réplicas de lectura y carga por cola (estas dos últimas, solo como idea) |
| Dockerfile y docker-compose | `Dockerfile` (API), `frontend/Dockerfile` y `docker-compose.yml` (MySQL + API + frontend) | `docker compose up --build -d` y `docker compose ps`; `docker compose config -q` valida el archivo |
| Integración continua | `.github/workflows/ci.yml`: jobs `api` y `frontend` en paralelo ([Integración continua](#integración-continua)) | Pestaña Actions del repositorio (o la insignia de arriba): los dos jobs en verde |
| Pruebas unitarias y de integración | [Pruebas](#pruebas): `tests/PruebaTecnica.Tests` (79 unitarias y 36 de integración con un MySQL real en un contenedor) | `dotnet test PruebaTecnica.sln` (las de integración necesitan Docker) |
| Endpoints: crear categorías, carga masiva, listar con paginación, filtros y búsqueda por nombre, detalle, actualizar y borrar | [Endpoints](#endpoints) | Swagger en http://localhost:8080/swagger o los `curl` de esa sección; todos exigen token salvo el login |
| Carga de 100.000 productos | `POST /Product` (100.000 por defecto): `ProductBulkLoadService` y `MySqlProductBulkWriter` ([Carga masiva](#carga-masiva-post-product)) | El paso 5 del arranque rápido responde `{"inserted":100000,...}` (en la máquina de referencia, menos de un segundo) |
| Productos asociados a las categorías SERVIDORES y CLOUD | La carga reparte al azar solo entre esas dos categorías (se buscan por nombre) y responde 400 si falta alguna | `docker compose exec mysql sh -c 'mysql -u"$MYSQL_USER" -p"$MYSQL_PASSWORD" "$MYSQL_DATABASE" -e "SELECT c.CategoryName, COUNT(*) FROM Products p JOIN Categories c ON c.CategoryId = p.CategoryId GROUP BY c.CategoryName"'` muestra solo SERVIDORES y CLOUD |
| Autenticación con JWT | Login, política por defecto que exige token y hash PBKDF2 ([Endpoints](#endpoints), [decisiones](#decisiones-arquitectónicas)) | `curl -i http://localhost:8080/Products` responde 401; con el token del arranque rápido, 200 |
| Caché | [Caché](#caché): detalle de producto, TTL, límite e invalidación | Pruebas `ProductFlowIntegrationTests` y la sección «Ver el SQL que ejecuta EF» |
| Frontend en React: login, token en `localStorage`, interceptor de Axios, guard de rutas, listado con paginación y filtros, formularios de crear y editar | [Frontend (React)](#frontend-react) y su [tabla de equivalencias](#requerimiento-del-enunciado--implementación-en-react) | Abrir http://localhost:3000 e iniciar sesión |

## Estructura de la solución

```
PruebaTecnica.sln
global.json                  SDK 8.0.401 fijado
src/
  Domain/                    Entidades. Sin dependencias.
  Application/               DTOs, interfaces (servicios, repositorios, caché, tokens), servicios, mapeo explícito.
  Infrastructure/            EF Core + MySQL, carga masiva, caché en memoria, JWT, hash de contraseñas.
  Api/                       Controllers, Program.cs, Swagger.
frontend/                    SPA en React (Vite): src/, Dockerfile y nginx.conf.
tests/PruebaTecnica.Tests/   xUnit: pruebas unitarias (Moq) y de integración (Testcontainers + WebApplicationFactory), en `Integration/`.
docs/spike-bulk-insert/      Código del spike que comparó MySqlBulkCopy con inserts por lotes de EF (resultados en la sección de carga masiva).
Dockerfile                   Imagen de la API (multi-etapa).
docker-compose.yml           MySQL + API + frontend.
.env.example                 Variables de ejemplo (de desarrollo) para copiar a .env.
.github/workflows/ci.yml     CI: dos jobs, api y frontend.
AI_NOTES.md                  Cómo se trabajó con IA: decisiones, correcciones y qué se verificó.
```

### Dependencias entre capas

```
                 Api
         ┌────────┴─────────┐
         │                  ┊
         ▼                  ▼
    Application ◄──── Infrastructure
         │
         ▼
       Domain
```

La flecha punteada (`Api` → `Infrastructure`) existe solo para registrar los servicios al arrancar; el resto de `Api` usa únicamente `Application`.

| Capa | Qué contiene | Regla |
|---|---|---|
| Domain | Entidades `Category`, `Product`, `User` | No depende de nada |
| Application | Servicios, DTOs, mapeo manual, interfaces (`IProductRepository`, `IProductBulkWriter`) | No conoce EF ni MySQL |
| Infrastructure | `DbContext`, repositorios, `MySqlBulkCopy`, JWT, PBKDF2, caché | Implementa las interfaces de `Application` |
| Api | Controllers, `Program.cs`, autenticación, manejo de errores | Delgada: solo recibe y delega |

En resumen: `Api → Application`, `Api → Infrastructure` (solo para registrar servicios en
`Program.cs`), `Infrastructure → Application → Domain`. Application define las interfaces
(`ICacheService`, `ITokenService`, `IProductBulkWriter`, repositorios) y Infrastructure las implementa;
así Application no conoce EF, MySQL ni la caché concreta. Los controllers solo usan DTOs.

## Cómo clonar, construir y ejecutar

### Ruta principal: Docker Compose (MySQL + API + frontend)

Los comandos están en el [arranque rápido](#arranque-rápido). `docker compose up --build -d` construye dos imágenes (API y frontend) y levanta tres servicios:

| Servicio | Puerto del host | Qué es |
|---|---|---|
| `mysql` | 3307 (y no 3306, para no chocar con un MySQL local; entre contenedores la API usa `mysql:3306`) | MySQL 8.0 con `--local-infile=1`, healthcheck y un volumen para los datos |
| `api` | 8080 | La API; espera a que MySQL esté "healthy", aplica las migraciones y crea el usuario semilla al arrancar |
| `frontend` | 3000 | La SPA servida por nginx (ver [Frontend en Docker](#frontend-en-docker)) |

El nombre de la carpeta del proyecto es también el nombre del proyecto de Compose, y de él depende el del volumen de datos: dos copias del repositorio
en carpetas con el mismo nombre compartirían la base de datos (y los nombres de contenedor fijos impiden tenerlas arriba a la vez).

Si alguno de esos puertos está ocupado hay que liberarlo o cambiar el número de la izquierda en `docker-compose.yml`
(en el frontend, además, el origen permitido por CORS: `Cors__AllowedOrigins__1` del servicio `api`).

> **Configuración de demostración, no de producción.** El compose fija `ASPNETCORE_ENVIRONMENT=Development`
> para que Swagger esté disponible, y las contraseñas y la clave JWT salen del `.env.example`. En un despliegue
> real se usaría el entorno `Production`, secretos del proveedor y HTTPS.

### Alternativa: ejecutar la API con `dotnet run`

Requisitos: SDK de .NET 8.0.401 (lo fija `global.json`) y Docker solo para MySQL. Si el compose completo está arriba, hay que bajar la API
(`docker compose stop api`) porque usaría el mismo puerto 8080.

```bash
cp .env.example .env
docker compose up -d mysql          # solo la base (puerto 3307, local_infile activo)
set -a; source .env; set +a         # ConnectionStrings__Default, Jwt__Key, Seed__*
export ASPNETCORE_ENVIRONMENT=Development   # para tener Swagger
dotnet build PruebaTecnica.sln
dotnet run --project src/Api --urls http://localhost:8080    # Swagger en /swagger
```

Si falta `ConnectionStrings__Default` o `Jwt__Key`, la API no arranca y lo dice. Con esta API en marcha, el login y las categorías se crean con los
pasos 3 y 4 del arranque rápido.

### Alternativa: el frontend en modo desarrollo (`npm run dev`)

Para editar el frontend con recarga en caliente hace falta Node 22 LTS (`frontend/.nvmrc`; con nvm: `nvm use`) y la API en el puerto 8080
(por ejemplo `docker compose up -d mysql api`). En otra terminal:

```bash
cd frontend
npm ci                   # instala exactamente lo que fija package-lock.json
npm run dev              # http://localhost:5173
```

Abrir **http://localhost:5173** (no `127.0.0.1`: ese es el origen que la API permite; ver [CORS](#cors)). El compose ya permite ese origen. Más detalles en [Frontend (React)](#frontend-react).

### Variables de entorno de la API

| Variable | Para qué | Obligatoria |
|---|---|---|
| `ConnectionStrings__Default` | Cadena de conexión a MySQL (con `AllowLoadLocalInfile=true`) | Sí |
| `Jwt__Key` | Clave de firma de los JWT, mínimo 32 caracteres | Sí: sin ella (o si es corta) la API no arranca y lo dice |
| `Seed__Username`, `Seed__Password` | Usuario semilla que se crea al arrancar si no existe | No, pero sin ellos no hay con quién iniciar sesión (queda un warning en el log) |
| `Jwt__ExpiryMinutes` | Duración del token (60 por defecto) | No |

`.env.example` trae valores de desarrollo obviamente falsos; los reales no se versionan (`.env` está en `.gitignore`).
`Jwt:Issuer` y `Jwt:Audience` están en `appsettings.json`.

### Migraciones (herramienta `dotnet-ef` local)

`dotnet-ef` 8.x va como herramienta local del repositorio (`.config/dotnet-tools.json`), no global:

```bash
dotnet tool restore
dotnet ef migrations add <Nombre> --project src/Infrastructure --startup-project src/Api --output-dir Persistence/Migrations
```

## Endpoints

Todos los endpoints exigen un JWT (cabecera `Authorization: Bearer <token>`) salvo `POST /Auth/login`.
Sin token, con token inválido o vencido: 401. Todavía no hay roles, así que el 403 no aplica.
Los ejemplos suponen la API en `http://localhost:8080` (Docker Compose, o `dotnet run --urls http://localhost:8080`) y la variable `TOKEN` del [arranque rápido](#arranque-rápido).

| Método y ruta | Qué hace |
|---|---|
| `GET /Category` | Lista `[{ "id", "name" }]` ordenada por nombre, sin foto ni descripción y sin paginación (son pocas). **Existe para el formulario de productos y el filtro del listado que pide el enunciado**; es lo único fuera de los endpoints literales del enunciado |
| `POST /Category` | Crea una categoría (se crean "SERVIDORES" y "CLOUD"). 201 con el cuerpo (sin `Location`: no hay `GET /Category/{id}`); nombre duplicado: 409 |
| `POST /Product` | **Carga masiva**: recibe `{ "count": N }` (opcional; 100000 por defecto; de 1 a 1000000), genera productos aleatorios y los inserta. 201 con `{ inserted, elapsedMilliseconds }`; faltan categorías o `count` fuera de rango: 400 |
| `POST /Product/single` | Crea un producto (lo usa el formulario del frontend). 201; categoría inexistente: 400 |
| `GET /Products` | Listado paginado con filtros y búsqueda por nombre |
| `GET /Products/{id}` | Detalle con la categoría y su foto en base64 (cacheado 5 min, ver "Caché"). No existe: 404 |
| `PUT /Products/{id}` | Actualiza e invalida la caché de ese producto. 204; no existe: 404; categoría inexistente: 400 |
| `DELETE /Products/{id}` | Borra e invalida la caché de ese producto. 204; no existe: 404 |
| `POST /Auth/login` | Recibe `{ username, password }` y responde `{ token, expiresAt }`. Credenciales inválidas: 401 |

### Ejemplo: crear un producto

El usuario semilla sale de `Seed__Username` y `Seed__Password`. Las categorías no vienen sembradas: se crean por la API (pasos 3 y 4 del arranque rápido).
Con `$TOKEN` del login:

```bash
curl -X POST http://localhost:8080/Product/single -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"name":"Servidor Dell R750","categoryId":1,"unitPrice":4500.50,"unitsInStock":10}'
```

El login responde `{ "token": "...", "expiresAt": "2026-12-09T18:51:13Z" }`. En Swagger (`/swagger`, en Development):
botón **Authorize**, pegar el token (sin la palabra `Bearer`) y probar los demás endpoints.

`pictureBase64` es opcional en la categoría; si se envía, el detalle del producto la devuelve en `category.pictureBase64`.

### Listado: `GET /Products`

| Parámetro | Por defecto | Notas |
|---|---|
| `page` | 1 | Mínimo 1 |
| `pageSize` | 20 | Entre 1 y 100 |
| `search` | | El nombre contiene el texto (sin distinguir mayúsculas) |
| `categoryId` | | |
| `minPrice`, `maxPrice` | | `minPrice` mayor que `maxPrice`: 400 |
| `discontinued` | | `true` o `false`; sin valor, trae ambos |

El orden es fijo, por `ProductId`: así la paginación es determinista (sin un orden estable, `Skip/Take` puede repetir u omitir filas entre páginas).

```bash
curl -H "Authorization: Bearer $TOKEN" 'http://localhost:8080/Products?search=servidor&categoryId=1&discontinued=false&minPrice=3000&page=1&pageSize=10'
```

```json
{ "items": [ { "id": 1, "name": "Servidor Dell R750", "categoryId": 1, "categoryName": "SERVIDORES", "unitPrice": 4500.50, "...": "..." } ],
  "page": 1, "pageSize": 10, "totalCount": 2, "totalPages": 1 }
```

**Sobre la búsqueda por nombre:** EF genera `ProductName LIKE '%texto%'`. Con el comodín al inicio MySQL
no puede usar el índice de `ProductName`: recorre la tabla. Con 100.000 filas es aceptable; a mayor
escala se usaría un índice `FULLTEXT` con `MATCH ... AGAINST` (o un motor de búsqueda).
El índice sí ayuda al filtro por `categoryId` y a la búsqueda por prefijo.

### Carga masiva: `POST /Product`

Genera productos aleatorios y los inserta de una vez con `MySqlBulkCopy`. Requiere que existan las categorías
`SERVIDORES` y `CLOUD` (se buscan por nombre); si falta alguna responde 400 diciendo cuál y que se crea con `POST /Category`.

```bash
# 100.000 productos (el cuerpo es opcional: sin cuerpo o con {} también carga 100.000)
curl -X POST http://localhost:8080/Product -H "Authorization: Bearer $TOKEN" \
  -H 'Content-Type: application/json' -d '{"count":100000}'
# {"inserted":100000,"elapsedMilliseconds":707}
```

- `count` va de 1 a 1.000.000; fuera de ese rango: 400. Sin token: 401.
- Cada producto va al azar a una de las dos categorías. Nombres según la categoría (`Servidor Dell R750`,
  `Plan Cloud Premium 8 vCPU`), `UnitPrice` de 10,00 a 10000,00, `UnitsInStock` 0-500, `UnitsOnOrder` 0-100,
  `ReorderLevel` 0-50, ~10 % descontinuados y `QuantityPerUnit` "1 unidad".
- La respuesta es 201 sin `Location`: no crea un recurso que se consulte por una sola URL.
- Los productos se generan sobre la marcha (secuencia perezosa) y se escriben en lotes de 50.000 filas, **todos dentro de una
  transacción**: si un lote falla, no queda una carga a medias.
- Los ids autoincrementales quedan con huecos (por ejemplo, 200.000 filas con `max(ProductId)` = 246.605): es normal en las
  cargas masivas de InnoDB, que reserva rangos de ids por adelantado. No afecta a nada.
- Se ejecuta dentro de la petición, sin cola ni segundo plano: con 100.000 filas dura menos de un segundo.

### Caché

Estrategia de caché del detalle de producto, con `IMemoryCache` detrás de `ICacheService` (interfaz en Application,
implementación en Infrastructure).

| Aspecto | Qué se hace |
|---|---|
| Qué se cachea | **Solo** `GET /Products/{id}`: el DTO de detalle completo (con la foto de la categoría en base64), bajo la clave `product:{id}` |
| TTL | 5 minutos, expiración **absoluta** (leer el dato no la prolonga) |
| Límite | 10.000 entradas (`SizeLimit`, cada entrada cuenta 1): con 100.000+ productos consultados la caché no crece sin control. Al llegar al tope, las entradas nuevas no se guardan hasta que haya espacio por expiración o limpieza |
| Invalidación | `PUT` y `DELETE /Products/{id}` eliminan la clave de ese producto después de guardar el cambio |
| Lo que no la toca | `POST /Product/single` y la carga masiva `POST /Product` no leen ni escriben la caché |
| "No encontrado" | Un 404 **no** se guarda: si el producto se crea después, la siguiente lectura lo encuentra |
| Configuración | Sección `Cache` de `appsettings.json` (`ProductDetailTtlMinutes: 5`, `MaxEntries: 10000`); si falta, esos mismos valores |

**Por qué no se cachea el listado (`GET /Products`):** hay demasiadas combinaciones de página, tamaño, búsqueda y
filtros (cada una sería una clave distinta con pocas repeticiones) y cualquier `PUT`, `DELETE` o alta cambiaría el
resultado de muchas de ellas: invalidarlas bien sería frágil. Además esa consulta ya usa índices y proyección
directa (medida en el apartado de rendimiento).

**Limitación aceptada:** si dos peticiones fallan en la caché a la vez para el mismo producto, las dos consultan la base y
la última en terminar deja su valor. No hay bloqueos a propósito: el costo es una consulta repetida, y evitarlo exigiría
sincronización que complica el código. Otras consecuencias que conviene conocer: una petición que lee justo antes de
un `PUT` puede guardar el valor viejo un instante después de la invalidación (el TTL de 5 minutos acota el efecto), y
si alguien cambia la base por fuera de la API (SQL directo, `TRUNCATE`) la caché no se entera hasta que expire.

### Errores

Todos los errores salen como `ProblemDetails` (`application/problem+json`):

| Caso | Código |
|---|---|
| Datos inválidos (campo obligatorio, longitud, rango, categoría inexistente, base64 inválido) | 400 |
| Sin token, token inválido o vencido; o login con credenciales incorrectas | 401 |
| Producto no encontrado | 404 |
| Categoría con nombre repetido | 409 |
| Error inesperado | 500, con mensaje genérico; el detalle va solo al log del servidor |

```json
{ "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5", "title": "Recurso no encontrado", "status": 404, "detail": "No existe el producto 999." }
```

### Ver el SQL que ejecuta EF (para comprobar la caché)

Por defecto el log no muestra las consultas SQL. Para verlas, con Docker Compose basta una variable de entorno en el
servicio `api` (por ejemplo en un archivo de override propio, sin tocar el del repositorio):

```yaml
services:
  api:
    environment:
      Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command: Information
```

Con eso, `GET /Products/{id}` dos veces seguidas deja **un solo** `SELECT` del producto en el log (la segunda sale de la caché).

## Pruebas

```bash
dotnet test PruebaTecnica.sln                                          # todo (unitarias + integración)
dotnet test PruebaTecnica.sln --filter "FullyQualifiedName~Integration"   # solo integración
dotnet test PruebaTecnica.sln --filter "FullyQualifiedName!~Integration"  # solo unitarias
```

**Las de integración necesitan Docker en marcha** (Testcontainers descarga `mysql:8.0` la primera vez y arranca un contenedor en un puerto
aleatorio; no usa el MySQL del `docker-compose` ni ninguna otra base). Sin Docker no se pueden ejecutar (la inicialización de la fixture no logra arrancar el contenedor).
La suite completa (115 pruebas; los tiempos siguientes se midieron cuando eran 113) tardó 18 segundos de reloj desde un clon limpio, incluyendo restaurar y compilar, y unos 13 con la solución ya compilada (medido el 10/12/2026 en un Mac con Apple M2 Pro, con la imagen de MySQL ya descargada); en el runner de GitHub Actions, 27 segundos. Buena parte es arrancar el contenedor y la API.

**Unitarias (79, `Services/`, `Security/`, `Caching/`):** xUnit + Moq sobre los servicios de Application, sin base de datos. Casos felices y errores
(duplicado, categoría inexistente, no encontrado, paginación y filtros, login y hash), la generación de la carga masiva (cantidad exacta, solo las dos
categorías, valores dentro de rango, categoría faltante, validación de `count`), el listado de categorías y la caché (fallo y acierto, invalidación en
`PUT` y `DELETE`, un 404 no se guarda, y la implementación real sobre `IMemoryCache`: valor guardado, límite de tamaño y vencimiento por TTL).

**Integración (36, `Integration/`):** la API real (`WebApplicationFactory<Program>`, con toda su pipeline: JwtBearer, CORS, manejo de errores, EF y la
caché) contra un MySQL 8.0 real en un contenedor (`--local-infile=1`). No se mockea la base ni JwtBearer; los tokens se firman con la misma clave configurada.

| Clase | Qué comprueba |
|---|---|
| `SecurityIntegrationTests` | Sin token: 401 en los 8 endpoints protegidos; firma o cuerpo manipulado: 401; vencido hace solo 1 minuto: 401 (demuestra `ClockSkew` en cero); firmado con otra clave o con otra audiencia: 401; token válido: 200; el token del login funciona; contraseña mala y usuario inexistente dan el mismo 401 con el mismo cuerpo |
| `CategoryRaceIntegrationTests` | 10 `POST /Category` con el mismo nombre a la vez: un 201, nueve 409 y una sola fila. Hay dos pruebas (ver más abajo): la natural y la que **fuerza** la carrera para que el error 1062 del índice único ocurra siempre |
| `BulkLoadIntegrationTests` | `POST /Product` con `count=1000`: 201, 1000 filas, solo en SERVIDORES y CLOUD; sin categorías o con solo una: 400 y cero filas. **Rollback:** el writer real con una secuencia que falla a mitad de la segunda tanda (tras 60.000 filas, lotes de 50.000) deja **0 filas**; una prueba de control confirma que sin fallo sí inserta las 60.000 |
| `ProductFlowIntegrationTests` | Crear, detalle, actualizar, detalle, borrar, detalle 404 contra MySQL, preguntando a la `IMemoryCache` de la API si la clave `product:{id}` está o no (invalidación en `PUT` y `DELETE`, y que crear o un 404 no la llenan); categoría inexistente, id inexistente y cuerpo inválido |
| `ProductListingIntegrationTests` | Siete productos conocidos: paginación (`totalCount`, `totalPages`, última página y página vacía), búsqueda sin distinguir mayúsculas, categoría, rango de precio (límites incluidos), estado, filtros combinados, sin resultados y `minPrice` mayor que `maxPrice` |

**Aislamiento:** hay UN contenedor y UNA API para toda la colección (`[CollectionDefinition]` + `ICollectionFixture`), y xUnit ejecuta las clases de esa colección una
tras otra. Cada prueba empieza con `Products` y `Categories` vacías (`DELETE` en su inicialización; `Users` no se toca porque el usuario semilla se crea una sola vez al arrancar la API).
La configuración se sobrescribe con `UseSetting` (cadena de conexión, `Jwt__Key`, usuario semilla), que gana a las variables de entorno del desarrollador, y una guardia aborta
antes de borrar nada si la API no usa la base del contenedor.

**Se comprobó que pueden fallar** (sabotaje temporal, ya revertido): confirmar por lote en el writer hace fallar la prueba de rollback (`Expected: 0, Actual: 50000`); quitar la conversión del
error 1062 a 409 hace fallar la prueba de carrera forzada (`201, 500 ×9`). Eso reveló que la prueba natural de 10 peticiones, ejecutada con la app ya "caliente", **seguía pasando
sin la conversión** (las 9 respuestas 409 salían de la comprobación previa, no del índice único): por eso existe la versión forzada, que envuelve el repositorio real con un decorador de
prueba que espera a que las 10 peticiones hayan comprobado "¿ya existe?" antes de dejar insertar a ninguna.

**Qué NO cubren:** el frontend (no hay pruebas de React); la carga masiva de 100.000 o 1.000.000 de filas (se midió a mano, ver "Rendimiento"; en pruebas son 1.000 y 60.000);
el rendimiento y la concurrencia real con varias instancias de la API (la caché es por instancia); MySQL distinto de 8.0; ejecución con Docker Compose y HTTPS (la API de las pruebas
corre en memoria con `TestServer`, no por red); y la configuración de producción (las pruebas usan `Development`).

## Integración continua

`.github/workflows/ci.yml` se ejecuta en cada push y pull request sobre `main`: instala el SDK fijado en
`global.json`, restaura, verifica `dotnet format --verify-no-changes`, compila tratando las advertencias como
errores, corre las pruebas (las de integración arrancan un MySQL con Docker, que ya trae `ubuntu-latest`), valida el
`docker-compose.yml` (`docker compose config -q` con los valores de `.env.example`) y construye la imagen Docker de la API.
Un segundo job, `frontend`, corre **en paralelo**: instala Node según `frontend/.nvmrc` (con caché de npm), `npm ci`, `npm run lint`,
`npm run build` y construye la imagen Docker del frontend. No usa secretos. El frontend no tiene pruebas automáticas, así que el job
no tiene paso de pruebas.

## Frontend (React)

SPA en `frontend/`: React con JavaScript (sin TypeScript), Vite, React Router y Axios. No hay librerías de formularios, de estado ni de componentes visuales.
Tiene login, protección de rutas, el listado de productos con filtros y paginación, y los formularios de crear y editar. No hay botón de borrar en la interfaz (el enunciado pide crear y editar; el borrado existe en la API: `DELETE /Products/{id}`).

**Cómo ejecutarlo:** con `docker compose up --build` (en el puerto 3000, sin Node) o en modo desarrollo con `npm run dev`
(ver [Alternativa: el frontend en modo desarrollo](#alternativa-el-frontend-en-modo-desarrollo-npm-run-dev)). Otros comandos, dentro de `frontend/`:
`npm run lint` (oxlint, el linter que trae la plantilla de Vite) y `npm run build` (genera `dist/`). Se inicia sesión con el usuario semilla de `Seed__Username` / `Seed__Password`.

**Variable `VITE_API_URL`:** dirección base de la API. Si no se define, se usa `http://localhost:8080` (para otra dirección en modo desarrollo: `cp frontend/.env.example frontend/.env` y editarla). Vite la incorpora al compilar,
así que no es un secreto (todo lo que empieza por `VITE_` queda visible en el código que baja al navegador).

### Listado de productos

Página `/products` (`pages/ProductsPage.jsx`), alimentada por `GET /Products` y `GET /Category`:

- **Tabla** con id, nombre, categoría, precio, stock y estado (Activo o Descontinuado).
- **Filtros** en un formulario: búsqueda por nombre, categoría (select con "Todas" y las de `GET /Category`), estado (Todos, Activos, Descontinuados) y precio mínimo y máximo.
  Se aplican **al pulsar "Buscar"** (no hay debounce: no se consulta en cada tecla). "Limpiar" vacía el formulario y recarga sin filtros.
  Los precios se validan antes de llamar a la API: número no negativo y mínimo no mayor que el máximo.
- **Paginación:** Anterior y Siguiente (deshabilitados en los extremos y mientras se carga), "Página X de Y", total de resultados y tamaño de página (10, 20 o 50).
  Cambiar un filtro o el tamaño vuelve a la página 1.
- **Estados:** cargando; error con botón "Reintentar" (distingue "no se pudo conectar" —no hubo respuesta— de "el servidor respondió con un error"); y "Sin resultados".
- **Estado en React:** los filtros ya aplicados, la página y el tamaño viven en `ProductsPage`; lo que se está escribiendo en el formulario vive en `ProductFilters`
  (estado local). Un `useEffect` con esas tres cosas como dependencias pide los productos cada vez que cambian.
- **Respuestas atrasadas ("ignore"):** si se cambia de página o de filtro antes de que llegue la respuesta anterior, hay dos peticiones en vuelo y no se garantiza que lleguen en orden;
  si la vieja llegara última, pisaría a la nueva con datos obsoletos (condición de carrera). La función de limpieza del efecto marca esa ejecución con `ignore = true` y su respuesta se descarta.

### Rutas

| Ruta | Pública | Qué muestra |
|---|---|---|
| `/login` | Sí | Formulario de inicio de sesión |
| `/products` | No (guard) | Listado con filtros y paginación; botón "Nuevo producto" y enlace "Editar" por fila |
| `/products/new` | No (guard) | Formulario para crear |
| `/products/:id/edit` | No (guard) | El mismo formulario, precargado, para editar |

`/` y cualquier ruta desconocida llevan a `/products`.

### Formularios de producto (crear y editar)

- **Un solo formulario para los dos casos.** `pages/ProductFormPage.jsx` mira la ruta (`useParams`): sin `:id` es crear (`POST /Product/single`), con `:id` es editar (carga `GET /Products/{id}` y guarda con `PUT /Products/{id}`).
  `components/ProductForm.jsx` no sabe en cuál está: recibe los valores iniciales, las categorías y una función `onSubmit`.
- **Formulario controlado:** un `useState` con un objeto con todos los campos y un `handleChange` que usa el atributo `name` del input (en el checkbox lee `checked`).
- **Validación manual en una función pura** (`validation/productValidation.js`): `validateProduct(valores)` devuelve `{ campo: mensaje }`. Los límites salen de las DataAnnotations de la API,
  para que cliente y servidor coincidan: nombre obligatorio y hasta 100 caracteres; categoría obligatoria; cantidad por unidad hasta 50; precio entre 0 y 99.999.999,99 (acepta punto o coma y se
  normaliza a punto antes de enviar); stock, en pedido y reorden enteros entre 0 y 2.147.483.647. Los números empiezan en `0` (la API toma 0 si no vienen) y no pueden quedar vacíos.
  El listado reutiliza la misma validación para sus filtros de precio.
- **Cuándo se muestran los errores:** al salir de un campo (estado `touched`) o tras intentar enviar. Los errores del cliente no son un estado: se calculan en cada render a partir de los valores.
  Cada input tiene su `label` asociado (`htmlFor`/`id`) y su mensaje bajo el campo. El botón se deshabilita y dice "Guardando..." mientras se guarda (evita el doble envío).
- **Errores del servidor** (`validation/serverErrors.js`): si la API responde 400 con el formato de validación de ASP.NET (`errors`), cada mensaje se muestra bajo su campo
  (las claves llegan como `Name` o `$.unitsInStock`; se normalizan a los nombres del formulario). Cualquier otro error muestra el `detail` (o el `title`) del ProblemDetails como mensaje general.
  Sin conexión: mensaje general y el formulario conserva lo escrito. Limitación: los mensajes de validación de ASP.NET llegan en inglés y se muestran tal cual (el cliente se adelanta con sus mensajes en español, así que solo se ven si el servidor rechaza algo que el cliente dejó pasar).
- **Edición:** muestra "Cargando...", "Producto no encontrado." con enlace de vuelta (404 o un id que no es un número) y un error de conexión con botón "Reintentar". La carga usa un `useEffect` con la bandera `ignore`, como el listado.
- **Mensaje de éxito:** al guardar se navega a `/products` con `navigate('/products', { state: { message } })`. El listado lo lee de `useLocation().state`, lo muestra 4 segundos y lo borra del historial para que no reaparezca al recargar.

### Frontend en Docker

`frontend/Dockerfile` tiene dos etapas, igual que el de la API:

1. **`build`** (`node:22-alpine`): copia primero `package*.json` y hace `npm ci` (mientras no cambien las dependencias, esa capa queda en caché) y luego copia el código y corre `npm run build`.
2. **`runtime`** (`nginxinc/nginx-unprivileged:1.30-alpine`): solo lleva la carpeta `dist` y `nginx.conf`. No tiene Node ni el código fuente, y nginx corre con un usuario **sin privilegios** (`nginx`, uid 101) y por eso escucha en el
   puerto 8080 y no en el 80 (un usuario normal no puede abrir puertos por debajo del 1024). El compose lo publica en el **3000** del host.

`nginx.conf` tiene una sola regla, `try_files $uri $uri/ /index.html`: una SPA solo tiene un archivo real (`index.html`) y rutas como `/products` o `/products/5/edit` existen únicamente en el navegador;
si alguien recarga la página o abre un enlace directo, nginx no encontraría ese archivo y respondería 404. Con la regla devuelve `index.html` y React Router muestra la página correcta.

**Por qué `VITE_API_URL` queda fija al construir la imagen.** Vite no lee variables de entorno cuando la app se ejecuta: al empaquetar (`npm run build`) **reemplaza** `import.meta.env.VITE_API_URL` por el texto de la dirección
dentro del JavaScript que se sirve. Cuando el contenedor ya está construido, el valor está escrito en los archivos de `dist` y cambiar una variable del contenedor no lo modifica. Por eso se pasa como argumento de construcción
(`ARG VITE_API_URL` en el Dockerfile; `build.args` en el compose) y vale `http://localhost:8080`: la dirección con la que **el navegador del usuario** alcanza la API (no el nombre `api` de la red interna de compose,
que el navegador no conoce). No es un secreto: cualquiera puede leerla en el JavaScript del sitio.

**Para cambiarla** (por ejemplo, una API en `https://api.midominio.com`): editar `build.args.VITE_API_URL` en `docker-compose.yml` (o construir con
`docker compose build --build-arg VITE_API_URL=https://api.midominio.com frontend`) y **reconstruir** la imagen (`docker compose up --build`). Además, la API debe permitir el origen del frontend:
agregar su dirección en `Cors__AllowedOrigins__N` del servicio `api`. Una alternativa que no exige reconstruir (un `config.js` generado al arrancar el contenedor) no se implementó: añade piezas que no pide el enunciado.

### CORS

El navegador bloquea las llamadas de una página a otro origen (aquí `localhost:5173` → `localhost:8080`) salvo que la API lo autorice.
La API define una política explícita (`Frontend`) con los orígenes de la sección `Cors:AllowedOrigins` de la configuración
(por defecto `http://localhost:5173`), solo las cabeceras `Authorization` y `Content-Type` y solo los métodos `GET`, `POST`, `PUT` y `DELETE`.
No se usa `AllowAnyOrigin`. Para otro origen, por variable de entorno: `Cors__AllowedOrigins__0=https://mi-front.example.com` (y `__1`, `__2`... para más).
`UseCors` va antes de `UseAuthentication`: la petición de preflight (`OPTIONS`) no lleva token y debe responderse sin autenticar.

### Requerimiento del enunciado → implementación en React

| Requerimiento | Implementación | Archivo |
|---|---|---|
| Login contra la API | Formulario controlado con validación por campo y estado de carga; `POST /Auth/login` | `pages/LoginPage.jsx`, `services/authService.js` |
| Token guardado en `localStorage` | Clave `token`; se escribe al iniciar sesión, se lee al arrancar la app y se borra al cerrar sesión | `context/AuthContext.jsx` |
| Interceptor de Axios | De petición: agrega `Authorization: Bearer <token>`. De respuesta: ante un 401 (salvo en el login) borra el token y lleva a `/login` | `services/api.js` |
| Guard de rutas (el enunciado lo llama AuthGuard) | `ProtectedRoute`: sin token redirige a `/login`; con token renderiza la ruta hija (`Outlet`) | `components/ProtectedRoute.jsx` |
| Enrutamiento modular | Todas las rutas en un archivo con React Router; las privadas cuelgan de `ProtectedRoute` | `routes/AppRoutes.jsx` |
| Estado global de la sesión | Context API: `AuthProvider` y hook `useAuth()` | `context/AuthContext.jsx` |
| Listado de productos con paginación | Tabla; Anterior/Siguiente, "Página X de Y", total y tamaño de página; consulta con `useEffect` | `pages/ProductsPage.jsx`, `components/Pagination.jsx`, `components/ProductTable.jsx` |
| Filtros y búsqueda por nombre | Formulario controlado (texto, categoría, estado, rango de precios) con validación de precios; los parámetros vacíos se omiten al llamar a la API | `components/ProductFilters.jsx`, `services/productService.js` |
| Categorías para el filtro | `GET /Category` al abrir la página | `services/categoryService.js` |
| Formularios con validaciones (Reactive Forms en Angular) | Formulario controlado con validación manual (función pura `validateProduct`); errores por campo al salir del campo o al enviar | `components/ProductForm.jsx`, `validation/productValidation.js` |
| Crear producto | `POST /Product/single` desde `/products/new` | `pages/ProductFormPage.jsx`, `services/productService.js` |
| Editar producto | `GET /Products/{id}` para precargar y `PUT /Products/{id}` para guardar, desde `/products/:id/edit` | `pages/ProductFormPage.jsx` |
| Errores de la API en el formulario | El 400 de validación se muestra bajo cada campo; los demás errores, como mensaje general | `validation/serverErrors.js` |

## Decisiones arquitectónicas

| Decisión | Alternativa descartada | Por qué |
|---|---|---|
| MySQL 8 | PostgreSQL | Cubre el requisito, el autor domina el motor y la carga masiva con MySqlBulkCopy se midió ~14 veces más rápida que EF por lotes. |
| EF Core 8 + Pomelo 8.0.3 | Pomelo 9.x | 8.0.3 es la versión alineada con EF Core 8 / .NET 8. |
| `POST /Product` es la carga masiva y `POST /Product/single` crea uno | `POST /Product/generate` | El enunciado define `POST /Product` como la carga masiva; el alta individual necesita otra ruta. |
| Carga masiva con `MySqlBulkCopy` detrás de `IProductBulkWriter` (interfaz en Application, implementación en Infrastructure) | Inserts por lotes con EF | Medido con 100.000 filas: ~0,6 s contra ~8 s (spike). Requiere `local_infile` (ver más abajo). La alternativa con EF no está implementada: solo documentada. |
| Lotes de 50.000 filas dentro de **una** transacción | Un solo `DataTable` con todo; una transacción por lote | Un lote acota lo que se materializa a la vez; una sola transacción garantiza todo o nada. |
| El servicio de generación arma los productos (sin EF) y entrega una secuencia perezosa al writer | Generar una lista completa en memoria | Con 1.000.000 de filas no se construye una lista de un millón de entidades; además el servicio se prueba sin base de datos. |
| Sin cola ni procesamiento en segundo plano | `Channel<T>` + `BackgroundService` | A 100.000 filas dura menos de 1 s; una cola añadiría complejidad (estado del trabajo, reintentos) sin necesidad. Se menciona como idea de escalado. |
| El middleware de excepciones de .NET 8 no registra los errores controlados (categoría de log en `None`); los 500 los registra el handler propio | Dejar el log por defecto | Por defecto el middleware escribe un `fail` con stack trace por CADA excepción, incluso un 400 o un 404 ya resueltos por el handler: ruido que tapa los errores reales. |
| Categorías "SERVIDORES" y "CLOUD" no se siembran; se crean con `POST /Category` | Seed en migraciones | El flujo de uso las crea por API. `POST /Product` responde 400 si no existen. |
| Capas Domain / Application / Infrastructure / Api, DTOs y mapeo explícito | AutoMapper, entidades expuestas | Menos magia que explicar; las entidades nunca salen de la API. |
| Esquema por Fluent API, una clase `IEntityTypeConfiguration` por entidad | Atributos (`[MaxLength]`, etc.) en las entidades | Domain queda sin referencias a EF; todo el detalle de la base vive en Infrastructure. |
| Migraciones aplicadas al arrancar la API (`Database.Migrate`) | Ejecutar `dotnet ef database update` a mano | Quien clone el repo solo levanta MySQL y ejecuta la API. En producción multi-instancia convendría un paso de despliegue aparte (ver escalado). |
| Datos semilla (usuario) fuera de la migración | `HasData` en migraciones | El usuario se crea al arrancar si no existe, con credenciales de configuración; una migración dejaría la contraseña (aunque sea su hash) en el repositorio. |
| FK `Products → Categories` con `Restrict` | `Cascade` | Borrar una categoría no debe borrar sus productos en silencio. |
| Índices en `Products(CategoryId)` y `Products(ProductName)`; únicos en `CategoryName` y `Username` | Sin índices | Cubren el filtro por categoría y la búsqueda por nombre; los únicos garantizan integridad en la base. |
| `dotnet-ef` como herramienta local con versión fijada (8.0.34) | Herramienta global | La versión queda versionada con el repo y no depende de lo que tenga instalado cada equipo. |
| Puerto 3307 en el host | 3306 | Evita choque con un MySQL local. |
| Servicios con las reglas en Application; repositorios (interfaz en Application, EF en Infrastructure) que llaman a `SaveChanges` | Controllers hablando con el `DbContext` | Las reglas (duplicado, categoría existente) se prueban con Moq sin base de datos; los controllers quedan delgados y sin tipos de Domain. |
| Excepciones de aplicación (`NotFound`, `Conflict`, `Validation`) traducidas a 404/409/400 por un `IExceptionHandler` | `try/catch` en cada controller; códigos de estado devueltos por los servicios | Un único punto de traducción, mismas respuestas `ProblemDetails` siempre y un 500 genérico sin stack trace. |
| Validación de forma con DataAnnotations en los DTOs de entrada; reglas de negocio en el servicio | Librería de validación (FluentValidation) | Sin dependencias nuevas; `[ApiController]` ya responde 400 automáticamente. |
| Listado con `AsNoTracking` y proyección directa al DTO (`Select`), orden fijo por `ProductId` | Cargar entidades y mapear en memoria; orden configurable | Solo se leen las columnas necesarias; la paginación es determinista. |
| `Contains` para la búsqueda por nombre | `FULLTEXT` | Suficiente para el volumen del ejercicio; la nota está en la sección del listado. |
| La unicidad del nombre de categoría se comprueba en el servicio y además la garantiza el índice único; si dos peticiones chocan, el repositorio convierte el error de MySQL en 409 | Solo comprobar antes de insertar | La comprobación previa no es atómica. |
| JWT con la pipeline nativa (`AddAuthentication` + `JwtBearer`), HS256 | Validar el token a mano; ASP.NET Identity | La validación de firma, emisor, audiencia y vencimiento ya está resuelta y probada en el framework; Identity traería tablas y conceptos que el enunciado no pide. |
| Clave JWT por variable de entorno (`Jwt__Key`, mínimo 32 caracteres), validada al arrancar | Clave en `appsettings.json` | Los secretos no se versionan; HS256 necesita al menos 256 bits, y fallar al arrancar con un mensaje claro es mejor que descubrirlo con el primer login. |
| `ClockSkew = 0` | Los 5 minutos por defecto | Con la tolerancia por defecto un token vencido seguiría sirviendo 5 minutos más. Un solo servidor emite y valida, así que no hace falta. |
| PBKDF2 nativo (`Rfc2898DeriveBytes.Pbkdf2`, SHA-256, 600.000 iteraciones, sal aleatoria de 16 bytes por usuario) con comparación en tiempo constante | Librería externa (BCrypt, Argon2); SHA-256 simple | Viene en .NET, sin dependencia nueva; la sal evita hashes iguales para claves iguales y las iteraciones encarecen la fuerza bruta. Se guarda `iteraciones.sal.hash` para poder subir las iteraciones en el futuro sin romper los usuarios existentes. |
| Mismo mensaje 401 para usuario inexistente y contraseña incorrecta | Mensajes distintos | No permite averiguar qué usuarios existen por el mensaje. Tampoco por el tiempo: con un usuario inexistente el login verifica la contraseña contra un **hash de relleno** (mismo formato y 600.000 iteraciones que los reales) antes de responder, así que las dos rutas cuestan lo mismo. Se prefirió al retardo aleatorio porque iguala el costo real en lugar de añadir ruido que se puede promediar. Si se cambian las iteraciones del hasher hay que regenerar el hash de relleno. La igualdad de tiempo no se prueba en el CI (sería frágil); se midió a mano (ver `AI_NOTES.md`). |
| Usuario semilla creado al arrancar desde `Seed__Username` / `Seed__Password`, nunca en la migración | Usuario fijo en el código o en la migración | Las credenciales no quedan en el repositorio. Si ya existe no se toca; si faltan las variables no se crea y se avisa en el log. |
| Política por defecto (`FallbackPolicy`: usuario autenticado) y `[AllowAnonymous]` solo en el login | `[Authorize]` en cada controller | Un endpoint nuevo queda protegido sin que nadie tenga que acordarse. |
| `ITokenService` e `IPasswordHasher` en Application, implementadas en Infrastructure | Usar JWT y PBKDF2 directamente en el servicio | Application no depende de librerías de criptografía ni de JWT; el servicio de login se prueba con Moq. |
| Dockerfile multi-etapa: etapa `build` (SDK) restaura y publica; etapa `runtime` (aspnet) solo ejecuta lo publicado | Una sola imagen con el SDK | La imagen final no lleva compilador ni código fuente: es más pequeña y expone menos superficie. Los `.csproj` se copian antes que el código para que la capa de `restore` se cachee mientras no cambien las dependencias. |
| La API corre con el usuario no root `app` que trae la imagen (`USER $APP_UID`) y puerto 8080 | Correr como root | Si alguien explota la aplicación, no tiene privilegios dentro del contenedor; además un puerto superior a 1024 no exige privilegios. |
| `depends_on` con `condition: service_healthy` | Solo `depends_on`, o reintentos en el código | La API migra la base al arrancar: sin MySQL listo fallaría y se reiniciaría. `service_started` no basta, porque MySQL tarda en aceptar conexiones. |
| El compose define `ASPNETCORE_ENVIRONMENT=Development` | `Production` | Solo para que Swagger esté disponible al probar; está documentado como configuración de demostración. |
| CI en GitHub Actions: restore, format, build sin advertencias, test y docker build | Solo build y test | Cada push se valida solo; el formato y las advertencias fallan el CI en vez de acumularse. |
| Caché solo del detalle (`product:{id}`), TTL 5 min absoluto, tope de 10.000 entradas, invalidación en `PUT` y `DELETE` | Cachear también el listado; TTL deslizante; sin tope | El detalle es una clave simple y fácil de invalidar; el listado tiene demasiadas combinaciones. El tope evita crecer sin control y el TTL absoluto acota cuánto dura un dato viejo. |
| `ICacheService.GetOrCreateAsync(clave, fábrica, ttl)` que no guarda `null`; `RemoveAsync` | Usar `IMemoryCache.GetOrCreateAsync` directo | Un 404 no debe quedar en caché; con la interfaz propia el servicio no conoce `IMemoryCache` y el paso a Redis solo cambia la implementación. |
| Sin bloqueo anti-estampida | `SemaphoreSlim` por clave | Complica el código para evitar, como mucho, una consulta repetida; se documenta como limitación. |
| `Microsoft.EntityFrameworkCore.Database.Command` en `Warning` por defecto | Dejar el log por defecto (Information) | Sin esto cada consulta SQL salía en el log en uso normal. Se activa solo cuando se quiere ver el SQL, con una variable de entorno (ver «Ver el SQL que ejecuta EF»). |
| Frontend en JavaScript (no TypeScript) | TypeScript | Es lo que pide el enunciado y reduce piezas que explicar. |
| Estado de sesión con Context API; sin Redux/Zustand | Librería de estado | Solo hay un dato global (el token); `useState` + Context alcanza. |
| Formularios controlados con validación manual | React Hook Form, Formik | Pocos campos y reglas simples; se ve cada línea de la validación. |
| Filtros que se aplican al pulsar "Buscar" | Consultar en cada tecla (con debounce) | Más simple de explicar y de depurar, y evita decenas de consultas `LIKE '%texto%'` mientras se escribe. |
| `ignore` en la limpieza del `useEffect` | Cancelar con `AbortController`; librería de datos (React Query) | Es el patrón de la documentación de React, no agrega dependencias y resuelve el problema (respuestas que llegan fuera de orden). La petición vieja se completa, pero su resultado se descarta. |
| `GET /Category` (`[{ id, name }]`, sin foto ni descripción, sin paginación) | Pedir las categorías a otro endpoint o dejarlas fijas en el front | El filtro del listado y el formulario necesitan las categorías reales; la proyección evita traer la foto (un blob) de cada una. |
| La tabla y la paginación siguen visibles (atenuadas) mientras carga | Reemplazarlas por "Cargando..." | Los controles no parpadean y, al estar deshabilitados, no se lanzan dos consultas con un doble clic. |
| Un solo formulario (`ProductForm`) y una sola página (`ProductFormPage`) para crear y editar | Dos formularios casi idénticos | Los campos y las reglas son los mismos; lo único que cambia es de dónde salen los valores iniciales y qué llamada se hace al guardar, y eso lo decide la página. |
| Validación en funciones puras (`validateProduct`, `validateDecimal`, `validateInteger`) con los límites de las DataAnnotations | Validar dentro de cada componente; librería de validación | Se explican línea por línea, se reutilizan (el listado valida precios con la misma función) y cliente y servidor rechazan lo mismo. El servidor sigue siendo quien decide: el cliente solo evita viajes inútiles. |
| Los errores 400 de ASP.NET se mapean a los campos del formulario | Mostrar solo un mensaje general | El usuario ve exactamente qué campo falló. Las claves (`Name`, `$.unitsInStock`) se normalizan a los nombres de los campos. |
| Mensaje de éxito en el estado de navegación del router (`navigate(..., { state })`) | Contexto global de notificaciones; librería de toasts; parámetro en la URL | No agrega dependencias ni estado global; vive solo en esa navegación y se borra del historial al leerlo. |
| Decimal como texto con punto o coma, normalizado antes de enviar | `<input type="number">` | `type="number"` depende del idioma del navegador y oculta lo escrito inválido; con texto se controla el mensaje y se acepta la coma. |
| Pruebas de integración con MySQL 8.0 real en un contenedor (Testcontainers) | Proveedor `InMemory` o SQLite de EF Core | InMemory y SQLite no implementan lo que se quiere probar: el índice único y su error 1062, las transacciones y el rollback, `MySqlBulkCopy` con `local_infile`, la colación (mayúsculas/minúsculas en la búsqueda) y las migraciones reales. Una prueba que pasa contra otra base no demuestra nada sobre MySQL. |
| Un solo contenedor y una sola API compartidos por toda la colección | Un contenedor por clase o por prueba | Arrancar MySQL y la API tarda segundos: repetirlo por prueba (36 veces) multiplicaría la duración por mucho. Compartirlo exige que las pruebas no se ejecuten en paralelo entre sí (misma colección de xUnit) y que cada una limpie lo suyo. |
| Limpieza con `DELETE FROM` en la inicialización de cada prueba, sin librerías | Respawn u otra librería de limpieza; recrear la base | Son dos tablas: dos sentencias bastan y se leen en una línea. No se agrega una dependencia para eso. `Users` no se borra para conservar al usuario semilla. |
| Carrera de categorías forzada con un decorador de prueba sobre el repositorio real | Confiar solo en N peticiones paralelas | Con 10 peticiones la carrera depende del tiempo: con la app caliente no ocurría y la prueba no detectaba el defecto. El decorador espera a que todas hayan comprobado "¿ya existe?" y así el error 1062 ocurre siempre. La base sigue siendo la real. |
| Configuración de las pruebas con `UseSetting` más una guardia | Variables de entorno del proceso; editar `appsettings` | No toca archivos versionados, gana a las variables de entorno del desarrollador y la guardia evita que una prueba que borra filas apunte, por error, a la base de desarrollo. |
| El frontend se sirve con nginx como archivos estáticos (`dist`), con `try_files ... /index.html` | Servir con `vite preview` o con Node; no incluir fallback | Una SPA compilada son archivos estáticos: nginx los sirve sin Node ni código fuente, con una imagen mucho más pequeña. Sin el fallback, recargar `/products` daría 404. |
| `nginxinc/nginx-unprivileged` (usuario `nginx`, puerto 8080) en el compose en el puerto 3000 | La imagen `nginx` oficial (root, puerto 80) | El proceso no corre como root, igual que la API; si alguien lo vulnera, tiene menos permisos dentro del contenedor. 3000 es solo el puerto de entrada del host. |
| `VITE_API_URL` se fija al **construir** la imagen (`ARG`) | Leerla al ejecutar (`config.js` generado al arrancar) | Vite la incorpora al empaquetar, así que es lo natural y lo más simple. El costo: cambiar la dirección exige reconstruir la imagen (explicado en "Frontend en Docker"). |
| Dockerfile del frontend con `package*.json` primero y `.dockerignore` (`node_modules`, `dist`, `.env`) | Copiar todo y luego instalar | `npm ci` se repite solo si cambian las dependencias; y no se copian al contexto las dependencias de la máquina ni un `.env` local que cambiaría la dirección de la API. |
| Orígenes de CORS del servicio `api` en el compose: `http://localhost:5173` (desarrollo) y `http://localhost:3000` (frontend del compose) | Un solo origen; `AllowAnyOrigin` | El navegador solo deja llamar a la API desde esos dos orígenes y los dos modos de ejecución funcionan sin tocar nada. |
| CI con dos jobs en paralelo (`api`, `frontend`); el de la API valida el compose con `docker compose config -q` | Un solo job; no validar el compose | Son independientes y así un fallo de uno no tapa al otro. Validar el compose detecta variables obligatorias o sintaxis rotas sin levantar nada. |
| Una sola instancia de Axios con interceptores | `fetch` en cada componente | El token y el manejo del 401 se escriben una vez en lugar de repetirse. |
| CORS con política explícita y orígenes por configuración | `AllowAnyOrigin`; proxy de Vite | Con `AllowAnyOrigin` cualquier sitio podría llamar a la API desde un navegador con un token robado; el origen permitido cambia por entorno sin recompilar. |
| JWT en `localStorage` | Cookie `HttpOnly` | **Es lo que pide el enunciado, pero es vulnerable a XSS:** cualquier script inyectado en la página puede leer el token. Se mitiga en parte porque React escapa lo que dibuja y no se usa `dangerouslySetInnerHTML`; en un sistema real sería preferible una cookie `HttpOnly` con protección CSRF. |
| Lint con oxlint (el de la plantilla actual de Vite) | ESLint | Viene configurado en la plantilla; añadir ESLint sería una dependencia extra. |

### Carga masiva y `local_infile`

`MySqlBulkCopy` envía las filas con `LOAD DATA LOCAL INFILE`: el **cliente** (la API) manda los datos al servidor en un
flujo, en lugar de insertarlos fila a fila con `INSERT`. Por eso es tan rápido, y por eso hay que habilitar `local_infile`.

- **Por qué viene apagado en MySQL 8:** con `LOCAL`, el servidor pide al cliente que le envíe datos de un archivo local.
  Un servidor malicioso (o una conexión interceptada) podría pedir archivos que el cliente nunca quiso enviar; es una
  vía conocida de lectura de archivos del cliente. Por seguridad el valor por defecto es `OFF`.
- **Cómo se habilita:** en el servidor con `--local-infile=1` (ya está en el `docker-compose` y en el contenedor de las pruebas de integración) y
  **también** en el cliente con `AllowLoadLocalInfile=true` en la cadena de conexión. Sin cualquiera de los dos falla con
  `Loading local data is disabled; this must be enabled on both the client and server sides`.
- **Implicación de seguridad:** solo debe usarse en una conexión hacia un servidor de confianza, como aquí (la API habla con
  su propio MySQL dentro de la red de compose). No conviene dejarlo activado en cadenas de conexión que apunten a servidores
  que no controlamos.

**Alternativa si el servidor no permite `local_infile`:** inserts por lotes con EF Core (`AddRange` + `SaveChanges` cada
1.000 o 5.000 filas, con un contexto nuevo por lote). En el spike (100.000 filas, MySQL 8 en Docker) tardó ~8 s frente a
~0,6 s de `MySqlBulkCopy`. No está implementada en la API; solo documentada. Código y números del spike en
`docs/spike-bulk-insert/` y en `AI_NOTES.md`.

### Rendimiento (referencia)

Medido el 9 de diciembre de 2026 en un Mac con Apple M2 Pro (10 núcleos, 16 GB), Docker Desktop (8 GB, 10 CPU), API y MySQL 8.0 en contenedores,
peticiones con `curl` desde el mismo equipo. Son números de referencia de esta máquina, no una garantía. Tiempos de
tres peticiones seguidas (la primera suele ser la más lenta).

**Carga masiva (`POST /Product`)**

| Filas | Tiempo medido por la API | Tiempo total de `curl` |
|---|---|---|
| 100.000 | 639 a 783 ms (cuatro cargas) | ~0,64 a 0,76 s |
| 1.000.000 (máximo permitido) | 5,8 a 6,5 s | ~5,8 s |

La memoria del contenedor de la API pasó de ~68 MiB en reposo a ~155 MiB con 100.000 filas y a ~626 MiB con 1.000.000.
Crece con la cantidad (el recolector de basura no libera de inmediato teniendo memoria disponible); no se perfiló más.

**Lectura con 100.000 filas** (`pageSize` 20 salvo que se indique)

| Petición | Tiempos (s) |
|---|---|
| `GET /Products` (página 1) | 0,072 / 0,012 / 0,009 |
| `GET /Products?page=4000` (offset 79.980) | 0,027 / 0,024 / 0,023 |
| `GET /Products?page=5000` (última página) | 0,027 / 0,026 / 0,033 |
| `GET /Products?search=Dell` | 0,032 / 0,019 / 0,019 |
| `GET /Products?categoryId=1` | 0,012 / 0,008 / 0,007 |
| `GET /Products?categoryId=1&search=Dell` | 0,038 / 0,024 / 0,025 |
| `GET /Products?categoryId=2&page=1000&pageSize=50` | 0,028 / 0,027 / 0,027 |
| `GET /Products?search=zzzz` (sin resultados) | 0,046 / 0,044 / 0,044 |
| `GET /Products/50000` (detalle) | 0,015 / 0,003 / 0,002 |

Con 200.000 filas: página 1 ~0,014 s, `page=9000` ~0,045 s, `search=Dell` ~0,034 s, `categoryId=1` ~0,010 s y detalle ~0,002 s.

**Qué índice usa cada consulta (`EXPLAIN`, 100.000 filas)**

| Consulta | Resultado |
|---|---|
| `WHERE CategoryId = 1 ORDER BY ProductId LIMIT 20` | `type: ref`, usa `IX_Products_CategoryId`. Con solo 2 categorías el índice casi no filtra (estima 49.828 filas de 100.000): sirve más con muchas categorías. |
| `COUNT(*)` con `CategoryId = 1` | `ref` sobre `IX_Products_CategoryId`, `Using index` (cubre la consulta sin leer la tabla). |
| `WHERE ProductName LIKE '%Dell%' ORDER BY ProductId LIMIT 20` | `type: index`, **sin** `possible_keys`: recorre la clave primaria en orden y se detiene al juntar 20 coincidencias. No usa el índice de nombre. |
| `COUNT(*)` con `LIKE '%Dell%'` | Recorre **entero** `IX_Products_ProductName` (99.657 filas, `Using index`): es un escaneo del índice, no una búsqueda. |
| `COUNT(*)` con `LIKE 'Servidor Dell%'` (por prefijo) | `type: range` sobre `IX_Products_ProductName`: aquí sí lo aprovecha. |
| `WHERE ProductId = 50000` | `type: const`, clave primaria, 1 fila. |

La búsqueda `%texto%` no puede seguir el índice porque el comodín va al inicio; con el volumen del ejercicio es rápida,
y a mayor escala se pasaría a `FULLTEXT`.

## Escalado horizontal en la nube

- **API sin estado:** la autenticación es JWT, no hay sesión en servidor; se pueden poner N réplicas detrás de un balanceador.
- **Caché:** `IMemoryCache` vive dentro del proceso: **cada instancia de la API tiene la suya**. Con varias instancias, un producto actualizado en una (que invalida su propia caché) se vería con el dato viejo en las otras hasta que expire el TTL de 5 minutos. En la nube se sustituye por una caché distribuida compartida (por ejemplo Redis) escribiendo otra implementación de `ICacheService`: el servicio de productos no cambia. Es solo una idea: no se implementa aquí ni va en el compose.
- **Base de datos:** réplicas de lectura para `GET /Products`; escritura en la instancia principal.
- **Carga masiva por cola (idea, no implementada):** hoy `POST /Product` inserta dentro de la petición, lo que funciona hasta el millón de filas (~6 s). A mayor escala, o con muchas cargas simultáneas, la petición respondería `202 Accepted` con un id de trabajo, un mensaje iría a una cola (RabbitMQ, SQS, Azure Service Bus) y un worker distinto la procesaría y dejaría consultar su estado. Así la API no se bloquea ni compite por la base con el tráfico normal.

## Mejoras futuras

- Rate limiter en el login (no se incluye por no estar en el alcance).
- ~~Igualar el tiempo de respuesta del login para usuarios inexistentes (calcular un hash de relleno).~~ **Aplicada en esta versión:** si el usuario no existe, el login calcula igualmente el hash de la contraseña recibida contra un hash de relleno, de modo que ambas rutas tardan lo mismo.
- Refresh tokens y roles, si el alcance crece.
- Guardar el JWT en una cookie `HttpOnly` en lugar de `localStorage` (ver la decisión sobre XSS).
- Que el CI arranque el stack (`docker compose up`) y haga una llamada de salud a la API y al frontend antes de terminar. Hoy el CI compila, prueba, valida el estilo y construye las dos imágenes, pero no las ejecuta; el arranque completo se comprobó ejecutando este README desde un clon limpio.

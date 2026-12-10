# AI_NOTES — uso de IA en esta prueba

Documento vivo. Solo hechos reales de la sesión; se actualiza bloque por bloque.
La transcripción de la sesión se publica en `ai-session/` (revisada, sin datos personales ni secretos).

## 1. Decisiones iniciales

Estas decisiones se debatieron en una sesión de planeación aparte (no publicada, con contexto personal); aquí aparecen ya cerradas, con su motivo.

| Decisión | Motivo |
|---|---|
| MySQL 8 (no PostgreSQL) | Cubre el requisito, el autor domina el motor y la carga masiva con MySqlBulkCopy se midió ~14 veces más rápida que EF por lotes. |
| EF Core 8 + Pomelo 8.0.3 | Pomelo 8.0.3 es la versión alineada con EF Core 8 / .NET 8 (arrastra MySqlConnector 2.3.5). Pomelo 9.x apunta a EF Core 9; se descartó para no mezclar versiones con el SDK 8.0.401 fijado. |
| React JS sin TypeScript, sin librerías de formularios/estado | Lo pide el alcance; menos superficie que explicar en la sustentación. |
| El PDF del enunciado no se sube | Es confidencial; el README lo resume con palabras propias. |
| `global.json` con SDK 8.0.401 | El `dotnet` por defecto del equipo es el 10; hay que fijar el 8. |
| Carga masiva con `MySqlBulkCopy` detrás de `IProductBulkWriter` (ver spike) | Medido: ~14x más rápido que EF por lotes. Requiere `local_infile` activo (ver §4). EF por lotes queda documentado como alternativa. |
| `POST /Product` = carga masiva (`{count}`, 100000 por defecto); alta individual en `POST /Product/single` | El enunciado define `POST /Product` como la carga masiva. Reemplaza la idea inicial de `POST /Product/generate`. |
| Categorías "SERVIDORES" y "CLOUD" creadas vía `POST /Category`, no sembradas | `POST /Product` responde 400 con mensaje claro si no existen. |
| Sin rate limiter en el login ni cola con `Channel` | No están en el enunciado; el limiter queda como mejora futura en el README. Regla: todo extra debe justificarse con una frase o se quita. |
| `ICacheService` e `ITokenService` definidas en Application, implementadas en Infrastructure | Application no referencia EF, MySQL ni caché concreta. |

| Esquema con Fluent API (una clase por entidad), migración inicial y `Database.Migrate` al arrancar | Domain sin referencias a EF; quien clone el repo solo levanta MySQL y ejecuta la API. |
| Usuario semilla fuera de la migración (se crea al arrancar, bloque 5) | Evitar credenciales (aunque sea el hash) dentro de una migración versionada. |
| MySQL en compose con puerto 3307 en el host, `--local-infile=1`, healthcheck y volumen | El 3306 del equipo ya está ocupado por otro MySQL. Credenciales por `.env` (no versionado) con `.env.example` versionado. |
| `dotnet-ef` 8.0.34 como herramienta local | La global del equipo es la 10. |

## 2. Dónde ayudó la IA

- Bloque 6: caché del detalle de producto (`ICacheService`, `MemoryCacheService`, invalidación en PUT/DELETE) y 17 pruebas unitarias nuevas.
- Bloque 4: carga masiva (`POST /Product`, `IProductBulkWriter`, `MySqlBulkCopy` por lotes en una transacción), 18 pruebas unitarias nuevas y mediciones de rendimiento.
- Bloque 4A: Dockerfile multi-etapa, servicio `api` en el compose y workflow de CI.
- Bloque 5: seguridad JWT (login, PBKDF2, usuario semilla, política por defecto, Swagger con Authorize) y 17 pruebas unitarias nuevas.
- Bloque 3: servicios, repositorios, DTOs, mapeo explícito, controllers, manejo de errores y 23 pruebas unitarias.
- Bloque 2: entidades, configuraciones EF, migración inicial, compose y arranque con migraciones automáticas.
- Bloque 1: esqueleto de la solución (sln, 4 capas + pruebas, referencias, limpieza de la plantilla) y README inicial.
- Paso 1: preparar el spike de carga masiva (código, ejecución en Docker, medición) y redactar estas notas.
- Verificar la compatibilidad Pomelo/EF Core antes de elegir versión (ver §3: la primera versión que `dotnet add package` instaló era Pomelo 9.0.0).

## 3. Dónde se corrigió o ignoró a la IA

- `dotnet add package Pomelo.EntityFrameworkCore.MySql` sin versión instaló la 9.0.0 (EF Core 9) en un proyecto net8.0. Se corrigió fijando 8.0.3 y quitando la referencia directa a MySqlConnector 3.0.0, que no es la que usa Pomelo 8.
- Bloque 1: la plantilla `webapi` genera `WeatherForecast` (controller y modelo); se borraron por no ser parte del enunciado. Se borró también el `.http` de ejemplo y el `UnitTest1.cs` vacío de xunit. Se conservó Swagger (viene en la plantilla).
- Alcance: el plan inicial incluía rate limiter en login y una cola con `Channel` como extra; se retiraron por no estar en el enunciado.
- Bloque 2: `CLAUDE.md` se actualizó a petición directa del autor con los ajustes acordados (carga masiva en `POST /Product`, categorías sin sembrar, sin rate limiter, interfaces en Application). Una petición equivalente llegó antes desde otra sesión y no se aplicó hasta que el autor la confirmó en esta.
- Bloque 2: la primera comprobación de la API dejó la base solo con `__EFMigrationsHistory` y "No migrations were applied". Causa: se ejecutó con `--no-build` y el binario era anterior a la migración recién creada. Se recompiló y la migración se aplicó. No era un fallo del código.
- Bloque 2: `dotnet build` falló con `MSB4062` (tarea de la extensión C# Dev Kit de VS Code que apunta a System.Runtime 10) porque el entorno de la sesión traía definidas `CustomAfterMicrosoftCommonTargets` y `CustomAfterMicrosoftCommonCrossTargetingTargets`. Se resolvió quitando esas dos variables solo en los comandos de la sesión; el repo no cambia. Al construir fuera de esa sesión no aplica.
- Bloque 3: al comprobar con `curl` que `POST /Category` devuelve `Location`, se creó por error una categoría `TEMP` en la base de desarrollo; se eliminó con `DELETE` en `mysql` antes de seguir. Quedó solo SERVIDORES y CLOUD.
- Bloque 3: los mensajes de validación automáticos de DataAnnotations salen en inglés ("The Name field is required."), mientras que los de las reglas propias salen en español. Se deja así (no hay requisito de idioma y localizarlos añadiría configuración); queda anotado como inconsistencia conocida.
- Bloque 3: `POST /Category` devolvía `Location` apuntando a `/Category/{id}`, una ruta que no existe (el enunciado no pide `GET /Category/{id}`). La IA lo dejó señalado como duda y el autor decidió quitar el `Location`; desde el bloque 5 responde 201 solo con el cuerpo.
- Bloque 5: `dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer --version "8.0.*"` dejó la versión flotante `8.0.*` en el `.csproj`; se fijó a 8.0.34 para que la compilación sea reproducible. El paquete arrastra `System.IdentityModel.Tokens.Jwt` 7.7.3; Infrastructure usa esa misma versión.
- Bloque 5: la primera compilación falló porque `IConfigurationSection.Get<T>()` pertenece a `Microsoft.Extensions.Configuration.Binder`, que Infrastructure no referencia. En lugar de agregar un paquete solo para leer cuatro valores, `JwtOptions.FromConfiguration` los lee directamente de `IConfiguration`.
- Bloque 4A: la primera versión del Dockerfile fijaba `ASPNETCORE_URLS=http://+:8080`. Al arrancar el contenedor, el log mostró `warn ... Overriding HTTP_PORTS '8080' and HTTPS_PORTS ''. Binding to values defined by URLS instead`: las imágenes de ASP.NET 8 ya traen `ASPNETCORE_HTTP_PORTS=8080`, así que la línea sobraba. Se quitó y se confirmó con `printenv` en la imagen (HTTP_PORTS=8080, URLS sin definir).
- Bloque 4A: se intentó `.dockerignore` con `.github/` y `*.md`; se quitaron porque no estaban en lo pedido ni hacían falta (el Dockerfile solo copia `src/`).
- Bloque 4: el primer mensaje cuando faltaban las dos categorías salió con mala gramática: "Falta la categoría 'SERVIDORES' y 'CLOUD'. Créela con ...". Se corrigió con singular/plural ("Falta la categoría 'CLOUD'" / "Faltan las categorías 'SERVIDORES' y 'CLOUD'. Créelas ...") y la prueba unitaria ahora comprueba ambos textos. La versión de dos categorías faltantes solo quedó cubierta por la prueba unitaria tras la corrección; el recorrido con `curl` de ese caso se hizo antes del arreglo.
- Bloque 4: el mensaje de `count` fuera de rango salió como "entre 1 y 1,000,000" (formato `N0`, con la cultura del contenedor). Se cambió a números sin formato: "entre 1 y 1000000".
- Bloque 4: al revisar el log de la API se vio que `ExceptionHandlerMiddleware` de .NET 8 escribe un `fail:` con stack trace por cada excepción, aunque un `IExceptionHandler` la resuelva: un simple 400 (`count=0`) quedaba como error en el log. Esto contradecía lo afirmado antes (que solo los 500 irían al log). Se puso la categoría de log del middleware en `None` en `appsettings.json` y el handler propio registra solo los 500. Verificado: tras un 400, un 404 y un 409, 0 entradas `fail:`; con MySQL detenido, el 500 sigue registrándose (3 entradas `fail:`: dos de EF y la del handler).
- Bloque 4: la primera lectura de la base con el cliente `mysql` mostró nombres como "Est�ndar". No era un error de datos: el cliente usaba otro juego de caracteres. Con `--default-character-set=utf8mb4`, y con `hex(ProductName)` (`C3A1` para "á"), la codificación UTF-8 es correcta. (Una consulta `LIKE '%Ã%'` dio 50.244 coincidencias por la colación insensible a acentos: falso positivo, no mojibake.)
- Bloque 4: la API de producción del compose no cambia el comportamiento de memoria esperado: se esperaba que los lotes de 50.000 filas dejaran la memoria casi plana, pero el contenedor creció con la cantidad de filas (ver mediciones). No se corrigió ni se perfiló; se documenta tal cual.
- Bloque 6: desde el bloque 3, `ProductService.CreateAsync` terminaba llamando a `GetByIdAsync` para devolver el detalle. Al volver cacheado `GetByIdAsync`, ese camino habría guardado el producto recién creado en la caché, contra lo pedido ("POST /Product/single no toca la caché"). Se separó un `LoadDetailAsync` sin caché que usan el alta y la fábrica de la caché; hay una prueba con `VerifyNoOtherCalls` sobre `ICacheService` que lo garantiza.
- Bloque 6: la primera versión de las pruebas de TTL comprobaba también que el valor "seguía vivo dentro del TTL" y que el TTL es absoluto, con esperas de decenas de milisegundos. Esas aserciones pueden fallar en un runner lento (la espera real supera el TTL) y dar un fallo intermitente en CI. Se dejó solo la que no puede romperse por esperar de más (vence tras el TTL) y se cubre "sigue vivo" con un TTL largo. Quedaron 75 pruebas (de 76).
- Bloque 6: el log de comandos de EF ya estaba en `Information` por defecto (porque `Logging:LogLevel:Default` es `Information`): cada SQL salía siempre. Para cumplir "activarlo solo para la verificación", se dejó `Microsoft.EntityFrameworkCore.Database.Command` en `Warning` en `appsettings.json` y se activó con una variable de entorno (`Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command=Information`) desde un archivo de override de compose fuera del repo, que se borró al terminar. Comprobado al final: sin el override, `GET` del detalle deja 0 comandos `Executed DbCommand` en el log.
- Bloque 6, fallos propios de la verificación: (1) el id 54321 que elegí no existe (los ids de la carga masiva tienen huecos: 100.000 filas con `max(ProductId)` = 115.535), así que mi primera "doble lectura" fue 404 dos veces; se repitió con un id que existe (65536, elegido con `select ... offset 50000`); (2) mi primer contador de `SELECT` usaba un patrón con comillas mal escapadas y dio 0; (3) el listado de "comandos SQL del PUT" salió vacío porque mi filtro no contaba el prefijo del log de compose; (4) el primer script de tiempos dio `n=1` y `0.00 ms` (curl fallando) y no se identificó la causa; se reescribió como archivo, con comprobación del código HTTP 200 en cada petición, y dio n=40. Ninguno afectó al código del repo.
- (Se irá completando con correcciones reales de los siguientes bloques.)

## 4. Qué se verificó corriendo

### Spike: carga de 100.000 productos (MySQL 8.0.46 en Docker, contenedor desechable, puerto 3399)

Entorno: macOS arm64, .NET 8.0.401, Release, MySQL `mysql:8.0` con `--local-infile=1`. La tabla se trunca antes de cada ejecución; ambos métodos insertan los mismos datos (semilla fija). Tabla `Products` con FK a `Categories`, 100.000 filas, 3 repeticiones cada uno.

| Método | Run 1 | Run 2 | Run 3 |
|---|---|---|---|
| `MySqlBulkCopy` (un solo `WriteToServerAsync` desde `DataTable`) | 0,63 s | 0,56 s | 0,60 s |
| EF Core, `SaveChanges` cada 1.000 filas (contexto nuevo por lote, `AutoDetectChanges` off) | 9,50 s | 8,15 s | 8,13 s |
| EF Core, `SaveChanges` cada 5.000 filas (ídem) | 8,37 s | 7,95 s | 7,92 s |

Las tres ejecuciones dejaron 100.000 filas (verificado con `COUNT(*)`).

**Hallazgo clave:** con `local_infile` en `OFF` en el servidor (que es el valor por defecto de MySQL 8; aquí se activó con `--local-infile=1`), `MySqlBulkCopy` falla con
`MySqlException: Loading local data is disabled; this must be enabled on both the client and server sides`.
Se exige activarlo en servidor **y** en cliente (`AllowLoadLocalInfile=true` en la cadena de conexión).

**Decisión:** `POST /Product` (carga masiva) usa `MySqlBulkCopy` detrás de `IProductBulkWriter`. En `docker-compose` y en Testcontainers el MySQL se levanta con `--local-infile=1`, y el README lo documenta, junto con la alternativa EF por lotes (~8 s, sin requisito de servidor) si el despliegue no permite `local_infile`. Implicación de seguridad a mencionar: `LOAD DATA LOCAL` solo se activa en la conexión que lo pide.

Caveat: es un spike en una máquina local con MySQL en contenedor; los números sirven para comparar métodos, no como valor absoluto. El código está en `docs/spike-bulk-insert/Program.cs.txt` (extensión `.txt` para que no entre en ningún build).

### Otros hechos verificados

- Docker 29.1.3 (arm64) funciona; el contenedor del spike se eliminó al terminar. No se tocó el MySQL local ni los demás contenedores existentes.
- SDKs disponibles: 8.0.401 está instalado en `/usr/local/share/dotnet`.

### Bloque 1 — esqueleto

- `dotnet --version` con `global.json` devuelve 8.0.401 (el `dotnet` por defecto del equipo es el 10).
- `dotnet build PruebaTecnica.sln`: 0 advertencias, 0 errores.
- `dotnet run --project src/Api` en Development: `GET /swagger/index.html` responde 200.
- `dotnet format --verify-no-changes` sobre la solución: sin cambios pendientes.
- Referencias entre proyectos revisadas en los `.csproj`: Domain sin dependencias; Application → Domain; Infrastructure → Application; Api → Application + Infrastructure; Tests → Application + Api. Application no tiene paquetes NuGet.

### Bloque 2 — Domain y EF (MySQL en compose)

- `docker compose up -d`: el contenedor `pruebatecnica-mysql` pasó a `healthy`; `show variables like 'local_infile'` devuelve `ON`.
- `dotnet tool restore` instala `dotnet-ef` 8.0.34 desde `.config/dotnet-tools.json`.
- `dotnet ef migrations add InitialCreate` generó la migración; el `Up` solo crea tablas e índices, sin datos semilla.
- Primer arranque de la API contra esa base: log `Applying migration '20261209180318_InitialCreate'`; `GET /swagger/index.html` responde 200. Segundo arranque: "No migrations were applied" (idempotente).
- Con `mysql` dentro del contenedor: tablas `Categories`, `Products`, `Users` y `__EFMigrationsHistory`; `Users` y `Categories` con 0 filas. Índices: `Categories.CategoryName` único, `Products.CategoryId`, `Products.ProductName`, `Users.Username` único. Tipos: `Picture` mediumblob, `UnitPrice` decimal(10,2), `ProductName` varchar(100), `CategoryName` varchar(50). FK `Products → Categories` con `RESTRICT`.
- Sin `ConnectionStrings__Default` la API falla al arrancar con el mensaje "Falta la cadena de conexión...".
- `dotnet build`: 0 advertencias, 0 errores; `dotnet format --verify-no-changes` pasa (exit 0).
- No verificado todavía: carga masiva con `MySqlBulkCopy` desde la API (bloque 4), usuario semilla (bloque 5), pruebas automáticas (bloque 7).

### Bloque 3 — categorías y productos

Contra la API (`dotnet run`, puerto 5099) y MySQL del compose, con `curl`:

- `POST /Category`: SERVIDORES (con imagen) y CLOUD → 201 con `Location`. Nombre repetido → 409. Sin nombre → 400. Base64 inválido → 400.
- `POST /Product/single`: 5 productos → 201 con el detalle y la categoría. Categoría 99 → 400. Nombre vacío y precio negativo → 400.
- `GET /Products` (5 productos): totalCount 5 y totalPages 1 por defecto. `pageSize=2`: páginas 1, 2 y 3 con 2, 2 y 1 filas, y la página 9 vacía. `search=servidor` y `search=SERV` → 3 filas (no distingue mayúsculas). `categoryId=2` → 2. `minPrice=300&maxPrice=3200` → 2. `minPrice=1000` → 2. `discontinued=true` → 2. `discontinued=false&categoryId=1` → 2. Filtros combinados con `pageSize=1` → totalCount 2, totalPages 2.
- Errores del listado: `pageSize=101` → 400, `page=0` → 400, `minPrice=100&maxPrice=10` → 400, `discontinued=quizas` → 400.
- `GET /Products/1`: detalle con `category.pictureBase64` = `iVBORw0KGgo=`; `/Products/3` con `pictureBase64` null; `/Products/999` → 404; `/Products/abc` → 404 (la ruta exige entero).
- `PUT /Products/5` → 204 y el detalle refleja el cambio (incluida la categoría). Producto 999 → 404, categoría 99 → 400, nombre vacío → 400.
- `DELETE /Products/4` → 204; luego `GET` y otro `DELETE` → 404.
- SQL real de la búsqueda (log de EF): `WHERE ProductName LIKE @param` con el comodín en el parámetro, `ORDER BY ProductId LIMIT/OFFSET`, un `COUNT(*)` aparte y un SELECT con solo las columnas del DTO (más `INNER JOIN Categories` para el nombre). Es decir, no usa el índice de `ProductName` para `%texto%`.
- Error 500: con el contenedor MySQL detenido, `GET /Products` → 500 `ProblemDetails` con "Ocurrió un error inesperado."; la respuesta no contiene "exception" ni "at ..."; el detalle sí queda en el log del servidor. Tras reiniciar MySQL, `GET /Products` → 200.
- `dotnet test`: 23 pruebas, 0 fallos. `dotnet build`: 0 advertencias. `dotnet format --verify-no-changes`: exit 0. Búsqueda en `src/Api`: ningún `using PruebaTecnica.Domain` en controllers, handler ni Program.
- No verificado todavía: la rama de `ConflictException` por carrera (dos inserciones simultáneas con el mismo nombre, que captura el error 1062 de MySQL en el repositorio) no tiene prueba automática; llegará con la prueba de integración del bloque 7.

### Bloque 5 — seguridad con JWT

Contra la API y el MySQL del compose, con `Jwt__ExpiryMinutes=1` y las variables del `.env`:

- Arranque: log "Usuario semilla 'admin' creado."; en la tabla `Users` una fila con el hash `600000.<sal>.<hash>` (76 caracteres). Segundo arranque: no se duplica (1 fila) y no se vuelve a crear. Sin `Seed__*`: `warn: DatabaseInitializer ... no se crea el usuario semilla`.
- `POST /Auth/login` correcto → 200 `{token, expiresAt}`. Token decodificado: header `{"alg":"HS256","typ":"JWT"}`; payload `sub:"1"`, `unique_name:"admin"`, `nbf`, `exp`, `iss:"PruebaTecnica.Api"`, `aud:"PruebaTecnica.Client"`; `exp - nbf = 60` segundos, y `expiresAt` coincide con `exp`.
- `GET /Products` sin token → 401 (`WWW-Authenticate: Bearer`); con token → 200 con los datos; con el payload manipulado (`unique_name` cambiado a `root`, misma firma) → 401 `invalid_token`; con basura (`abc.def.ghi`) → 401.
- `GET /Products/1`, `POST /Category`, `POST /Product/single` y `DELETE /Products/1` sin token → 401 los cuatro.
- Token vencido: 3 segundos después de `expiresAt`, `GET /Products` → 401 "The token expired at '12/09/2026 18:51:13'" (con `ClockSkew` en cero); un login nuevo vuelve a dar 200.
- Login con contraseña incorrecta y con usuario inexistente → 401 con cuerpos idénticos: `{"title":"No autenticado","status":401,"detail":"Usuario o contraseña incorrectos."}`. Sin contraseña → 400.
- Arranque sin `Jwt__Key` → "Falta la clave JWT. Defina la variable de entorno Jwt__Key (mínimo 32 caracteres)."; con 10 caracteres → "La clave JWT es demasiado corta (10 caracteres)...". En ambos casos la API no arranca.
- Swagger UI responde 200 (no pasa por la política por defecto) y `swagger.json` declara el esquema `Bearer` (http, bearer, JWT). La contraseña semilla no aparece en ninguno de los logs de las ejecuciones.
- `POST /Category` con token → 201 con el cuerpo y sin cabecera `Location` (verificado con `curl -i`; la categoría de prueba se borró de la base).
- Observación: en `swagger.json` el requisito de seguridad es global, no por operación; el login también muestra el candado aunque es público. No afecta al funcionamiento.
- `dotnet test`: 40 pruebas, 0 fallos (hash con sal distinta, verificación correcta/incorrecta/formato inválido, token con claims `sub` y `unique_name`, HS256, emisor, audiencia, expiración, firma válida solo con la misma clave, login correcto y los dos fallos con el mismo mensaje). `dotnet build`: 0 advertencias.
- No verificado todavía: el flujo completo contra la pipeline real de `JwtBearer` en una prueba automática (llega con la integración de Testcontainers del bloque 7); la diferencia de tiempos del login para usuarios inexistentes (limitación documentada, no medida).

### Bloque 4A — Docker y CI (verificación local)

- `docker compose down` en el proyecto y clon limpio del repositorio local en una carpeta temporal fuera del proyecto (con `git clone`, solo lo versionado); `cp .env.example .env`; `docker compose up --build -d` terminó con exit 0. El puerto 8080 del host estaba libre.
- Estado: `pruebatecnica-mysql` healthy (3307→3306) y `pruebatecnica-api` arriba (8080→8080). El log de la API muestra `Applying migration '20261209180318_InitialCreate'`, `Usuario semilla 'admin' creado.`, `Now listening on: http://[::]:8080`, `Hosting environment: Development`.
- Dentro del contenedor, `id` devuelve `uid=1654(app)`: la API no corre como root.
- `GET /Products` sin token → 401; `POST /Auth/login` → 200; `GET /Products` con token → 200 (lista vacía); `POST /Category` de SERVIDORES y CLOUD → 201 los dos; `GET /swagger/index.html` → 200. Tablas `Categories`, `Products`, `Users` y `__EFMigrationsHistory`; `local_infile` = ON.
- Imagen final de la API: 367 MB. Se repitió todo el recorrido con el Dockerfile corregido (sin `ASPNETCORE_URLS`): migración, semilla, login 200, `GET /Products` 200 con token y 401 sin él.
- Los pasos del CI se ejecutaron antes en local con el mismo comando: `dotnet format --verify-no-changes` (exit 0), `dotnet build -c Release -p:TreatWarningsAsErrors=true` (0 errores) y `dotnet test` (40 pruebas, 0 fallos).
- Avisos que siguen en el log y no se corrigen: dos `warn` de DataProtection ("Storing keys in a directory ... may not be persisted outside of the container"); la API no usa Data Protection para nada (los JWT no dependen de él), así que no afecta.
- Los datos de la base de desarrollo del proyecto (volumen anterior) no se tocaron; el clon usó su propio volumen, que se eliminó con `docker compose down -v`.

### Bloque 4A — resultado real del CI en GitHub Actions

- Push `793fc60..43794aa` a `main`. Ejecución 48381292105 del workflow `CI`: **success** en 1 min 23 s. Pasos en verde: restore, format, build con advertencias como error, test, docker build de la API.
- No hubo ningún fallo del CI en esta ejecución, por lo que no hay corrección que registrar: los mismos pasos ya se habían corrido en local antes de empujar (ver arriba).
- Anotación del runner, sin afectar al resultado: "Node.js 20 is deprecated. The following actions target Node.js 20 but are being forced to run on Node.js 24: actions/checkout@v4, actions/setup-dotnet@v4". Queda como aviso a revisar (subir esas acciones a una versión que ya use Node 24) cuando haya una versión estable; no se cambió porque el pipeline funciona y no se verificó cuál es la versión adecuada.
- Las acciones se referencian por etiqueta mayor (`@v4`), no por SHA; el SDK de .NET sí queda exacto por `global.json` (8.0.401).

### Bloque 4 — carga masiva (verificación en el compose)

Base de desarrollo recreada con `docker compose down -v` y `docker compose up --build -d`; API en contenedor con `local_infile` activo. Máquina: Apple M2 Pro (10 núcleos, 16 GB), Docker Desktop con 8 GB y 10 CPU.

1. **Sin categorías:** `POST /Product {"count":100000}` → 400 `"Falta la categoría 'SERVIDORES' y 'CLOUD'. Créela con POST /Category antes de la carga masiva."` (texto anterior a la corrección gramatical). Con solo SERVIDORES creada → 400 `"Falta la categoría 'CLOUD'. ..."`. Productos en la base tras los 400: 0.
2. **100.000 filas:** `{"inserted":100000,"elapsedMilliseconds":707}`, `curl` 0,764 s, HTTP 201. `SELECT COUNT(*)` = 100000. Distribución: CLOUD 50.244 (50,2 %), SERVIDORES 49.756 (49,8 %). Descontinuados 10.197 (10,2 %); `UnitPrice` entre 10,03 y 9999,98; `UnitsInStock` 0 a 500; `UnitsOnOrder` máx. 100; `ReorderLevel` máx. 50. Nombres con tildes correctos en UTF-8. Hay 93 nombres distintos en 100.000 filas (combinaciones de marca/modelo y nivel/vCPU): el índice de nombre tiene cardinalidad 94.
3. **Errores:** `count` 0, 1000001 y -3 → 400 `count debe estar entre 1 y 1,000,000.`; `"count":"muchos"` → 400 de validación del binder (`The JSON value could not be converted to System.Int32`); sin token → 401. Total en la base tras los errores: 100000 (sin cargas a medias).
4. **Lectura con 100.000 filas** (3 mediciones de `curl`, segundos): `/Products` p. 1: 0,072 / 0,012 / 0,009; `page=4000`: 0,027 / 0,024 / 0,023; `page=5000`: 0,027 / 0,026 / 0,033; `search=Dell`: 0,032 / 0,019 / 0,019; `categoryId=1`: 0,012 / 0,008 / 0,007; `categoryId=1&search=Dell`: 0,038 / 0,024 / 0,025 (totalCount 7.110); `categoryId=2&page=1000&pageSize=50`: 0,028 / 0,027 / 0,027; `search=zzzz`: 0,046 / 0,044 / 0,044; `/Products/50000`: 0,015 / 0,003 / 0,002.
   - **EXPLAIN:** `CategoryId = 1 ... ORDER BY ProductId LIMIT 20` → `type: ref`, `key: IX_Products_CategoryId` (rows 49.828); `COUNT(*)` por categoría → `ref`, `Using index`; `LIKE '%Dell%'` (lista) → `type: index`, `possible_keys: NULL`, `key: PRIMARY`, rows 20; `COUNT(*)` con `LIKE '%Dell%'` → `type: index` sobre `IX_Products_ProductName`, rows 99.657 (escaneo completo del índice); `LIKE 'Servidor Dell%'` → `type: range` sobre `IX_Products_ProductName`; `ProductId = 50000` → `const`, `PRIMARY`. El índice de categoría casi no discrimina porque solo hay 2 categorías.
5. **Segunda carga:** `POST /Product` **sin cuerpo** → 201 `{"inserted":100000,"elapsedMilliseconds":742}`; total 200.000 (CLOUD 100.355, SERVIDORES 99.645), sin errores. Con 200.000 filas: p. 1 ~0,014 s, `page=9000` ~0,045 s, `search=Dell` ~0,034 s, `categoryId=1` ~0,010 s, detalle ~0,002 s.
6. **Cuerpo `{}`** → 201, 639 ms. **Hueco en los ids:** con 200.000 filas, `max(ProductId)` = 246.605 (InnoDB reserva rangos de autoincremento en inserciones masivas); los ids 50000, 100000 y 150000 existen (200 en `GET`).
7. **Límite superior:** `count=1000000` → 5788 ms y 6542 ms en dos cargas, HTTP 201, filas en la base según lo esperado. Memoria del contenedor de la API (reiniciado antes de cada una): 68 MiB en reposo; máximo muestreado 155 MiB con 100.000 filas y 626 MiB con 1.000.000.
8. La base de desarrollo quedó vacía de productos (`TRUNCATE`; las dos categorías se conservan) tras llegar a 2.400.000 filas en las pruebas.
- Verificación local previa al push: `dotnet build -p:TreatWarningsAsErrors=true` sin advertencias, `dotnet test` con 58 pruebas sin fallos y `dotnet format --verify-no-changes` en 0.
- No verificado todavía: el rollback de la transacción cuando un lote falla a mitad de camino (no hay forma de provocarlo desde la API; lo cubrirá la prueba de integración del bloque 7). Tampoco se probó la carga con `local_infile` apagado en el servidor desde la API (el spike ya mostró el mensaje de error de MySqlConnector).
- CI del bloque 4: push `0ea8c7d..33c0802`; ejecución 48384738348 del workflow `CI` en GitHub Actions: **success** en 1 min 12 s (restore, format, build con advertencias como error, test y docker build en verde). Sin fallos que corregir.

### Bloque 6 — caché del detalle (verificación en el compose)

API en contenedor con 100.000 productos cargados con `POST /Product` (`inserted: 100000`, 890 ms; `max(ProductId)` 115.535; las categorías ya existían). Log de comandos de EF activado solo con el override temporal.

- **2. Dos lecturas del mismo producto (id 65536, existe):** la primera → 200 en 14,2 ms y 1 `SELECT` del producto (`SELECT p.ProductId, ... FROM Products AS p INNER JOIN Categories AS c ON p.CategoryId = c.CategoryId WHERE p.ProductId = @__productId_0 LIMIT 1`); la segunda → 200 en 2,1 ms y **0** comandos SQL. Total: 1 `SELECT`.
- **3. PUT y GET** (id 75537): GET #1 → 1 `SELECT`; GET #2 → 0 comandos; `PUT` → 204 con 4 comandos (`SELECT` del producto para actualizar, `SELECT EXISTS` de la categoría, `UPDATE`, `SELECT ROW_COUNT()`); GET #3 → 1 `SELECT` del detalle; GET #4 → 0 comandos. El detalle tras el PUT mostró el cambio (`"Producto cambiado"`, precio 99,99); en la comprobación con el id 65536 se vio `"Servidor EDITADO"`, 1234,56, 7 en stock y descontinuado, y la lectura siguiente salió de caché (0 `SELECT`).
- **4. DELETE y GET** (id 65536): `DELETE` → 204; `GET` → **404** con 1 `SELECT` del detalle (no se sirvió un valor cacheado); un segundo `GET` → 404 con otro `SELECT`.
- **5. Id inexistente (54321, 0 filas en la base) dos veces:** 404 las dos, con **2** `SELECT` del detalle: el 404 no se cachea.
- **6. Tiempos (curl, 40 productos distintos, tres rondas):** fallo de caché: mediana 2,05 ms (mín 1,71, máx 5,22); acierto: mediana 1,26 ms y 1,16 ms (mín 0,94). La diferencia es de unos 0,8 ms en una máquina local con la base en la misma red de Docker, y la petición ya incluye autenticación JWT y serialización; no se saca una conclusión fuerte. Lo que sí es concluyente es la ausencia de `SELECT` en los aciertos.
- Estado final de la base de desarrollo: 99.999 productos (se borró el 65536) y las dos categorías; el producto 75537 quedó editado.
- `dotnet build -p:TreatWarningsAsErrors=true`: 0 advertencias; `dotnet test`: 75 pruebas, 0 fallos (3 ejecuciones seguidas); `dotnet format --verify-no-changes`: 0.
- No verificado: el comportamiento con varias instancias de la API (cada una con su caché); la limitación de la carrera (dos fallos simultáneos) solo está razonada y documentada, no medida.
- CI del bloque 6: push `ee30e80..203d2e8`; ejecución 48616661605 del workflow `CI` en GitHub Actions: **success** en 1 min 54 s (restore, format, build con advertencias como error, test y docker build en verde). Sin fallos que corregir.

### Bloque 8A — arranque del frontend (login, guard, rutas, CORS)

- **Backend (único cambio):** política CORS `Frontend` con orígenes de `Cors:AllowedOrigins` (por defecto `http://localhost:5173`), solo cabeceras `Authorization`/`Content-Type` y métodos GET/POST/PUT/DELETE; `UseCors` antes de `UseAuthentication`.
- **Verificación CORS con curl contra la API del compose:** preflight `OPTIONS /Products` desde `http://localhost:5173` (GET y PUT) → 204 con `Access-Control-Allow-Origin/Methods/Headers`; desde `http://evil.example.com` → 204 **sin** ningún encabezado CORS (la API no lo rechaza con un 403: es el navegador el que bloquea al no ver los encabezados); petición real sin token con origen permitido → 401 con `Access-Control-Allow-Origin`; con origen no permitido → 401 sin él. Con la variable `Cors__AllowedOrigins__0=http://localhost:4000` (override temporal de compose, borrado después) el origen 4000 pasó a estar permitido y el 5173 dejó de estarlo: la configuración sí manda.
- **Sorpresa de la plantilla:** asumí que Vite traería ESLint; la plantilla actual (`npm create vite`, Vite 8) trae **oxlint** (`npm run lint` ejecuta `oxlint`), React 19 y `@types/react` aunque sea JS. Se mantuvo oxlint (documentado en la tabla de decisiones) y se quitaron `@types/*`, los logos, el README y el CSS de demostración.
- **Advertencia de lint real y su corrección:** `react/only-export-components` avisó en `AuthContext.jsx` porque exporta `AuthProvider` y `useAuth` juntos. No es un error (afecta solo al recargado en caliente), así que se mantuvo la estructura pedida con un comentario `oxlint-disable-next-line` que lo explica, en lugar de partir el archivo en tres.
- **Error mío evitado a tiempo:** arranqué Vite con `--host 127.0.0.1` y la API solo permite el origen `http://localhost:5173`; el navegador habría fallado por CORS. Se reinició con la configuración por defecto (`localhost`) y se dejó la advertencia en el README.
- **Comprobado:** `npm run lint` (sin avisos, salida 0), `npm run build` (89 módulos, `dist/` de ~320 kB JS) y Vite sirviendo contra la API del compose. **En un navegador real (Chrome, con las herramientas de automatización de la sesión):** `/products` sin sesión redirige a `/login` (guard); enviar el formulario vacío muestra "El usuario es obligatorio." y "La contraseña es obligatoria." sin llamar a la API; credenciales inventadas muestran "Usuario o contraseña incorrectos" y se queda en `/login` (la petición cruzó CORS y el interceptor no redirigió en el login).
- **NO comprobado:** el login con credenciales correctas, la navegación a `/products` tras el login, que el token quede en `localStorage`, que el interceptor agregue el `Authorization` en una petición real y el cierre de sesión. Para el login real necesitaba las credenciales semilla del `.env` local y el sistema de permisos de la sesión me negó leer ese archivo; no se rodeó. Kevin y su asistente deben probarlo a mano.
- Sin pruebas de frontend (fuera de alcance de este bloque) y sin CI de frontend todavía.
- CI del bloque 8A: push `c45b344..2f9ba9b`; ejecución 48619271809 del workflow `CI`: **success** en 1 min 14 s. La carpeta `frontend/` no afectó al CI de .NET (solo construye la solución); se agregó `frontend/` a `.dockerignore` para que no entre al contexto de la imagen de la API. Antes de subir se corrieron localmente format, build con advertencias como error, 75 pruebas y `docker build` de la API: todo en verde.

### Bloque 8B — listado de productos (solo lectura)

- **Backend (único cambio):** `GET /Category` → `[{ id, name }]` ordenada por nombre, protegida por la política global. El repositorio proyecta a `CategoryListItem` con `AsNoTracking` (no se carga la foto, que es un blob). 2 pruebas unitarias nuevas (Moq): conserva el orden del repositorio y no llama a nada más (`VerifyNoOtherCalls`), y lista vacía. Total: 77 pruebas, 0 fallos. Con curl: 200 `[{"id":2,"name":"CLOUD"},{"id":1,"name":"SERVIDORES"}]`; sin token 401.
- **Fallo mío:** el primer `dotnet build` falló por un `using PruebaTecnica.Application.Dtos` que faltaba en `CategoryRepository`. Mi comando encadenó `test` con `--no-build`, que corrió con el binario anterior y mostró "75 pasadas": ese resultado no valía. Se corrigió el `using` y se repitió todo (77 pruebas, format 0, build con advertencias como error: 0).
- **Frontend:** `productService.getProducts` (omite parámetros vacíos: Axios omite `null`/`undefined` pero enviaría `?search=`), `categoryService`, y `ProductsPage` dividida en `ProductFilters` (estado local del borrador y validación de precios), `ProductTable` y `Pagination` (sin estado), más `constants/products.js`.
- **Lint (oxlint):** tres avisos al primer intento. Dos (`only-export-components` por exportar constantes desde componentes) se resolvieron moviendo las constantes a `constants/products.js`. El tercero (`set-state-in-effect`, por `setLoading(true)` dentro del efecto que consulta la API) se silenció en esa línea con un comentario: la alternativa era repetir `setLoading(true)` en cinco manejadores, más frágil.
- **Defecto de diseño encontrado al verificar:** mi primera versión reemplazaba la tabla y la paginación por "Cargando..." mientras se consultaba. Un script de prueba que guardaba el `<select>` del tamaño de página mostró un resultado idéntico al paso anterior (el cambio a 10 "no hacía nada"): el elemento se había desmontado. No era un error de la app sino de mi script, pero reveló que `disabled={loading}` en `Pagination` era código muerto (nunca se renderizaba cargando) y que los controles parpadeaban. Se cambió para que tabla y paginación sigan montadas (atenuadas, con `aria-busy`, botones y selector deshabilitados) y se repitió la prueba entera.
- **Otro detalle visual real:** "7131 resultados" frente a "99.999" y precios como "4964,11": el locale `es` no agrupa miles de 4 cifras. Se corrigió con `Intl.NumberFormat('es', { useGrouping: 'always' })` y se comprobó en pantalla ("6.143,31").

**Verificación en navegador real (Chrome con las herramientas de la sesión; API del compose con 99.999 productos; login real con las credenciales de ejemplo de `.env.example`, sin leer `.env`):**

1. **Login y primera página:** login correcto → `/products` con 20 filas (ids 1–20), "Página 1 de 5000", "99.999 resultados". La pestaña de red (herramienta de la sesión) mostró `OPTIONS` 204 y `GET /Products?page=1&pageSize=20` 200 y `GET /Category` 200. Esa herramienta **no muestra los encabezados de petición**, así que el `Authorization: Bearer` no se vio en la red directamente. Lo que sí se comprobó: la API devuelve 401 sin token (curl), esas mismas peticiones dieron 200 con la sesión, y al ejecutar el interceptor de petición real de la app en la página produjo un valor de 251 caracteres con 3 partes separadas por puntos (forma de JWT; el valor "empieza por Bearer" no pude imprimirlo porque la herramienta bloquea esa clave). Conclusión: el interceptor de petición funciona contra la API real; la prueba es indirecta, no una captura del encabezado. Se observaron peticiones duplicadas al cargar: es el `StrictMode` de desarrollo, que monta, limpia y vuelve a montar los efectos (justo el caso que el `ignore` descarta).
2. **Paginación:** Siguiente (21–40), Anterior (1–20, "Anterior" deshabilitado en la 1), tamaño 50 (1–50, "de 2000"), pasar a la página 3 con tamaño 50 (101–150) y cambiar a 10 → vuelve a la página 1 ("de 10000"). Extremo final con un filtro de pocas páginas (`minPrice` 9985 → 135 resultados, tamaño 20): "Página 7 de 7" con 15 filas (135 = 6×20+15) y "Siguiente" deshabilitado; Anterior → "Página 6 de 7".
3. **Filtros:** "Dell" → 7131 resultados (todas las filas contienen "Dell"); Dell + CLOUD → "Sin resultados." (sin tabla ni paginación); Dell + SERVIDORES → 7131; Descontinuados → 9912; Activos → 90.087; precio 1000–1100 → 1021 (mín 1006,85, máx 1099,98); combinación Dell + SERVIDORES + Activos + 1000–3000 → 1274 con todas las filas cumpliéndola. **Los totales coinciden con los de la API consultada por curl** (7131, 1274, 9912, 90087, 1021, 0). "Limpiar" deja el formulario vacío y vuelve a 99.999. Validación: mínimo 5 > máximo 1 → "El mínimo no puede ser mayor que el máximo."; "abc" y "-3" → "Ingrese un número válido." y "No puede ser negativo."; en ninguno de los casos se hizo una petición nueva a `/Products` (contadas con `performance.getEntriesByType`).
4. **Error de red:** `docker stop pruebatecnica-api` + Buscar → "No se pudo conectar con el servidor. Verifique que la API esté en ejecución." con botón Reintentar y sin tabla; Reintentar con la API aún caída → sigue en error; `docker start` + Reintentar → vuelve la tabla (20 filas, 99.999). **Rama de error del servidor:** con `docker stop pruebatecnica-mysql` (API viva) Buscar → "El servidor respondió con un error. Intente de nuevo." (el login por curl también falló en ese momento); se levantó MySQL (healthy en ~6 s, los datos persisten en el volumen) y Reintentar recuperó la tabla.
5. **Interceptor de respuesta:** con sesión iniciada se cambió `token` en `localStorage` por texto basura y se pulsó Buscar → la app llevó a `/login` y la clave `token` ya no estaba en `localStorage`.

- **No comprobado:** la condición de carrera en sí (no se provocó una respuesta vieja que llegue después de la nueva; solo se razonó y se vieron las ejecuciones dobles de `StrictMode`); el aspecto en pantallas pequeñas; las capturas se tomaron solo en la sesión de la primera verificación y el resto de pasos se leyeron del DOM con scripts, no a ojo. Los pasos se hicieron escribiendo en los inputs con el setter nativo y disparando eventos desde JavaScript, no con teclado y ratón reales (el login sí se hizo con clics reales).
- Observación: el origen `localhost:5173` guarda claves de otros proyectos (`jwt_token`, `devframes-*`) que no son de esta app; no se tocaron.
- CI del bloque 8B: push `fe7d5d8..60cbcc1`; ejecución 48623284591 del workflow `CI`: **success** en 1 min 17 s (el CI solo construye la parte .NET; el frontend se verificó localmente con lint y build).

### Bloque 8C — formularios de crear y editar producto

- **Antes de escribir el cliente** se leyeron las DataAnnotations de `CreateProductRequest`/`UpdateProductRequest` y se probó con curl cómo responde la API a datos inválidos: el 400 de validación trae `errors` con claves en **PascalCase** (`Name`, `UnitPrice`); un decimal en un entero llega como `$.unitsInStock` más una clave `request`; los mensajes están en **inglés**; un 400 de negocio (categoría inexistente) trae `title`/`detail` y no `errors`; `GET /Products/abc` y un id gigante dan 404 sin cuerpo. De ahí salió `validation/serverErrors.js` (normaliza las claves y separa lo que no es de un campo).
- **Decisión sobre los numéricos:** la API toma 0 cuando un número no viene; el formulario empieza con `0` y exige que no queden vacíos (no se puede enviar `""` como número). Así "formulario vacío" solo falla en nombre y categoría, que son lo único que el servidor exige; no se inventaron más obligatorias. Limitación conocida: el precio con más de 2 decimales pasa la validación (la API solo valida el rango) y MySQL lo redondea a la columna `decimal(10,2)`; no se probó.
- **Cambio en el listado por reutilizar la validación:** `ProductFilters` ahora usa `validateDecimal` del módulo compartido. Efectos reales: acepta coma decimal (se normaliza a punto antes de enviar), rechaza `1e3` y `0x10` (antes `Number()` los aceptaba) y aplica el máximo 99.999.999,99. En el navegador solo se vio por casualidad el mensaje "Ingrese un número válido." en el filtro; la coma en el filtro se comprobó en Node, no en pantalla.
- **Lint:** limpio al primer intento (el `set-state-in-effect` de `ProductFormPage` ya tenía el comentario de 8B).

**Verificación con clics y escritura reales de la herramienta del navegador** (login con teclado, `Tab` entre campos, clics en botones y enlaces; API del compose con 99.999 productos; credenciales de `.env.example`; productos de prueba con prefijo `PRUEBA-FORM`):

1. **Formulario vacío** + clic en "Crear producto": "El nombre es obligatorio." y "Seleccione una categoría."; la pestaña de red no registró ninguna petición. **Valores inválidos** (escritos y saliendo de cada campo con Tab, sin enviar): nombre de 101 caracteres → "Máximo 100 caracteres."; cantidad de 51 → "Máximo 50 caracteres."; precio `abc` → "Ingrese un número válido."; stock `1.5` → "Ingrese un número entero."; en pedido `-3` → "No puede ser negativo."; reorden `99999999999` → "No puede ser mayor que 2147483647.". No probé el precio negativo en pantalla (sí `-1` en Node: "No puede ser negativo.").
2. **Crear:** `PRUEBA-FORM-crear-1`, SERVIDORES, cantidad `caja x 10`, precio `1234,56` (coma), 5/2/1. Se vio el botón en "Guardando...", `OPTIONS` 204 y `POST /Product/single` 201, la vuelta al listado y el mensaje "Producto creado.". Buscado por nombre en el listado: apareció con 1.234,56. `SELECT` en MySQL: `ProductId 115536`, `UnitPrice 1234.56` (la coma llegó como punto), 5, 2, 1, `Discontinued 0`.
3. **Editar:** el formulario llegó precargado; se cambió el precio a `999,99` y se marcó "Descontinuado" con un clic. Con curl, **antes** del PUT el detalle valía 1234.56 (cacheado por la carga del formulario) y **después** 999.99 con `discontinued: true`, igual que en MySQL: la invalidación de la caché funciona de punta a punta. Al recargar la página de edición, los valores persistieron (999.99, casilla marcada). El listado mostró "Producto actualizado.".
4. **No encontrado:** `/products/999999999/edit`, `/products/abc/edit` y `/products/99999999999/edit` muestran "Producto no encontrado." con "Volver al listado" y no rompen la pantalla (el segundo y el tercero se resuelven sin ir a la API o con el 404 de la ruta).
5. **Error de red al guardar:** con la API detenida, guardar mostró "No se pudo conectar con el servidor. Lo escrito se conservó: intente guardar de nuevo.", con el stock `77` conservado y el botón otra vez activo; con la API levantada, guardar de nuevo funcionó (`UnitsInStock 77` en MySQL). Además, **error de red al cargar** `/products/1/edit` con la API detenida: mensaje con "Reintentar"; con la API arriba, Reintentar cargó el producto.
6. **Doble clic** en "Crear producto" (acción de doble clic de la herramienta): una sola fila nueva (`PRUEBA-FORM-doble`, id 115537; el total pasó de 100.000 a 100.001) y un único `POST` en la lista de red. No puedo afirmar si el segundo clic llegó a un botón ya deshabilitado o si lo frenó la comprobación `if (saving) return`; en cualquier caso solo hubo una petición.
7. **400 del servidor que el cliente no detecta**, de dos formas: (a) con la categoría `PRUEBA-FORM-CAT` creada por la API, abierto el formulario y seleccionada, se **borró en MySQL** y se guardó → el servidor respondió 400 (`detail`) y el formulario mostró "La categoría 3 no existe." como mensaje general, con lo escrito conservado; (b) para el formato `errors` se subió **temporalmente** el límite del cliente del nombre de 100 a 150, se guardó un nombre de 118 caracteres y el servidor respondió 400 con `errors.Name`: se mostró bajo el campo Nombre "The field Name must be a string or array type with a maximum length of '100'." (en inglés, tal como lo manda ASP.NET); al editar el campo, ese error desapareció. El límite se revirtió a 100 (comprobado con `grep`) y no se creó ninguna fila en esos dos intentos.

- **Limpieza:** `DELETE` por curl de 115536 y 115537 (204 y luego 404 en el GET: la caché también se invalidó con el borrado). Estado final: 99.999 productos, 0 con prefijo `PRUEBA-FORM`, 2 categorías (CLOUD, SERVIDORES; la categoría temporal se borró). Los ids autoincrementales sí avanzaron (productos hasta 115537 usados, categoría 3 usada) y eso no se revierte.
- **Sorpresas y fallos míos durante la verificación (ninguno en el código):** (1) un clic en el campo de búsqueda cayó en "Precio máximo" porque el mensaje de éxito se ocultó solo a los 4 s y el diseño subió; se repitió con las coordenadas nuevas. Sirvió de rebote para ver la validación compartida. (2) Mi primer bucle de borrado partió la lista de ids por el salto de línea (`115536\n115537` en una sola variable) y las peticiones dieron código 000: **no borró nada** (lo confirmó el `SELECT`) y se repitió iterando por id. (3) Al probar que el error del servidor se limpia al editar, el clic dejó el cursor a mitad del texto y la tecla Retroceso borró una letra intermedia; no afecta a la comprobación. (4) La herramienta de red devuelve lo acumulado antes de limpiar cuando se llama con `clear`, así que el contador del paso 6 se tomó de la segunda lectura. 
- **No comprobado:** el aspecto en pantallas pequeñas; que `Tab` hacia el `select` y la letra elijan la categoría en todos los navegadores (aquí funcionó en Chrome); el precio negativo escrito en pantalla; el comportamiento con dos pestañas editando el mismo producto a la vez (no hay control de concurrencia: gana el último `PUT`); el borrado desde la interfaz (no existe a propósito).
- CI del bloque 8C: push `b84e13a..64751a5`; ejecución 48626983547 del workflow `CI`: **success** en 1 min 20 s (solo construye la parte .NET, que en este bloque no cambió; el frontend se verificó con lint y build en local).

### Bloque 7 — pruebas de integración (Testcontainers + WebApplicationFactory)

- **Único cambio en producción:** `public partial class Program;` al final de `Program.cs` (4 líneas con su comentario), necesario para `WebApplicationFactory<Program>`. Paquetes con versión fija: `Testcontainers.MySql` 4.17.0 (la más reciente que aún declara `net8.0`; Docker Desktop es 29.x, que exige clientes de API recientes) y `Microsoft.AspNetCore.Mvc.Testing` 8.0.34 (la misma línea que el `JwtBearer` ya fijado).
- **Diseño:** una fixture de xUnit (`IntegrationFixture`) arranca UN contenedor `mysql:8.0` (`--local-infile=1`, puerto aleatorio) y UNA API (`ApiFactory`, `UseSetting` para conexión, `Jwt:Key` y usuario semilla), compartidos por la colección `Integration` (las clases se ejecutan una tras otra). Cada prueba empieza con `DELETE FROM Products; DELETE FROM Categories;` (`Users` no se toca para conservar al usuario semilla). Una guardia en la fixture aborta si la API no usa la cadena del contenedor, porque las pruebas borran filas.
- **36 pruebas de integración** (suite completa: 77 unitarias + 36 = 113): seguridad (16), carrera de categorías (2), carga masiva y rollback (5), flujo de producto (4), listado (9).

**Fallos y correcciones reales durante la construcción:**
1. `MySqlBuilder()` sin argumentos está marcado obsoleto en 4.17.0 y el build con advertencias como error falló (CS0618); se usó el constructor con la imagen.
2. Mi edición del `csproj` con un script de Python normalizó los finales de línea (el archivo tenía CRLF) y el diff pasó a 54 líneas de ruido. Lo vi con `git diff --stat` al revertir los sabotajes; se restauró el archivo y se añadieron solo las 2 líneas con sus finales de línea (diff final: `+2`).
3. Un comentario descuidado que dejé en una prueba de filtros combinados ("que contienen 'e'...") no describía lo que hacía; se corrigió.

**Antes del sabotaje:** 35 pruebas en verde a la primera, 5 de 5 ejecuciones estables (~12–13 s de reloj; la columna "Duration" de la salida de `dotnet test` muestra solo ~2 s para la integración porque no cuenta el arranque del contenedor). Con `ConnectionStrings__Default` falsa, `Jwt__Key` corta y `Seed__Username` distinto exportados en el entorno las pruebas siguieron pasando: `UseSetting` gana a las variables de entorno. La base de desarrollo quedó intacta (99.999 productos, 2 categorías, solo el usuario `admin`) y no se tocaron `pruebatecnica-*` ni `sqlserver`; solo apareció el contenedor `testcontainers-ryuk` (el recolector de Testcontainers).

**Sabotajes (obligatorios), con la salida real:**
- **(a) Writer confirmando por lote** (una transacción por tanda con `CommitAsync` tras cada una): falla exactamente `Writer_FailureInTheMiddleOfTheSecondBatch_RollsBackEverything_ZeroRowsRemain` con `Expected: 0 / Actual: 50000` (el primer lote quedó confirmado); las otras 34 pasan. Revertido con `git checkout`.
- **(b) Sin la conversión 1062→409** en `CategoryRepository` (condición del `catch` anulada con `&& false`): **mi prueba de carrera de 10 peticiones siguió pasando 3 de 3.** Era un hallazgo real sobre MI prueba: no estaba ejerciendo la ruta que decía probar; las 9 respuestas 409 salían de la comprobación previa "¿ya existe?", no del índice único. Experimento: con N=50 sí aparecían 500 (siempre 10 de 50, tres de tres ejecuciones), o sea, la carrera existe pero depende del tiempo y del número de peticiones. No se "ajustó la prueba para que pase": se añadió una prueba **forzada** (decorador de prueba sobre el repositorio real que espera, sin bloquear hilos, a que las 10 peticiones hayan comprobado "¿ya existe?" antes de dejar insertar a ninguna; la base sigue siendo la real; asserts: las 10 llegaron, ninguna vio la categoría existente, un 201, nueve 409, una fila). Con el sabotaje activo la forzada falla de forma determinista: `Los 9 perdedores debían ser 409. Estados: 201, 500, 500, 500, 500, 500, 500, 500, 500, 500`. En esa misma ejecución la natural también falló (`201, 500 ×9`) porque corrió sola y "en frío"; en la suite completa, con la app caliente, había pasado 3 de 3 con el mismo sabotaje. Conclusión: la natural es dependiente de la temporización y del orden y no sirve como detector; se conserva como prueba de comportamiento y la forzada es la que cubre la ruta del índice único. Revertido con `git checkout`; `git diff -- src/Infrastructure` vacío.
- **(c) Extra, sin que se pidiera:** quitar `ClockSkew = TimeSpan.Zero` de `Program.cs` hace fallar solo `Token_ExpiredOneMinuteAgo_Returns401_BecauseClockSkewIsZero` (`Expected: Unauthorized / Actual: OK`). Se revirtió solo esa línea (un `git checkout` habría borrado el `partial class`); el diff final de `Program.cs` es solo el `partial class`.
- Solo estos tres sabotajes se hicieron. Las demás pruebas (manipulación de firma y de cuerpo, audiencia, listado, flujo) **no** se han sabotageado una por una.

**Estado final:** `dotnet format --verify-no-changes` 0; build en Release con advertencias como error: 0 advertencias; `dotnet test`: 113 pruebas (77 unitarias, 36 de integración), 0 fallos, 5 de 5 ejecuciones completas estables, ~13 s de reloj.

**Lo que antes era "no verificado" y ahora está cubierto:** el rollback de la carga masiva ante un fallo a mitad de la segunda tanda (0 filas); la carrera de nombres duplicados de categoría (error 1062 → 409, forzada y con una sola fila); la invalidación de la caché de punta a punta contra MySQL real (con la `IMemoryCache` de la API consultada directamente: crear y un 404 no la llenan, `PUT` y `DELETE` la vacían); la carga masiva por la API con `local_infile` en un MySQL real (1.000 filas, solo en las dos categorías, 400 sin categorías o con una sola); el 401 sin token en los 8 endpoints, firma o cuerpo manipulados, token vencido por solo 1 minuto, otra clave y otra audiencia; el listado (paginación, filtros, mayúsculas/minúsculas) con `totalCount` y `totalPages` contra MySQL real.

**Sigue sin cubrirse:** la diferencia de tiempo del login para usuarios inexistentes (la prueba compara el cuerpo, no el tiempo); la carga con `local_infile` desactivado en el servidor; la caché con varias instancias de la API; el frontend; la carga de 100.000+ filas (en pruebas son 1.000 y 60.000); la API por red real, HTTPS y Docker Compose (las pruebas usan `TestServer` en memoria y el entorno `Development`).
- **No se pudo comprobar:** qué ocurre cuando Docker no está disponible. Lo intenté con `DOCKER_HOST=tcp://127.0.0.1:1` y las pruebas siguieron pasando (Testcontainers localizó el socket de Docker Desktop por otra vía); no quise apagar Docker. El README dice solo que sin Docker no se pueden ejecutar.
- **Observación:** existe localmente `src/Api/appsettings.Development.json` (ignorado por git, solo configura el nivel de log); como las pruebas corren en `Development`, localmente lo leen y en el CI no existe. Por ahora solo afecta al log.
- **CI del bloque 7:** push `b90d506..3626434`; ejecución 48632576568 del workflow `CI`: **success** en 1 min 57 s, a la primera (sin fallos de entorno que corregir). El log del paso `Test` en `ubuntu-latest` muestra `Passed! - Failed: 0, Passed: 113, Skipped: 0, Total: 113, Duration: 27 s`: las 36 pruebas de integración se ejecutaron de verdad (Docker ya viene en el runner) y la suite completa tardó 27 s allí (frente a ~12 s en local; el runner descarga la imagen `mysql:8.0` y tiene menos núcleos), por debajo del objetivo de ~60 s.

### Bloque 8D — Docker y CI del frontend

- **Piezas:** `frontend/Dockerfile` (etapa `node:22-alpine` con `npm ci` tras copiar solo `package*.json`, `ARG VITE_API_URL` y `npm run build`; etapa `nginxinc/nginx-unprivileged:1.30-alpine` con `dist` y `nginx.conf`), `frontend/nginx.conf` (`try_files $uri $uri/ /index.html`, puerto 8080), `frontend/.dockerignore`, servicio `frontend` en el compose (3000→8080, `depends_on: api`, `build.args.VITE_API_URL=http://localhost:8080`) y `Cors__AllowedOrigins__0/1` (5173 y 3000) en el servicio `api`. CI: job `frontend` en paralelo (setup-node con `frontend/.nvmrc` y caché npm, `npm ci`, lint, build, docker build) y un paso `docker compose config -q` en el job `api`.
- **Etiquetas:** consulté Docker Hub para fijar `nginx-unprivileged:1.30-alpine` (línea estable) y `node:22-alpine`, en vez de `latest`.
- **Puerto 3000:** comprobado antes (`lsof` y `docker ps`): libre, no hubo que cambiar nada.
- **Verificación desde un clon limpio** (carpeta temporal fuera del proyecto, `.env` copiado de `.env.example`; el compose de desarrollo se bajó SIN `-v`): `docker compose up --build` levantó los tres servicios (MySQL healthy); la API aplicó `InitialCreate`; el login con el usuario de ejemplo funcionó (usuario semilla creado).
  - `curl` a `/`, `/products` y `/products/5/edit`: 200 `text/html` con el `index.html` (contiene `<div id="root">`).
  - Proceso de nginx: `uid=101(nginx)`, también el maestro (PID 1), no root.
  - `VITE_API_URL`: `http://localhost:8080` aparece una vez dentro del JavaScript compilado.
  - CORS (preflight con curl): 3000 y 5173 permitidos con su `Access-Control-Allow-Origin`; para `http://evil.example` la respuesta no trae esa cabecera (la API contesta 204 igual, pero el navegador la bloquearía).
  - **Navegador real (Chrome, clics y teclado reales):** `/` redirigió a `/login`; login con las credenciales de desarrollo; listado vacío; el selector mostró CLOUD y SERVIDORES (creadas por curl); producto "PRUEBA-8D Servidor" creado por el formulario (precio escrito `1234,50`) → mensaje "Producto creado." y fila en el listado con `1.234,50`; recarga directa de `/products/1/edit` cargó el formulario con datos. Esto confirma CORS y `VITE_API_URL` dentro del compose.
  - Limpieza: clon, volumen e imágenes borrados (`down -v --rmi local`); desarrollo levantado de nuevo con `docker compose up -d`, 99.999 productos intactos.
- **Hallazgo (no corregido, es consecuencia del diseño):** `try_files` devuelve `index.html` con 200 también para archivos inexistentes (`/nada.png` → 200). Es el comportamiento normal de una SPA con este fallback; el 404 real no existe a nivel de nginx.
- **No verifiqué:** que el origen no permitido sea realmente bloqueado por un navegador (solo la ausencia de la cabecera con curl); el comportamiento en Firefox/Safari; el reinicio del contenedor frontend si la API aún no está lista (nginx no depende de ella en tiempo de ejecución, solo el navegador); la imagen en arm64 vs amd64 más allá de esta máquina (el CI usa amd64).
- **Verifiqué en local solo con `docker compose config -q`** el nuevo paso del CI; el resultado real del CI está más abajo.

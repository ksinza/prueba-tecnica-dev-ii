# AI_NOTES — uso de IA en esta prueba

Documento vivo. Solo hechos reales de la sesión; se actualiza bloque por bloque.
La transcripción de la sesión se publica en `ai-session/` (revisada, sin datos personales ni secretos).

## 1. Decisiones iniciales

| Decisión | Motivo |
|---|---|
| MySQL 8 (no PostgreSQL) | Decidido por el autor por dominio propio de la tecnología. |
| EF Core 8 + Pomelo 8.0.3 | Pomelo 8.0.3 es la versión alineada con EF Core 8 / .NET 8 (arrastra MySqlConnector 2.3.5). Pomelo 9.x apunta a EF Core 9; se descartó para no mezclar versiones con el SDK 8.0.401 fijado. |
| React JS sin TypeScript, sin librerías de formularios/estado | Lo pide el alcance; menos superficie que explicar en la sustentación. |
| El PDF del enunciado no se sube | Es confidencial; el README lo resume con palabras propias. |
| `global.json` con SDK 8.0.401 | El `dotnet` por defecto del equipo es el 10; hay que fijar el 8. |
| Carga masiva con `MySqlBulkCopy` detrás de `IProductBulkWriter` (ver spike) | Medido: ~14x más rápido que EF por lotes. Requiere `local_infile` activo (ver §4). EF por lotes queda documentado como alternativa. |
| `POST /Product` = carga masiva (`{count}`, 100000 por defecto); alta individual en `POST /Product/single` | El enunciado define `POST /Product` como la carga masiva. Reemplaza la idea inicial de `POST /Product/generate`. |
| Categorías "SERVIDORES" y "CLOUD" creadas vía `POST /Category`, no sembradas | `POST /Product` responde 400 con mensaje claro si no existen. |
| Sin rate limiter en el login ni cola con `Channel` | No están en el enunciado; el limiter queda como mejora futura en el README. Regla: todo extra debe justificarse con una frase o se quita. |
| `ICacheService` e `ITokenService` definidas en Application, implementadas en Infrastructure | Application no referencia EF, MySQL ni caché concreta. |

## 2. Dónde ayudó la IA

- Bloque 1: esqueleto de la solución (sln, 4 capas + pruebas, referencias, limpieza de la plantilla) y README inicial.
- Paso 1: preparar el spike de carga masiva (código, ejecución en Docker, medición) y redactar estas notas.
- Verificar la compatibilidad Pomelo/EF Core antes de elegir versión (ver §3: la primera versión que `dotnet add package` instaló era Pomelo 9.0.0).

## 3. Dónde se corrigió o ignoró a la IA

- `dotnet add package Pomelo.EntityFrameworkCore.MySql` sin versión instaló la 9.0.0 (EF Core 9) en un proyecto net8.0. Se corrigió fijando 8.0.3 y quitando la referencia directa a MySqlConnector 3.0.0, que no es la que usa Pomelo 8.
- Bloque 1: la plantilla `webapi` genera `WeatherForecast` (controller y modelo); se borraron por no ser parte del enunciado. Se borró también el `.http` de ejemplo y el `UnitTest1.cs` vacío de xunit. Se conservó Swagger (viene en la plantilla).
- Alcance: el plan inicial incluía rate limiter en login y una cola con `Channel` como extra; se retiraron por no estar en el enunciado.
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

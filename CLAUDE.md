# Contexto del proyecto: Prueba técnica — Desarrollador II

## Qué es
Prueba técnica de selección (cargo Desarrollador II). API REST en .NET sobre un modelo
tipo Northwind (solo se usan Categories y Products) más una SPA en React.
Entrega: repositorio público en GitHub, con README para clonar, construir y ejecutar.
El enunciado original NO se publica en este repo; el README lo resume con palabras propias.

La solución se sustenta técnicamente en una entrevista, con cambios en vivo.
Regla de oro: **todo lo que se escriba debe poder explicarse línea por línea.**
Cero sobre-ingeniería. Si una librería no es necesaria, no se agrega.
**Regla madre:** se cumple todo lo que pide el enunciado y no se agrega nada fuera de él. Cada extra debe
poder justificarse con una frase o se quita. No se cita el enunciado literalmente ni se nombra a la
empresa en ningún archivo del repo ni en la transcripción.

## Alcance — NO EXPANDIR
### Backend (.NET 8, C#)
- Capas: `Domain`, `Application`, `Infrastructure`, `Api` + proyecto de pruebas.
- DTOs y mapeo EXPLÍCITO (métodos de extensión). Sin AutoMapper. Entidades nunca expuestas.
- Base de datos: **MySQL 8** (decidido). EF Core con el proveedor Pomelo (verificar compatibilidad).
- Endpoints (rutas fijadas por el enunciado):
  - `POST /Category` — crear categorías. "SERVIDORES" y "CLOUD" se crean por este endpoint; NO se siembran en migraciones.
  - `POST /Product` — carga masiva: recibe `{ "count": N }` (100000 por defecto), genera productos aleatorios y los guarda con `IProductBulkWriter` (MySqlBulkCopy). Responde 400 con mensaje claro si las categorías no existen.
  - `POST /Product/single` — crea un producto (lo usa el formulario del frontend). Reemplaza la idea inicial de `POST /Product/generate`; decisión documentada en el README.
  - `GET /Products` — paginación, filtros y búsqueda por nombre.
  - `GET /Products/{id}` — detalle con la foto de la categoría (base64).
  - `PUT` y `DELETE` de productos.
- Carga masiva: antes de decidir, **spike de 15 min** con 100.000 filas comparando `MySqlBulkCopy`
  (exige `local_infile`) contra inserts por lotes con EF. Se decide con el dato y se deja en el README.
- Interfaces en Application, implementadas en Infrastructure: `ICacheService`, `ITokenService`, `IProductBulkWriter` y los repositorios. Application no referencia EF, MySQL ni la caché concreta. Los controllers no usan tipos de Domain.
- Caché: `IMemoryCache` (tras `ICacheService`) en detalle y categorías; el README explica el paso a Redis como texto, sin implementarlo.
- Seguridad: JWT, `[Authorize]` en todo salvo login, hash PBKDF2 nativo, secretos por variables de entorno. Usuario semilla creado al arrancar si no existe (no en la migración). Sin rate limiter (queda como mejora futura en el README).
- Pruebas: xUnit + Moq (servicios) y al menos una de integración con Testcontainers (MySQL) + `WebApplicationFactory` con la pipeline real (nada de mockear JwtBearer).
- DevOps: Dockerfile multi-etapa, `docker-compose` (api + mysql + frontend), CI en `.github/workflows` (build, test, `dotnet format --verify-no-changes`, docker build; front: `npm ci`, lint, build).

### Frontend (React JS, sin TypeScript)
- Vite, React Hooks, Context API, React Router, Axios con interceptor (`services/api.js`).
- Login (JWT en `localStorage`), `ProtectedRoute`, listado con paginación/filtros, formularios crear/editar con validación manual, rutas modulares.
- Sin librerías de formularios ni de estado.

### README (también se evalúa)
Cómo correr local, decisiones arquitectónicas (qué y por qué), escalado horizontal en la nube,
y tabla "Requerimiento del enunciado → Implementación en React".
El README es vivo: desde el bloque 1, con sección "Decisiones arquitectónicas" (decisión / alternativa / por qué)
que se actualiza en cada bloque.

## Fuera de alcance
Resto de tablas de Northwind (incluido Suppliers), colas externas, cola con `Channel<T>`, rate limiter,
Redis real, Kubernetes. Redis y la cola por mensajería solo se mencionan como texto en el README.

## Forma de trabajo
- Avance incremental: estructura aprobada, luego bloque por bloque. Nunca todo de golpe.
- En cada bloque se explica qué hace y qué podrían preguntar en la sustentación.
- Verificar corriendo (build, tests, curl), no asumiendo.
- `AI_NOTES.md` se escribe en vivo, solo con hechos reales de la sesión.
- Entorno: macOS Apple Silicon (arm64). .NET 8: el `dotnet` por defecto es el 10, usar `global.json`
  (SDK 8.0.401) y `DOTNET_ROOT=/usr/local/share/dotnet`. Node 22 LTS para el front. `npm install` con `--cache` propio.
- Fecha límite de entrega: 14/12/2026 antes del mediodía.

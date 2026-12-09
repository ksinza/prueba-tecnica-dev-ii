# Contexto del proyecto: Prueba técnica — Desarrollador II

## Qué es
Prueba técnica de selección (cargo Desarrollador II). API REST en .NET sobre un modelo
tipo Northwind (solo se usan Categories y Products) más una SPA en React.
Entrega: repositorio público en GitHub, con README para clonar, construir y ejecutar.
El enunciado original NO se publica en este repo; el README lo resume con palabras propias.

La solución se sustenta técnicamente en una entrevista, con cambios en vivo.
Regla de oro: **todo lo que se escriba debe poder explicarse línea por línea.**
Cero sobre-ingeniería. Si una librería no es necesaria, no se agrega.

## Alcance — NO EXPANDIR
### Backend (.NET 8, C#)
- Capas: `Domain`, `Application`, `Infrastructure`, `Api` + proyecto de pruebas.
- DTOs y mapeo EXPLÍCITO (métodos de extensión). Sin AutoMapper. Entidades nunca expuestas.
- Base de datos: **MySQL 8** (decidido). EF Core con el proveedor Pomelo (verificar compatibilidad).
- Endpoints (rutas literales del enunciado):
  - `POST /Category` — crear categorías ("SERVIDORES", "CLOUD").
  - `POST /Product` — crear un producto. `POST /Product/generate` recibe `{count}` y genera productos aleatorios en masa (100.000). Desviación documentada en el README.
  - `GET /Products` — paginación, filtros y búsqueda por nombre.
  - `GET /Products/{id}` — detalle con la foto de la categoría (base64).
  - `PUT` y `DELETE` de productos.
- Carga masiva: antes de decidir, **spike de 15 min** con 100.000 filas comparando `MySqlBulkCopy`
  (exige `local_infile`) contra inserts por lotes con EF. Se decide con el dato y se deja en el README.
- Caché: `IMemoryCache` en detalle y categorías; el README explica el paso a Redis.
- Seguridad: JWT, `[Authorize]` en todo salvo login, hash PBKDF2 nativo, secretos por variables de entorno, rate limiter en login. Usuario semilla.
- Pruebas: xUnit + Moq (servicios) y al menos una de integración con Testcontainers (MySQL) + `WebApplicationFactory` con la pipeline real (nada de mockear JwtBearer).
- DevOps: Dockerfile multi-etapa, `docker-compose` (api + mysql + frontend), CI en `.github/workflows` (build, test, `dotnet format --verify-no-changes`, docker build; front: `npm ci`, lint, build).

### Frontend (React JS, sin TypeScript)
- Vite, React Hooks, Context API, React Router, Axios con interceptor (`services/api.js`).
- Login (JWT en `localStorage`), `ProtectedRoute`, listado con paginación/filtros, formularios crear/editar con validación manual, rutas modulares.
- Sin librerías de formularios ni de estado.

### README (también se evalúa)
Cómo correr local, decisiones arquitectónicas (qué y por qué), escalado horizontal en la nube,
y tabla "Requerimiento del enunciado → Implementación en React".

## Fuera de alcance
Resto de tablas de Northwind, colas externas, Redis real, Kubernetes. Una cola con
`Channel<T>` + `BackgroundService` solo como extra si sobra tiempo.

## Forma de trabajo
- Avance incremental: estructura aprobada, luego bloque por bloque. Nunca todo de golpe.
- En cada bloque se explica qué hace y qué podrían preguntar en la sustentación.
- Verificar corriendo (build, tests, curl), no asumiendo.
- `AI_NOTES.md` se escribe en vivo, solo con hechos reales de la sesión.
- Entorno: macOS Apple Silicon (arm64). .NET 8: el `dotnet` por defecto es el 10, usar `global.json`
  (SDK 8.0.401) y `DOTNET_ROOT=/usr/local/share/dotnet`. Node 22 LTS para el front. `npm install` con `--cache` propio.
- Fecha límite de entrega: 14/12/2026 antes del mediodía.

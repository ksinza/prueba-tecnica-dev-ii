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
dotnet build PruebaTecnica.sln
dotnet run --project src/Api
```

Swagger queda en `http://localhost:<puerto>/swagger` (en Development).

🚧 Base de datos, migraciones automáticas y `docker-compose` (bloque 2). Login y flujo completo con `curl` (bloque 5).

## Endpoints

| Método y ruta | Qué hace | Bloque |
|---|---|---|
| `POST /Category` | Crea una categoría (se crean "SERVIDORES" y "CLOUD") | 3 |
| `POST /Product` | **Carga masiva**: recibe `{ "count": N }` (100000 por defecto), genera productos aleatorios y los inserta | 4 |
| `POST /Product/single` | Crea un producto (lo usa el formulario del frontend) | 3 |
| `GET /Products` | Listado con paginación, filtros y búsqueda por nombre | 3 |
| `GET /Products/{id}` | Detalle con la foto de la categoría en base64 | 3 |
| `PUT /Products/{id}`, `DELETE /Products/{id}` | Actualizar y borrar | 3 |
| Login | Emite el JWT; el resto de endpoints exige token | 5 |

## Decisiones arquitectónicas

Se actualiza en cada bloque.

| Decisión | Alternativa descartada | Por qué |
|---|---|---|
| MySQL 8 | PostgreSQL | Dominio propio de la tecnología. |
| EF Core 8 + Pomelo 8.0.3 | Pomelo 9.x | 8.0.3 es la versión alineada con EF Core 8 / .NET 8. |
| `POST /Product` es la carga masiva y `POST /Product/single` crea uno | `POST /Product/generate` | El enunciado define `POST /Product` como la carga masiva; el alta individual necesita otra ruta. |
| Carga masiva con `MySqlBulkCopy` detrás de `IProductBulkWriter` | Inserts por lotes con EF | Medido con 100.000 filas: ~0,6 s contra ~8 s. Requiere `local_infile` (ver más abajo). |
| Categorías "SERVIDORES" y "CLOUD" no se siembran; se crean con `POST /Category` | Seed en migraciones | El flujo de uso las crea por API. `POST /Product` responde 400 si no existen. |
| Capas Domain / Application / Infrastructure / Api, DTOs y mapeo explícito | AutoMapper, entidades expuestas | Menos magia que explicar; las entidades nunca salen de la API. |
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

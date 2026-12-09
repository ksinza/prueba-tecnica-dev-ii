# ---- Etapa 1: compilar y publicar (imagen con el SDK, pesada, no llega a producción) ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Primero solo los .csproj: mientras no cambien las dependencias, esta capa de
# "restore" queda en caché y no se vuelven a descargar los paquetes al cambiar el código.
COPY src/Api/PruebaTecnica.Api.csproj src/Api/
COPY src/Application/PruebaTecnica.Application.csproj src/Application/
COPY src/Domain/PruebaTecnica.Domain.csproj src/Domain/
COPY src/Infrastructure/PruebaTecnica.Infrastructure.csproj src/Infrastructure/
RUN dotnet restore src/Api/PruebaTecnica.Api.csproj

# Ahora sí el resto del código, y se publica sin repetir el restore.
COPY src/ src/
RUN dotnet publish src/Api/PruebaTecnica.Api.csproj -c Release -o /app/publish --no-restore

# ---- Etapa 2: ejecutar (imagen solo con el runtime de ASP.NET, más liviana) ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# Las imágenes de ASP.NET 8 ya escuchan en el puerto 8080 (ASPNETCORE_HTTP_PORTS=8080), sin tocar nada.
EXPOSE 8080

# La imagen trae el usuario "app" (sin privilegios); el proceso no corre como root.
USER $APP_UID

ENTRYPOINT ["dotnet", "PruebaTecnica.Api.dll"]

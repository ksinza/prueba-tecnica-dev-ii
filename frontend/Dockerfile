# ---- Etapa 1: compilar la SPA (imagen con Node, pesada, no llega a producción) ----
FROM node:22-alpine AS build
WORKDIR /app

# Primero solo package*.json: mientras no cambien las dependencias, la capa de "npm ci" queda en
# caché y no se vuelven a descargar los paquetes al cambiar el código.
COPY package*.json ./
RUN npm ci

COPY . .

# Dirección de la API que alcanza el NAVEGADOR del usuario. Vite la copia dentro del JavaScript al
# empaquetar (npm run build), así que se decide aquí, al construir la imagen, y no al ejecutarla.
ARG VITE_API_URL=http://localhost:8080
ENV VITE_API_URL=$VITE_API_URL
RUN npm run build

# ---- Etapa 2: servir los archivos estáticos (nginx sin privilegios, sin Node ni código fuente) ----
FROM nginxinc/nginx-unprivileged:1.30-alpine AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html

# Esta imagen ya corre con un usuario sin privilegios (nginx, uid 101) y escucha en el 8080.
EXPOSE 8080

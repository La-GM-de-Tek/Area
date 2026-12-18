FROM node:26-alpine AS build
WORKDIR /app/web
COPY --from=docs . /app/docs
COPY . .
RUN npm ci && npm run build

FROM nginx:alpine
# Correctifs de sécurité de l'OS publiés après l'image de base (sinon Trivy bloque la publication).
RUN apk upgrade --no-cache
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/web/dist /usr/share/nginx/html

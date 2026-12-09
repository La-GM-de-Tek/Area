FROM node:24-alpine AS build
WORKDIR /app/web
COPY --from=docs . /app/docs
COPY . .
RUN npm ci && npm run build

FROM nginx:alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/web/dist /usr/share/nginx/html

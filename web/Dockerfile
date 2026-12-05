# Access: Level 2
# Last Updated: 2026-12-05

# The frontend's image: the static files of `npm run build`, served by nginx
# with web/nginx/minioasis.conf (FE-003, FE-004). compose.yaml builds it on the
# server; no registry holds it. docs/deploying.md describes the deployment.

# Build the static files. Node.js 22.22 is the oldest version that
# web/package.json accepts.
FROM node:22.22-alpine AS build
WORKDIR /web
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

# Serve them. The image's own site, which listens on port 80, is removed:
# with the machine's network it would listen on the machine's port 80.
FROM nginx:1.30-alpine
RUN rm /etc/nginx/conf.d/default.conf
COPY nginx/minioasis.conf /etc/nginx/conf.d/minioasis.conf
COPY --from=build /web/dist /srv/minioasis

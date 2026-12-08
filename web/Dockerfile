# Access: Level 2
# Last Updated: 2026-12-08

# The frontend's image: the static files of `npm run build`, served by nginx
# with web/nginx/minioasis.conf (FE-003, FE-004). CI builds it and
# publishes it to ghcr.io (.github/workflows/publish-images.yml), and
# docker-compose.yml pulls it on the server. docs/deploying.md describes the deployment.

# Build the static files on Node.js 22. The tag names the major version only,
# so that each CI build (`docker build --pull`) brings each later 22.x
# release and its security fixes. web/package.json accepts Node.js 22.22 and later, and every
# image that the tag names from now on is 22.22 or later.
FROM node:22-alpine AS build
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

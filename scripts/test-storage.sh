#!/usr/bin/env bash
# Access: Level 2
# Last Updated: 2026-12-09
# Starts or stops the throwaway file storage that the tests of Minioasis.Files run against
# (brief 012, decision 9; TS-004, TS-008). scripts/preflight.sh, and so CI's backend job, uses it.
# Usage: scripts/test-storage.sh start | stop
#
#   start: removes any earlier throwaway storage, then starts the storage and its Postgres
#          database in Docker, on their own network, and waits until the storage answers on
#          http://127.0.0.1:5101 (at most two minutes). Every start begins with an empty storage.
#   stop:  removes both containers and their network. Nothing is kept.
#
# The storage uses the same images as docker-compose.yml, read from that file, and the throwaway
# credentials below, which protect nothing and are also written in
# backend/Minioasis.Files.Tests/Shared/TestDoubles/TestStorage.cs. It publishes port 5101 on
# 127.0.0.1 only, so that it never collides with a deployment's storage on port 5100.
# Needs: Docker.
set -euo pipefail
cd "$(dirname "$0")/.."

network=minioasis-test-storage
database=minioasis-test-storage-db
storage=minioasis-test-storage
port=5101
access_key_id=minioasis-test-storage-key-id
secret_access_key=minioasis-test-storage-secret-not-a-real-secret
jwt_secret=minioasis-test-storage-jwt-secret-not-a-real-secret
database_password=minioasis-test-storage-db-password

fail() { echo "test-storage: $*" >&2; exit 1; }

image_of() {
  local image
  image=$(grep -m1 -oE "image: $1:[^[:space:]]+" docker-compose.yml | sed 's/^image: //') \
    || fail "docker-compose.yml names no image $1."
  echo "$image"
}

stop() {
  docker rm -f "$storage" "$database" >/dev/null 2>&1 || true
  docker network rm "$network" >/dev/null 2>&1 || true
}

wait_until() {
  local description=$1; shift
  for _ in $(seq 1 120); do
    if "$@" >/dev/null 2>&1; then
      return 0
    fi
    sleep 1
  done
  docker logs --tail 50 "$storage" >&2 2>&1 || true
  stop
  fail "$description did not become ready within two minutes."
}

start() {
  command -v docker >/dev/null || fail "Docker is missing."
  local storage_image database_image
  storage_image=$(image_of supabase/storage-api)
  database_image=$(image_of postgres)

  stop
  docker network create "$network" >/dev/null
  docker run -d --name "$database" --network "$network" \
    -e POSTGRES_PASSWORD="$database_password" \
    "$database_image" >/dev/null
  # Over TCP, because the database's first start runs a temporary server that listens on no port.
  wait_until "The storage's database" docker exec "$database" pg_isready -h 127.0.0.1 -U postgres

  docker run -d --name "$storage" --network "$network" -p "127.0.0.1:$port:5000" \
    -e DATABASE_URL="postgres://postgres:$database_password@$database:5432/postgres" \
    -e DB_INSTALL_ROLES=true \
    -e STORAGE_BACKEND=file \
    -e FILE_STORAGE_BACKEND_PATH=/var/lib/storage \
    -e GLOBAL_S3_BUCKET=minioasis \
    -e REGION=local \
    -e S3_PROTOCOL_ACCESS_KEY_ID="$access_key_id" \
    -e S3_PROTOCOL_ACCESS_KEY_SECRET="$secret_access_key" \
    -e AUTH_JWT_SECRET="$jwt_secret" \
    "$storage_image" >/dev/null
  wait_until "The storage" curl -sf -o /dev/null "http://127.0.0.1:$port/status"
  echo "test-storage: the throwaway storage answers on http://127.0.0.1:$port/s3."
}

case "${1:-}" in
  start) start ;;
  stop) stop ;;
  *) fail "usage: scripts/test-storage.sh start | stop" ;;
esac

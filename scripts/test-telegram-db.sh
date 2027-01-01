#!/usr/bin/env bash
# Access: Level 2
# Last Updated: 2027-01-01
# Starts or stops the throwaway MariaDB that the tests of Minioasis.Telegram run against
# (brief 062, decision 7; TS-004, TS-008). scripts/preflight.sh, and so CI's backend job, uses it.
# Usage: scripts/test-telegram-db.sh start | stop
#
#   start: removes any earlier throwaway database, then starts MariaDB in Docker and waits until it
#          answers on 127.0.0.1:5307 (at most two minutes). Every start begins with an empty database.
#   stop:  removes the container. Nothing is kept.
#
# The database uses the same image as docker-compose.yml, read from that file, and the throwaway
# password below, which protects nothing and is also written in
# backend/Minioasis.Telegram.Tests/TestDoubles/TestTelegramDatabase.cs. It publishes port 5307 on
# 127.0.0.1 only, so that it never collides with a deployment's database on port 5306.
# Needs: Docker.
set -euo pipefail
cd "$(dirname "$0")/.."

container=minioasis-test-telegram-db
port=5307
name=minioasis_telegram
password=minioasis-test-telegram-db-password

fail() { echo "test-telegram-db: $*" >&2; exit 1; }

stop() { docker rm -f -v "$container" >/dev/null 2>&1 || true; }

start() {
  command -v docker >/dev/null || fail "Docker is missing."
  local image
  image=$(grep -m1 -oE "image: mariadb:[^[:space:]]+" docker-compose.yml | sed 's/^image: //') \
    || fail "docker-compose.yml names no image mariadb."

  stop
  docker run -d --name "$container" -p "127.0.0.1:$port:3306" \
    -e MARIADB_DATABASE="$name" \
    -e MARIADB_USER="$name" \
    -e MARIADB_PASSWORD="$password" \
    -e MARIADB_ROOT_PASSWORD="$password" \
    -e MARIADB_ROOT_HOST=localhost \
    "$image" >/dev/null

  # Over TCP, because the database's first start runs a temporary server that listens on no port.
  for _ in $(seq 1 120); do
    if docker exec -e MYSQL_PWD="$password" "$container" \
      mariadb -h 127.0.0.1 -u "$name" -e 'SELECT 1' "$name" >/dev/null 2>&1; then
      echo "test-telegram-db: the throwaway MariaDB answers on 127.0.0.1:$port."
      return 0
    fi
    sleep 1
  done
  docker logs --tail 50 "$container" >&2 2>&1 || true
  stop
  fail "The throwaway MariaDB did not become ready within two minutes."
}

case "${1:-}" in
  start) start ;;
  stop) stop ;;
  *) fail "usage: scripts/test-telegram-db.sh start | stop" ;;
esac

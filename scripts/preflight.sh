#!/usr/bin/env bash
# Access: Level 2
# Last Updated: 2026-12-09
# Runs every check a pull request must pass: restore, formatting, tests, publish. Stops at the first failure.
# The tests of Minioasis.Files need a real storage (brief 012, decision 9), so a throwaway storage runs in
# Docker from just before the tests until this script ends, whether it passes or fails (scripts/test-storage.sh).
set -euo pipefail
cd "$(dirname "$0")/.."

if [ ! -f backend/minioasis.slnx ]; then
  if [ -n "$(find . -name '*.csproj' -not -path './.git/*' -print -quit)" ]; then
    echo "Projects exist, but backend/minioasis.slnx is missing." >&2
    exit 1
  fi
  echo "No .NET code yet: nothing to check."
  exit 0
fi

storage_script="$PWD/scripts/test-storage.sh"

cd backend
dotnet restore minioasis.slnx
dotnet format minioasis.slnx --verify-no-changes --no-restore
trap 'bash "$storage_script" stop' EXIT
bash "$storage_script" start
dotnet test minioasis.slnx --configuration Release --no-restore --nologo
dotnet publish Minioasis.Api/Minioasis.Api.csproj --configuration Release --no-restore

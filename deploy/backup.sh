#!/usr/bin/env bash
# Backs up TalentBridge on Docker Compose (D79, D99, D124): the database, the ID images, the profile pictures and the Data
# Protection keys of the backend and the website. See backend/Readme.md, "Backups".
#
#   deploy/backup.sh <age public key file> <folder for the backups>
#
# Everything goes straight into age, so nothing unencrypted is written to disk. The database must be running; the
# backend and the website may run or not. Prints the new backup's folder as its last line, and keeps 14 days.
set -euo pipefail
recipient=$(realpath -e "${1:?the age public key file}")
backups=$(realpath -m "${2:?the folder for the backups}")
cd "$(dirname "$(realpath "$0")")/.." # the folder with docker-compose.yml and .env

umask 077
mkdir -p "$backups"
backup=$backups/$(date -u +%Y-%m-%dT%H%M%SZ)
mkdir "$backup.partial" # it gets its name when it is complete
trap 'rm -rf "$backup.partial"' EXIT

# 1. The database, in pg_dump's custom format (what pg_restore reads).
# shellcheck disable=SC2016 # the variables are the container's
docker compose exec -T db sh -c 'pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Fc' \
  | age -R "$recipient" > "$backup.partial/db.dump.age"

# 2. The ID images, the profile pictures and the backend's keys, then the website's keys, each through the image that owns
#    them.
docker compose run --rm -T --no-deps --entrypoint tar backend -C /data -cf - files pictures keys \
  | age -R "$recipient" > "$backup.partial/data.tar.age"
docker compose run --rm -T --no-deps --entrypoint tar frontend -C /data -cf - keys \
  | age -R "$recipient" > "$backup.partial/frontend-keys.tar.age"

mv "$backup.partial" "$backup"

# 3. Keep 14 days. The pattern names only this script's own folders.
find "$backups" -mindepth 1 -maxdepth 1 -type d -name '20[0-9][0-9]-[0-9][0-9]-[0-9][0-9]T[0-9]*Z*' -mtime +13 \
  -exec rm -rf {} +

echo "$backup"

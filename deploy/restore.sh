#!/usr/bin/env bash
# Restores a TalentBridge backup (D79, D99, D124). See backend/Readme.md, "Backups".
#
#   deploy/restore.sh <backup folder> <age private key file>
#
# Replaces the database, the ID images, the profile pictures and the Data Protection keys, and signs everyone out. Nothing
# decrypted is written to disk. It stops at the first error; then fix the cause and run it again from the start.
set -euo pipefail
backup=$(realpath -e "${1:?the backup folder with the .age files}")
key=$(realpath -e "${2:?the age private key file}")
cd "$(dirname "$(realpath "$0")")/.." # the folder with docker-compose.yml and .env

# Runs one SQL statement in the database container.
sql() {
  # shellcheck disable=SC2016 # the variables are the container's
  docker compose exec -T db sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 -At' <<< "$1"
}

# 1. Every file is there and decrypts (the right key, nothing damaged) before anything is stopped or deleted.
for file in "$backup/db.dump.age" "$backup/data.tar.age" "$backup"/*.age; do
  age -d -i "$key" "$file" > /dev/null
done

# 2. The database running, the backend and the website stopped. On a new machine this starts an empty database.
docker compose up -d --wait db
docker compose stop frontend backend

# 3. An empty database, then the dump. pg_restore reads the custom format from the pipe, so it cannot use -j
#    (parallel jobs need a file it can seek in).
# shellcheck disable=SC2016
docker compose exec -T db sh -c \
  'dropdb -U "$POSTGRES_USER" --if-exists --force "$POSTGRES_DB" && createdb -U "$POSTGRES_USER" "$POSTGRES_DB"'
# shellcheck disable=SC2016
age -d -i "$key" "$backup/db.dump.age" \
  | docker compose exec -T db sh -c 'pg_restore -U "$POSTGRES_USER" -d "$POSTGRES_DB" --no-owner --exit-on-error'

# 4. The ID images, the profile pictures and the backend's keys, then the website's keys, replacing what is in the volumes.
age -d -i "$key" "$backup/data.tar.age" \
  | docker compose run --rm -T --no-deps --entrypoint sh backend \
      -c 'set -e; rm -rf /data/files/* /data/pictures/* /data/keys/*; tar -C /data -xf -'
if [[ -e $backup/frontend-keys.tar.age ]]; then
  age -d -i "$key" "$backup/frontend-keys.tar.age" \
    | docker compose run --rm -T --no-deps --entrypoint sh frontend \
        -c 'set -e; rm -rf /data/keys/*; tar -C /data -xf -'
else
  echo "A backup from before D99, without the website's keys: the website keeps the keys it has."
fi

# 5. Remove ID images that the restored database doesn't know: the files were read a moment after the database. The
#    list is read first, so that a failed query stops here instead of looking like an empty list.
known=$(sql 'SELECT "ProofReference" FROM "StudentVerifications" WHERE "ProofReference" IS NOT NULL AND "ProofDeletedAt" IS NULL')
# shellcheck disable=SC2016
docker compose run --rm -T --no-deps --entrypoint sh backend -c '
  cat > /tmp/known
  cd /data/files
  for file in *; do
    if [ -f "$file" ] && ! grep -qxF -e "$file" /tmp/known; then rm -- "$file" && echo "removed $file"; fi
  done' <<< "$known"

# 6. Sign everyone out: sessions revoked after the backup was taken would otherwise work again.
sql 'UPDATE "RefreshTokens" SET "RevokedAt" = now() WHERE "RevokedAt" IS NULL'

# 7. Start. migrate brings an older schema up to date. Two jobs run at startup: the ID retention job deletes images whose
#    30 days ran out since the backup, and the picture job deletes the profile pictures that no account in the database has.
docker compose up -d

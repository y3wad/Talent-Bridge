#!/usr/bin/env bash
# The real site on its VM, behind Pangolin (D133): installs it, moves it to another version, checks it and backs it up.
# backend/Readme.md, "The real site", explains how to use it.
#
#   production.sh install          first installation, of the version in this folder
#   production.sh update <commit or branch>
#                                  a newer version; if a check fails, the old one is put back with its database.
#                                  While the site is closed in Pangolin, it is checked only inside this VM
#   production.sh check [inside]   every service, and the site through Pangolin; inside: without Pangolin
#   production.sh seed             showcase: makes the test data that is missing, and writes the accounts file again
#   production.sh mailbox <address>
#                                  showcase: the newest email to an invented person, whose address ends in .test
#   production.sh backup           an encrypted backup, kept for 14 days; every night by itself
#   production.sh restore <backup folder> [age private key file]
#                                  replaces all data with that backup's
#   production.sh rollback         after an interrupted update: puts the old version and its database back
#   production.sh check-email [times]
#                                  connects to the mail service and signs in, without sending an email
#   production.sh test-email <address> [ar|en]
#                                  sends a test email and shows the mail server's answer
#   production.sh compose ...      docker compose for this site, for example: compose logs --tail 50 backend
#                                  ("compose config" shows the secrets)
#
# It touches only TalentBridge's own containers, networks, volumes and images. The website joins Pangolin's network;
# Pangolin itself is never changed or restarted. No command deletes a volume.
#
# This folder is a clone of the repository, with the secrets in .env. Next to it:
#   <folder>-data/                 backups/, the key that encrypts them, test-data.json, build.log
#   <folder>-accounts.txt          showcase: the test accounts
set -euo pipefail
umask 077

files=$(realpath "$(dirname "$(realpath "$0")")/../..")
data=$files-data
accounts=$files-accounts.txt

# In a function called from "if" or before "||", bash ignores set -e. Such functions end each step that may fail with
# "|| return 1".

say() { printf '\n== %s\n' "$*"; }
fail() { printf '\nproduction: %s\n' "$*" >&2; exit 1; }

retry() {
  local try
  for try in 1 2 3; do
    if "$@"; then return 0; fi
    echo "That was try $try of 3." >&2
    sleep 5
  done
  return 1
}

# One change at a time. The new version's script goes on with the lock of the script that started it.
lock() {
  if [[ -n ${PRODUCTION_LOCKED:-} ]]; then return; fi
  mkdir -p "$data/backups"
  exec 9> "$data/lock"
  flock -w "${1:-0}" 9 || fail "Another command is running."
  export PRODUCTION_LOCKED=1
}

no_interrupted_update() {
  [[ ! -e $data/update-in-progress ]] || fail "The last update was interrupted. Run rollback first."
}

# Makes docker compose work on the version in this folder.
use() {
  local name
  version=$(git -C "$files" rev-parse HEAD)
  set -a
  # shellcheck source=/dev/null
  . "$files/deploy/production/site.env"
  set +a
  export COMPOSE_PROJECT_NAME=talentbridge COMPOSE_PROFILES=ai IMAGE_TAG=${version:0:12}
  # The AI images are named after the content of ai/, so they are built, and the services restarted, only when it changed.
  AI_IMAGE_TAG=$(git -C "$files" rev-parse --short=12 HEAD:ai)
  export AI_IMAGE_TAG
  COMPOSE_FILE=$files/docker-compose.yml:$files/docker-compose.production.yml
  if [[ $SHOWCASE == yes ]]; then COMPOSE_FILE+=:$files/docker-compose.showcase.yml; fi
  export COMPOSE_FILE
  export COMPOSE_ENV_FILES=$files/.env
  if [[ -e $data/first-start.env ]]; then COMPOSE_ENV_FILES+=,$data/first-start.env; fi
  PANGOLIN_SUBNET=$(pangolin_subnet) || fail "Docker's network $PANGOLIN_NETWORK is not there. Is Pangolin running?"
  export PANGOLIN_SUBNET
  # Settings left in the shell would go before those in .env.
  for name in POSTGRES_PASSWORD JWT_SIGNING_KEY EMAIL_LOGIN EMAIL_KEY; do unset "$name"; done
}

# Read from Docker each time, because the network gets another range when Pangolin makes it again.
pangolin_subnet() {
  local ranges
  ranges=$(docker network inspect -f '{{range .IPAM.Config}}{{println .Subnet}}{{end}}' "$PANGOLIN_NETWORK" 2> /dev/null) || return 1
  grep -m1 -F . <<< "$ranges" # an IPv6 range has no dot
}

# .env is there, private and complete. No value is shown, and neither is Docker's own message, which can have a part of one.
secrets() {
  local name missing=
  [[ -f $files/.env ]] || fail "There is no $files/.env. Copy .env.example to it and fill in the secrets."
  [[ $(stat -c %a "$files/.env") == 600 ]] || fail "Others can read $files/.env. Run: chmod 600 $files/.env"
  for name in POSTGRES_PASSWORD JWT_SIGNING_KEY; do
    grep -qE "^$name=." "$files/.env" || missing+=" $name"
  done
  [[ -z $missing ]] || fail "Not filled in, in $files/.env:$missing"
  for name in EMAIL_LOGIN EMAIL_KEY; do
    grep -qE "^$name=." "$files/.env" || echo "WARNING: $name is not filled in, in $files/.env: no real person can register or apply." >&2
  done
  [[ -z $(docker compose config --quiet 2>&1) ]] \
    || fail "Docker Compose cannot read $files/.env as it is. Look for a value with \$, # or a space: it needs single quotes around it."
}

# ---------- Versions ----------

# The full name of a commit. A branch is always fetched, a commit only when this VM doesn't have it.
resolve() {
  if [[ $1 =~ ^[0-9a-f]{7,40}$ ]] && git -C "$files" rev-parse --quiet --verify "$1^{commit}"; then return; fi
  retry git -C "$files" fetch --quiet origin >&2 || fail "GitHub cannot be reached."
  git -C "$files" rev-parse --quiet --verify "origin/$1^{commit}" || git -C "$files" rev-parse --quiet --verify "$1^{commit}" \
    || fail "There is no commit or branch $1 on GitHub."
}

# Readable for everyone, or the images get files that their own users cannot read. .env stays private.
switch_to() { (umask 022 && git -C "$files" checkout --quiet --detach "$1"); }

# One image after the other, because the VM has 8 GB of memory. The site keeps running meanwhile.
build() {
  local service services=(migrate backend frontend) free
  free=$(df --output=avail -BG "$files" | tail -1 | tr -dc 0-9)
  if (( free < 10 )); then echo "Only $free GB of disk space are free; 10 are needed." >&2; return 1; fi
  if [[ $SHOWCASE == yes ]]; then services+=(check); fi
  for service in ai-models text-ai id-ai; do
    docker image inspect "talentbridge-$service:$AI_IMAGE_TAG" > /dev/null 2>&1 || services+=("$service")
  done
  for service in "${services[@]}"; do
    say "Building $service"
    # On the newest base images, for their security fixes (D125).
    COMPOSE_PROFILES=ai,check retry build_image "$service" || return 1
  done
  retry docker compose pull --quiet db
}

build_image() {
  if docker compose --progress plain build --pull "$1" > "$data/build.log" 2>&1; then return 0; fi
  tail -20 "$data/build.log" >&2
  return 1
}

# Downloads the AI models' files that are missing, before anything is stopped (D111). Usually there are none.
models() {
  say "AI models"
  retry docker compose run --rm -T --no-deps --pull never ai-models
}

start() {
  say "Starting ${version:0:12}, one container after the other"
  timeout --foreground 10m docker compose up -d --no-build --pull never --remove-orphans
}

# Removes the images of versions before the last two. Only TalentBridge's own, by name: this Docker is not ours alone.
clean() {
  local image keep
  keep="${1:0:12}|${2:0:12}|$(git -C "$files" rev-parse --short=12 "$1:ai")|$(git -C "$files" rev-parse --short=12 "$2:ai")"
  while read -r image; do
    docker image rm "$image" > /dev/null || true
  done < <(docker image ls --format '{{.Repository}}:{{.Tag}}' \
    | grep -E '^talentbridge-(migrate|backend|frontend|check|ai-models|text-ai|id-ai):[0-9a-f]{12}$' | grep -vE ":($keep)$" || true)
}

# ---------- Checks ----------

health() { docker compose exec -T backend curl -sS --max-time 10 -H "Host: $API_HOST" http://127.0.0.1:8080/health 2>&1; }

# The API is Healthy only when the database and both AI services answer.
wait_for_api() {
  local end=$((SECONDS + $1 * 60)) answer=
  say "Waiting for the API and both AI services (at most $1 minutes)"
  while (( SECONDS < end )); do
    answer=$(health) || true
    if [[ $answer == '{"status":"Healthy",'* ]]; then echo "OK: $answer"; return 0; fi
    sleep 5
  done
  echo "FAILED: $answer" >&2
  return 1
}

check_inside() {
  local ports believed killed
  wait_for_api "$1" || return 1
  say "Checking the containers"
  docker compose exec -T frontend curl -fsS -o /dev/null -H "Host: $SITE_HOST" http://127.0.0.1:8080/login || return 1
  echo "OK: the website answers"
  ports=$(docker ps --filter "label=com.docker.compose.project=$COMPOSE_PROJECT_NAME" --format '{{.Names}} {{.Ports}}' | grep -F -- '->' || true)
  if [[ -n $ports ]]; then echo "FAILED: a port is published: $ports" >&2; return 1; fi
  echo "OK: no port is published"
  believed=$(docker compose exec -T frontend printenv ForwardedHeaders__KnownNetworks__0) || return 1
  if [[ $believed != "$PANGOLIN_SUBNET" ]]; then
    echo "FAILED: the website believes $believed about visitors' addresses, but Pangolin's network is $PANGOLIN_SUBNET now. Run: $0 compose up -d --no-build frontend" >&2
    return 1
  fi
  echo "OK: visitors' addresses are believed only from Pangolin's network, $believed"
  killed=$(docker ps -aq --filter "label=com.docker.compose.project=$COMPOSE_PROJECT_NAME" \
    | xargs -r docker inspect -f '{{if .State.OOMKilled}}{{.Name}}{{end}}' | grep . || true)
  if [[ -n $killed ]]; then echo "FAILED: ended at the memory limit: $killed" >&2; return 1; fi
  echo "OK: no container ended at its memory limit"
  docker stats --no-stream --format '    {{.Name}} {{.MemUsage}}' | grep -F " $COMPOSE_PROJECT_NAME-" || true
}

# As a visitor asks for it, but straight to Pangolin on this VM. The certificate must be one that browsers accept.
visit() { curl -sS --max-time 20 --connect-to "::127.0.0.1:" "$@"; }

# Whether Pangolin lets visitors through (D137). 502 and 504 count too: then it is our site that does not answer. While the
# site is closed, Pangolin itself answers: with its own login (401 or a redirect), or that there is no such site (404).
# "seen" is what it answered. The certificate is not looked at here: a bad one must fail the check, not leave it out.
site_is_open() {
  seen=$(visit -k -o /dev/null -w '%{http_code}' --retry 2 --retry-delay 3 "https://$SITE_HOST/login" 2> /dev/null) || true
  if [[ $seen == 000 ]]; then seen=nothing; fi
  [[ $seen == 200 || $seen == 502 || $seen == 504 ]]
}

check_outside() {
  local got email password
  say "Checking https://$SITE_HOST through Pangolin"
  got=$(visit -o /dev/null -w '%{http_code}' --retry 5 --retry-delay 3 "https://$SITE_HOST/login") || return 1
  if [[ $got != 200 ]]; then
    echo "FAILED: it answers $got. Does Pangolin send $SITE_HOST to http://talentbridge:8080, without its own login?" >&2
    return 1
  fi
  echo "OK: the site opens, with a valid certificate"
  got=$(visit -o /dev/null -w '%{http_code} %{redirect_url}' "http://$SITE_HOST/login?a=b") || return 1
  if [[ ! $got =~ ^30[1278]\ https://$SITE_HOST/login\?a=b$ ]]; then echo "FAILED: port 80 answers $got" >&2; return 1; fi
  echo "OK: http goes to https"
  got=$(visit -o /dev/null -w '%{http_code} %{redirect_url}' "https://www.$SITE_HOST/login?a=b") || return 1
  if [[ $got != "301 https://$SITE_HOST/login?a=b" ]]; then echo "FAILED: www answers $got" >&2; return 1; fi
  echo "OK: www goes to $SITE_HOST"
  got=$(visit -k "https://$API_HOST/health") || return 1
  if [[ $got == *'"checks"'* ]]; then echo "FAILED: the API can be reached at https://$API_HOST" >&2; return 1; fi
  echo "OK: the API cannot be reached"
  if [[ $SHOWCASE != yes ]]; then return; fi
  read -r email password < <(python3 "$files/deploy/staging/seed.py" account --notes "$data/test-data.json") || return 1
  COMPOSE_PROFILES=ai,check CHECK_EMAIL=$email CHECK_PASSWORD=$password \
    timeout --foreground 10m docker compose run --rm -T --no-deps --pull never check
}

last_backup() {
  local newest
  newest=$(find "$data/backups" -mindepth 1 -maxdepth 1 -type d -name '20*Z' -mmin -1560 | sort | tail -1)
  if [[ -z $newest ]]; then echo "WARNING: there is no backup from the last 26 hours. See $data/nightly.log" >&2; return; fi
  echo "OK: the newest backup is ${newest##*/}"
}

check() { check_inside "$1" && check_outside && last_backup; }

show_problem() {
  say "What the containers say"
  docker compose ps -a --format 'table {{.Service}}\t{{.Status}}' >&2 || true
  docker compose logs --no-color --tail 25 migrate ai-models text-ai id-ai backend frontend >&2 || true
}

# ---------- Backups and test data ----------

backup() {
  say "Backing up"
  latest_backup=$("$files/deploy/backup.sh" "$data/backup-recipient.txt" "$data/backups" | tail -1) || return 1
  echo "$latest_backup"
}

# At 03:00 in Jordan. The VM's clock is in UTC.
schedule() {
  local line="0 0 * * * $files/deploy/production/production.sh nightly >> $data/nightly.log 2>&1"
  { crontab -l 2> /dev/null | grep -vF "$files/deploy/production/production.sh nightly" || true; echo "$line"; } | crontab -
  echo "The nightly backup is in this account's crontab."
}

only_in_the_showcase() { [[ $SHOWCASE == yes ]] || fail "Only for the showcase (SHOWCASE=yes in deploy/production/site.env)."; }

seed() {
  local address
  say "Test data"
  # The backend has no port on this VM. The VM reaches the container's own address; nobody outside can.
  address=$(docker inspect -f "{{(index .NetworkSettings.Networks \"${COMPOSE_PROJECT_NAME}_talentbridge\").IPAddress}}" \
    "$(docker compose ps -q backend)") || return 1
  python3 "$files/deploy/staging/seed.py" seed --notes "$data/test-data.json" --accounts "$accounts" \
    --api "http://$address:8080" --host "$API_HOST" --site "https://$SITE_HOST" --title "TalentBridge showcase" || return 1
  echo "The accounts are in $accounts on this VM."
}

# ---------- Commands ----------

install() {
  [[ ! -e $data/installed ]] || fail "The site is installed already. Use update."
  if docker volume inspect "${COMPOSE_PROJECT_NAME}_db-data" > /dev/null 2>&1 && [[ ! -e $data/install-started ]]; then
    fail "There is a database of an earlier installation. Nothing was changed."
  fi
  touch "$data/install-started"
  if [[ ! -e $data/backup-recipient.txt ]]; then
    # The showcase has only invented data, so its key may be on the VM. Before real students the key is made on another
    # computer, and only its public half comes here.
    [[ $SHOWCASE == yes ]] || fail "Put the public half of the backup key into $data/backup-recipient.txt first."
    age-keygen 2> /dev/null > "$data/backup-key.txt"
    age-keygen -y "$data/backup-key.txt" > "$data/backup-recipient.txt"
  fi
  build || fail "The images could not be built. Run install again."
  models || fail "The AI models could not be downloaded. Run install again: it goes on where it stopped."
  if [[ $SHOWCASE == yes ]]; then
    # From these settings the backend makes the script's Admin while there is no Admin. They are deleted right after.
    python3 "$files/deploy/staging/seed.py" first-start --notes "$data/test-data.json" > "$data/first-start.env"
    use
  fi
  if ! start || ! wait_for_api 15; then
    show_problem
    fail "The first start failed. Run install again when the cause is fixed."
  fi
  if [[ $SHOWCASE == yes ]]; then
    seed || fail "The site runs, but the test data could not be made. Run install again."
    rm "$data/first-start.env"
    use
    start
  fi
  check_inside 10 || { show_problem; fail "The site is installed, but a check failed."; }
  schedule
  backup || fail "The site is installed, but the first backup failed."
  mv "$data/install-started" "$data/installed"
  say "Installed ${version:0:12}. In Pangolin, send $SITE_HOST and www.$SITE_HOST to http://talentbridge:8080, without Pangolin's login. Then run: $0 check"
}

update() {
  local old new
  old=$version
  new=$(resolve "$1")
  [[ $new != "$old" ]] || fail "${new:0:12} is installed already."
  [[ -z $(git -C "$files" status --porcelain --untracked-files=no) ]] || fail "Files of the repository were changed in $files. Nothing was updated."
  git -C "$files" merge-base --is-ancestor "$old" "$new" \
    || fail "${new:0:12} does not contain the installed version ${old:0:12}, so the database may not fit it. Nothing was changed."
  printf 'old=%s\nnew=%s\nbackup=\n' "$old" "$new" > "$data/update-in-progress"
  switch_to "$new"
  exec "$files/deploy/production/production.sh" next-version "$old" "$new"
}

# After an update, through Pangolin only when the site was open before it (D137).
check_updated() {
  if [[ $1 == open ]]; then check 10; else check_inside 10 && last_backup; fi
}

# The rest of update, with the new version's own script. The backup is made after the build and with the site stopped, so
# nothing that was entered in the meantime is lost when the old version is put back.
next_version() {
  local old=$1 new=$2 latest_backup='' site=open seen=''
  if ! build || ! models; then
    switch_to "$old"
    rm "$data/update-in-progress"
    fail "The images or the AI models could not be prepared. Nothing was changed: ${old:0:12} is still running."
  fi
  say "Looking whether the site is open"
  if site_is_open; then
    echo "It is open: the new version is also checked through Pangolin."
  else
    site=closed
    echo "It is closed: Pangolin answers $seen at https://$SITE_HOST. The new version is checked only inside this VM."
  fi
  say "Stopping the site"
  docker compose stop frontend backend
  if ! backup; then rollback; fail "The backup failed, so nothing was changed: ${old:0:12} runs again."; fi
  printf 'old=%s\nnew=%s\nbackup=%s\n' "$old" "$new" "$latest_backup" > "$data/update-in-progress"
  if ! start || ! check_updated "$site"; then
    show_problem
    rollback
    fail "${new:0:12} failed. The old version ${old:0:12} and its database are back."
  fi
  rm "$data/update-in-progress"
  say "Updated from ${old:0:12} to ${new:0:12}"
  if [[ $site == closed ]]; then
    echo "Only the checks inside this VM ran, because the site is closed in Pangolin. After opening it, run: $0 check"
  fi
  clean "$old" "$new"
  if [[ $SHOWCASE == yes ]]; then seed || fail "The update is done, but the new test data could not be made. Run seed again."; fi
}

rollback() {
  local old new backup
  [[ -e $data/update-in-progress ]] || fail "No update was interrupted; there is nothing to put back."
  # shellcheck source=/dev/null # old, new and backup, written by update
  . "$data/update-in-progress"
  switch_to "$old"
  use
  if [[ -n $backup ]]; then
    [[ -e $data/backup-key.txt ]] \
      || fail "The old version's files are back. The key that opens the backup is not on this VM, so put the data back yourself: $0 restore $backup <key file>. Then delete $data/update-in-progress."
    say "Putting ${old:0:12} and its database back"
    "$files/deploy/restore.sh" "$backup" "$data/backup-key.txt"
  fi
  start
  check_inside 10 || { show_problem; fail "The old version is back, but its check fails too."; }
  rm "$data/update-in-progress"
  echo "${new:0:12} is not used."
}

restore() {
  "$files/deploy/restore.sh" "$1" "${2:-$data/backup-key.txt}"
  check_inside 10
}

# Emails to invented people are not sent; the backend keeps them in memory until it stops (D100).
mailbox() {
  [[ $1 == *@*.test ]] || fail "$1 does not end in .test: its emails were really sent."
  docker compose exec -T backend sh -c \
    'cd /data/test-emails && file=$(grep -lixF -- "To: $1" *.txt 2> /dev/null | tail -1) && [ -n "$file" ] && cat -- "$file"' sh "$1" \
    || fail "No email to $1 since the backend was last started."
}

command=${1:-}
if (( $# > 0 )); then shift; fi
case $command in
  install|update|check|seed|mailbox|backup|nightly|restore|rollback|check-email|test-email|compose|next-version) use; secrets ;;
  *) sed -n '5,/^# It touches/{/^# It touches/!s/^# \{0,1\}//p}' "$0"; exit 2 ;;
esac
case $command in
  install) lock; install ;;
  update) lock; no_interrupted_update; update "${1:?a commit or branch}" ;;
  check) if [[ ${1:-} == inside ]]; then check_inside 1; else check 1; fi ;;
  seed) only_in_the_showcase; lock; no_interrupted_update; seed ;;
  mailbox) only_in_the_showcase; mailbox "${1:?the address of an invented person, ending in .test}" ;;
  backup) lock; backup ;;
  nightly) date -u; lock 7200; backup ;; # an update makes its own backup; this one waits until it is done
  restore) lock; no_interrupted_update; restore "${1:?the backup folder}" "${2:-}" ;;
  rollback) lock; rollback ;;
  check-email) docker compose exec -T backend dotnet backend.dll check-email-server "${1:-1}" ;;
  test-email) docker compose exec -T backend dotnet backend.dll send-test-email "${1:?an address}" "${2:-ar}" ;;
  compose) docker compose "$@" ;;
  next-version) lock; next_version "$1" "$2" ;; # started by update only
esac

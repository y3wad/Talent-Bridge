#!/usr/bin/env bash
# The staging site on the test VM (D99): installs it, moves it to another version, checks it and looks after its test
# data. backend/Readme.md, "Staging site", explains how to use it.
#
#   staging.sh init <commit or branch> <address of this VM>
#                                  first installation, for example: init main 10.0.30.20
#   staging.sh update <commit or branch>
#                                  a newer version; if a check fails, the old one is put back with its database
#   staging.sh address <address>   after this VM got another address: the settings, a new certificate, the accounts file
#   staging.sh check               the API with both AI services, HTTPS, the home page and a sign-in
#   staging.sh seed                makes the test data that is missing, and writes the accounts file again
#   staging.sh reset [--yes]       deletes all data except the Admin accounts, and makes the test data again
#   staging.sh backup              an encrypted backup, kept for 14 days
#   staging.sh email               asks for the mail service's SMTP login and key, without showing them
#   staging.sh test-email <address> [ar|en]
#                                  sends a test email and shows the mail server's answer
#   staging.sh check-email [times] connects to the mail service and signs in, without sending an email
#   staging.sh mailbox <address>   the newest email to an invented person, whose address ends in .test
#   staging.sh real-email <domain> adds a partner university for real addresses of this domain, to try a registration
#   staging.sh rollback            after an interrupted update: puts the old version and its database back
#   staging.sh compose ...         docker compose for this site, for example: compose logs --tail 50 backend
#
# No command deletes a volume. The accounts are in ~/talentbridge-staging-accounts.txt, everything else is in
# ~/talentbridge-staging:
#   versions/<commit>/   the files of the installed version and of the one before it; current points to the installed one
#   repository/          a clone, only to take versions from
#   .env                 settings and secrets, made on this VM
#   certificate/         the self-signed certificate and its key
#   backups/             encrypted backups; backup-key.txt opens them (the real site keeps that key offline)
#   test-data.json       the test accounts' passwords, and what the script made
#   build.log            what the last image build said
set -euo pipefail
umask 077

home=${STAGING_HOME:-$HOME/talentbridge-staging}
accounts=$home-accounts.txt
source=https://github.com/y3wad/Talent-Bridge.git

# In a function called from "if" or before "||", bash ignores set -e. Such functions end each step that may fail with
# "|| return 1".

say() { printf '\n== %s\n' "$*"; }
fail() { printf '\nstaging: %s\n' "$*" >&2; exit 1; }

# Ten tries: the VM's network loses packets, so looking up a name fails now and then. What was downloaded stays, so
# every try gets further.
retry() {
  local try
  for try in {1..10}; do
    if "$@"; then return 0; fi
    echo "That was try $try of 10." >&2
    sleep 5
  done
  return 1
}

setting() { sed -n "s/^$1=//p" "$home/.env"; }

# The same settings with this one changed or added. The file is replaced in one step, so it is never half written.
set_setting() {
  local name=$1 value=$2
  { grep -v "^$name=" "$home/.env" || true; echo "$name=$value"; } > "$home/.env.new"
  chmod 600 "$home/.env.new"
  mv "$home/.env.new" "$home/.env"
}

# One change at a time. The new version's script goes on with the lock of the script that started it.
lock() {
  if [[ -n ${STAGING_LOCKED:-} ]]; then return; fi
  exec 9> "$home/lock"
  flock -n 9 || fail "Another staging command is running."
  export STAGING_LOCKED=1
}

no_interrupted_update() {
  [[ ! -e $home/update-in-progress ]] || fail "The last update was interrupted. Run rollback first."
}

# ---------- Versions ----------

# Makes docker compose work on one version: its files and its images, with this VM's settings.
use() {
  version=$1
  files=$home/versions/$version
  export COMPOSE_FILE=$files/docker-compose.yml:$files/docker-compose.staging.yml
  export COMPOSE_ENV_FILES=$home/.env
  if [[ -e $home/first-start.env ]]; then COMPOSE_ENV_FILES+=,$home/first-start.env; fi
  export COMPOSE_PROFILES=ai CERTIFICATE_DIR=$home/certificate
  # The containers' name servers (D122): the VM's own one, and a public one for when it does not answer.
  NAME_SERVER=$(awk '$1 == "nameserver" && $2 ~ /^[0-9.]+$/ && $2 !~ /^127\./ { print $2; exit }' /etc/resolv.conf)
  export NAME_SERVER=${NAME_SERVER:-9.9.9.9} SECOND_NAME_SERVER=1.1.1.1
  if [[ $NAME_SERVER == "$SECOND_NAME_SERVER" ]]; then SECOND_NAME_SERVER=9.9.9.9; fi
  export IMAGE_TAG=${version:0:12}
  AI_IMAGE_TAG=$(ai_tag "$version")
  export AI_IMAGE_TAG
}

# The AI images are named after the content of ai/, so they are built, and the services restarted, only when it changed.
ai_tag() { git -C "$home/repository" rev-parse --short=12 "$1:ai"; }

installed() {
  [[ -L $home/current ]] || fail "The staging site is not installed on this VM. Run init first."
  basename "$(readlink -f "$home/current")"
}

use_installed() {
  local current
  current=$(installed)
  use "$current"
}

# The full name of a commit. A branch is always fetched, a commit only when this VM doesn't have it.
resolve() {
  local git=(git -C "$home/repository")
  if [[ ! $1 =~ ^[0-9a-f]{7,40}$ ]] || ! "${git[@]}" cat-file -e "$1^{commit}" 2> /dev/null; then
    retry "${git[@]}" fetch --quiet origin '+refs/heads/*:refs/heads/*' >&2 || fail "GitHub cannot be reached."
  fi
  "${git[@]}" rev-parse --quiet --verify "$1^{commit}" || fail "There is no commit or branch $1 on GitHub."
}

unpack() {
  local folder=$home/versions/$1
  if [[ -d $folder ]]; then return; fi
  rm -rf "$folder.partial"
  # Readable for everyone, or the images get files that their own users cannot read. $home itself stays private.
  (umask 022 && mkdir "$folder.partial" && git -C "$home/repository" archive "$1" | tar -x -C "$folder.partial")
  mv "$folder.partial" "$folder"
}

# One image after the other, because the VM has 8 GB of memory. The site keeps running meanwhile.
build() {
  local service services=(migrate backend frontend check) free
  free=$(df --output=avail -BG "$home" | tail -1 | tr -dc 0-9)
  if (( free < 6 )); then echo "Only $free GB of disk space are free; 6 are needed." >&2; return 1; fi
  for service in ai-models text-ai id-ai; do
    docker image inspect "talentbridge-$service:$AI_IMAGE_TAG" > /dev/null 2>&1 || services+=("$service")
  done
  for service in "${services[@]}"; do
    say "Building $service"
    # On the newest images of .NET, for their security fixes (D125). The AI services keep theirs until something in ai/
    # changes: building them anew takes hours here, and they can neither reach the internet nor be reached from it.
    case $service in
      migrate|backend|frontend)
        if timeout --foreground 20m docker compose --progress plain build --pull "$service" > "$home/build.log" 2>&1; then continue; fi
        echo "The newest .NET images could not be used; trying with those this VM has." >&2 ;;
    esac
    COMPOSE_PROFILES=ai,check retry build_image "$service" || return 1
  done
  # The same for the database (its version stays 18) and nginx. The next start uses them.
  if ! timeout --foreground 10m docker compose pull --quiet db nginx; then
    echo "The newest images of the database and nginx could not be downloaded; those this VM has are used." >&2
    retry docker compose pull --quiet --policy missing db nginx
  fi
}

build_image() {
  if docker compose --progress plain build "$1" > "$home/build.log" 2>&1; then return 0; fi
  tail -20 "$home/build.log" >&2
  return 1
}

# Downloads the AI models' files that are missing, while the installed version still runs (D111). Usually there are none.
models() {
  say "AI models"
  retry docker compose run --rm -T --no-deps --pull never ai-models
}

# One container after the other, each when the one before it is ready: docker-compose.staging.yml has the order (D127).
# migrate and ai-models must succeed. Services that this version doesn't have are removed; their volumes stay.
start() {
  say "Starting ${version:0:12}, one container after the other"
  timeout --foreground 25m docker compose up -d --no-build --pull never --remove-orphans
}

# Removes what belongs to versions before the last two, and build cache beyond 12 GB.
clean() {
  local folder image versions="${1:0:12}|${2:0:12}" ai
  ai="$(ai_tag "$1")|$(ai_tag "$2")"
  for folder in "$home"/versions/*; do
    [[ ${folder##*/} =~ ^($versions) ]] || rm -rf "$folder"
  done
  while read -r image; do
    docker image rm "$image" > /dev/null || true
  done < <(docker image ls --format '{{.Repository}}:{{.Tag}}' \
    | grep -E '^talentbridge-(migrate|backend|frontend|staging-check|ai-models|text-ai|id-ai):[0-9a-f]{12}$' \
    | grep -vE "^talentbridge-(ai-models|text-ai|id-ai):($ai)$|^talentbridge-(migrate|backend|frontend|staging-check):($versions)$")
  docker image prune --force > /dev/null || true # what newer images of .NET, the database and nginx replaced
  docker builder prune --force --max-used-space 12gb > /dev/null || true
}

# ---------- Backup, checks and test data ----------

backup() {
  say "Backing up"
  latest_backup=$("$files/deploy/backup.sh" "$home/backup-recipient.txt" "$home/backups" | tail -1) || return 1
  echo "$latest_backup"
}

# The API is Healthy only when the database and both AI services answer.
wait_for_api() {
  local minutes=$1 end=$((SECONDS + $1 * 60)) answer=
  say "Waiting for the API and both AI services (at most $minutes minutes)"
  while (( SECONDS < end )); do
    answer=$(curl -sS --max-time 10 -H "Host: $(setting API_HOST)" "http://127.0.0.1:$(setting BACKEND_PORT)/health" 2>&1) || true
    if [[ $answer == '{"status":"Healthy",'* ]]; then echo "OK: $answer"; return 0; fi
    sleep 5
  done
  echo "FAILED: $answer" >&2
  return 1
}

check() {
  local site email password redirect
  site=$(setting SITE_HOST)
  wait_for_api "$1" || return 1

  say "Checking https://$site"
  # Only the certificate made on this VM is accepted. The website may need a moment to start; nginx answers 502 until then.
  curl -fsS --retry 20 --retry-delay 3 --retry-connrefused --cacert "$home/certificate/site.crt" -o /dev/null \
    "https://$site/" || return 1
  echo "OK: HTTPS with this VM's certificate"
  redirect=$(curl -sS --max-time 10 -o /dev/null -w '%{http_code} %{redirect_url}' "http://$site/login?a=b") || return 1
  if [[ $redirect != "301 https://$site/login?a=b" ]]; then echo "FAILED: port 80 answers $redirect" >&2; return 1; fi
  echo "OK: port 80 redirects to it"
  read -r email password < <(python3 "$files/deploy/staging/seed.py" account --notes "$home/test-data.json") || return 1
  COMPOSE_PROFILES=ai,check CHECK_EMAIL=$email CHECK_PASSWORD=$password \
    timeout --foreground 10m docker compose run --rm -T --no-deps --pull never check
}

seed() {
  say "Test data"
  python3 "$files/deploy/staging/seed.py" seed --notes "$home/test-data.json" --accounts "$accounts" \
    --api "http://127.0.0.1:$(setting BACKEND_PORT)" --host "$(setting API_HOST)" --site "https://$(setting SITE_HOST)" --real-domain "$(setting REAL_EMAIL_DOMAIN)" \
    --fingerprint "$(fingerprint)" || return 1
  echo "The accounts are in $accounts on this VM."
}

# Asked for in the terminal, so neither is in the shell's history or in the list of processes.
email() {
  local login key new=$home/.env.new
  [[ -t 0 ]] || fail "Run this in a terminal: ssh -t <this VM> talentbridge-staging/staging email"
  read -rsp "SMTP login (not shown): " login; echo
  read -rsp "SMTP key (not shown): " key; echo
  login=${login//[[:space:]]/} key=${key//[[:space:]]/}
  if [[ -z $login || -z $key ]]; then fail "Both are needed. Nothing was changed."; fi
  if [[ $login$key == *\'* ]]; then fail "A login or key with an apostrophe cannot be kept in .env. Nothing was changed."; fi
  sed '/^EMAIL_LOGIN=/d;/^EMAIL_KEY=/d' "$home/.env" > "$new"
  printf "EMAIL_LOGIN='%s'\nEMAIL_KEY='%s'\n" "$login" "$key" >> "$new"
  chmod 600 "$new"
  mv "$new" "$home/.env"
  start
  wait_for_api 5
  echo "Saved in $home/.env. Now send a test email: $home/staging test-email <address>"
}

# Emails to invented people are not sent; the backend keeps them in memory until it stops (D100).
mailbox() {
  [[ $1 == *@*.test ]] || fail "$1 does not end in .test: its emails were really sent."
  docker compose exec -T backend sh -c \
    'cd /data/test-emails && file=$(grep -lixF -- "To: $1" *.txt 2> /dev/null | tail -1) && [ -n "$file" ] && cat -- "$file"' sh "$1" \
    || fail "No email to $1 since the backend was last started."
}

# Kept only in this VM's settings: a tester's own email domain does not belong in the repository.
real_email() {
  [[ $1 =~ ^[a-z0-9-]+(\.[a-z0-9-]+)+$ ]] || fail "$1 is not a domain."
  set_setting REAL_EMAIL_DOMAIN "$1"
  seed
}

# Self-signed, for the address given. Not made again while there is one for that address.
certificate() {
  local folder=$home/certificate
  if [[ -e $folder/site.crt && $(openssl x509 -in "$folder/site.crt" -noout -checkip "$1") == *"does match"* ]]; then return; fi
  openssl req -x509 -newkey ec -pkeyopt ec_paramgen_curve:P-256 -noenc -days 825 -quiet \
    -keyout "$folder/new.key" -out "$folder/new.crt" -config <(cat << END
[req]
prompt = no
distinguished_name = name
x509_extensions = extensions
[name]
CN = TalentBridge staging
[extensions]
subjectAltName = IP:$1
basicConstraints = critical,CA:FALSE
keyUsage = critical,digitalSignature
extendedKeyUsage = serverAuth
END
    )
  mv "$folder/new.key" "$folder/site.key"
  mv "$folder/new.crt" "$folder/site.crt"
}

# This VM got another address (D127). Everything else in .env stays, and so do the data. If it is interrupted, run it again.
address() {
  [[ $1 =~ ^[0-9]{1,3}(\.[0-9]{1,3}){3}$ ]] || fail "$1 is not an address like 10.0.30.20."
  [[ $(ip -4 -o address show) == *" $1/"* ]] || fail "This VM does not have the address $1. Nothing was changed."
  say "Moving the site to https://$1"
  certificate "$1"
  set_setting SITE_HOST "$1"
  set_setting FRONTEND_ORIGIN "https://$1"
  # nginx reads the certificate only when it starts.
  if ! start || ! docker compose restart nginx || ! wait_for_api 10 || ! seed || ! check 10; then
    show_problem
    fail "The settings and the certificate are for $1 now, but the site does not work yet. Run this again when the cause is fixed."
  fi
  say "The site is at https://$1. Its certificate's SHA-256 fingerprint: $(fingerprint)"
}

fingerprint() { openssl x509 -in "$home/certificate/site.crt" -noout -fingerprint -sha256 | cut -d= -f2; }

show_problem() {
  say "What the containers say"
  docker compose ps -a --format 'table {{.Service}}\t{{.Status}}' >&2 || true
  docker compose logs --no-color --tail 25 migrate ai-models text-ai id-ai backend frontend nginx >&2 || true
}

# ---------- Commands ----------

init() {
  local new address=$2
  if [[ -L $home/current ]]; then fail "The staging site is installed already. Use update."; fi
  if [[ ! -e $home/.env ]] && docker volume inspect "${COMPOSE_PROJECT_NAME:-talentbridge-staging}_db-data" > /dev/null 2>&1; then
    fail "There is a database of an earlier installation, but its settings ($home/.env) are gone. Nothing was changed."
  fi
  mkdir -p "$home/versions" "$home/backups" "$home/certificate"
  lock

  if [[ ! -d $home/repository ]]; then
    say "Cloning $source"
    retry git clone --quiet --bare "$source" "$home/repository" || fail "GitHub cannot be reached."
  fi
  if [[ ! -e $home/.env ]]; then
    cat > "$home/.env" << END
# The staging site's settings and secrets, made on this VM by staging.sh init (D99). See .env.example.
POSTGRES_PASSWORD=$(openssl rand -hex 32)
JWT_SIGNING_KEY=$(openssl rand -base64 48)
API_HOST=api.talentbridge-staging.example
SITE_HOST=$address
FRONTEND_ORIGIN=https://$address
BACKEND_PORT=8080
DOCKER_SUBNET=172.30.99.0/24
TEXT_AI_URL=http://text-ai:8765
ID_AI_URL=http://id-ai:8766
END
  fi
  certificate "$(setting SITE_HOST)"
  if [[ ! -e $home/backup-recipient.txt ]]; then
    age-keygen 2> /dev/null > "$home/backup-key.txt"
    age-keygen -y "$home/backup-key.txt" > "$home/backup-recipient.txt"
  fi

  new=$(resolve "$1")
  unpack "$new"
  exec bash "$home/versions/$new/deploy/staging/staging.sh" first-version "$new"
}

# The rest of init, with the installed version's own script.
first_version() {
  use "$1"
  build || fail "The images could not be built. Run init again."
  models || fail "The AI models could not be downloaded. Run init again: it goes on where it stopped."
  # From these settings the backend makes the script's Admin while there is no Admin. They are deleted right after.
  python3 "$files/deploy/staging/seed.py" first-start --notes "$home/test-data.json" > "$home/first-start.env"
  use "$1"
  if ! start || ! wait_for_api 15 || ! seed; then
    show_problem
    fail "The first start failed. Run init again when the cause is fixed."
  fi
  rm "$home/first-start.env"
  use "$1"
  start
  ln -sfn "versions/$1" "$home/current"
  ln -sfn current/deploy/staging/staging.sh "$home/staging"
  check 10 || { show_problem; fail "The site is installed, but a check failed."; }
  say "Installed ${1:0:12} at https://$(setting SITE_HOST)"
}

update() {
  local old new
  old=$(installed)
  lock
  no_interrupted_update
  new=$(resolve "$1")
  if [[ $new == "$old" ]]; then fail "${new:0:12} is installed already."; fi
  git -C "$home/repository" merge-base --is-ancestor "$old" "$new" \
    || fail "${new:0:12} does not contain the installed version ${old:0:12}, so the database may not fit it. Nothing was changed."
  unpack "$new"
  exec bash "$home/versions/$new/deploy/staging/staging.sh" next-version "$old" "$new"
}

# The rest of update, with the new version's own script. The backup is made after the build and with the site stopped,
# so nothing that was entered in the meantime is lost when the old version is put back.
next_version() {
  local old=$1 new=$2 latest_backup=
  printf 'old=%s\nnew=%s\nbackup=\n' "$old" "$new" > "$home/update-in-progress"
  use "$old"
  say "Stopping the AI services while the images are built; the site keeps running"
  docker compose stop text-ai id-ai
  use "$new"
  if ! build; then keep_old "$old" "$new" "The images could not be built."; fi
  if ! models; then keep_old "$old" "$new" "The AI models could not be downloaded."; fi

  use "$old"
  say "Stopping the site"
  docker compose stop frontend backend
  if ! backup; then
    rollback
    fail "The backup failed, so nothing was changed: ${old:0:12} runs again."
  fi
  printf 'old=%s\nnew=%s\nbackup=%s\n' "$old" "$new" "$latest_backup" > "$home/update-in-progress"

  use "$new"
  if ! start || ! check 10; then
    show_problem
    rollback
    fail "${new:0:12} failed. The old version ${old:0:12} and its database are back."
  fi
  ln -sfn "versions/$new" "$home/current"
  rm "$home/update-in-progress"
  say "Updated from ${old:0:12} to ${new:0:12}"
  clean "$old" "$new"
  seed || fail "The update is done, but the new test data could not be made. Run seed again."
}

# Before the site was stopped: only the AI services have to come back.
keep_old() {
  use "$1"
  if ! start; then fail "$3 And the AI services of ${1:0:12} did not start again. Run rollback."; fi
  rm "$home/update-in-progress"
  rm -rf "$home/versions/$2"
  fail "$3 Nothing was changed: ${1:0:12} is still running."
}

rollback() {
  local old new backup
  [[ -e $home/update-in-progress ]] || fail "No update was interrupted; there is nothing to put back."
  # shellcheck source=/dev/null # old, new and backup, written by next_version
  . "$home/update-in-progress"
  use "$old"
  if [[ -n $backup ]]; then
    say "Putting ${old:0:12} and its database back"
    "$files/deploy/restore.sh" "$backup" "$home/backup-key.txt"
  fi
  start
  check 10 || { show_problem; fail "The old version is back, but its check fails too."; }
  rm "$home/update-in-progress"
  rm -rf "$home/versions/$new"
}

reset() {
  local answer latest_backup
  use_installed
  lock
  no_interrupted_update
  if [[ ${1:-} != --yes ]]; then
    printf 'This deletes everything on the staging site except the Admin accounts, and makes the test data again.\nType yes: '
    read -r answer
    [[ $answer == yes ]] || fail "Nothing was changed."
  fi
  say "Stopping the site"
  docker compose stop frontend backend
  backup || { start; fail "The backup failed, so nothing was deleted."; }
  say "Deleting the data"
  # shellcheck disable=SC2016 # the variables are the container's
  docker compose exec -T db sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 --quiet --single-transaction' \
    < "$files/deploy/staging/reset.sql"
  docker compose run --rm -T --no-deps --entrypoint sh backend -c 'rm -rf /data/files/* /data/pictures/*'
  python3 "$files/deploy/staging/seed.py" forget --notes "$home/test-data.json"
  start
  wait_for_api 10
  seed
  check 10
}

command=${1:-}
if (( $# > 0 )); then shift; fi
case $command in
  init) init "${1:?a commit or branch}" "${2:?the address of this VM, for example 10.0.30.20}" ;;
  update) update "${1:?a commit or branch}" ;;
  address) use_installed; lock; no_interrupted_update; address "${1:?the new address of this VM, for example 10.0.30.20}" ;;
  check) use_installed; check 1 ;;
  seed) use_installed; lock; no_interrupted_update; seed ;;
  reset) reset "$@" ;;
  backup) use_installed; lock; backup ;;
  email) use_installed; lock; no_interrupted_update; email ;;
  test-email) use_installed; docker compose exec -T backend dotnet backend.dll send-test-email "${1:?an address}" "${2:-ar}" ;;
  check-email) use_installed; docker compose exec -T backend dotnet backend.dll check-email-server "${1:-1}" ;;
  mailbox) use_installed; mailbox "${1:?the address of an invented person, ending in .test}" ;;
  real-email) use_installed; lock; no_interrupted_update; real_email "${1:?a domain, for example example.com}" ;;
  rollback) lock; rollback ;;
  compose) use_installed; docker compose "$@" ;;
  # Started by init and update only.
  first-version) lock; first_version "$1" ;;
  next-version) lock; next_version "$1" "$2" ;;
  *) sed -n '5,/^# No command/{/^# No command/!s/^# \{0,1\}//p}' "$0"; exit 2 ;;
esac

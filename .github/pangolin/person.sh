#!/usr/bin/env bash
# What the person who runs Pangolin does, on GitHub's machine (production.yml):
#   person.sh start     Traefik with a certificate that this machine accepts, and the site open; also installs age
#   person.sh open      the site is open to visitors
#   person.sh close     Pangolin's login is in front of it
#   person.sh remove    Pangolin doesn't know the site
# It works on a copy in /tmp, because production.sh switches the files of the repository to other versions.
set -euo pipefail
here=$(dirname "$(realpath "$0")")
copy=/tmp/pangolin
export CERTIFICATE_DIR=/tmp/certificate

# Waits until Traefik has noticed: any of the given answers.
wait_for() {
  local got try
  for try in {1..30}; do
    got=$(curl -s -o /dev/null -w '%{http_code}' --connect-to "::127.0.0.1:" https://talentbridge.company/login) || true
    if [[ " $* " == *" $got "* ]]; then echo "The site answers $got."; return 0; fi
    sleep 1
  done
  echo "The site answers $got after try $try, not one of: $*" >&2
  return 1
}

case ${1:-} in
  start)
    mkdir -p "$CERTIFICATE_DIR" "$copy/resources"
    cp "$here"/* "$copy"
    openssl req -x509 -newkey rsa:2048 -nodes -days 2 -subj "/CN=talentbridge.company" \
      -addext "subjectAltName=DNS:talentbridge.company,DNS:www.talentbridge.company" \
      -keyout "$CERTIFICATE_DIR/site.key" -out "$CERTIFICATE_DIR/site.crt" 2> /dev/null
    # This machine accepts it, as every machine accepts the one that Pangolin gets.
    sudo cp "$CERTIFICATE_DIR/site.crt" /usr/local/share/ca-certificates/stand-in.crt
    sudo update-ca-certificates > /dev/null
    sudo systemctl stop nginx apache2 2> /dev/null || true
    sudo apt-get install -y age > /dev/null
    cp "$copy/certificate.yml" "$copy/open.yml" "$copy/resources"
    docker compose -f "$copy/docker-compose.yml" up -d --wait
    wait_for 200 502 504
    ;;
  open)
    cp "$copy/open.yml" "$copy/resources"
    rm -f "$copy/resources/closed.yml"
    wait_for 200 502 504 # the last two while our site is not installed
    ;;
  close)
    cp "$copy/open.yml" "$copy/resources"
    sed "s|NOBODY_KNOWS_IT|$(openssl rand -hex 16 | openssl passwd -apr1 -stdin)|" "$copy/closed.yml" > "$copy/closed.new"
    mv "$copy/closed.new" "$copy/resources/closed.yml"
    wait_for 401
    ;;
  remove)
    rm -f "$copy/resources/open.yml" "$copy/resources/closed.yml"
    wait_for 404
    ;;
  *) sed -n '2,7p' "$0"; exit 2 ;;
esac

#!/usr/bin/env bash
set -Eeuo pipefail
umask 077

: "${GCP_PROJECT_ID:?Set GCP_PROJECT_ID}"
: "${GCP_ZONE:?Set GCP_ZONE}"
: "${GCP_VM_NAME:?Set GCP_VM_NAME}"
: "${GCP_VM_HOST_KEY:?Set GCP_VM_HOST_KEY to the pinned public host key}"
: "${GITHUB_SHA:?Set GITHUB_SHA}"
[[ "$GCP_PROJECT_ID" =~ ^[a-z][a-z0-9-]{4,28}[a-z0-9]$ ]] || { echo "Invalid project ID" >&2; exit 1; }
[[ "$GCP_ZONE" =~ ^[a-z0-9-]+$ ]] || { echo "Invalid zone" >&2; exit 1; }
[[ "$GCP_VM_NAME" =~ ^[a-z]([-a-z0-9]*[a-z0-9])?$ ]] || { echo "Invalid VM name" >&2; exit 1; }
[[ "$GITHUB_SHA" =~ ^[0-9a-f]{40}$ ]] || { echo "Invalid commit SHA" >&2; exit 1; }
[[ "$GCP_VM_HOST_KEY" != *$'\n'* && "$GCP_VM_HOST_KEY" != *$'\r'* ]] || { echo "Host key must be one line" >&2; exit 1; }
read -r key_type key_data extra <<< "$GCP_VM_HOST_KEY"
[[ "$key_type" == ssh-ed25519 && "$key_data" =~ ^[A-Za-z0-9+/]+={0,2}$ && -z "$extra" ]] || {
  echo "GCP_VM_HOST_KEY must contain only ssh-ed25519 and its base64 key" >&2
  exit 1
}

tmp=$(mktemp -d)
tunnel_pid=
registered=false
cleanup() {
  if [[ -n "$tunnel_pid" ]]; then
    kill "$tunnel_pid" 2>/dev/null || true
    wait "$tunnel_pid" 2>/dev/null || true
  fi
  if [[ "$registered" == true ]]; then
    gcloud compute os-login ssh-keys remove --key-file="$tmp/id.pub" \
      --project="$GCP_PROJECT_ID" --quiet >/dev/null 2>&1 || true
  fi
  rm -rf -- "$tmp"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

printf 'formation-football-vm %s %s\n' "$key_type" "$key_data" > "$tmp/known_hosts"
ssh-keygen -l -f "$tmp/known_hosts" >/dev/null
ssh-keygen -q -t ed25519 -N '' -f "$tmp/id"
gcloud compute os-login ssh-keys add --key-file="$tmp/id.pub" --ttl=1h \
  --project="$GCP_PROJECT_ID" --quiet >/dev/null
registered=true
os_user=$(gcloud compute os-login describe-profile --project="$GCP_PROJECT_ID" \
  --format='value(posixAccounts[0].username)')
[[ "$os_user" =~ ^[a-z_][a-z0-9_-]*$ ]] || { echo "Could not resolve a valid OS Login username" >&2; exit 1; }

gcloud compute start-iap-tunnel "$GCP_VM_NAME" 22 --project="$GCP_PROJECT_ID" \
  --zone="$GCP_ZONE" --local-host-port=localhost:2222 --quiet >"$tmp/tunnel.log" 2>&1 &
tunnel_pid=$!
connected=false
for attempt in {1..30}; do
  if ! kill -0 "$tunnel_pid" 2>/dev/null; then break; fi
  if (echo > /dev/tcp/localhost/2222) 2>/dev/null; then connected=true; break; fi
  sleep 2
done
if [[ "$connected" != true ]]; then
  echo "IAP tunnel did not start:" >&2
  cat "$tmp/tunnel.log" >&2
  exit 1
fi
ssh_cmd=(ssh -F /dev/null -p 2222 -i "$tmp/id"
  -o BatchMode=yes -o IdentitiesOnly=yes -o StrictHostKeyChecking=yes
  -o "UserKnownHostsFile=$tmp/known_hosts" -o GlobalKnownHostsFile=/dev/null
  -o HostKeyAlias=formation-football-vm -o CheckHostIP=no
  -o ConnectTimeout=20 -o ServerAliveInterval=30 "$os_user@localhost")

# Verify access using the pinned key before transferring anything.
"${ssh_cmd[@]}" 'sudo -n -u formation-deploy -- true'
if [[ "${CHECK_ONLY:-false}" == true ]]; then
  echo "Checking deployment directories, Docker and backup database access."
  "${ssh_cmd[@]}" 'sudo -n -u formation-deploy -- bash -s' <<'REMOTE'
set -eu
for tool in curl flock tar gzip; do
  command -v "$tool" >/dev/null || { echo "Missing tool: $tool" >&2; exit 1; }
done
test -w /opt/formation-football/releases
test -w /opt/formation-football/shared
for f in api.env migrate.env backup.env; do
  test -s "/opt/formation-football/shared/$f" || { echo "Missing or empty: $f" >&2; exit 1; }
done
docker compose version
docker info >/dev/null
docker run --rm --network host --env-file /opt/formation-football/shared/backup.env \
  -e PGCONNECT_TIMEOUT=30 postgres:18-alpine \
  psql -X -w -v ON_ERROR_STOP=1 -c 'SELECT current_database(), current_user;'
REMOTE
  echo "Preflight passed. No release or migration was run."
  exit 0
fi

[[ "${DEPLOY_ENABLED:-false}" == true ]] || { echo "Deployment is disabled" >&2; exit 1; }
schema=$(git rev-parse "HEAD:src/FormationFootball.Infrastructure/Migrations")
[[ "$schema" =~ ^[0-9a-f]{40}$ ]] || { echo "Invalid migration tree SHA" >&2; exit 1; }
release="/opt/formation-football/releases/$GITHUB_SHA"
tar -C deploy -cf - compose.production.yml deploy.sh |
  "${ssh_cmd[@]}" "sudo -n -u formation-deploy -- bash -o pipefail -c 'umask 077; mkdir -p \"$release\"; tar -xf - -C \"$release\"'"
docker save "formation-football-api:$GITHUB_SHA" "formation-football-web:$GITHUB_SHA" \
  "formation-football-migrate:$GITHUB_SHA" |
  gzip | "${ssh_cmd[@]}" "sudo -n -u formation-deploy -- bash -o pipefail -c 'gzip -d | docker load'"
"${ssh_cmd[@]}" "sudo -n -u formation-deploy -- bash '$release/deploy.sh' '$GITHUB_SHA' '$schema'"

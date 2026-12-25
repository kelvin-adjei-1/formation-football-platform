#!/usr/bin/env bash
set -Eeuo pipefail
umask 077

sha="${1:?Release SHA required}"
schema="${2:?Migration tree SHA required}"
[[ "$sha" =~ ^[0-9a-f]{40}$ && "$schema" =~ ^[0-9a-f]{40}$ ]] || {
  echo "Invalid release or migration SHA" >&2
  exit 1
}

root=/opt/formation-football
shared="$root/shared"
release="$root/releases/$sha"
compose="$release/compose.production.yml"

cd -- "$release"
mkdir -p "$shared/backups"
exec 9>"$shared/deploy.lock"
flock -n 9 || { echo "Another deployment is running" >&2; exit 1; }

for file in api.env migrate.env backup.env; do
  [[ -s "$shared/$file" ]] || { echo "Missing $shared/$file" >&2; exit 1; }
done
for image in api web migrate; do
  docker image inspect "formation-football-$image:$sha" >/dev/null
done
export RELEASE_SHA="$sha"
docker compose -p formation-football -f "$compose" config --quiet

previous=""
previous_schema=""
[[ ! -f "$shared/current-release" ]] || previous=$(cat "$shared/current-release")
[[ ! -f "$shared/current-schema" ]] || previous_schema=$(cat "$shared/current-schema")
if [[ -n "$previous" && ! "$previous" =~ ^[0-9a-f]{40}$ ]]; then
  echo "Invalid current-release marker" >&2
  exit 1
fi

if [[ "$schema" != "$previous_schema" ]]; then
  # A verified dump is required before changing the database schema.
  docker image inspect postgres:18-alpine >/dev/null 2>&1 || docker pull postgres:18-alpine
  stamp=$(date -u +%Y%m%dT%H%M%SZ)
  dump="/backups/${stamp}-${sha}.dump"
  docker run --rm --network host --user "$(id -u):$(id -g)" \
    --env-file "$shared/backup.env" -v "$shared/backups:/backups" \
    postgres:18-alpine sh -c 'umask 077; exec pg_dump --format=custom --no-owner --no-acl --file "$1"' sh "$dump"
  docker run --rm --user "$(id -u):$(id -g)" -v "$shared/backups:/backups:ro" \
    postgres:18-alpine pg_restore --list "$dump" >/dev/null
  docker compose -p formation-football -f "$compose" run --rm --no-deps migrate
  printf '%s\n' "$schema" > "$shared/current-schema.tmp"
  mv -- "$shared/current-schema.tmp" "$shared/current-schema"
fi

ready() {
  local attempt
  for attempt in {1..30}; do
    if curl --fail --silent --max-time 5 "http://127.0.0.1:8080/" >/dev/null &&
       curl --fail --silent --max-time 5 "http://127.0.0.1:8080/api/v1/competitions?pageSize=1" >/dev/null; then
      return 0
    fi
    sleep 2
  done
  return 1
}

if docker compose -p formation-football -f "$compose" up -d --no-build api web && ready; then
  printf '%s\n' "$sha" > "$shared/current-release.tmp"
  mv -- "$shared/current-release.tmp" "$shared/current-release"
  echo "Deployed $sha"
else
  echo "New release failed readiness checks." >&2
  if [[ -n "$previous" && -f "$root/releases/$previous/compose.production.yml" ]]; then
    echo "Rolling application containers back to $previous." >&2
    RELEASE_SHA="$previous" docker compose -p formation-football \
      -f "$root/releases/$previous/compose.production.yml" up -d --no-build api web
    ready || echo "Previous release also failed readiness checks." >&2
  else
    docker compose -p formation-football -f "$compose" stop api web
  fi
  echo "Database migrations are not automatically reversed." >&2
  exit 1
fi

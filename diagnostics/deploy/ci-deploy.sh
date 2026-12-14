#!/usr/bin/env bash
set -Eeuo pipefail
umask 077

project_dir=/opt/cega-diagnostics
state_dir=/var/lib/cega-diagnostics-deploy
registry=ghcr.io/gladn/cega-company
compose=(
  docker compose --project-name cega-diagnostics --project-directory "$project_dir"
  -f "$project_dir/deploy/compose.yml"
)

command=${SSH_ORIGINAL_COMMAND:-}
if [[ "$command" == check ]]; then
  docker compose version --short
  CEGA_DIAGNOSTICS_IMAGE=cega-diagnostics:preflight "${compose[@]}" config --quiet
  exit
fi
if [[ ! "$command" =~ ^deploy\ ([0-9a-f]{40})\ (sha256:[0-9a-f]{64})$ ]]; then
  echo 'Expected: deploy COMMIT DIGEST' >&2
  exit 2
fi
revision=${BASH_REMATCH[1]}
image="$registry/diagnostics@${BASH_REMATCH[2]}"

install -d -m 0700 "$project_dir/private" "$state_dir"
exec 9>"$state_dir/deploy.lock"
flock -n 9 || { echo 'A diagnostics deployment is already running.' >&2; exit 1; }
for name in write-token admin-token; do
  if [[ ! -s "$project_dir/private/$name" ]]; then
    openssl rand -hex 32 > "$project_dir/private/$name"
    chmod 0600 "$project_dir/private/$name"
  fi
done

docker_config=$(mktemp -d)
IFS= read -r -t 20 token
printf '%s' "$token" | timeout 30 docker --config "$docker_config" login ghcr.io \
  --username Gladn --password-stdin >/dev/null
unset token
timeout 240 docker --config "$docker_config" pull "$image"
if [[ "$(docker image inspect --format '{{index .Config.Labels "org.opencontainers.image.revision"}}' "$image")" != "$revision" ]]; then
  echo "Image revision does not match $revision." >&2
  exit 1
fi
export CEGA_DIAGNOSTICS_IMAGE="$image"
"${compose[@]}" up -d --no-build --pull never --force-recreate
for _ in {1..30}; do
  if curl --fail --silent --max-time 3 http://127.0.0.1:8787/api/v1/health >/dev/null \
    && curl --fail --silent --max-time 3 http://127.0.0.1:8787/api/v1/openapi.json | grep -q '/api/v1/health' \
    && curl --fail --silent --max-time 3 http://127.0.0.1:8787/api/docs | grep -q 'swagger-ui'; then
    rm -rf -- "$docker_config"
    exit 0
  fi
  sleep 2
done
echo 'Diagnostics health check failed.' >&2
exit 1

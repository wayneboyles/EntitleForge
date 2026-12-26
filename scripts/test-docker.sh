#!/bin/bash
# Tests the Docker image with deployment/docker/compose.yaml: starts it, signs in, replaces the container and checks that the
# signing keys' key ring still opens. Needs Docker. It uses its own names and port, so it leaves a real installation alone.
#
#   scripts/test-docker.sh 0.6.0
set -euo pipefail

[ $# -eq 1 ] || { echo "Usage: $0 <image version>" >&2; exit 2; }
export ENTITLEFORGE_VERSION=$1
cd "$(dirname "$0")/.."

. scripts/test-sign-in.sh
work=$(mktemp -d)
address=http://localhost:17080
jar=$work/cookies

cat >"$work/override.yaml" <<'YAML'
services:
  entitleforge:
    container_name: entitleforge-test
    pull_policy: never
    ports: !override
      - "127.0.0.1:17080:7080"
volumes:
  data:
    name: entitleforge-test
YAML

compose() {
    docker compose -p entitleforge-test -f deployment/docker/compose.yaml -f - "$@" <"$work/override.yaml"
}
clean_up() {
    compose down --volumes >/dev/null 2>&1 || true
    rm -rf "$work"
}
trap clean_up EXIT

echo 'start...'
check 'the container starts and is healthy' compose up -d --wait --quiet-pull
check 'the app answers' healthy
check 'the entitleforge command shows the setup code' grep -qE '^[A-Z0-9-]{16,}' <<<"$(docker exec entitleforge-test entitleforge setup-code)"
make_administrator() {
    printf '%s\n%s\n' "$password" "$password" | docker exec -i entitleforge-test entitleforge reset-admin tester >"$work/reset.log" 2>&1
}
check 'an Administrator can be made on the command line' make_administrator
sign_in || true
check 'signing in works' signed_in

echo 'replace the container...'
check 'the new container starts and is healthy' compose up -d --wait --force-recreate
check 'the app answers' healthy
check 'the key ring still opens (the old cookie works)' signed_in

[ "$failed" -eq 0 ] || docker logs --tail 40 entitleforge-test
finish

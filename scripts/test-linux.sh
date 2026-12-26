#!/bin/bash
# Tests a Linux package in a container with systemd: installs one version with install.sh, updates it to another, removes it
# and installs it again. After each step it checks that the service runs and that the signing keys' key ring still opens.
# Needs Docker. Changes nothing outside the container, which it deletes afterwards.
#
#   scripts/test-linux.sh debian:12 artifacts/linux-0.0.1 artifacts/linux
set -euo pipefail

if [ "${1:-}" != --inside ]; then
    [ $# -eq 3 ] || { echo "Usage: $0 <base image> <folder with old packages> <folder with new packages>" >&2; exit 2; }
    here=$(dirname "$0")
    # Git Bash on Windows would turn the paths in the container into Windows paths.
    export MSYS_NO_PATHCONV=1
    name=entitleforge-test-$(tr -c 'a-z0-9\n' - <<<"$1")

    # A container doesn't normally have systemd.
    docker build -q -t "$name" --build-arg "BASE=$1" - <<'DOCKERFILE' >/dev/null
ARG BASE
FROM ${BASE}
RUN if command -v apt-get; then \
        apt-get update -q && apt-get install -y -q systemd systemd-sysv curl && rm -f /usr/sbin/policy-rc.d; \
    else \
        dnf install -y -q --allowerasing systemd curl; \
    fi
CMD ["/sbin/init"]
DOCKERFILE

    container=$(docker run -d --privileged --tmpfs /run --tmpfs /tmp:exec "$name")
    trap 'docker rm -f "$container" >/dev/null' EXIT
    docker exec "$container" mkdir /test
    docker cp -q "$2" "$container:/test/old"
    docker cp -q "$3" "$container:/test/new"
    docker cp -q "$here/test-linux.sh" "$container:/test/"
    docker cp -q "$here/test-sign-in.sh" "$container:/test/"
    docker exec "$container" bash /test/test-linux.sh --inside
    exit
fi

. /test/test-sign-in.sh
address=http://localhost:7080
jar=/test/cookies
data=/var/lib/entitleforge
settings=/etc/entitleforge/appsettings.json

run_installer() {
    echo "$1..."
    if ENTITLEFORGE_DOWNLOAD_URL=file://$2 sh /test/new/install.sh >"/test/$1.log" 2>&1; then
        echo "  ok    $1"
    else
        tail -n 30 "/test/$1.log"
        echo "  FAIL  $1"
        exit 1
    fi
}

version() {
    if command -v dpkg-query >/dev/null; then
        dpkg-query -W -f '${Version}' entitleforge 2>/dev/null
    else
        rpm -q --qf '%{VERSION}' entitleforge
    fi
}

check_running() {
    check 'the app answers' healthy
    check 'the service runs' systemctl is-active -q entitleforge
    check 'the service starts with the server' systemctl is-enabled -q entitleforge
}

check_kept() {
    check 'the key ring still opens (the old cookie works)' signed_in
    check 'no new key was made' test "$(find $data/dp-keys -type f | wc -l)" = 1
    check 'changed settings are kept' grep -q changed-by-test $settings
}

for _ in $(seq 40); do
    case "$(systemctl is-system-running 2>/dev/null)" in running | degraded) break ;; esac
    sleep 0.5
done

mkdir /test/damaged
cp /test/old/* /test/damaged/
for file in /test/damaged/*.deb /test/damaged/*.rpm; do echo >>"$file"; done
echo 'damaged download...'
check_not 'it is refused' sh -c 'ENTITLEFORGE_DOWNLOAD_URL=file:///test/damaged sh /test/new/install.sh >/test/damaged.log 2>&1'
check 'it says why' grep -q 'checksum is wrong' /test/damaged.log
check_not 'nothing was installed' test -e /opt/entitleforge
rm -r /test/damaged

run_installer install /test/old
check_running
old_version=$(version)
check 'only the service can open the data' test "$(stat -c '%a %U' $data)" = '700 entitleforge'
check 'other users cannot read the settings' test "$(stat -c '%a %U %G' $settings)" = '640 root entitleforge'
check 'the entitleforge command shows the setup code' grep -qE '^[A-Z0-9-]{16,}$' <<<"$(entitleforge setup-code)"
printf '%s\n%s\n' "$password" "$password" >/test/answers
check 'an Administrator can be made on the command line' sh -c 'entitleforge reset-admin tester </test/answers >/test/reset.log 2>&1'
sign_in || true
check 'signing in works' signed_in
# A JSON comment, which the app allows.
echo '// changed-by-test' >>$settings

run_installer update /test/new
check_running
check_kept
check 'the new version is installed' test "$(version)" != "$old_version"

echo 'remove...'
if command -v apt-get >/dev/null; then apt-get purge -y -q entitleforge; else dnf remove -y -q entitleforge; fi >/test/remove.log 2>&1
check_not 'the service is gone' systemctl is-active -q entitleforge
check_not 'the app is gone' test -e /opt/entitleforge/EntitleForge.Admin
check 'the data is kept' test -e $data/licenses.db

run_installer reinstall /test/new
check_running
# Removing the package also removes its settings, as other packages do.
check 'the key ring still opens (the old cookie works)' signed_in
check 'no new key was made' test "$(find $data/dp-keys -type f | wc -l)" = 1

[ "$failed" -eq 0 ] || journalctl -u entitleforge --no-pager -n 40
finish

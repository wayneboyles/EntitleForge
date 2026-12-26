#!/bin/sh
# Runs before the files are unpacked. dpkg passes "install" or "upgrade"; rpm passes 1 for an install, 2 for an update.
set -e

if ! getent group entitleforge >/dev/null; then
    groupadd --system entitleforge
fi
if ! getent passwd entitleforge >/dev/null; then
    useradd --system --gid entitleforge --home-dir /var/lib/entitleforge --no-create-home \
        --shell /usr/sbin/nologin --comment "EntitleForge" entitleforge
fi

# These tell postinstall.sh what to do: only this script knows a new install, or whether the service was running.
rm -f /run/entitleforge.install /run/entitleforge.start
case "${1:-}" in
    install | 1)
        touch /run/entitleforge.install
        ;;
    upgrade | 2)
        # Stopped first, so it never runs a mix of old and new files.
        if [ -d /run/systemd/system ] && systemctl is-active --quiet entitleforge.service; then
            touch /run/entitleforge.start
            systemctl stop entitleforge.service
        fi
        ;;
esac

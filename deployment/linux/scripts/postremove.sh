#!/bin/sh
# Never deletes the data, not even on "purge": without the signing keys, no more licenses can be issued for shipped apps.
set -e

if [ -d /run/systemd/system ]; then
    systemctl daemon-reload || true
fi

case "${1:-}" in
    remove | purge | 0)
        if [ -e /var/lib/entitleforge/licenses.db ]; then
            echo "The licenses and signing keys are still in /var/lib/entitleforge."
        fi
        ;;
esac

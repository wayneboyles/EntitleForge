#!/bin/sh
# Also runs during an update, when dpkg passes "upgrade" and rpm passes 1. preinstall.sh stops the service then.
set -e

case "${1:-}" in
    remove | 0)
        if [ -d /run/systemd/system ]; then
            systemctl disable --now entitleforge.service || true
        elif command -v systemctl >/dev/null; then
            systemctl disable entitleforge.service || true
        fi
        ;;
esac

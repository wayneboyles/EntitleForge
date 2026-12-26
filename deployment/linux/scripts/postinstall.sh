#!/bin/sh
# Runs once the files are in place. A service that doesn't start must not fail the install: the package manager would be left
# with a broken package, and the log says more than it can.
set -e

start() {
    systemctl start entitleforge.service ||
        echo "EntitleForge is installed but didn't start. To see why: sudo journalctl -u entitleforge" >&2
}

if [ -d /run/systemd/system ]; then
    systemctl daemon-reload
fi

if [ -e /run/entitleforge.install ]; then
    if command -v systemctl >/dev/null; then
        systemctl enable entitleforge.service || true
    fi
    if [ -d /run/systemd/system ]; then
        start
    fi
    cat <<'TEXT'

EntitleForge is installed.
  Open:        http://localhost:7080/Account/Setup
  Setup code:  sudo entitleforge setup-code
  Settings:    /etc/entitleforge/appsettings.json
  Data:        /var/lib/entitleforge (back this up: it holds the signing keys)

It only accepts connections from this machine until you put an HTTPS proxy in front of it:
  https://github.com/wayneboyles/EntitleForge/blob/main/deployment/README.md

TEXT
elif [ -e /run/entitleforge.start ]; then
    start
fi

rm -f /run/entitleforge.install /run/entitleforge.start

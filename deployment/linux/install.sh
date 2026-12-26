#!/bin/sh
# Installs EntitleForge on Linux, or updates it. Settings and data are kept.
#
#   curl -fsSL https://github.com/wayneboyles/EntitleForge/releases/latest/download/install.sh | sudo sh
#
# To choose a version, add: -s -- --version 1.2.3
#
# It downloads the .deb or .rpm package for this server, checks it, and installs it with the system's package manager.
set -eu

releases=https://github.com/wayneboyles/EntitleForge/releases

fail() {
    echo "install.sh: $1" >&2
    exit 1
}

download() {
    curl --fail --silent --show-error --location --retry 3 --output "$2" "$1" ||
        fail "could not download $1"
}

# Everything is in a function that is called on the last line, so a download that breaks off halfway runs nothing.
main() {
    version=
    while [ $# -gt 0 ]; do
        case "$1" in
            --version)
                [ -n "${2:-}" ] || fail "--version needs a version, such as 1.2.3"
                version=${2#v}
                shift 2
                ;;
            *) fail "unknown option $1. The only option is --version <version>" ;;
        esac
    done

    [ "$(uname -s)" = Linux ] || fail "this is for Linux. For Windows, see $releases"
    [ "$(id -u)" -eq 0 ] || fail "run this as root, for example with sudo"
    [ -d /run/systemd/system ] || fail "this server doesn't use systemd. Use the Docker image instead"
    for tool in curl sha256sum; do
        command -v "$tool" >/dev/null || fail "$tool is needed. Install it first"
    done

    case "$(uname -m)" in
        x86_64 | amd64) arch=x64 ;;
        aarch64 | arm64) arch=arm64 ;;
        *) fail "there is no package for the processor type $(uname -m)" ;;
    esac

    if command -v apt-get >/dev/null; then
        format=deb
    elif command -v dnf >/dev/null; then
        format=rpm
    else
        fail "needs apt or dnf (Debian, Ubuntu, RHEL, Fedora and similar). Use the Docker image instead"
    fi

    # ENTITLEFORGE_DOWNLOAD_URL is for servers that get the files from a mirror.
    if [ -n "${ENTITLEFORGE_DOWNLOAD_URL:-}" ]; then
        url=$ENTITLEFORGE_DOWNLOAD_URL
    elif [ -n "$version" ]; then
        url=$releases/download/v$version
    else
        url=$releases/latest/download
    fi

    file=entitleforge-linux-$arch.$format
    folder=$(mktemp -d)
    trap 'rm -rf "$folder"' EXIT
    # So that apt's own download account can read the package.
    chmod 755 "$folder"

    echo "Downloading $url/$file"
    download "$url/SHA256SUMS" "$folder/SHA256SUMS"
    download "$url/$file" "$folder/$file"
    grep "  $file\$" "$folder/SHA256SUMS" >"$folder/expected" || fail "SHA256SUMS doesn't list $file"
    (cd "$folder" && sha256sum --check --status expected) ||
        fail "the download is damaged: its checksum is wrong. Nothing was installed. Try again"

    # Nothing may ask a question: the answers would be read from this script. Settings that were changed are kept.
    if [ "$format" = deb ]; then
        export DEBIAN_FRONTEND=noninteractive
        apt-get update -q </dev/null
        apt-get install -y -q -o Dpkg::Options::=--force-confdef -o Dpkg::Options::=--force-confold "$folder/$file" </dev/null
    else
        dnf install -y "$folder/$file" </dev/null
    fi
}

main "$@"

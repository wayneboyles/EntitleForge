#!/bin/sh
# Replaces the website on the server. deploy-website.ps1 sends this along with the site and runs it there.
# Usage: install-website.sh <new site> <website folder> <number of files>
set -eu

new=$1
site=${2%/}
expected=$3

fail() {
    echo "$1 Nothing was changed." >&2
    exit 1
}

[ "$(find "$new" -type f | wc -l)" -eq "$expected" ] || fail "Not all files arrived."
[ -d "$site" ] || fail "$site does not exist. Create it first: sudo mkdir -p $site && sudo chown \$USER: $site."
[ -w "$site" ] || fail "You may not write to $site."

# Files are deleted below, so make sure that this is the website's folder and not, say, a home folder.
if [ -n "$(ls -A "$site")" ] && ! { [ -f "$site/index.html" ] && [ -d "$site/_astro" ] && [ -d "$site/pagefind" ]; }; then
    fail "$site holds something other than this website."
fi

# The web server runs as another user, which must be able to read everything.
chmod -R u=rwX,go=rX "$new"

# New files first, and pages after the files they use, so that visitors never get a page without its styles.
(cd "$new" && find . -type f ! -name '*.html' -exec cp --parents -p {} "$site/" \;)
(cd "$new" && find . -type f -name '*.html' -exec cp --parents -p {} "$site/" \;)

# Then what is no longer part of the site. Hidden folders stay: Certbot uses .well-known.
cd "$site"
find . -path './.*' -prune -o -type f -print | while IFS= read -r file; do
    [ -e "$new/$file" ] || rm -- "$file"
done
find . -mindepth 1 -depth -type d -empty ! -path './.*' -delete

# Used by test-linux.sh and test-docker.sh. Whether the key ring still opens is shown by a sign-in cookie from before: the app
# can only read it with the same keys.
# shellcheck shell=bash

password=Test-Only-Password-1234
failed=0

check() {
    local what=$1
    shift
    if "$@"; then echo "  ok    $what"; else echo "  FAIL  $what"; failed=$((failed + 1)); fi
}

# check_not <what> <command>: ok when the command fails.
check_not() {
    local what=$1
    shift
    if "$@"; then echo "  FAIL  $what"; failed=$((failed + 1)); else echo "  ok    $what"; fi
}

healthy() {
    for _ in $(seq 60); do
        [ "$(curl -s "$address/healthz")" = Healthy ] && return
        sleep 0.5
    done
    return 1
}

sign_in() {
    local page fields=() name value
    page=$(curl -fsS -c "$jar" "$address/Account/Login") || return
    while IFS= read -r field; do
        name=$(sed -n 's/.*name="\([^"]*\)".*/\1/p' <<<"$field")
        value=$(sed -n 's/.*value="\([^"]*\)".*/\1/p' <<<"$field")
        fields+=(--data-urlencode "$name=$value")
    done < <(grep -o '<input[^>]*type="hidden"[^>]*>' <<<"$page")
    curl -fsS -o /dev/null -b "$jar" -c "$jar" "${fields[@]}" \
        --data-urlencode 'Input.UserName=tester' --data-urlencode "Input.Password=$password" "$address/Account/Login"
}

# 200 when the app can read the cookie. Otherwise it redirects to the sign-in page: 302.
signed_in() {
    [ "$(curl -s -o /dev/null -w '%{http_code}' -b "$jar" "$address/dashboard")" = 200 ]
}

finish() {
    if [ "$failed" -gt 0 ]; then
        echo "$failed checks failed."
        exit 1
    fi
    echo 'Everything passed.'
}

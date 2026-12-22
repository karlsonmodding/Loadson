#!/usr/bin/env bash
# Run under Debian/WSL or on an Ubuntu Actions runner with OpenSSL 3.
set -euo pipefail
export LC_ALL=C
here=$(cd -- "$(dirname -- "$0")" && pwd)
fail() { echo "$*" >&2; exit 1; }

# Only public data is used for authorization. The private root never goes into CI.
modulus() {
    openssl pkey -pubin -in "$1" -pubcheck -noout >/dev/null
    openssl rsa -pubin -in "$1" -text -noout | grep -Eq '^Exponent: 65537 ' ||
        fail 'Expected RSA exponent 65537'
    local hex
    hex=$(openssl rsa -pubin -in "$1" -noout -modulus | cut -d= -f2)
    [[ $hex =~ ^[89A-F][A-F0-9]{767}$ ]] || fail 'Expected RSA-3072'
    printf '%s' "$hex" | xxd -r -p | openssl base64 -A
}

check_key() {
    openssl dgst -sha256 -verify "$here/root-public.pem" -signature "$here/release.key.sig" \
        "$here/release.key" >&2
    mapfile -t fields < "$here/release.key"
    [[ ${#fields[@]} == 5 && ${fields[0]} == loadson-release-v1 &&
       ${fields[1]} =~ ^[1-9][0-9]{0,8}$ && ${fields[2]} =~ ^[1-9][0-9]{9}$ &&
       ${fields[3]} =~ ^[1-9][0-9]{9}$ ]] || fail 'Invalid release authorization'
    local now
    now=$(date -u +%s)
    (( fields[2] <= now && now < fields[3] )) || fail 'Release authorization is not current'
    [[ $(modulus "$1") == "${fields[4]}" ]] || fail 'Release key does not match the authorization'
}

sign() (
    local dir=$1 revision=$2
    [[ $revision =~ ^[1-9][0-9]{0,17}$ ]] || fail 'Invalid revision'
    # Keep the PKCS#8 secret out of child process environments and off disk.
    set +x
    local key=${LOADSON_SIGNING_KEY:?Set the release-signing environment secret}
    unset LOADSON_SIGNING_KEY
    local tmp
    tmp=$(mktemp -d)
    trap 'rm -f -- "$tmp/public.pem"; rmdir -- "$tmp"' EXIT
    printf '%s' "$key" | base64 --decode | openssl pkey -inform DER -pubout -out "$tmp/public.pem"
    check_key "$tmp/public.pem"
    (
        cd "$dir/files"
        printf 'loadson-manifest-v1\n%s\n%s\n' "${fields[1]}" "$revision"
        sha256sum -- 'Internal/Launcher.dll' 'Internal/Loadson.dll' \
            'Internal/Loadson deps/0Harmony.dll' 'Internal/Loadson deps/Loadson.Net.dll' '_Loadson.dll'
    ) > "$dir/manifest"
    printf '%s' "$key" | base64 --decode | openssl dgst -sha256 -keyform DER \
        -sign /dev/stdin -out "$dir/manifest.sig" "$dir/manifest"
    openssl dgst -sha256 -verify "$tmp/public.pem" -signature "$dir/manifest.sig" "$dir/manifest"
    cp "$here/release.key" "$here/release.key.sig" "$dir/"
)

if [[ ${BASH_SOURCE[0]} == "$0" ]]; then
    sign "$1" "$2"
fi

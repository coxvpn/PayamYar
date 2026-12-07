#!/usr/bin/env bash
# Makes the key the releases are signed with, and prints what to put in the GitHub secrets.
# Run once and keep payamyar-release.keystore safe (not in git): a lost key means the installed apps cannot be updated.
set -euo pipefail

keystore="payamyar-release.keystore"
[[ -e "$keystore" ]] && { echo "$keystore exists already; it was not touched." >&2; exit 1; }

alias="payamyar"
read -r -s -p "Password for the key (at least 6 characters): " password; echo
[[ ${#password} -ge 6 ]] || { echo "The password is too short." >&2; exit 1; }

keytool -genkeypair -v -keystore "$keystore" -alias "$alias" -keyalg RSA -keysize 4096 -validity 10000 \
  -storepass "$password" -keypass "$password" -dname "CN=PayamYar, O=PayamYar, C=IR"

echo
echo "In GitHub: Settings > Secrets and variables > Actions, add:"
echo "  ANDROID_KEYSTORE_BASE64    $(base64 -w0 "$keystore" | head -c 20)... (the whole output of: base64 -w0 $keystore)"
echo "  ANDROID_KEYSTORE_PASSWORD  (the password you typed)"
echo "  ANDROID_KEY_ALIAS          $alias"
echo "  ANDROID_KEY_PASSWORD       (the same password)"

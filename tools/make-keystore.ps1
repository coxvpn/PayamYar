# Makes the key the releases are signed with, and prints what to put in the GitHub secrets.
#
# Run once, on your computer, and keep the .keystore file somewhere safe (not in the repository: .gitignore skips it).
# If it is lost or replaced, the installed apps cannot be updated: Android refuses an update signed with another key.
#
#   powershell -ExecutionPolicy Bypass -File tools\make-keystore.ps1
#
# Needs keytool, which comes with a JDK (Android Studio has one).

$ErrorActionPreference = "Stop"

$keystore = Join-Path (Get-Location) "payamyar-release.keystore"
if (Test-Path $keystore) { throw "$keystore exists already; it was not touched." }

$alias = "payamyar"
$password = Read-Host "Password for the key (at least 6 characters; you will need it as a secret)"
if ($password.Length -lt 6) { throw "The password is too short." }

keytool -genkeypair -v -keystore $keystore -alias $alias -keyalg RSA -keysize 4096 -validity 10000 `
    -storepass $password -keypass $password -dname "CN=PayamYar, O=PayamYar, C=IR"

$base64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes($keystore))
Set-Clipboard -Value $base64

Write-Host ""
Write-Host "Done. In GitHub: Settings > Secrets and variables > Actions > New repository secret, add these four:"
Write-Host "  ANDROID_KEYSTORE_BASE64    the base64 of the file (it is on the clipboard now)"
Write-Host "  ANDROID_KEYSTORE_PASSWORD  $password"
Write-Host "  ANDROID_KEY_ALIAS          $alias"
Write-Host "  ANDROID_KEY_PASSWORD       $password"
Write-Host ""
Write-Host "Keep $keystore (and the password) in a safe place. The next release is signed with it."

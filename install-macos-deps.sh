#!/bin/bash
# Installs the Mono MDK (with msbuild) and Xamarin.Mac that build-macos-arm64.sh needs.
# Both are the original vendor packages; the checksums are verified before installing.
set -euo pipefail

WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT

install_pkg() {
  local name="$1" url="$2" sha="$3" pkg
  pkg="$WORK/$(basename "$url")"
  echo "Downloading $name..."
  curl -fL --progress-bar -o "$pkg" "$url"
  echo "$sha  $pkg" | shasum -a 256 -c -
  echo "Installing $name (may ask for your password, takes a few minutes)..."
  sudo installer -verbose -pkg "$pkg" -target /
}

echo "Installing Mono and Xamarin.Mac: about 500 MB to download, usually 5-10 minutes."
install_pkg "Mono MDK 6.12.0.206 (1/2)" \
  "https://download.mono-project.com/archive/6.12.0/macos-10-universal/MonoFramework-MDK-6.12.0.206.macos10.xamarin.universal.pkg" \
  80b0dbfa59ba9ed76dbf1393998e6a2ed2d1ccc8f5850c7a46fbe31a2aea88d8
install_pkg "Xamarin.Mac 9.3.0.23 (2/2)" \
  "https://download.visualstudio.microsoft.com/download/pr/ceb0ea3f-4db8-46b4-8dc3-8049d27c0107/7b04843d469aae253519989fcb8e750f/xamarin.mac-9.3.0.23.pkg" \
  9aa89a4d273e5fc246f779db5d23907c414b98b76fe51e30cb60e8ccd1199956
echo "Done. Now run ./build-macos-arm64.sh"

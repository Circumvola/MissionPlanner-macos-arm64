#!/bin/bash
set -euo pipefail
export PATH="/Library/Frameworks/Mono.framework/Versions/Current/Commands:/usr/local/share/dotnet:$PATH"
cd "$(dirname "$0")"

./apply-mono-patch.sh

echo "Building native ARM64 Mission Planner..."
msbuild -v:m -restore -p:Configuration=Release -p:XamMacArch=ARM64 \
  "ExtLibs/Xamarin/Xamarin.MacOS/Xamarin.MacOS.csproj"

APP_SRC="ExtLibs/Xamarin/Xamarin.MacOS/bin/Release/Mission Planner.app"
test -d "$APP_SRC"

# Bundle themes next to the exe (ThemeManager looks in running directory)
cp -f BurntKermit.mpsystheme HighContrast.mpsystheme \
  "$APP_SRC/Contents/MonoBundle/" 2>/dev/null || true
cp -f ExtLibs/Xamarin/Xamarin/Resources/BurntKermit.mpsystheme \
  "$APP_SRC/Contents/MonoBundle/" 2>/dev/null || true

# Install as the primary app (native ARM64)
rm -rf "/Applications/Mission Planner.app"
ditto "$APP_SRC" "/Applications/Mission Planner.app"
xattr -cr "/Applications/Mission Planner.app"

ENT=$(mktemp)
cat > "$ENT" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>com.apple.security.cs.disable-library-validation</key><true/>
  <key>com.apple.security.cs.allow-unsigned-executable-memory</key><true/>
  <key>com.apple.security.cs.allow-jit</key><true/>
</dict></plist>
PLIST

find "/Applications/Mission Planner.app/Contents/MonoBundle" -name '*.dylib' -print0 | while IFS= read -r -d '' f; do
  codesign --force --sign - "$f" 2>/dev/null || true
done
codesign --force --sign - "/Applications/Mission Planner.app/Contents/MacOS/Mission Planner"
codesign --force --deep --sign - --entitlements "$ENT" "/Applications/Mission Planner.app"
rm -f "$ENT"

ARCH=$(lipo -archs "/Applications/Mission Planner.app/Contents/MacOS/Mission Planner")
echo "Installed native Mission Planner ($ARCH) to /Applications/Mission Planner.app"

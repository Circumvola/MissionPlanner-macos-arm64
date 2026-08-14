#!/bin/bash
set -euo pipefail

cd /src

echo "Mono: $(mono --version | head -1)"
echo "MSBuild: $(msbuild -version | tail -1)"

# Main WinForms app + dependencies (skip wix / Windows-only solution projects)
msbuild -v:m -restore -p:Configuration=Release -p:Platform=AnyCPU \
  MissionPlanner.csproj /p:BuildProjectReferences=true

OUT="bin/Release/net461"
test -d "$OUT"
test -f "$OUT/MissionPlanner.exe"

# Themes / assets expected beside the exe
cp -f BurntKermit.mpsystheme HighContrast.mpsystheme "$OUT/" 2>/dev/null || true
cp -f ExtLibs/Xamarin/Xamarin/Resources/BurntKermit.mpsystheme "$OUT/" 2>/dev/null || true

# Drop duplicate plugin binaries (same as CI cleanup)
if [ -d "$OUT/plugins" ]; then
  (
    cd "$OUT/plugins"
    for f in *; do
      [ -e "$f" ] || continue
      if [ -f "../$f" ]; then
        rm -f "$f"
      fi
    done
  )
fi

PKG="dist/MissionPlanner-linux-x64"
rm -rf "$PKG" "dist/MissionPlanner-linux-x64.zip"
mkdir -p "$PKG"
cp -a "$OUT/." "$PKG/"

cat > "$PKG/run-missionplanner.sh" <<'RUN'
#!/bin/bash
cd "$(dirname "$0")"
exec mono MissionPlanner.exe "$@"
RUN
chmod +x "$PKG/run-missionplanner.sh"

(
  cd dist
  zip -r MissionPlanner-linux-x64.zip MissionPlanner-linux-x64
)

echo "Built: dist/MissionPlanner-linux-x64.zip"
file "$PKG/MissionPlanner.exe"
ls -lh dist/MissionPlanner-linux-x64.zip

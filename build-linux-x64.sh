#!/bin/bash
# Build Mission Planner for Linux x86_64 (Intel/AMD) using Mono + WinForms.
# Output: dist/MissionPlanner-linux-x64.zip
#
# Requires Docker with linux/amd64. On Apple Silicon, Docker/QEMU may crash msbuild;
# use a native Linux x86_64 machine/VM, or trigger .github/workflows/linux-x64.yml.
set -euo pipefail
cd "$(dirname "$0")"

IMAGE="missionplanner-linux-x64-builder"
PLATFORM="linux/amd64"

echo "Building Docker image ($PLATFORM)..."
docker build --platform "$PLATFORM" -f docker/linux-x64/Dockerfile -t "$IMAGE" .

chmod +x docker/linux-x64/build-inside.sh
mkdir -p dist

echo "Compiling Mission Planner for Linux x86_64 (Mono)..."
docker run --platform "$PLATFORM" --rm \
  -v "$(pwd)":/src \
  -w /src \
  "$IMAGE" \
  bash /src/docker/linux-x64/build-inside.sh

echo "Done: $(pwd)/dist/MissionPlanner-linux-x64.zip"
echo "Run on Linux: unzip, then ./run-missionplanner.sh"

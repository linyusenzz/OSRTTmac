#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
APP_DIR="$ROOT/publish/OSRTT.MacApp.app"
ZIP_PATH="$ROOT/publish/OSRTT.MacApp-macos.zip"

if [ ! -d "$APP_DIR" ]; then
  echo "App bundle not found: $APP_DIR" >&2
  echo "Run scripts/package-app.sh first." >&2
  exit 1
fi

rm -f "$ZIP_PATH"
/usr/bin/ditto -c -k --sequesterRsrc --keepParent "$APP_DIR" "$ZIP_PATH"
echo "Created zip archive at: $ZIP_PATH"

#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
APP_DIR="$ROOT/publish/OSRTT.MacApp.app"
DMG_PATH="$ROOT/publish/OSRTT.MacApp-macos.dmg"
STAGING_DIR="$ROOT/publish/dmg-staging"

if [ ! -d "$APP_DIR" ]; then
  echo "App bundle not found: $APP_DIR" >&2
  echo "Run scripts/package-app.sh first." >&2
  exit 1
fi

rm -rf "$STAGING_DIR" "$DMG_PATH"
mkdir -p "$STAGING_DIR"
cp -R "$APP_DIR" "$STAGING_DIR/"
ln -s /Applications "$STAGING_DIR/Applications"
/usr/bin/hdiutil create -volname "OSRTT Mac" -srcfolder "$STAGING_DIR" -ov -format UDZO "$DMG_PATH"
rm -rf "$STAGING_DIR"
echo "Created DMG at: $DMG_PATH"

#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PROJECT="$ROOT/src/OSRTT.MacApp/OSRTT.MacApp.csproj"
PUBLISH_DIR="$ROOT/publish/osx-arm64"
APP_DIR="$ROOT/publish/OSRTT.MacApp.app"
CONTENTS_DIR="$APP_DIR/Contents"
MACOS_DIR="$CONTENTS_DIR/MacOS"
RESOURCES_DIR="$CONTENTS_DIR/Resources"

rm -rf "$PUBLISH_DIR" "$APP_DIR"
dotnet publish "$PROJECT" -c Release -r osx-arm64 -o "$PUBLISH_DIR"
mkdir -p "$MACOS_DIR" "$RESOURCES_DIR"
cp -R "$PUBLISH_DIR/." "$MACOS_DIR/"

# Icon: convert icon_small.png to AppIcon.icns if possible.
ICON_PNG="$ROOT/assets/branding/icon_small.png"
ICNS_OUT="$RESOURCES_DIR/AppIcon.icns"
ICON_BUNDLE_KEY=""

if [ -f "$ICON_PNG" ] && command -v iconutil &>/dev/null; then
  ICONSET_DIR="$(mktemp -d)/AppIcon.iconset"
  mkdir -p "$ICONSET_DIR"
  for size in 16 32 64 128 256 512; do
    sips -z $size $size "$ICON_PNG" --out "$ICONSET_DIR/icon_${size}x${size}.png"    &>/dev/null
    sips -z $((size*2)) $((size*2)) "$ICON_PNG" --out "$ICONSET_DIR/icon_${size}x${size}@2x.png" &>/dev/null
  done
  iconutil -c icns "$ICONSET_DIR" -o "$ICNS_OUT"
  ICON_BUNDLE_KEY="  <key>CFBundleIconFile</key>
  <string>AppIcon</string>"
  echo "Icon generated: $ICNS_OUT"
else
  echo "Skipping icon generation (assets/branding/icon_small.png not found or iconutil missing)."
fi

cat > "$CONTENTS_DIR/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "https://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDevelopmentRegion</key>
  <string>en</string>
  <key>CFBundleExecutable</key>
  <string>OSRTT.MacApp</string>
  <key>CFBundleIdentifier</key>
  <string>com.osrtt.macapp</string>
  <key>CFBundleInfoDictionaryVersion</key>
  <string>6.0</string>
  <key>CFBundleName</key>
  <string>OSRTT Mac</string>
  <key>CFBundlePackageType</key>
  <string>APPL</string>
  <key>CFBundleShortVersionString</key>
  <string>0.1.0</string>
  <key>CFBundleVersion</key>
  <string>1</string>
  <key>LSMinimumSystemVersion</key>
  <string>13.0</string>
  <key>NSHighResolutionCapable</key>
  <true/>
  <key>NSPrincipalClass</key>
  <string>NSApplication</string>
  <key>NSRequiresAquaSystemAppearance</key>
  <false/>
${ICON_BUNDLE_KEY}
</dict>
</plist>
EOF

chmod +x "$MACOS_DIR/OSRTT.MacApp"
echo "Created app bundle at: $APP_DIR"

#!/usr/bin/env bash
set -euo pipefail
mkdir -p artifacts
case "$RID" in
  win-*)
    ./out/Clipdock.exe --self-test
    if [ "$RID" = win-x64 ]; then
      cp out/Clipdock.exe artifacts/Clipdock.exe
    else
      cp out/Clipdock.exe "artifacts/Clipdock-$RID.exe"
    fi ;;
  osx-*)
    mkdir -p Clipdock.app/Contents/{MacOS,Resources}
    cp out/Clipdock Clipdock.app/Contents/MacOS/
    cp LICENSE NOTICE.md Clipdock.app/Contents/Resources/
    version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' Clipdock.csproj)
    cat > Clipdock.app/Contents/Info.plist <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>io.github.imgdevel.clipdock</string>
<key>CFBundleName</key><string>Clipdock</string>
<key>CFBundleExecutable</key><string>Clipdock</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleVersion</key><string>$version</string>
<key>CFBundleShortVersionString</key><string>$version</string>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
EOF
    codesign --force --sign - Clipdock.app
    codesign --verify --strict Clipdock.app
    ./Clipdock.app/Contents/MacOS/Clipdock --self-test
    ditto -c -k --keepParent Clipdock.app "artifacts/Clipdock-$RID.zip" ;;
  linux-*)
    ./out/Clipdock --self-test
    cp LICENSE NOTICE.md out/
    tar -C out -czf "artifacts/Clipdock-$RID.tar.gz" Clipdock LICENSE NOTICE.md ;;
  *) exit 1 ;;
esac

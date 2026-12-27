#!/bin/bash
# Holt den Routenrechner für iOS (valhalla-mobile, MIT) mit Prüfsumme und baut unsere C-Hülle dazu.
# Ergebnis: native/ios/{geraet,simulator}/libwalkhop_valhalla.a (eingebunden in WalkHop.csproj).
# Läuft nur auf dem Mac (ios.yml), aus dem Repo-Stamm: bash tools/valhalla_ios.sh
set -euo pipefail

# Beim Wechsel der Fassung: Prüfsumme aus Package.swift des Release übernehmen, native/valhalla.json aus
# apple/Sources/Valhalla/SupportData/default.json erneuern und prüfen, ob die Straßennetze noch passen.
FASSUNG=0.6.6
SHA=b28e73f6d314fa7fea9f27f1ce8683867f3afec920411d35dddeb8419bbc5518
# Zeitzonen, die Valhalla auf iOS aus Library/tzdata liest (entpackt von ValhallaZeitzonen.cs)
SHA_TZ=0d28b24fbbe940be9e0522086358ba74a438e4d81d2da4a2d290db929b7a8649
MIN_IOS=16.4

ZIEL=native/ios
rm -rf "$ZIEL"
mkdir -p "$ZIEL/geraet" "$ZIEL/simulator" "$ZIEL/roh"

curl -fsSL --retry 3 -o "$ZIEL/roh/w.zip" \
  "https://github.com/Rallista/valhalla-mobile/releases/download/$FASSUNG/valhalla-wrapper.xcframework.zip"
echo "$SHA  $ZIEL/roh/w.zip" | shasum -a 256 -c -
curl -fsSL --retry 3 -o "$ZIEL/tzdata.tar" \
  "https://raw.githubusercontent.com/Rallista/valhalla-mobile/$FASSUNG/apple/Sources/Valhalla/SupportData/tzdata.tar"
echo "$SHA_TZ  $ZIEL/tzdata.tar" | shasum -a 256 -c -
unzip -q "$ZIEL/roh/w.zip" -d "$ZIEL/roh"
XC=$(find "$ZIEL/roh" -maxdepth 2 -name '*.xcframework' | head -1)

huelle() { # <Ordner> <SDK> <Ziel-Tripel> <Scheibe im xcframework>
  local scheibe="$XC/$4"
  xcrun --sdk "$2" clang++ -std=c++20 -O2 -target "$3" -I "$scheibe/Headers" \
    -c native/walkhop_valhalla.cpp -o "$ZIEL/$1/huelle.o"
  # Simulator-Bibliothek enthält zwei Architekturen, gebraucht wird arm64
  if lipo -info "$scheibe/libvalhalla_all.a" | grep -q x86_64; then
    lipo "$scheibe/libvalhalla_all.a" -thin arm64 -output "$ZIEL/$1/valhalla.a"
  else
    cp "$scheibe/libvalhalla_all.a" "$ZIEL/$1/valhalla.a"
  fi
  xcrun libtool -static -no_warning_for_no_symbols -o "$ZIEL/$1/libwalkhop_valhalla.a" \
    "$ZIEL/$1/huelle.o" "$ZIEL/$1/valhalla.a"
  rm "$ZIEL/$1/huelle.o" "$ZIEL/$1/valhalla.a"
}
huelle geraet iphoneos "arm64-apple-ios$MIN_IOS" ios-arm64
huelle simulator iphonesimulator "arm64-apple-ios$MIN_IOS-simulator" ios-arm64_x86_64-simulator

xcrun --sdk iphonesimulator clang++ -std=c++20 -O2 -target "arm64-apple-ios$MIN_IOS-simulator" \
  native/probe.cpp "$ZIEL/simulator/libwalkhop_valhalla.a" -lz -framework CoreFoundation -o "$ZIEL/probe"
rm -rf "$ZIEL/roh"
ls -la "$ZIEL"/*

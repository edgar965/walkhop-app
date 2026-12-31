#!/bin/bash
# Nimmt die App-Store-Bilder im iOS-Simulator auf (läuft in store-bilder-mac.yml, nur auf dem Mac).
# Aufruf: aufnehmen.sh <pfad/zur/App.app> <Zielordner>
# Ergebnis: <Zielordner>/fertig/<sprache>/<gerät>_<nr>_<name>.jpg; PNG und Protokolle liegen in <Zielordner>/roh.
set -euo pipefail
APP=$1
mkdir -p "$2/roh" "$2/fertig"
ZIEL=$(cd "$2" && pwd)
HIER=$(cd "$(dirname "$0")" && pwd)
KENNUNG=$(/usr/libexec/PlistBuddy -c 'Print CFBundleIdentifier' "$APP/Info.plist")
FEHLER=0

(cd "$HIER" && xcodegen generate --quiet)

# Ein Gerät nach dem anderen: Zwei Simulatoren zugleich bremsen den Runner so, dass Wartezeiten ablaufen.
for ART in iphone ipad; do
  UDID=$(xcrun simctl list devices available -j | python3 "$HIER/geraet.py" "$ART")
  xcrun simctl boot "$UDID"
  xcrun simctl bootstatus "$UDID" -b > /dev/null
  xcrun simctl ui "$UDID" appearance light
  xcrun simctl status_bar "$UDID" override --time 9:41 --dataNetwork wifi --wifiMode active --wifiBars 3 \
    --cellularMode active --cellularBars 4 --batteryState charged --batteryLevel 100
  xcrun simctl install "$UDID" "$APP"
  xcrun simctl privacy "$UDID" grant location "$KENNUNG"

  # TEST_RUNNER_<NAME> reicht xcodebuild als <NAME> an den Test weiter.
  if ! TEST_RUNNER_APP_KENNUNG="$KENNUNG" TEST_RUNNER_GERAET="$ART" TEST_RUNNER_BILD_ORDNER="$ZIEL/roh" \
    xcodebuild test -project "$HIER/StoreBilder.xcodeproj" -scheme StoreBilder -destination "id=$UDID" \
      -parallel-testing-enabled NO -resultBundlePath "$ZIEL/roh/$ART.xcresult" > "$ZIEL/roh/$ART.log" 2>&1; then
    echo "::error::Aufnahme auf $ART gescheitert"
    grep -E 'error:|Fehler|failed' "$ZIEL/roh/$ART.log" | head -20 || true
    FEHLER=1
  fi
  grep 'Hinweis:' "$ZIEL/roh/$ART.log" || true
  xcrun simctl shutdown "$UDID"
done

python3 "$HIER/pruefen.py" "$ZIEL/roh" || FEHLER=1

# JPEG, weil Apple keine Bilder mit Alphakanal annimmt und die Bilder vom Simulator einen haben können.
for PNG in "$ZIEL"/roh/*_[1-9]_*.png; do
  [ -e "$PNG" ] || continue
  NAME=$(basename "$PNG" .png)
  mkdir -p "$ZIEL/fertig/${NAME%%_*}"
  sips -s format jpeg -s formatOptions 95 "$PNG" --out "$ZIEL/fertig/${NAME%%_*}/${NAME#*_}.jpg" > /dev/null
done
find "$ZIEL/fertig" -name '*.jpg' | sort
exit $FEHLER

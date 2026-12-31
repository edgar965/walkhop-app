#!/bin/bash
# Startprobe im iOS-Simulator (läuft in ios-mac.yml): installiert die App, startet sie und prüft, ob sie
# danach noch läuft. Fängt den Fall ab, dass die App baut, aber beim Start abstürzt.
# Aufruf: ios_startprobe.sh <pfad/zur/App.app> <screenshot.png>
set -euo pipefail
APP=$1
BILD=$2

GERAET=$(xcrun simctl list devices available -j | python3 -c '
import json, re, sys
# Nur iPhone mit Nummer: Das iPhone Duo hat zwei Displays, daran scheitert der Screenshot (27.12.2026)
funde = []
for laufzeit, geraete in json.load(sys.stdin)["devices"].items():
    m = re.search(r"iOS-(\d+)-(\d+)", laufzeit)
    if m:
        funde += [((int(m[1]), int(m[2])), g["name"], g["udid"]) for g in geraete if re.match(r"iPhone \d", g["name"])]
if not funde:
    sys.exit("Kein iPhone-Simulator gefunden")
version, name, udid = max(funde)
print(f"iOS {version[0]}.{version[1]}, {name}", file=sys.stderr)
if version[0] < 27:
    sys.exit("Kein Simulator mit iOS 27 vorhanden, die Probe wäre wertlos")
print(udid)
')
ID=$(/usr/libexec/PlistBuddy -c 'Print CFBundleIdentifier' "$APP/Info.plist")

xcrun simctl boot "$GERAET"
xcrun simctl bootstatus "$GERAET" -b > /dev/null
xcrun simctl install "$GERAET" "$APP"
PID=$(xcrun simctl launch "$GERAET" "$ID" | awk '{print $NF}')
echo "Gestartet: $ID, PID $PID"
sleep 25
xcrun simctl io "$GERAET" screenshot "$BILD" || echo "::warning::Kein Screenshot"

# Simulator-Apps sind normale macOS-Prozesse
if ! kill -0 "$PID" 2>/dev/null; then
  echo "::error::Die App ist nach dem Start abgestürzt"
  find ~/Library/Logs/DiagnosticReports -name '*.ips' -mmin -5 -exec head -c 6000 {} \;
  exit 1
fi
echo "Die App läuft 25 s nach dem Start noch"

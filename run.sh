#!/usr/bin/env bash
# usage: ./run.sh android   (needs a running emulator; set ANDROID_SERIAL if more than one device)
#        ./run.sh ios       (uses SIM_UDID, or the booted simulator)
# EXPECT=fixed or EXPECT=android-net11 checks another .NET MAUI build
set -euo pipefail
cd "$(dirname "$0")"

PLATFORM=${1:?usage: ./run.sh android|ios}
ID=com.companyname.nestedflexrepro
OUT=artifacts/$PLATFORM
mkdir -p "$OUT"

dotnet build app/NestedFlexRepro.csproj -f "net11.0-$PLATFORM" -c Debug -p:TargetFrameworks="net11.0-$PLATFORM" -p:EmbedAssembliesIntoApk=true | tee "$OUT/build.log"

if [ "$PLATFORM" = android ]; then
	ADB=${ADB:-${ANDROID_HOME:-$HOME/Library/Android/sdk}/platform-tools/adb}
	"$ADB" uninstall $ID >/dev/null 2>&1 || true
	"$ADB" install app/bin/Debug/net11.0-android/$ID-Signed.apk
	"$ADB" logcat -c
	ACTIVITY=$("$ADB" shell cmd package resolve-activity --brief -c android.intent.category.LAUNCHER $ID | tail -1 | tr -d '\r')
	"$ADB" shell am start -W -n "$ACTIVITY"
	for _ in $(seq 120); do
		"$ADB" logcat -d > "$OUT/app.log"
		grep -q "REPRO DONE" "$OUT/app.log" && break
		sleep 1
	done
	sleep 3
	"$ADB" exec-out screencap -p > "$OUT/screen.png"
else
	DEVICE=${SIM_UDID:-booted}
	APP=$(find app/bin/Debug/net11.0-ios -maxdepth 2 -name NestedFlexRepro.app | head -1)
	xcrun simctl terminate "$DEVICE" $ID >/dev/null 2>&1 || true
	xcrun simctl uninstall "$DEVICE" $ID >/dev/null 2>&1 || true
	xcrun simctl install "$DEVICE" "$APP"
	rm -f "$OUT/app.log" "$OUT/app-err.log"
	xcrun simctl launch --stdout="$PWD/$OUT/app.log" --stderr="$PWD/$OUT/app-err.log" "$DEVICE" $ID
	for _ in $(seq 120); do
		grep -qs "REPRO DONE" "$OUT/app.log" "$OUT/app-err.log" && break
		sleep 1
	done
	sleep 3
	xcrun simctl io "$DEVICE" screenshot "$OUT/screen-device-colors.png"
	sips --matchTo '/System/Library/ColorSync/Profiles/sRGB Profile.icc' "$OUT/screen-device-colors.png" --out "$OUT/screen.png" >/dev/null
fi

cat "$OUT"/app*.log | grep -ao "REPRO .*" | tee "$OUT/report.txt"
python3 -I check.py "${EXPECT:-$PLATFORM}" "$OUT/report.txt" "$OUT/screen.png" | tee "$OUT/result.txt"

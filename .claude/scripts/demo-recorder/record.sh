#!/bin/bash
# Records the README / site media into docs/images (needs ffmpeg on PATH and Microsoft Edge for the web scene).
#
#   record.sh [scene ...]        scenes: focus pause web (animations, each in English and Portuguese)
#                                        stills (app-live.png, app-standby.png, app-paused.png: the app window alone)
#                                        tour (clean view, settings, window picker filtered to the demo windows, save-profile dialog)
#                                default: all
#   APP_EXE=<path> record.sh     record an installed app instead of building the working tree
#
# While it runs, three demo windows, Capture Manager and (web scene) an Edge window open and take the focus.
# Frames are built from pictures of those windows only; the screen itself is never captured. The app runs with a
# throwaway data folder, so the user's profiles and settings are neither read nor changed.
HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$HERE/../../.." && pwd)"
WORK="${TEMP:-/tmp}/ccm-demo"
OUT="$REPO/docs/images"
SCENES="${*:-focus pause web stills tour}"

# The app is single-instance: with one already running, a second launch only shows the first. Never kill it here.
# tasklist cuts image names at 25 characters ("CodescoveryCaptureManager"), so match the name without its extension.
if tasklist 2>/dev/null | grep -qi "CodescoveryCaptureManager"; then
  echo "Capture Manager is running. Quit it from the tray icon first, then run this again."
  exit 1
fi

mkdir -p "$WORK" "$OUT"
if [ -n "$APP_EXE" ]; then
  APP="$APP_EXE"
else
  VERSION="$(git -C "$REPO" describe --tags --abbrev=0 2>/dev/null | sed 's/^v//')"
  dotnet build "$REPO/src/Presentation/CodescoveryCaptureManager.App" -o "$WORK/app" -p:Version="${VERSION:-1.0.0}" --nologo -v q | grep -E " error |Web UI not built" | sort -u
  APP="$(cygpath -w "$WORK/app/CodescoveryCaptureManager.App.exe")"
fi
dotnet build "$HERE" -o "$WORK/rec" --nologo -v q | grep -E " error " | sort -u

for scene in $SCENES; do
  if [ "$scene" = "stills" ] || [ "$scene" = "tour" ]; then
    "$WORK/rec/ccm-demo.exe" --scene "$scene" --app "$APP" --out "$(cygpath -w "$OUT")" 2>/dev/null \
      && echo "$scene: done" || echo "FAILED $scene: $(head -2 "$OUT/error.txt")"
    continue
  fi
  # The still must show what the section is about: the paused state for the pause scene.
  still=12; [ "$scene" = "pause" ] && still=36
  for lang in en pt; do
    frames="$WORK/$scene-$lang"
    rm -rf "$frames"
    "$WORK/rec/ccm-demo.exe" --scene "$scene" --lang "$lang" --app "$APP" --out "$(cygpath -w "$frames")" 2>/dev/null
    if [ $? -ne 0 ]; then echo "FAILED $scene-$lang: $(head -2 "$frames/error.txt")"; continue; fi
    bash "$HERE/encode.sh" "$frames" "$OUT/$scene.$lang" "$still"
  done
done

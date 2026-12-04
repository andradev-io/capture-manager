#!/bin/bash
# encode.sh <frames dir> <output path without extension> [still frame number, default 12]
# Turns the recorder's PNG frames (1280 px wide, 10 per second) into <output>.gif at full size, and copies one
# frame as <output>.png: the still the site shows to visitors who ask for reduced motion.
FRAMES="$1"; OUT="$2"; STILL="$(printf '%04d' "${3:-12}")"
ffmpeg -loglevel error -y -framerate 10 -i "$FRAMES/%04d.png" \
  -vf "split[a][b];[a]palettegen=max_colors=160:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle" \
  -loop 0 "$OUT.gif"
cp "$FRAMES/$STILL.png" "$OUT.png"
echo "$(basename "$OUT").gif  $(ls "$FRAMES"/*.png | wc -l) frames  $(du -k "$OUT.gif" | cut -f1) KB"

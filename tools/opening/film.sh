#!/bin/bash
# The opening, from the 3D scene to the two copies of the film in the game.
#   1. the pictures: push to the branch opening-render with the message "... [w=0 s=24 step=1] [look]" (opening.yml renders them on 20 machines)
#   2. bash film.sh pictures-folder        makes the music and writes StreamingAssets/opening.mp4 (60 pictures a second) and opening_light.mp4 (for weak phones)
set -e; H=$(cd "$(dirname "$0")" && pwd); P=$(realpath "$1"); O="$H/../../unity/Assets/StreamingAssets"; W=$(mktemp -d); mkdir -p "$O"; (cd "$H" && python3 music.py "$W/open.wav")
C="-color_primaries bt709 -color_trc bt709 -colorspace bt709 -color_range tv"; M="-bf 2 -x264-params b-pyramid=none"        # two pictures of three can be left out by a phone that is late
ffmpeg -y -loglevel error -framerate 60 -start_number 0 -i "$P/%04d.jpg" -i "$W/open.wav" -vf "scale=1920:864:out_color_matrix=bt709:out_range=tv,format=yuv420p" -c:v libx264 -profile:v high -level 4.2 -preset slower -crf 22 -maxrate 12M -bufsize 12M -g 60 $M $C -c:a aac -b:a 192k -movflags +faststart "$O/opening.mp4"
ffmpeg -y -loglevel error -framerate 60 -start_number 0 -i "$P/%04d.jpg" -i "$W/open.wav" -vf "fps=30,scale=1280:576:flags=area:out_color_matrix=bt709:out_range=tv,format=yuv420p" -c:v libx264 -profile:v main -level 3.1 -preset slower -crf 22 -maxrate 5M -bufsize 5M -g 30 $M $C -c:a aac -b:a 160k -movflags +faststart "$O/opening_light.mp4"
ls -la "$O"/*.mp4

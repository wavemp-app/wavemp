#!/bin/sh
# Creates the synthetic test media of the E2E tests with ffmpeg: sine tones, test pictures and
# tags written with -metadata, no files from other sources. The result are 4 tracks:
#   E2E Artist/E2E Album/01 - First Song.mp3          tagged audio (genre E2E Genre, 2026, mood
#                                                      E2E Mood)
#   E2E Artist/E2E Album/02 - Second Song.flac + .mp4  audio with a portrait music video in
#                                                      MPEG-4 Part 2, stored lying (320x240) and
#                                                      turned upright like videos of phones;
#                                                      browsers cannot play it: transcoded to HLS
#   E2E Artist/E2E Album/cover.jpg                     album cover
#   E2E Artist/Video Only.mp4                          music video without audio file
#   Loose Artist - Loose Song.mp3 + .webm              audio without tags in the root, with a
#                                                      music video browsers play as it is (VP9, Opus)
#   Loose Artist - Loose Song.lrc                      its lyrics with a time per word (enhanced
#                                                      LRC) and a part without singing
# All songs last 2 seconds, except Loose Song: it lasts 60 seconds, so the tests can switch the
# view of Now Playing while it plays. That is as long as the time limit of the WebKit tests of
# playback in the background, the longest test that plays it, so the song never ends before such a
# test has checked it, also on a busy machine.
# The files and folders are made writable for everyone: the metadata editor test writes tags, the
# organize test moves files into new folders of the media folder and back, and the container runs
# as another user (1654) than the one who creates the media.
#
# Usage: generate-media.sh <target folder>
# With the ffmpeg of the WaveMP image (see README):
#   docker run --rm -v "$PWD/media:/media" -v "$PWD/tests/WaveMP.E2E/scripts:/scripts:ro" \
#     --entrypoint sh wavemp:dev /scripts/generate-media.sh /media
set -eu

# Length of Loose Song (audio and music video) in seconds.
loose_seconds=60

target="${1:?Usage: generate-media.sh <target folder>}"
artist="$target/E2E Artist"
album="$artist/E2E Album"
mkdir -p "$album"

ff() {
    ffmpeg -hide_banner -loglevel error -nostdin -y "$@"
}

audio() {
    # $1 frequency, $2 duration in seconds, $3 output file, further arguments: codec options and tags
    frequency="$1"
    duration="$2"
    output="$3"
    shift 3
    ff -f lavfi -i "sine=frequency=$frequency:duration=$duration" -ac 2 "$@" "$output"
}

video() {
    # $1 size, $2 output file
    ff -f lavfi -i "testsrc=size=$1:rate=10:duration=2" -f lavfi -i "sine=frequency=330:duration=2" \
        -c:v mpeg4 -q:v 5 -pix_fmt yuv420p -c:a aac -b:a 64k -shortest "$2"
}

audio 440 2 "$album/01 - First Song.mp3" -c:a libmp3lame -b:a 128k \
    -metadata title="First Song" -metadata artist="E2E Artist" \
    -metadata album="E2E Album" -metadata track=1 -metadata date=2026 \
    -metadata genre="E2E Genre" -metadata MOOD="E2E Mood"
audio 550 2 "$album/02 - Second Song.flac" -c:a flac
# Portrait like a video of a phone: the picture is stored lying (320x240), the display matrix turns
# it upright.
video 320x240 "$album/second-song-lying.mp4"
ff -display_rotation 90 -i "$album/second-song-lying.mp4" -c copy "$album/02 - Second Song.mp4"
rm "$album/second-song-lying.mp4"
ff -f lavfi -i "testsrc=size=300x300:rate=1" -frames:v 1 -update 1 "$album/cover.jpg"
video 320x240 "$artist/Video Only.mp4"
audio 660 "$loose_seconds" "$target/Loose Artist - Loose Song.mp3" -c:a libmp3lame -b:a 128k
ff -f lavfi -i "testsrc=size=320x240:rate=10:duration=$loose_seconds" \
    -f lavfi -i "sine=frequency=660:duration=$loose_seconds" \
    -c:v libvpx-vp9 -b:v 200k -deadline realtime -cpu-used 8 -pix_fmt yuv420p \
    -c:a libopus -b:a 64k -shortest "$target/Loose Artist - Loose Song.webm"
printf '%s\n' \
    '[ti:Loose Song]' \
    '[00:00.50]<00:00.50>Loose <00:01.50>first <00:02.50>line<00:04.00>' \
    '[00:05.00]<00:05.00>Loose <00:06.00>second <00:07.00>line<00:09.00>' \
    '[00:10.00]' \
    '[00:13.00]<00:13.00>Loose <00:14.00>last <00:15.00>line' \
    >"$target/Loose Artist - Loose Song.lrc"

chmod a+rwX "$target"
chmod -R a+rwX "$artist" "$target/Loose Artist - Loose Song.mp3" "$target/Loose Artist - Loose Song.webm" \
    "$target/Loose Artist - Loose Song.lrc"
echo "Test media created in $target"

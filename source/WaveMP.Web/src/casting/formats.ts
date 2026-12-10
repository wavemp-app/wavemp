// The formats of the devices. The server plays these directly and transcodes everything else to an
// HLS stream (AAC, H.264), which every device plays.

import type { CastFormats } from './types'

/**
 * What the Default Media Receiver of a Chromecast plays (the supported media of Google Cast): MP3,
 * AAC, FLAC, Opus, Vorbis and WAV for the sound; MP4 and WebM with H.264, VP8 or VP9 for videos.
 */
export const chromecastFormats: CastFormats = {
    audio: [
        'Mp3',
        'Flac',
        'AdtsAac',
        'Mp4Aac',
        'OggOpus',
        'OggVorbis',
        'WebmOpus',
        'WebmVorbis',
        'WavPcm',
    ],
    video: {
        containers: ['Mp4', 'Webm'],
        videoCodecs: ['H264', 'Vp8', 'Vp9'],
        audioCodecs: ['Aac', 'Mp3', 'Opus', 'Vorbis'],
    },
}

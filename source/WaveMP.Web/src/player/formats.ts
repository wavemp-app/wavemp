// The audio formats the browser plays. The server decides by them between direct play and
// transcoding; a browser tells by the MIME type with its codecs (canPlayType), so each format of
// the API has the type it is tested with. Pure functions besides the default probe.

import { type AudioFormat } from '@/api/generated/schema'

/** MIME type with codecs that canPlayType tests per format. */
export const audioFormatProbes: Readonly<Record<AudioFormat, string>> = {
    Mp3: 'audio/mpeg',
    Flac: 'audio/flac',
    OggFlac: 'audio/ogg; codecs="flac"',
    AdtsAac: 'audio/aac',
    Mp4Aac: 'audio/mp4; codecs="mp4a.40.2"',
    Mp4Alac: 'audio/mp4; codecs="alac"',
    OggOpus: 'audio/ogg; codecs="opus"',
    OggVorbis: 'audio/ogg; codecs="vorbis"',
    WebmOpus: 'audio/webm; codecs="opus"',
    WebmVorbis: 'audio/webm; codecs="vorbis"',
    WavPcm: 'audio/wav; codecs="1"',
    AiffPcm: 'audio/aiff',
}

/** Answer of canPlayType: "", "maybe" or "probably". */
export type CanPlayType = (type: string) => string

/**
 * The formats the probe can play, in the order of the API. "maybe" counts: browsers answer it for
 * most types without codecs, e.g. audio/mpeg. A format that fails to play anyway shows an error.
 */
export function supportedAudioFormats(canPlayType: CanPlayType): AudioFormat[] {
    return (Object.keys(audioFormatProbes) as AudioFormat[]).filter(
        (format) => canPlayType(audioFormatProbes[format]) !== '',
    )
}

let detected: AudioFormat[] | null = null

/** The formats of this browser, tested once with an audio element. */
export function browserAudioFormats(): AudioFormat[] {
    if (detected === null) {
        const audio = typeof document === 'undefined' ? null : document.createElement('audio')
        detected = audio ? supportedAudioFormats((type) => audio.canPlayType(type)) : []
    }

    return detected
}

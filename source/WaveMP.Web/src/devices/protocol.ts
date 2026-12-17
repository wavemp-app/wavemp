// Messages of the real-time connection of the devices (ASP.NET Core SignalR, JSON hub protocol).
// The contract is asyncapi.yaml in the root of the repository; the OpenAPI document does not cover
// real-time connections, so the types are written by hand with the names of its schemas and enums.
// Schemas it takes from the REST API (Device, Track, PlaybackSource, ValidationError, ...) are the
// types generated from the OpenAPI document: their JSON is the same as in every REST answer (see
// wire.ts), e.g. dates as ISO strings. src/devices/__tests__/protocol.spec.ts compares the
// enums and the methods with asyncapi.yaml.

import type {
    Device,
    DeviceType,
    PlaybackSource,
    PlayingRadio,
    RadioStation,
    RepeatMode,
    Track,
    ValidationError,
} from '@/api/generated/schema'

/** Path of the hub, below the API of the same origin. */
export const deviceHubPath = '/api/v1/hubs/devices'

/** Methods of the hub a client calls (operations with the action `receive`). */
export const hubMethods = {
    register: 'Register',
    setRemoteControl: 'SetRemoteControl',
    publishPlayback: 'PublishPlayback',
    sendCommand: 'SendCommand',
    transferPlayback: 'TransferPlayback',
    getQueue: 'GetQueue',
} as const

/** Messages the server sends (operations with the action `send`). */
export const hubEvents = {
    devicesChanged: 'DevicesChanged',
    playbackChanged: 'PlaybackChanged',
    commandReceived: 'CommandReceived',
    trackDisliked: 'TrackDisliked',
    deviceReplaced: 'DeviceReplaced',
    importChanged: 'ImportChanged',
} as const

export const RegisterStatusObject = {
    Registered: 'Registered',
    Invalid: 'Invalid',
} as const
export type RegisterStatus = (typeof RegisterStatusObject)[keyof typeof RegisterStatusObject]

export const LivePlaybackStatusObject = {
    Idle: 'Idle',
    Loading: 'Loading',
    Playing: 'Playing',
    Paused: 'Paused',
} as const
export type LivePlaybackStatus =
    (typeof LivePlaybackStatusObject)[keyof typeof LivePlaybackStatusObject]

/** Why the last radio the active device started could not start. */
export const RadioStartFailureObject = {
    /** The radio found no songs to play. */
    Empty: 'Empty',
    /** The songs of the radio could not be requested. */
    Error: 'Error',
} as const
export type RadioStartFailure =
    (typeof RadioStartFailureObject)[keyof typeof RadioStartFailureObject]

export const PublishStatusObject = {
    Accepted: 'Accepted',
    NotRegistered: 'NotRegistered',
    NotActive: 'NotActive',
    Invalid: 'Invalid',
} as const
export type PublishStatus = (typeof PublishStatusObject)[keyof typeof PublishStatusObject]

export const DeviceCommandTypeObject = {
    Play: 'Play',
    Pause: 'Pause',
    Stop: 'Stop',
    Next: 'Next',
    Previous: 'Previous',
    Seek: 'Seek',
    SetVolume: 'SetVolume',
    SetShuffle: 'SetShuffle',
    SetRepeat: 'SetRepeat',
    SetCrossfade: 'SetCrossfade',
    SetAutoplay: 'SetAutoplay',
    PlayTracks: 'PlayTracks',
    AddToQueue: 'AddToQueue',
    PlayNext: 'PlayNext',
    PlayQueueEntry: 'PlayQueueEntry',
    RemoveQueueEntry: 'RemoveQueueEntry',
    MoveQueueEntry: 'MoveQueueEntry',
    ClearQueue: 'ClearQueue',
    StartRadio: 'StartRadio',
    StopRadio: 'StopRadio',
    PlayWaitingEntry: 'PlayWaitingEntry',
    RemoveWaitingEntry: 'RemoveWaitingEntry',
} as const
export type DeviceCommandType =
    (typeof DeviceCommandTypeObject)[keyof typeof DeviceCommandTypeObject]

export const CommandStatusObject = {
    Accepted: 'Accepted',
    NotRegistered: 'NotRegistered',
    DeviceNotFound: 'DeviceNotFound',
    RemoteControlNotAllowed: 'RemoteControlNotAllowed',
    NotActive: 'NotActive',
    Conflict: 'Conflict',
    Invalid: 'Invalid',
} as const
export type CommandStatus = (typeof CommandStatusObject)[keyof typeof CommandStatusObject]

/** Registers the device the connection runs on; the first call of every connection. */
export interface RegisterDevice {
    deviceId: string
    name: string
    type: DeviceType
    /** Whether the user allowed remote control on the running page; never stored. */
    remoteControl: boolean
}

export interface RegisterResult {
    status: RegisterStatus
    snapshot: DeviceSessionSnapshot | null
    errors: ValidationError[]
}

/** All devices of the profile and the live playback, for a device that registered. */
export interface DeviceSessionSnapshot {
    deviceId: string
    devices: Device[]
    playback: LivePlayback
}

export interface SetRemoteControl {
    allowed: boolean
}

/** The state of the player of this device; with claim, the device takes playback over. */
export interface PublishPlayback {
    claim: boolean
    playback: LivePlaybackInput
}

export interface LivePlaybackInput {
    status: LivePlaybackStatus
    /** The queue; null or missing if it did not change since the last publication. */
    queue?: LiveQueueInput | null
    currentIndex: number
    positionMilliseconds: number
    durationMilliseconds: number
    repeat: RepeatMode
    volume: number
    muted: boolean
    crossfade: boolean
    autoplay: boolean
    /** The radio the device plays, which chooses the songs that follow; null while none plays. */
    radio?: RadioStation | null
    /** Whether the radio still chooses its first songs before it plays; ignored without a radio. */
    radioStarting?: boolean
    /**
     * Why the last radio the device started could not start; null if it started or none was
     * started. Ignored while a radio plays.
     */
    radioStartFailure?: RadioStartFailure | null
}

export interface LiveQueueInput {
    items: LiveQueueItem[]
    shuffle: boolean
    originalOrder?: number[] | null
    source?: PlaybackSource | null
    /**
     * The songs the radio or autoplay keeps waiting below the queue, in the order they play next
     * (at most 100); empty while none wait.
     */
    waitingTrackIds?: string[] | null
}

export interface LiveQueueItem {
    trackId: string
    autoplay: boolean
}

export interface PublishResult {
    status: PublishStatus
    version: number
    queueVersion: number
    errors: ValidationError[]
}

/** A command for the active device of the profile; only the members its type uses are read. */
export interface DeviceCommand {
    targetDeviceId: string
    type: DeviceCommandType
    expectedQueueVersion?: number | null
    positionMilliseconds?: number | null
    volume?: number | null
    muted?: boolean | null
    enabled?: boolean | null
    repeat?: RepeatMode | null
    trackIds?: string[] | null
    startIndex?: number | null
    source?: PlaybackSource | null
    shuffle?: boolean | null
    /**
     * The position of the entry in the live queue; for PlayWaitingEntry and RemoveWaitingEntry the
     * position among the waiting songs of the radio or autoplay.
     */
    index?: number | null
    toIndex?: number | null
    /** StartRadio: the radio. */
    radio?: RadioStation | null
}

/** Result of a command, a hand-over or a change of the permission. */
export interface CommandResult {
    status: CommandStatus
    version: number
    queueVersion: number
    errors: ValidationError[]
}

export interface TransferPlayback {
    targetDeviceId: string
    play: boolean
    expectedVersion?: number | null
}

export interface DeviceQueueResult {
    status: CommandStatus
    queue: DeviceQueue | null
}

/** The live queue of the profile with its songs. */
export interface DeviceQueue {
    version: number
    queueVersion: number
    currentIndex: number
    shuffle: boolean
    source: PlaybackSource | null
    items: DeviceQueueEntry[]
    /**
     * The songs the radio or autoplay of the active device keeps waiting below the queue, in the
     * order they play next; empty while none wait (and missing from an older server).
     */
    waiting?: DeviceWaitingEntry[]
}

export interface DeviceQueueEntry {
    /** Its position in the live queue; commands name entries by it. */
    position: number
    trackId: string
    autoplay: boolean
    /** The song; null if it left the library. */
    track: Track | null
}

/** A song the radio or autoplay of the active device keeps waiting below the live queue. */
export interface DeviceWaitingEntry {
    /** Its position among the waiting songs; PlayWaitingEntry and RemoveWaitingEntry name it. */
    position: number
    trackId: string
    /** The song; null if it left the library. */
    track: Track | null
}

export interface DeviceList {
    devices: Device[]
}

/** The live playback of the profile as the remotes show it. */
export interface LivePlayback {
    version: number
    queueVersion: number
    activeDeviceId: string | null
    status: LivePlaybackStatus
    currentIndex: number
    currentTrackId: string | null
    queueLength: number
    /** Position when the server sent the state (while playing, the time since the publication is added). */
    positionMilliseconds: number
    durationMilliseconds: number
    shuffle: boolean
    repeat: RepeatMode
    source: PlaybackSource | null
    volume: number
    muted: boolean
    crossfade: boolean
    autoplay: boolean
    handover: PlaybackHandover | null
    /**
     * The radio the active device plays, with the name of what it starts from; null while none
     * plays (and missing from an older server).
     */
    radio?: PlayingRadio | null
    /** Whether the radio still chooses its first songs before it plays (missing from an older server). */
    radioStarting?: boolean
    /**
     * Why the last radio the active device started could not start; null while a radio plays,
     * after a start that worked and if none was started (missing from an older server).
     */
    radioStartFailure?: RadioStartFailure | null
}

export interface PlaybackHandover {
    fromDeviceId: string | null
    play: boolean
}

/** A command for this device, checked by the server; members its type does not use are null. */
export interface ReceivedCommand {
    fromDeviceId: string
    type: DeviceCommandType
    version: number
    expectedQueueVersion: number | null
    positionMilliseconds: number | null
    volume: number | null
    muted: boolean | null
    enabled: boolean | null
    repeat: RepeatMode | null
    tracks: Track[] | null
    startIndex: number | null
    source: PlaybackSource | null
    shuffle: boolean | null
    index: number | null
    toIndex: number | null
    /** StartRadio: the radio with its name; tracks are the songs that play first. */
    radio?: PlayingRadio | null
}

/** The profile gave a song the thumbs down. */
export interface TrackDisliked {
    trackId: string
}

/** No members. */
export type DeviceReplaced = Record<string, never>

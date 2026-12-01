<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import {
    RadioStationKindObject,
    type RadioStation,
    type RadioStationOption,
    type RadioStations,
} from '@/api/generated/models'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import { listRadioStations } from '@/player/api'
import { isSameStation, personalStation, stationOf, type RadioChoice } from '@/player/radio'
import { usePlayerStore } from '@/stores/player'
import { useSessionStore } from '@/stores/session'

/**
 * The radios on the home page: the personal radio of the profile as a prominent panel with one
 * button that starts or stops it, and below it the radios of the genres, moods and artists it
 * listens to most (then the largest of the library) as rows of chips. A chip starts its radio and
 * stops it while it plays. Every radio, the panel and each chip carry their state: idle, starting
 * (the first songs are being chosen), playing, empty (the radio has no songs) or error. Given
 * stations (the component overview) show at once, without a request.
 */
const props = defineProps<{
    /** Stations to show instead of loading them. */
    stations?: RadioStations
}>()

type RadioState = 'idle' | 'starting' | 'playing' | 'empty' | 'error'

interface StationGroup {
    readonly kind: 'genre' | 'mood' | 'artist'
    readonly title: string
    readonly options: readonly RadioStationOption[]
}

const { t } = useI18n()
const player = usePlayerStore()
const session = useSessionStore()
const titleId = useId()
const hintId = useId()

const stations = ref<RadioStations | null>(props.stations ?? null)
const status = ref<'loading' | 'ready' | 'error'>(props.stations ? 'ready' : 'loading')
/** The station the user started last here, so its failure shows at its button. */
const requested = ref<RadioStation | null>(null)
let generation = 0

const groups = computed<StationGroup[]>(() => {
    const loaded = stations.value
    const all: StationGroup[] = [
        { kind: 'genre', title: t('radio.genres'), options: loaded?.genres ?? [] },
        { kind: 'mood', title: t('radio.moods'), options: loaded?.moods ?? [] },
        { kind: 'artist', title: t('radio.artists'), options: loaded?.artists ?? [] },
    ]
    return all.filter((group) => group.options.some((option) => option.id))
})

function stationOfOption(option: RadioStationOption): RadioStation {
    return stationOf(option.kind ?? RadioStationKindObject.Genre, option.id ?? '')
}

function stateOf(station: RadioStation): RadioState {
    if (isSameStation(player.radio?.station, station)) {
        return player.radioStarting ? 'starting' : 'playing'
    }

    if (isSameStation(requested.value, station)) {
        if (player.radioStarting) {
            return 'starting'
        }

        if (player.radioFailure) {
            return player.radioFailure
        }
    }

    return 'idle'
}

const personalState = computed(() => stateOf(personalStation))

const personalStatus = computed(() => {
    switch (personalState.value) {
        case 'starting':
            return t('radio.starting')
        case 'playing':
            return t('radio.playing')
        case 'empty':
            return t('radio.empty')
        case 'error':
            return t('radio.error')
        default:
            return ''
    }
})

/** Starts the radio, or stops it while it plays. */
function toggle(choice: RadioChoice): void {
    if (stateOf(choice.station) === 'playing') {
        player.stopRadio()
        return
    }

    requested.value = choice.station
    player.startRadio(choice)
}

function toggleOption(option: RadioStationOption): void {
    toggle({ station: stationOfOption(option), name: option.name ?? undefined })
}

async function load(): Promise<void> {
    if (props.stations) {
        return
    }

    const current = ++generation
    status.value = 'loading'
    try {
        const loaded = await listRadioStations()
        if (current === generation) {
            stations.value = loaded ?? null
            status.value = 'ready'
        }
    } catch {
        if (current === generation) {
            status.value = 'error'
        }
    }
}

// The radios belong to the profile of the session.
watch(() => session.token, load, { immediate: true })
</script>

<template>
    <section
        data-part="radio"
        :data-state="personalState"
        :aria-labelledby="titleId"
        :aria-describedby="hintId"
    >
        <div data-part="radio-personal" :data-state="personalState">
            <span data-part="radio-signal" aria-hidden="true">
                <span v-for="bar in 4" :key="bar" data-part="radio-signal-bar"></span>
            </span>
            <div data-part="radio-text">
                <h2 :id="titleId" data-part="radio-title">{{ t('radio.personal') }}</h2>
                <p :id="hintId" data-part="radio-hint">{{ t('radio.personalHint') }}</p>
                <p data-part="radio-status" role="status">{{ personalStatus }}</p>
            </div>
            <BaseButton
                variant="primary"
                icon="radio"
                :data-item="personalState === 'playing' ? 'stop-radio' : 'start-radio'"
                :label="personalState === 'playing' ? t('radio.stop') : t('radio.start')"
                :pressed="personalState === 'playing'"
                :state="personalState"
                :disabled="personalState === 'starting'"
                @click="toggle({ station: personalStation })"
            />
        </div>
        <nav
            v-if="groups.length > 0"
            data-part="radio-stations"
            :aria-label="t('radio.stations')"
            :data-state="status"
        >
            <section
                v-for="group in groups"
                :key="group.kind"
                data-part="radio-group"
                :data-kind="group.kind"
                :aria-label="group.title"
            >
                <h3 data-part="radio-group-title">{{ group.title }}</h3>
                <ul data-part="chip-list">
                    <li
                        v-for="option in group.options"
                        :key="option.id ?? ''"
                        data-part="chip-item"
                    >
                        <button
                            type="button"
                            data-part="chip"
                            :data-state="stateOf(stationOfOption(option))"
                            :aria-pressed="
                                stateOf(stationOfOption(option)) === 'playing' ? 'true' : 'false'
                            "
                            :title="t('radio.startStation', { name: option.name ?? '' })"
                            @click="toggleOption(option)"
                        >
                            <BaseIcon name="radio" />
                            <span data-part="label">{{ option.name }}</span>
                        </button>
                    </li>
                </ul>
            </section>
        </nav>
    </section>
</template>

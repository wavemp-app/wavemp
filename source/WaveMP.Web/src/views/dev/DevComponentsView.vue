<script setup lang="ts">
// Internal component overview, only part of the development build (see devRoutes). It shows every
// part of the theme API in the current theme and both layouts of the real app side by side.
// Its own structure uses dev-* parts, which are not part of the theme API.
import '@/styles/dev.css'
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { formatDate, formatFileSize } from '@/i18n/format'
import { lyricsTypeKey } from '@/lyrics/presentation'
import type { AutoplayEntry } from '@/player/autoplay'
import type {
    ApiKey,
    ApiKeyPermission,
    Backup,
    BackupSummary,
    CacheUsage,
    LyricsLookupSummary,
    FileSelectionFilter,
    FileSelectionSort,
    LibraryIssueSort,
    Job,
    MediaSource,
    PlayerViewMode,
    RadioReason,
    RecapPeriod,
    RecapShare,
    Scan,
    ScanIssue,
    ScrobblingService,
    ServiceKey,
    Theme,
    TranscodeJob,
    TranscodingStatus,
    TrashedFile,
    ProtectedFile,
    TrackDeletion,
    LibraryCleanup,
    LibraryCleanupFile,
    LibraryCleanupResult,
    TrackDistinction,
    TrackDuplicate,
    TrackMerge,
    TrackMergeFile,
    TrackSplitFile,
    TrashSummary,
    Import,
    ImportFolderStatus,
    Artist,
    Genre,
    Mood,
    TrackReviewSort,
    WantedTrackSort,
    WantedTrackState,
} from '@/api/generated/schema'

import { fileCategories, fileChoices } from '@/admin/fileSelections'
import AdminNav from '@/components/admin/AdminNav.vue'
import BackupList from '@/components/admin/BackupList.vue'
import TrashList from '@/components/admin/TrashList.vue'
import TrackDeletionSummary from '@/components/admin/TrackDeletionSummary.vue'
import TrackDuplicateList from '@/components/admin/TrackDuplicateList.vue'
import TrackMergeSummary from '@/components/admin/TrackMergeSummary.vue'
import TrackSplitFiles from '@/components/admin/TrackSplitFiles.vue'
import ImportDropZone from '@/components/imports/ImportDropZone.vue'
import ImportList from '@/components/imports/ImportList.vue'
import ImportRefusalList from '@/components/imports/ImportRefusalList.vue'
import TrashStatusPanel from '@/components/admin/TrashStatus.vue'
import ImportFolderStatusPanel from '@/components/admin/ImportFolderStatus.vue'
import ThemeErrorList from '@/components/admin/ThemeErrorList.vue'
import ThemeList from '@/components/admin/ThemeList.vue'
import GenreChips from '@/components/collection/GenreChips.vue'
import HomeRadio from '@/components/collection/HomeRadio.vue'
import MoodChips from '@/components/collection/MoodChips.vue'
import type { ThemePackageError } from '@/admin/themeErrors'
import BackupStatusPanel from '@/components/admin/BackupStatus.vue'
import CacheUsagePanel from '@/components/admin/CacheUsage.vue'
import LyricsLookupResults from '@/components/admin/LyricsLookupResults.vue'
import LibraryCleanupCategories from '@/components/admin/LibraryCleanupCategories.vue'
import LibraryCleanupFileList from '@/components/admin/LibraryCleanupFileList.vue'
import LibraryCleanupResults from '@/components/admin/LibraryCleanupResults.vue'
import LibraryCleanupSummary from '@/components/admin/LibraryCleanupSummary.vue'
import FileChoiceGroup from '@/components/admin/FileChoiceGroup.vue'
import FileSelectionFilters from '@/components/admin/FileSelectionFilters.vue'
import FileSelectionList from '@/components/admin/FileSelectionList.vue'
import LibraryCheckStatus from '@/components/admin/LibraryCheckStatus.vue'
import LibraryIssueFilters from '@/components/admin/LibraryIssueFilters.vue'
import LibraryIssueList from '@/components/admin/LibraryIssueList.vue'
import JobList from '@/components/admin/JobList.vue'
import MediaSourceList from '@/components/admin/MediaSourceList.vue'
import SearchServiceList from '@/components/admin/SearchServiceList.vue'
import type { SearchServiceRow } from '@/searchLinks/presentation'
import ScanHistory from '@/components/admin/ScanHistory.vue'
import ScanIssues from '@/components/admin/ScanIssues.vue'
import ScanPanel from '@/components/admin/ScanPanel.vue'
import ScanSummary from '@/components/admin/ScanSummary.vue'
import TranscodeJobList from '@/components/admin/TranscodeJobList.vue'
import TranscodingStatusPanel from '@/components/admin/TranscodingStatus.vue'
import AutoOrganizeQueueList from '@/components/organize/AutoOrganizeQueueList.vue'
import OrganizeLog from '@/components/organize/OrganizeLog.vue'
import OrganizePreviewPanel from '@/components/organize/OrganizePreviewPanel.vue'
import OrganizeProgress from '@/components/organize/OrganizeProgress.vue'
import OwnAlbumChoiceList from '@/components/organize/OwnAlbumChoiceList.vue'
import OwnAlbumCoverField from '@/components/organize/OwnAlbumCoverField.vue'
import ImageSourceField from '@/components/images/ImageSourceField.vue'
import OwnAlbumList from '@/components/organize/OwnAlbumList.vue'
import OwnAlbumTrackList from '@/components/organize/OwnAlbumTrackList.vue'
import TemplateField from '@/components/organize/TemplateField.vue'
import TemplatePreviewList from '@/components/organize/TemplatePreviewList.vue'
import TrackPickerList from '@/components/organize/TrackPickerList.vue'
import { templatePresets } from '@/admin/organize'
import type { OrganizeItemFilter } from '@/api/generated/schema'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import BaseColorPicker from '@/components/base/BaseColorPicker.vue'
import BaseContextMenu, { type MenuItem } from '@/components/base/BaseContextMenu.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import ShortcutOverview from '@/components/shell/ShortcutOverview.vue'
import { defaultShortcuts } from '@/shortcuts/defaults'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseMeter from '@/components/base/BaseMeter.vue'
import BaseProgress from '@/components/base/BaseProgress.vue'
import BaseRoundButton from '@/components/base/BaseRoundButton.vue'
import BaseSearchField from '@/components/base/BaseSearchField.vue'
import BaseSegmentedControl from '@/components/base/BaseSegmentedControl.vue'
import BaseSegmentedField from '@/components/base/BaseSegmentedField.vue'
import BaseSelect from '@/components/base/BaseSelect.vue'
import BaseSlider from '@/components/base/BaseSlider.vue'
import BaseTabs from '@/components/base/BaseTabs.vue'
import BaseTextField from '@/components/base/BaseTextField.vue'
import ArtistTokenField from '@/components/library/ArtistTokenField.vue'
import BaseTree from '@/components/base/BaseTree.vue'
import type { TreeNode } from '@/components/base/BaseTreeItem.vue'
import UserList, { type UserListItem } from '@/components/admin/UserList.vue'
import BaseCover from '@/components/base/BaseCover.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import HomeShelf from '@/components/collection/HomeShelf.vue'
import LibraryScopeSwitch from '@/components/collection/LibraryScopeSwitch.vue'
import ScopeNote from '@/components/collection/ScopeNote.vue'
import ShuffleAllButton from '@/components/library/ShuffleAllButton.vue'
import DetailHeader from '@/components/library/DetailHeader.vue'
import LibraryEmpty from '@/components/library/LibraryEmpty.vue'
import LoadMore from '@/components/library/LoadMore.vue'
import LoadPrevious from '@/components/library/LoadPrevious.vue'
import MetaItem from '@/components/library/MetaItem.vue'
import ArtistCredit from '@/components/library/ArtistCredit.vue'
import ArtistMatchList from '@/components/library/ArtistMatchList.vue'
import OnlineCompareTable from '@/components/library/OnlineCompareTable.vue'
import OnlineMatchList from '@/components/library/OnlineMatchList.vue'
import LyricsMatchList from '@/components/library/LyricsMatchList.vue'
import BaseTextArea from '@/components/base/BaseTextArea.vue'
import { compareRows, defaultSelection, onlineTrackFields } from '@/library/onlineMetadata'
import TileGroupList from '@/components/library/TileGroupList.vue'
import GroupOverview from '@/components/library/GroupOverview.vue'
import TileList from '@/components/library/TileList.vue'
import TrackFileList from '@/components/library/TrackFileList.vue'
import TrackGroupList from '@/components/library/TrackGroupList.vue'
import EqualizerPanel from '@/components/player/EqualizerPanel.vue'
import NowPlayingStage from '@/components/player/NowPlayingStage.vue'
import VisualizationControls from '@/components/player/VisualizationControls.vue'
import FullscreenControls from '@/components/player/FullscreenControls.vue'
import { aforceModes } from '@/visualization/modules/aforce/modes'
import { aforceColorSchemes } from '@/visualization/modules/aforce/schemes'
import { defaultVisualizationSettings, type VisualizationSettings } from '@/visualization/settings'
import AutoplayList from '@/components/player/AutoplayList.vue'
import CompactPlayer from '@/components/player/CompactPlayer.vue'
import PlayQueue from '@/components/player/PlayQueue.vue'
import QueuePane from '@/components/player/QueuePane.vue'
import PlaylistTrackList, {
    type PlaylistTrackRow,
} from '@/components/playlists/PlaylistTrackList.vue'
import SmartPlaylistRuleRow from '@/components/playlists/SmartPlaylistRuleRow.vue'
import { newRule } from '@/playlists/smartRules'
import PinPad from '@/components/profiles/PinPad.vue'
import ApiKeyList from '@/components/profiles/ApiKeyList.vue'
import ApiKeyPermissionFields from '@/components/profiles/ApiKeyPermissionFields.vue'
import AvatarCropper from '@/components/profiles/AvatarCropper.vue'
import AvatarPresetPicker from '@/components/profiles/AvatarPresetPicker.vue'
import ProfileAvatar from '@/components/profiles/ProfileAvatar.vue'
import ProfileSelect from '@/components/profiles/ProfileSelect.vue'
import ProfileSummary from '@/components/profiles/ProfileSummary.vue'
import KnownDeviceList from '@/components/profiles/KnownDeviceList.vue'
import DeviceThemeList from '@/components/profiles/DeviceThemeList.vue'
import ScrobbleList from '@/components/profiles/ScrobbleList.vue'
import ServiceKeyItem from '@/components/services/ServiceKeyItem.vue'
import StreamingList from '@/components/streaming/StreamingList.vue'
import StreamingRemote from '@/components/streaming/StreamingRemote.vue'
import StreamingTransport from '@/components/streaming/StreamingTransport.vue'
import type { StreamingNowPlaying, StreamingRow } from '@/streaming/presentation'
import RecapExport from '@/components/recaps/RecapExport.vue'
import RecapNav from '@/components/recaps/RecapNav.vue'
import RecapPeriodPicker from '@/components/recaps/RecapPeriodPicker.vue'
import RecapShareList from '@/components/recaps/RecapShareList.vue'
import RecapStory from '@/components/recaps/RecapStory.vue'
import RecapStorySlide from '@/components/recaps/RecapStorySlide.vue'
import StatisticsChart from '@/components/recaps/StatisticsChart.vue'
import StatisticsTable from '@/components/recaps/StatisticsTable.vue'
import type { RecapSlide } from '@/recaps/slides'
import ReviewActions from '@/components/review/ReviewActions.vue'
import ReviewBatchEditor from '@/components/review/ReviewBatchEditor.vue'
import ProtectedFileList from '@/components/review/ProtectedFileList.vue'
import ReviewBulkBar from '@/components/review/ReviewBulkBar.vue'
import ReviewFilters from '@/components/review/ReviewFilters.vue'
import ReviewInboxButton from '@/components/review/ReviewInboxButton.vue'
import ReviewList from '@/components/review/ReviewList.vue'
import WantedTrackFilters from '@/components/wanted/WantedTrackFilters.vue'
import WantedTrackList from '@/components/wanted/WantedTrackList.vue'
import PlaylistImportMapping from '@/components/playlists/PlaylistImportMapping.vue'
import PlaylistImportPlaylists from '@/components/playlists/PlaylistImportPlaylists.vue'
import PlaylistImportResults from '@/components/playlists/PlaylistImportResults.vue'
import PlaylistImportSource from '@/components/playlists/PlaylistImportSource.vue'
import ServicePlaylistList from '@/components/playlists/ServicePlaylistList.vue'
import ReviewNav from '@/components/review/ReviewNav.vue'
import type { ProfileTileData } from '@/components/profiles/ProfileTile.vue'
import AppBottomNav from '@/components/shell/AppBottomNav.vue'
import AppHeader from '@/components/shell/AppHeader.vue'
import AppSidebar from '@/components/shell/AppSidebar.vue'
import AppToolbar from '@/components/shell/AppToolbar.vue'
import AppTransport from '@/components/shell/AppTransport.vue'
import type { TransportDevices, TransportState } from '@/components/shell/transport'
import type { DeviceEntry } from '@/devices/presentation'
import { useFormat } from '@/composables/useFormat'
import { setLocale } from '@/i18n'
import { languageName, supportedLocales } from '@/i18n/locales'
import type { ArtistEntry } from '@/library/artists'
import { groupTracksByListGroup } from '@/library/grouping'
import { sortItemId, sortLabelKey, sortOptions } from '@/library/sorting'
import { libraryTree, mainNavigation, type NavigationTreeNode } from '@/navigation/libraryTree'
import {
    fallbackEqualizerBands,
    fallbackMaxGainDb,
    fallbackMinGainDb,
    flatCurve,
} from '@/player/equalizer'
import { stageViewOf } from '@/player/videoSync'
import { initialCrop, type AvatarCrop } from '@/profiles/avatarCrop'
import { profileColorOptions } from '@/profiles/presentation'
import type { ReviewFilter } from '@/review/inbox'
import type { LibraryIssueFilter } from '@/admin/libraryIssues'
import { useReviewStore } from '@/stores/review'
import { iconSlotNames, iconSlots } from '@/themes/iconSlots'
import { parts } from '@/themes/parts'
import ThemePicker from '@/components/themes/ThemePicker.vue'
import { applyTheme, themeById, themes, type ThemeVariant } from '@/themes/themes'
import NotFoundView from '@/views/NotFoundView.vue'
import NowPlayingView from '@/views/NowPlayingView.vue'
import PlaylistsView from '@/views/PlaylistsView.vue'
import {
    sampleFileSelection,
    sampleFileSummaries,
    sampleLibraryIssues,
    sampleLibraryIssueSummary,
    sampleFiles,
    sampleLyrics,
    sampleLyricsMatches,
    sampleLyricsPosition,
    sampleOtherVersionLyrics,
    sampleVideoDiagnostics,
    sampleOnlineCurrent,
    sampleOnlineMatches,
    sampleOrganizeItems,
    sampleAutoOrganizeQueue,
    sampleOrganizeOperations,
    sampleOwnAlbums,
    sampleRunningOperation,
    sampleTemplatePaths,
    sampleOverviewGroups,
    sampleLetterGroups,
    sampleTileGroups,
    sampleTiles,
    sampleImportedPlaylists,
    sampleServicePlaylists,
    sampleImportMapping,
    sampleImportPresets,
    sampleImportPlaylists,
    sampleTrackMetadataBatch,
    sampleTrackReviews,
    sampleTracks,
    sampleWantedTracks,
    sample,
} from './samples'

const i18n = useI18n({ useScope: 'global' })
const { t } = i18n

// Replaced pictures of the section cover-source: one kept, one shown now again.
const pictureVersionSamples = computed(() =>
    [
        { id: 'kept', name: 'cover.jpg', size: 184_220, at: Date.UTC(2026, 11, 1, 18, 5) },
        { id: 'current', name: 'Folder.png', size: 1_532_004, at: Date.UTC(2026, 10, 28, 9, 30) },
    ].map((sample) => ({
        id: sample.id,
        current: sample.id === 'current',
        date: formatDate(sample.at, i18n.locale.value, { dateStyle: 'medium', timeStyle: 'short' }),
        details: t('pictureVersions.details', {
            name: sample.name,
            size: formatFileSize(sample.size, i18n.locale.value),
        }),
    })),
)

// Replaced lyrics of a song: lyrics the server stored itself, one file kept with times and one
// plain file in use now again.
const lyricsVersionSamples = computed(() =>
    [
        {
            id: 'stored',
            origin: 'Database',
            name: 'Morning Light.lrc',
            size: 642,
            type: 'Static',
            at: Date.UTC(2026, 11, 9, 7, 5),
            preview: ['Typed in by hand', 'while the folder was read-only'],
        },
        {
            id: 'kept',
            origin: 'File',
            name: 'Morning Light.lrc',
            size: 2_314,
            type: 'LineSynchronized',
            at: Date.UTC(2026, 11, 6, 21, 40),
            preview: ['Morning light on the window', 'Coffee on the stove', 'Another day begins'],
        },
        {
            id: 'current',
            origin: 'File',
            name: 'Morning Light.lrc',
            size: 1_087,
            type: 'Static',
            at: Date.UTC(2026, 11, 2, 8, 15),
            preview: ['Written by hand on the train', 'Second line of my own'],
        },
    ].map((sample) => ({
        id: sample.id,
        current: sample.id === 'current',
        origin: sample.origin,
        type: sample.type,
        preview: sample.preview,
        date: formatDate(sample.at, i18n.locale.value, { dateStyle: 'medium', timeStyle: 'short' }),
        details: t('lyricsVersions.details', {
            name: sample.origin === 'Database' ? t('lyricsVersions.origins.database') : sample.name,
            size: formatFileSize(sample.size, i18n.locale.value),
            type: t(lyricsTypeKey(sample.type)),
        }),
    })),
)
const format = useFormat()

function switchLanguage(locale: string): void {
    setLocale(i18n, locale)
}

// Theme switch of the overview: shows every part in another theme and variant at once, without
// saving anything for a profile.
const devTheme = ref(document.documentElement.dataset.theme ?? themes[0].id)
const devVariant = ref<string>(document.documentElement.dataset.themeVariant ?? 'dark')
const devVariantOptions = computed(() =>
    themeById(devTheme.value).variants.map((variant) => ({
        value: variant,
        label: t(`settings.themeVariants.${variant}`),
    })),
)
const devThemeOptions = themes.map((theme) => ({ value: theme.id, label: theme.name }))

function switchTheme(id: string, variant?: string): void {
    const theme = themeById(id)
    const shown = theme.variants.find((candidate) => candidate === variant) ?? theme.variants[0]
    devTheme.value = theme.id
    devVariant.value = shown
    applyTheme(theme.id, shown as ThemeVariant)
}

// Buttons, tabs and tree
const tabs = computed(() =>
    mainNavigation.map((item) => ({
        id: item.id,
        label: t(item.labelKey),
        icon: item.icon,
        to: item.to,
    })),
)

function toTreeNode(node: NavigationTreeNode): TreeNode {
    return {
        id: node.id,
        label: t(node.labelKey),
        icon: node.icon,
        to: node.to,
        disabled: node.disabled,
        children: node.children?.map(toTreeNode),
    }
}

const treeNodes = computed(() => libraryTree.map(toTreeNode))
const treeExpanded = ref<string[]>(['playlists', 'library'])
const treeCollapsed = ref<string[]>([])

// List, library and sliders and fields
const selectedTrack = ref<string | undefined>('sample-track-2')
const sampleGroups = computed(() => groupTracksByListGroup(sampleTracks(t)))
const sampleQueue = computed(() =>
    sampleTracks(t)
        .filter((track) => track.hasAudio)
        .map((track, index) => ({ key: `sample-${index}`, track })),
)
const sampleQueueIndex = ref(1)
/** Songs autoplay plays after the sample queue, among them one with a music video only. */
const sampleAutoplay = ref(
    sampleTracks(t)
        .slice()
        .reverse()
        .slice(0, 3)
        .map((track, index) => ({ key: `sample-autoplay-${index}`, track })),
)
/** The next songs of a radio, each with why the radio chose it. */
const sampleRadio = computed<AutoplayEntry[]>(() => {
    const reasons: RadioReason[] = ['SameArtist', 'CloseGenre', 'NoCloserSongs']
    return sampleTracks(t)
        .slice(0, 3)
        .map((track, index) => ({ key: `sample-radio-${index}`, track, reason: reasons[index] }))
})
const sampleViewMode = ref<PlayerViewMode>('Video')
const sampleVideoTrack = computed(() => sampleTracks(t).find((track) => track.hasVideo))
const sampleLyricsTrack = computed(() => sampleTracks(t).find((track) => !track.hasVideo))
const sampleLyricsMode = ref<PlayerViewMode>('Lyrics')
// The controls of the visualization, which the stage shows only while a visualization draws.
const sampleVisualization = ref<VisualizationSettings>({
    ...defaultVisualizationSettings,
    module: 'AForce',
})
const sampleVisualizationPresets = computed(() =>
    aforceModes.map((mode) => ({ id: mode.id, label: t(mode.labelKey) })),
)
const sampleVisualizationPreset = ref('rings')
const sampleVisualizationColorSchemes = computed(() =>
    aforceColorSchemes.map((scheme) => ({ id: scheme.id, label: t(scheme.labelKey) })),
)
const sampleVisualizationColorScheme = ref('aurora')
const sampleOtherLyrics = computed(() =>
    sampleLyricsTrack.value ? sampleOtherVersionLyrics(t, sampleLyricsTrack.value.id ?? '') : null,
)
const sampleTrackLyrics = computed(() =>
    sampleLyricsTrack.value ? sampleLyrics(t, sampleLyricsTrack.value.id ?? '') : null,
)
const tiles = computed(() => sampleTiles(t))
const tileGroups = computed(() => sampleTileGroups(t))
/** The overview loads no pages. */
function loadNothing(): Promise<void> {
    return Promise.resolve()
}
// The list of a playlist also holds two wanted songs without file, one of them declined.
const playlistRows = computed<PlaylistTrackRow[]>(() => [
    ...sampleTracks(t).map((track, index) => ({ id: `sample-entry-${index}`, track })),
    ...sampleWantedTracks(t).map((wanted) => ({
        id: `sample-entry-${wanted.id ?? ''}`,
        wanted: {
            id: wanted.id,
            title: wanted.title,
            artist: wanted.artist,
            album: wanted.album,
            durationMilliseconds: wanted.durationMilliseconds,
            declined: !!wanted.declinedAt,
        },
    })),
])
const importPlaylists = computed(() => sampleImportPlaylists(t))
const importChoices = ref(
    sampleImportPlaylists(t).map((playlist, index) => ({
        include: index === 0,
        name: playlist.name ?? '',
    })),
)
/** A file with a single playlist lists its songs at once. */
const singleImportPlaylists = computed(() => importPlaylists.value.slice(0, 1))
const singleImportChoices = ref([
    { include: true, name: t('placeholders.playlist', { number: 1 }) },
])
const importedPlaylists = computed(() => sampleImportedPlaylists(t))
const servicePlaylists = computed(() => sampleServicePlaylists(t))
const chosenServicePlaylists = new Set(['sample-service-2'])
const importMapping = computed(() => sampleImportMapping(t))
const importPresets = sampleImportPresets()
const wantedSamples = computed(() => sampleWantedTracks(t))
const wantedState = ref<WantedTrackState>('Wanted')
const wantedSort = ref<WantedTrackSort>('CreatedAt')
const wantedSearch = ref('')
const wantedPending = new Set(['sample-wanted-declined'])
const smartRules = [
    { ...newRule('Genre'), text: 'Rock' },
    {
        ...newRule('Year'),
        operator: 'Between' as const,
        number: '1990',
        numberTo: '1999',
    },
    newRule('Favorite'),
]
const files = sampleFiles()
const fileSummaries = computed(() => sampleFileSummaries(t))
const libraryIssues = computed(() => sampleLibraryIssues(t))
const libraryIssueSummary = sampleLibraryIssueSummary()
const ownAlbums = computed(() => sampleOwnAlbums(t))
const organizeOperations = computed(() => sampleOrganizeOperations(t))
const autoOrganizeQueue = computed(() => sampleAutoOrganizeQueue(t))
const organizeItems = computed(() => sampleOrganizeItems(t))
const organizePreview = computed(() => organizeOperations.value[3] ?? sampleRunningOperation())
const runningOperation = sampleRunningOperation()
const templatePaths = computed(() => sampleTemplatePaths(t))
const layoutTemplate = ref(templatePresets.folders)
const organizeFilter = ref<OrganizeItemFilter>('All')
const skipOrganizeConflicts = ref(false)
const ownAlbumTracks = computed(() => sampleTracks(t).slice(0, 4))
const pickerTracks = computed(() => sampleTracks(t))
const issueSearch = ref('')
const issueFilter = ref<LibraryIssueFilter>('all')
const issueSort = ref<LibraryIssueSort>('Path')
const fileSelection = sampleFileSelection()
const onlineMatches = computed(() => sampleOnlineMatches(t))
const onlineCurrent = computed(() => sampleOnlineCurrent(t))
const onlineSelected = ref<string | null>('sample-match-1')
const lyricsMatches = computed(() => sampleLyricsMatches(t))
const lyricsSelected = ref<number | null>(3)
const sampleLyricsText = ref('[00:12.00]Line 1\n[00:15.50]Line 2')
const onlineValues = computed(
    () =>
        onlineMatches.value.find((match) => match.key === onlineSelected.value)?.values ??
        onlineCurrent.value,
)
const onlineRows = computed(() =>
    compareRows(onlineTrackFields, onlineCurrent.value, onlineValues.value),
)
const onlineChosen = computed(() =>
    defaultSelection(onlineTrackFields, onlineCurrent.value, onlineValues.value),
)
const onlineUseCover = ref(true)
const fileSearch = ref('')
/** Releases of the picture search of a song: the chosen one, one more and one without a cover. */
const sampleReleasePictures = computed(() => [
    {
        id: 'release-1',
        title: t('placeholders.album', { number: 1 }),
        artist: t('placeholders.artist', { number: 1 }),
        detail: [format.year(2006), 'GB', 'CD'].join(' · '),
        state: 'selected',
        missing: false,
    },
    {
        id: 'release-2',
        title: t('placeholders.album', { number: 1 }),
        artist: t('placeholders.artist', { number: 1 }),
        detail: [format.year(2007), 'XW', 'Digital Media'].join(' · '),
        state: undefined,
        missing: false,
    },
    {
        id: 'release-3',
        title: t('placeholders.album', { number: 2 }),
        artist: t('placeholders.artist', { number: 1 }),
        detail: format.year(2010),
        state: 'missing',
        missing: true,
    },
])
/** The song segments of a song with a music video: an audio file and a video with an intro. */
const sampleSongSegments = computed(
    () =>
        [
            {
                kind: 'audio',
                icon: 'song-audio',
                titleKey: 'trackSongSegments.audio',
                state: 'sure',
                methodKey: 'trackSongSegments.methods.wholeFile',
                percent: 100,
                pieces: [{ start: 0, length: 1 }],
                playhead: null,
                start: '',
                summary: t('trackSongSegments.summary', {
                    start: format.number(0, { minimumFractionDigits: 1 }),
                    end: format.number(214.6, { minimumFractionDigits: 1 }),
                    duration: format.number(214.6, { minimumFractionDigits: 1 }),
                }),
            },
            {
                kind: 'video',
                icon: 'song-video',
                titleKey: 'trackSongSegments.video',
                state: 'unsure',
                methodKey: 'trackSongSegments.methods.alignment',
                percent: 54,
                pieces: [
                    { start: 0.12, length: 0.5 },
                    { start: 0.66, length: 0.24 },
                ],
                playhead: 0.14,
                start: '31.4',
                summary: t('trackSongSegments.summary', {
                    start: format.number(31.4, { minimumFractionDigits: 1 }),
                    end: format.number(241.3, { minimumFractionDigits: 1 }),
                    duration: format.number(262, { minimumFractionDigits: 1 }),
                }),
            },
        ] as const,
)
const fileFilter = ref<FileSelectionFilter>('Choices')
const fileSort = ref<FileSelectionSort>('Path')
const reviewSamples = computed(() => sampleTrackReviews(t))
const reviewFilter = ref<ReviewFilter>('missing')
const reviewSort = ref<TrackReviewSort>('FirstSeenAt')
const reviewSearch = ref('')
const reviewSelected = new Set(['sample-review-missing'])
const reviewBatch = computed(() => sampleTrackMetadataBatch(t))
const reviewDone = new Set<string>()
// The badge of the review inbox shows a sample number; the overview never calls the API.
useReviewStore().unreviewedCount = 12
const sortSampleMenu = ref<InstanceType<typeof BaseContextMenu> | null>(null)
const sortSampleItems = computed<MenuItem[]>(() => [
    ...sortOptions('tracks', true).map((key) => ({
        id: sortItemId(key),
        label: t(sortLabelKey(key)),
        checked: key === 'Title',
    })),
    { id: 'separator', separator: true },
    { id: 'direction-asc', label: t('sort.ascending'), checked: true },
    { id: 'direction-desc', label: t('sort.descending'), checked: false },
])

function openSortSample(event: MouseEvent): void {
    const rect = (event.currentTarget as HTMLElement).getBoundingClientRect()
    void sortSampleMenu.value?.openAt(rect.left, rect.bottom + 4)
}

/** A picture of the theme stands in for a cover from the server. */
const sampleCover = '/themes/midnight/images/cover-placeholder.svg'

/** Credit of an online artist picture, as the API delivers it. */
const sampleArtistCredit = {
    provider: 'Wikimedia' as const,
    author: 'Jane Doe',
    license: 'CC BY-SA 4.0',
    licenseUrl: 'https://creativecommons.org/licenses/by-sa/4.0/',
    sourceUrl: 'https://commons.wikimedia.org/wiki/File:Sample.jpg',
}
/** Artists of MusicBrainz with the name of an artist, for the dialog of an artist picture. */
const sampleArtistMatches = computed(() => [
    {
        musicBrainzArtistId: 'sample-mb-1',
        name: t('placeholders.artist', { number: 1 }),
        disambiguation: 'rock band',
        type: 'Group',
        country: 'DE',
        lifeSpanBegin: '1991',
        lifeSpanEnd: '2004',
        score: 100,
        isRemembered: true,
    },
    {
        musicBrainzArtistId: 'sample-mb-2',
        name: t('placeholders.artist', { number: 1 }),
        type: 'Person',
        country: 'GB',
        score: 72,
        isRemembered: false,
    },
])
const sampleArtistMatch = ref<string | null>('sample-mb-1')
const samplePictureSources = ['local', 'uploaded', 'online', 'albums'] as const
const samplePictureCandidates = [
    { id: 'c1', provider: 'Wikimedia', author: 'Jane Doe', license: 'CC BY-SA 4.0', size: true },
    { id: 'c2', provider: 'FanartTv', author: null, license: null, size: false },
] as const
/** Aliases of the alias editor (fixture): one entered by an admin, one from MusicBrainz. */
const sampleArtistAliases = [
    { name: 'Alecia Moore', source: 'admin' },
    { name: 'Pink', source: 'musicbrainz' },
] as const
const sliders = ref([0, 0.5, 1])

// Equalizer (fixture): on with the own curve, off without Web Audio
const equalizerGains = ref([4, 3, 2, 0.5, -1, -1.5, 0, 2, 3.5, 5])
const equalizerPreamp = ref(-2)
const equalizerOn = ref(true)
const disabledSlider = ref(0.3)
const textEmpty = ref('')
const textFilled = ref('')
const searchEmpty = ref('')
const searchFilled = ref('')
const textInvalid = ref('')
const yearSample = ref('2006')
const sampleArtist = (number: number) => t('placeholders.artist', { number })
const artistsSample = ref<ArtistEntry[]>([
    { name: sampleArtist(1), role: 'Main', id: 'artist-1' },
    { name: sampleArtist(2), role: 'Featured' },
])
const albumArtistsSample = ref<ArtistEntry[]>([
    { name: sampleArtist(1), role: 'Main', id: 'artist-1' },
])
/** The suggestions of the token input for a typed text: two artists of the library and the text. */
const artistPreview = computed(() => ({
    text: sampleArtist(3).slice(0, -2),
    matches: sample<Artist[]>([
        { id: 'artist-3', name: sampleArtist(3) },
        { id: 'artist-4', name: sampleArtist(4) },
    ]),
}))
const numberSample = ref('1')
const selected = ref('one')
const selectOptions = computed(() => [
    { value: 'one', label: t('dev.samples.optionOne') },
    { value: 'two', label: t('dev.samples.optionTwo') },
])
/** Genres of the chips of the home page (genre-chips). */
const sampleGenres = [1, 2, 3].map((number) =>
    sample<Genre>({ name: t('placeholders.genre', { number }), trackCount: 4 - number }),
)
/** Moods of the chips of the home page (mood-chips). */
const sampleMoods = [1, 2].map((number) =>
    sample<Mood>({ name: t('placeholders.mood', { number }), trackCount: 3 - number }),
)
/** Radios of the home page (radio-stations): genres, moods and artists. */
const sampleRadioStations = {
    genres: sampleGenres.map((genre, index) => ({
        kind: 'Genre' as const,
        id: `genre-${index}`,
        name: genre.name,
        trackCount: genre.trackCount,
    })),
    moods: sampleMoods.map((mood, index) => ({
        kind: 'Mood' as const,
        id: `mood-${index}`,
        name: mood.name,
        trackCount: mood.trackCount,
    })),
    artists: [1, 2].map((number) => ({
        kind: 'Artist' as const,
        id: `artist-${number}`,
        name: t('placeholders.artist', { number }),
        trackCount: 3 - number,
    })),
}
textFilled.value = t('dev.samples.textValue')
searchFilled.value = t('dev.samples.searchValue')

// Dialog and context menu
const dialogOpen = ref(false)
const shortcutsOpen = ref(false)
// The overview of the groups of a long list of songs and of artists by letter (quick jump).
const groupOverviewOpen = ref(false)
const letterOverviewOpen = ref(false)
const overviewGroups = computed(() => sampleOverviewGroups(t))
const letterGroups = sampleLetterGroups()
const menu = ref<InstanceType<typeof BaseContextMenu> | null>(null)
const menuItems = computed<MenuItem[]>(() => [
    { id: 'edit', label: t('actions.edit'), icon: 'edit' },
    { id: 'delete', label: t('actions.delete'), icon: 'delete' },
    { id: 'separator-1', separator: true },
    { id: 'add', label: t('actions.add'), icon: 'add' },
    { id: 'settings', label: t('actions.settings'), icon: 'settings' },
    { id: 'profile', label: t('actions.profile'), icon: 'profile', disabled: true },
    {
        id: 'rate',
        label: t('contextMenu.rate'),
        icon: 'rate',
        children: [
            { id: 'rate-0', label: t('contextMenu.rating.none'), checked: false },
            { id: 'rate-3', label: t('contextMenu.rating.three'), checked: true },
            { id: 'rate-5', label: t('contextMenu.rating.five'), checked: false },
        ],
    },
    { id: 'separator-2', separator: true },
    { id: 'view-video', label: t('actions.showVideo'), icon: 'view-video' },
    { id: 'view-visualization', label: t('actions.showVisualization'), icon: 'view-visualization' },
    { id: 'view-cover', label: t('actions.showCover'), icon: 'view-cover' },
])

function openMenuAtElement(event: MouseEvent): void {
    const rect = (event.currentTarget as HTMLElement).getBoundingClientRect()
    void menu.value?.openAt(rect.left, rect.bottom + 4)
}

function openMenuAtPointer(event: MouseEvent): void {
    void menu.value?.openAt(event.clientX, event.clientY)
}

// Transport in all states (fixtures)
const idle: TransportState = {
    playback: 'idle',
    position: 0,
    duration: 0,
    shuffle: false,
    repeat: 'off',
    volume: 0.8,
    muted: false,
}
const track = computed(() => ({
    trackId: 'dev-track',
    title: t('placeholders.track', { number: 1 }),
    artist: t('placeholders.artist', { number: 1 }),
    position: 65,
    duration: 225,
}))
const transports = computed(() => [
    { id: 'idle', label: t('dev.transportStates.idle'), state: idle, expanded: false },
    {
        id: 'playing',
        label: t('dev.transportStates.playing'),
        state: { ...idle, ...track.value, playback: 'playing' as const },
        expanded: false,
    },
    {
        id: 'paused',
        label: t('dev.transportStates.paused'),
        state: { ...idle, ...track.value, playback: 'paused' as const },
        expanded: false,
    },
    {
        id: 'shuffle',
        label: t('dev.transportStates.shuffle'),
        state: { ...idle, ...track.value, playback: 'playing' as const, shuffle: true },
        expanded: false,
    },
    {
        id: 'repeat-all',
        label: t('dev.transportStates.repeatAll'),
        state: { ...idle, ...track.value, playback: 'playing' as const, repeat: 'all' as const },
        expanded: false,
    },
    {
        id: 'repeat-one',
        label: t('dev.transportStates.repeatOne'),
        state: { ...idle, ...track.value, playback: 'playing' as const, repeat: 'one' as const },
        expanded: false,
    },
    {
        id: 'muted',
        label: t('dev.transportStates.muted'),
        state: { ...idle, ...track.value, playback: 'paused' as const, muted: true },
        expanded: false,
    },
    {
        id: 'loading',
        label: t('dev.transportStates.loading'),
        state: { ...idle, ...track.value, playback: 'playing' as const, loading: true },
        expanded: false,
    },
    {
        id: 'message',
        label: t('dev.transportStates.message'),
        state: {
            ...idle,
            ...track.value,
            playback: 'playing' as const,
            message: 'unsupported' as const,
        },
        expanded: false,
    },
    {
        id: 'resume',
        label: t('dev.transportStates.resume'),
        state: { ...idle, ...track.value, playback: 'paused' as const, position: 42 },
        expanded: false,
        resume: { device: t('dev.resumeDevice') },
    },
    {
        id: 'sleep-timer',
        label: t('dev.transportStates.sleepTimer'),
        state: {
            ...idle,
            ...track.value,
            playback: 'playing' as const,
            equalizer: true,
            sleepTimer: { mode: 'duration' as const, remaining: 754, fading: false },
        },
        expanded: false,
    },
    {
        id: 'crossfade',
        label: t('dev.transportStates.crossfade'),
        state: { ...idle, ...track.value, playback: 'playing' as const, crossfade: true },
        expanded: false,
    },
    {
        id: 'autoplay',
        label: t('dev.transportStates.autoplay'),
        state: { ...idle, ...track.value, playback: 'playing' as const, autoplay: true },
        expanded: false,
    },
    {
        id: 'casting',
        label: t('dev.transportStates.casting'),
        state: {
            ...idle,
            ...track.value,
            playback: 'playing' as const,
            effects: false,
            cast: {
                availability: 'available' as const,
                connection: 'connected' as const,
                technology: 'chromecast' as const,
                device: t('dev.castDevice'),
                devicesFound: true,
            },
        },
        expanded: false,
    },
    {
        id: 'remote',
        label: t('dev.transportStates.remote'),
        state: { ...idle, ...track.value, playback: 'playing' as const, effects: false },
        expanded: false,
    },
    {
        id: 'plain-audio',
        label: t('dev.transportStates.plainAudio'),
        state: {
            ...idle,
            ...track.value,
            playback: 'playing' as const,
            audioPath: 'plain' as const,
        },
        expanded: false,
    },
    {
        id: 'cast-insecure',
        label: t('dev.transportStates.castInsecure'),
        state: {
            ...idle,
            ...track.value,
            playback: 'paused' as const,
            cast: {
                availability: 'insecure' as const,
                connection: 'disconnected' as const,
                technology: 'chromecast' as const,
                device: null,
                devicesFound: false,
            },
        },
        expanded: false,
    },
    {
        id: 'expanded',
        label: t('dev.transportStates.expanded'),
        state: { ...idle, ...track.value, playback: 'playing' as const },
        expanded: true,
        stage: {
            mode: 'Cover' as const,
            view: 'cover' as const,
            hasVideo: true,
            casting: false,
        },
    },
    {
        id: 'expanded-video',
        label: t('dev.transportStates.expandedVideo'),
        state: { ...idle, ...track.value, playback: 'playing' as const },
        expanded: true,
        stage: {
            mode: 'Video' as const,
            view: 'video' as const,
            hasVideo: true,
            casting: false,
        },
    },
    {
        id: 'expanded-visualization',
        label: t('dev.transportStates.expandedVisualization'),
        state: { ...idle, ...track.value, playback: 'playing' as const },
        expanded: true,
        stage: {
            mode: 'Visualization' as const,
            view: 'visualization' as const,
            hasVideo: false,
            casting: false,
        },
    },
])

/** The devices of the profile in the transport samples: this phone plays, or the desktop does. */
function sampleDeviceEntries(remote: boolean): DeviceEntry[] {
    return [
        {
            id: 'living-room',
            name: t('dev.deviceSamples.desktop'),
            icon: 'device-desktop',
            tokens: remote ? 'active allowed online playing' : 'allowed online',
            status: remote ? 'playing' : 'available',
            selectable: true,
            active: remote,
            current: false,
        },
        {
            id: 'this',
            name: t('dev.deviceSamples.phone'),
            icon: 'device-phone',
            tokens: remote ? 'current allowed online' : 'active current allowed online playing',
            status: remote ? 'this-device' : 'playing',
            selectable: true,
            active: !remote,
            current: true,
        },
        {
            id: 'tablet',
            name: t('dev.deviceSamples.tablet'),
            icon: 'device-tablet',
            tokens: 'blocked online',
            status: 'remote-control-off',
            selectable: false,
            active: false,
            current: false,
        },
        {
            id: 'tv',
            name: t('dev.deviceSamples.tv'),
            icon: 'device-tv',
            tokens: 'allowed online',
            status: 'available',
            selectable: true,
            active: false,
            current: false,
        },
    ]
}

const localDevices = computed<TransportDevices>(() => ({
    role: 'local',
    connection: 'connected',
    entries: sampleDeviceEntries(false),
    playingOn: null,
    remoteControl: true,
    appleMobile: false,
    status: null,
    replaced: false,
}))

const remoteDevices = computed<TransportDevices>(() => ({
    role: 'remote',
    connection: 'connected',
    entries: sampleDeviceEntries(true),
    playingOn: t('dev.deviceSamples.desktop'),
    remoteControl: false,
    appleMobile: true,
    status: 'RemoteControlNotAllowed',
    replaced: false,
}))

/** The devices of the profile as the settings page lists them. */
const sampleKnownDevices = computed(() => [
    {
        id: 'this',
        name: t('dev.deviceSamples.phone'),
        reportedName: t('dev.deviceSamples.phone'),
        customName: null,
        type: 'Phone' as const,
        online: true,
        remoteControl: false,
        active: false,
        lastActiveAt: sampleTime,
        ownTheme: null,
    },
    {
        id: 'living-room',
        name: t('dev.deviceSamples.desktop'),
        reportedName: t('dev.resumeDevice'),
        customName: t('dev.deviceSamples.desktop'),
        type: 'Desktop' as const,
        online: true,
        remoteControl: true,
        active: true,
        lastActiveAt: sampleTime,
        ownTheme: null,
    },
    {
        id: 'tv',
        name: t('dev.deviceSamples.tv'),
        reportedName: t('dev.deviceSamples.tv'),
        customName: null,
        type: 'Tv' as const,
        online: false,
        remoteControl: false,
        active: false,
        lastActiveAt: sampleTime,
        ownTheme: null,
    },
])

/** The devices of the profile with a theme of their own, as the settings page lists them. */
const sampleThemedDevices = computed(() => [
    { ...sampleKnownDevices.value[0]!, ownTheme: { id: 'petal', appearance: 'Dark' as const } },
    {
        ...sampleKnownDevices.value[1]!,
        ownTheme: { id: 'pinstripe', appearance: 'System' as const },
    },
])

const libraryLocation = { name: 'library-section', params: { section: 'songs' } }

// Profiles (fixtures; the colors are part of the palette of the server)
const adminProfile = computed<ProfileTileData>(() => ({
    id: 'admin',
    name: t('dev.samples.adminName'),
    initials: t('dev.samples.adminInitials'),
    color: '#1f6fd6',
    isBuiltIn: true,
}))
const sampleProfiles = computed<ProfileTileData[]>(() => [
    {
        id: 'first',
        name: t('dev.samples.profileName'),
        initials: t('dev.samples.profileInitials'),
        color: '#2e7d32',
        isBuiltIn: false,
    },
    {
        id: 'second',
        name: t('dev.samples.secondProfileName'),
        initials: t('dev.samples.secondProfileInitials'),
        color: '#c2185b',
        isBuiltIn: false,
        hasPin: true,
    },
    adminProfile.value,
])
const firstProfile = computed(() => ({ ...sampleProfiles.value[0]!, role: 'Admin' as const }))
const samplePin = ref('12')
const samplePresets = ['bubble', 'leaf', 'drop', 'sun']
const samplePresetPictures = Object.fromEntries(samplePresets.map((id) => [id, sampleCover]))
const samplePreset = ref<string | null>('leaf')
const sampleCropPicture = { width: 600, height: 400 }
const sampleCrop = ref<AvatarCrop>(initialCrop(sampleCropPicture))
const color = ref<string | null>('#2e7d32')
const colorOptions = computed(() =>
    profileColorOptions.map((option) => ({ value: option.value, label: t(option.labelKey) })),
)
const sampleUsers = computed<UserListItem[]>(() =>
    sampleProfiles.value.map((profile, index) => ({
        ...profile,
        isAdmin: profile.isBuiltIn || index === 1,
        hasPin: !!profile.hasPin,
        canImportFiles: index === 2,
        createdAt: new Date(Date.UTC(2026, 10, 1 + index)).toISOString(),
        avatarVersion: null,
        avatarPresetId: null,
    })),
)

// Administration (fixtures of the scan and the jobs)
const checkboxOn = ref(true)
const checkboxOff = ref(false)
const sampleTime = new Date(Date.UTC(2026, 10, 11, 9, 30)).toISOString()
const sampleIssues: ScanIssue[] = [
    { path: 'Artist/Album/03 Broken.mp3', code: 'file.probe_failed' },
    { path: 'Artist/Album/04 Locked.flac', code: 'file.tags_unreadable' },
]
// Problems in several media folders name the folder of every entry.
const sampleSourceIssues: ScanIssue[] = [
    { path: '', code: 'source.not_found', sourceId: 'videos', sourceName: 'Music videos' },
    {
        path: 'Artist/Album/03 Broken.mp3',
        code: 'file.probe_failed',
        sourceId: 'media',
        sourceName: 'Media',
    },
]
const sampleSources = sample<MediaSource[]>([
    {
        id: 'media',
        name: 'Media',
        path: '/media',
        followsMediaPath: true,
        isActive: true,
        isAvailable: true,
        isWatched: true,
        trackCount: 1240,
        fileCount: 2610,
    },
    {
        id: 'videos',
        name: 'Music videos',
        path: '/media-videos',
        followsMediaPath: false,
        isActive: false,
        isAvailable: false,
        isWatched: false,
        trackCount: 86,
        fileCount: 172,
    },
])
const sampleSourceFilter = ref('')
const sampleSearchServices = ref<SearchServiceRow[]>([
    { key: 1, service: 'YouTube', name: '', urlTemplate: '', shown: true },
    { key: 2, service: 'Spotify', name: '', urlTemplate: '', shown: false },
    {
        key: 3,
        service: 'Custom',
        name: 'Record shop',
        urlTemplate: 'https://shop.example/search?q={query}',
        shown: true,
    },
])
const sampleSourceOptions = computed(() => [
    { value: '', label: t('library.sourceFilter.all') },
    ...sampleSources.map((source) => ({ value: source.id ?? '', label: source.name ?? '' })),
])
const sampleProcessing: Scan = {
    id: 'processing',
    status: 'Running',
    trigger: 'Manual',
    queuedAt: sampleTime,
    startedAt: sampleTime,
    progress: {
        phase: 'Processing',
        directoriesFound: 42,
        filesFound: 512,
        directoriesToProcess: 6,
        directoriesProcessed: 2,
        filesToRead: 40,
        filesRead: 17,
    },
    isPartial: false,
    issues: [],
}
const sampleDiscovering: Scan = {
    ...sampleProcessing,
    id: 'discovering',
    progress: { ...sampleProcessing.progress!, phase: 'Discovering' },
}
const sampleFinished: Scan = {
    id: 'finished',
    status: 'Succeeded',
    trigger: 'Schedule',
    queuedAt: sampleTime,
    startedAt: sampleTime,
    finishedAt: new Date(Date.parse(sampleTime) + 83_000).toISOString(),
    durationMilliseconds: 83_000,
    isPartial: false,
    statistics: {
        directoriesScanned: 42,
        directoriesChanged: 3,
        filesFound: 512,
        filesAdded: 12,
        filesUpdated: 3,
        filesRemoved: 1,
        filesUnchanged: 496,
        filesFailed: 2,
        tracksAdded: 6,
        tracksUpdated: 2,
        tracksRemoved: 1,
        tracksTotal: 230,
        albumsTotal: 21,
        artistsTotal: 14,
    },
    issues: sampleIssues,
}
const sampleHistory: Scan[] = [
    sampleFinished,
    {
        ...sampleFinished,
        id: 'partial',
        trigger: 'FileWatcher',
        isPartial: true,
        issues: [],
    },
    {
        id: 'failed',
        status: 'Failed',
        trigger: 'Manual',
        queuedAt: sampleTime,
        startedAt: sampleTime,
        finishedAt: sampleTime,
        durationMilliseconds: 120,
        errorCode: 'scan.media_folder_empty',
        isPartial: false,
        issues: [],
    },
    {
        id: 'interrupted',
        status: 'Interrupted',
        trigger: 'Schedule',
        queuedAt: sampleTime,
        isPartial: false,
        issues: [],
    },
]
const sampleIdleJob: Job[] = [
    {
        id: 'library-scan',
        state: 'Idle',
        intervalMinutes: 360,
        nextRunAt: new Date(Date.parse(sampleTime) + 6 * 3_600_000).toISOString(),
        lastRun: {
            id: 'last',
            jobId: 'library-scan',
            status: 'Succeeded',
            trigger: 'Schedule',
            queuedAt: sampleTime,
            startedAt: sampleTime,
            durationMilliseconds: 83_000,
        },
    },
]
const sampleRunningJob: Job[] = [
    {
        ...sampleIdleJob[0]!,
        state: 'Running',
        lastRun: { ...sampleIdleJob[0]!.lastRun!, status: 'Running', durationMilliseconds: null },
    },
]
const sampleSongAnalysisJob: Job[] = [{ id: 'song-analysis', state: 'Idle' }]

const sampleCoverJob: Job[] = [
    {
        id: 'cover-cache',
        state: 'Idle',
        lastRun: {
            id: 'covers',
            jobId: 'cover-cache',
            status: 'Failed',
            trigger: 'LibraryScan',
            queuedAt: sampleTime,
            startedAt: sampleTime,
            durationMilliseconds: 1_200,
            errorCode: 'cache.ffmpeg_unavailable',
        },
    },
]
const sampleBackupJob: Job = {
    id: 'database-backup',
    state: 'Idle',
    intervalMinutes: 1440,
    dailyAt: '03:00',
    timeZone: 'UTC',
    nextRunAt: new Date(Date.parse(sampleTime) + 12 * 3_600_000).toISOString(),
    lastRun: {
        id: 'backup',
        jobId: 'database-backup',
        status: 'Failed',
        trigger: 'Schedule',
        queuedAt: sampleTime,
        startedAt: sampleTime,
        durationMilliseconds: 4_000,
        errorCode: 'backup.pg_dump_unavailable',
    },
}
const sampleServiceKeys: ServiceKey[] = [
    {
        service: 'FanartTv',
        status: 'Failed',
        failure: 'Rejected',
        source: 'Settings',
        fields: [{ field: 'ApiKey', isSet: true, maxLength: 64 }],
        testedAt: '2026-11-30T10:00:00Z',
    },
    {
        service: 'LastFm',
        status: 'Working',
        source: 'Environment',
        fields: [
            { field: 'ApiKey', isSet: true, maxLength: 64, environmentVariable: 'LASTFM_API_KEY' },
            {
                field: 'SharedSecret',
                isSet: true,
                maxLength: 64,
                environmentVariable: 'LASTFM_SHARED_SECRET',
            },
        ],
    },
]
const sampleGuideValues = {
    'last-fm-callback': 'https://music.example/settings/scrobbling/last-fm',
    'spotify-redirect': 'https://music.example/settings/streaming/spotify',
    'youtube-redirect': 'https://music.example/settings/streaming/youtube',
}

const sampleStreamingNow: StreamingNowPlaying = {
    playback: 'playing',
    title: 'Glass Harbour',
    artist: 'Lumen Field, Ana Ray',
    album: 'Tidewater',
    position: 74,
    duration: 213,
    device: 'Kitchen speaker',
    volume: 0.6,
    externalUrl: 'https://music.example/track',
}
const sampleStreamingRows: StreamingRow[] = [
    {
        kind: 'playlist',
        id: 'p1',
        uri: 'spotify:playlist:p1',
        title: 'Sunday morning',
        detail: 'by Ana, 42 songs',
        playable: true,
    },
    {
        kind: 'track',
        id: 't1',
        uri: 'spotify:track:t1',
        title: 'Glass Harbour',
        detail: 'Lumen Field, Tidewater',
        playable: true,
        duration: 213,
    },
    {
        kind: 'track',
        id: 't2',
        uri: 'spotify:track:t2',
        title: 'Not available here',
        detail: 'Lumen Field',
        playable: false,
        duration: 180,
    },
]

const sampleScrobbleServices: ScrobblingService[] = [
    {
        service: 'LastFm',
        isAvailable: true,
        status: 'Connected',
        accountName: 'anna',
        connectedAt: sampleTime,
        lastScrobbledAt: sampleTime,
        queuedScrobbles: 2,
    },
    {
        service: 'ListenBrainz',
        isAvailable: true,
        status: 'AuthorizationFailed',
        queuedScrobbles: 5,
    },
]
const sampleRecapPeriod = ref<RecapPeriod>('Custom')
const sampleRecapRange = ref({ from: '2026-10-01', to: '2026-09-01' })
const sampleRecapBars = Array.from({ length: 12 }, (_, index) => ({
    key: String(index),
    label: String(index + 1),
    description: String(index + 1),
    ratio: [0.2, 0.5, 0.35, 1, 0.6, 0.4, 0.1, 0, 0.3, 0.7, 0.45, 0.25][index] ?? 0,
    peak: index === 3,
    labelled: index % 3 === 0,
}))
const sampleRecapSlides: RecapSlide[] = [
    { kind: 'intro', title: 'Lars', figure: 'Aurora', figureLabel: 'Aurora', caption: '2026' },
    {
        kind: 'top-artists',
        title: 'Aurora',
        items: [1, 2, 3].map((rank) => ({
            key: String(rank),
            rank,
            title: `Artist ${rank}`,
            subtitle: 'Pop',
            value: String(10 - rank),
            coverTrackId: null,
        })),
    },
    { kind: 'timeline', title: 'Aurora', bars: sampleRecapBars, caption: 'Aurora' },
    {
        kind: 'summary',
        title: 'Aurora',
        coverTrackId: null,
        facts: [
            { key: 'minutes', label: 'Minutes', value: '1,234' },
            { key: 'tracks', label: 'Songs', value: '56' },
        ],
    },
]
const sampleRecapShares: RecapShare[] = [
    {
        id: 'share-1',
        owner: { id: 'user-1', name: 'Ada' },
        isOwn: false,
        period: 'LastMonth',
        from: '2026-10-21',
        to: '2026-11-20',
        timeZone: 'Europe/Berlin',
        design: 'aurora',
        createdAt: new Date(Date.UTC(2026, 10, 20, 18)).toISOString(),
        updatedAt: new Date(Date.UTC(2026, 10, 20, 18)).toISOString(),
    },
]
const sampleStatisticsColumns = [
    { key: 'rank', label: '#', numeric: true },
    { key: 'title', label: 'Aurora' },
    { key: 'plays', label: '12', numeric: true },
]
const sampleStatisticsRows = [
    { key: 'a', cells: { rank: '1', title: 'First Song', plays: '12' } },
    { key: 'b', cells: { rank: '2', title: 'Second Song', plays: '7' } },
]

const sampleApiKeys: ApiKey[] = [
    {
        id: 'api-key-1',
        profile: { id: 'user-1', name: 'Anna' },
        name: 'Home Assistant',
        prefix: 'wmp_Ab12Cd34',
        permissions: ['ReadLibrary', 'ControlPlayback'],
        createdAt: sampleTime,
        lastUsedAt: sampleTime,
    },
    {
        id: 'api-key-2',
        profile: { id: 'admin', name: 'Admin' },
        name: 'n8n',
        prefix: 'wmp_Ef56Gh78',
        permissions: ['ReadLibrary', 'ManageCollection', 'Upload', 'Admin'],
        createdAt: sampleTime,
        lastUsedAt: null,
    },
]
const sampleApiKeyPermissions = ref<ApiKeyPermission[]>(['ReadLibrary'])

const sampleBackups: Backup[] = [
    {
        id: 'wavemp-20261116T030000Z-schedule',
        fileName: 'wavemp-20261116T030000Z-schedule.dump',
        createdAt: sampleTime,
        sizeBytes: 4_200_000,
        trigger: 'Schedule',
    },
    {
        id: 'wavemp-20261115T193000Z-manual',
        fileName: 'wavemp-20261115T193000Z-manual.dump',
        createdAt: sampleTime,
        sizeBytes: 4_150_000,
        trigger: 'Manual',
    },
    {
        id: 'wavemp-20261114T080000Z-migration',
        fileName: 'wavemp-20261114T080000Z-migration.dump',
        createdAt: sampleTime,
        sizeBytes: 4_100_000,
        trigger: 'Migration',
    },
]
const sampleBackupSummary: BackupSummary = { count: 3, totalSizeBytes: 12_450_000 }
const sampleTrashedFile = (
    id: string,
    originalPath: string,
    reason: TrashedFile['reason'],
): TrashedFile => ({
    id,
    sourceId: 'music',
    sourceName: 'Music',
    originalPath,
    fileName: originalPath.slice(originalPath.lastIndexOf('/') + 1),
    directoryPath: originalPath.includes('/')
        ? originalPath.slice(0, originalPath.lastIndexOf('/'))
        : '',
    sizeBytes: 182_000,
    reason,
    trashedAt: sampleTime,
    expiresAt: sampleTime,
})
const sampleTrashedFiles: TrashedFile[] = [
    sampleTrashedFile('replaced', 'Band/Album/cover.png', 'Replaced'),
    sampleTrashedFile('deleted', 'Band/Album/01 Song.mp3', 'Deleted'),
    sampleTrashedFile('unknown', 'Loose.flac', 'Unknown'),
]
const sampleProtectedFiles: ProtectedFile[] = [
    {
        id: 'protected-audio',
        sourceId: 'media',
        sourceName: 'Media',
        relativePath: 'Band/Album/01 Song.m4p',
        directoryPath: 'Band/Album',
        fileName: '01 Song.m4p',
        kind: 'Audio',
        sizeBytes: 4_200_000,
        firstSeenAt: sampleTime,
        title: 'Song',
        artist: 'Band',
        trackId: null,
        trackTitle: null,
    },
    {
        id: 'protected-video',
        sourceId: 'media',
        sourceName: 'Media',
        relativePath: 'Clip.m4v',
        directoryPath: '',
        fileName: 'Clip.m4v',
        kind: 'Video',
        sizeBytes: 48_000_000,
        firstSeenAt: sampleTime,
        title: null,
        artist: null,
        trackId: 'clip',
        trackTitle: 'Clip',
    },
]
const sampleTrackDeletion: TrackDeletion = {
    trackId: 'song',
    deletesSong: true,
    files: [
        { id: 'jpg', relativePath: 'Band/Album/01 Song.jpg', kind: 'Image', sizeBytes: 182_000 },
        { id: 'mp3', relativePath: 'Band/Album/01 Song.mp3', kind: 'Audio', sizeBytes: 8_400_000 },
    ],
    totalSizeBytes: 8_582_000,
    remainingFileCount: 0,
    playCount: 42,
    ratingCount: 2,
    playlistEntryCount: 3,
    favoriteCount: 1,
}
const sampleLibraryCleanup: LibraryCleanup = {
    categories: [
        {
            category: 'UnusedPictures',
            fileCount: 2,
            totalSizeBytes: 364_000,
            isPreselected: true,
            removals: ['Trash'],
        },
        {
            category: 'EmptyFolders',
            fileCount: 0,
            totalSizeBytes: 0,
            isPreselected: true,
            removals: ['Delete'],
        },
        {
            category: 'UnknownFiles',
            fileCount: 1,
            totalSizeBytes: 2_100_000,
            isPreselected: false,
            removals: ['Trash'],
        },
    ],
    fileCount: 3,
    totalSizeBytes: 2_464_000,
    checkedAt: sampleTime,
}
const sampleCleanupFiles: LibraryCleanupFile[] = [
    {
        path: 'Band/Album/folder.jpg',
        sourceId: 'source',
        sourceName: 'Music',
        sizeBytes: 182_000,
        modifiedAt: sampleTime,
        removal: 'Trash',
    },
]
const sampleCleanupResult: LibraryCleanupResult = {
    categories: [
        { category: 'UnusedPictures', removedCount: 1, removedSizeBytes: 182_000, failedCount: 1 },
        { category: 'Cache', removedCount: 40, removedSizeBytes: 9_000_000, failedCount: 0 },
    ],
    removedCount: 41,
    removedSizeBytes: 9_182_000,
    failedCount: 1,
}
const sampleMergeFile = (
    id: string,
    trackId: string,
    relativePath: string,
    kind: TrackMergeFile['kind'],
    action: TrackMergeFile['action'],
    changes: Partial<TrackMergeFile> = {},
): TrackMergeFile => ({
    id,
    trackId,
    kind,
    relativePath,
    action,
    newRelativePath:
        action === 'Trash'
            ? null
            : `Band/Videos/Song (Official Video).${relativePath.split('.').pop()}`,
    sizeBytes: 8_400_000,
    tagCount: 6,
    ...changes,
})
const sampleTrackMerge: TrackMerge = {
    trackId: 'video',
    kind: 'AudioAndVideo',
    tracks: [
        { trackId: 'video', title: 'Song', artistName: 'Band', stays: true },
        { trackId: 'audio', title: 'Song', artistName: 'Band', stays: false },
        { trackId: 'copy', title: 'Song', artistName: 'Band', stays: false },
    ],
    directoryPath: 'Band/Videos',
    baseName: 'Song (Official Video)',
    files: [
        sampleMergeFile('mkv', 'video', 'Band/Videos/Song (Official Video).mkv', 'Video', 'Keep', {
            width: 1920,
            height: 1080,
            bitrate: 4_000_000,
        }),
        sampleMergeFile('flac', 'audio', 'Band/Album/01 Song.flac', 'Audio', 'Move', {
            bitrate: 900_000,
            durationMilliseconds: 215_000,
        }),
        sampleMergeFile('jpg', 'audio', 'Band/Album/01 Song.jpg', 'Image', 'Move'),
        sampleMergeFile('mp3', 'copy', 'Loose/Song.mp3', 'Audio', 'Trash', {
            bitrate: 128_000,
            durationMilliseconds: 214_000,
            tagCount: 2,
        }),
    ],
    audioFileId: 'flac',
    videoFileId: 'mkv',
    proposedAudioFileId: 'flac',
    proposedVideoFileId: 'mkv',
    movedPlayCount: 42,
    movedRatingCount: 2,
    movedPlaylistEntryCount: 3,
    movedFavoriteCount: 1,
}
const sampleTrackDuplicates: TrackDuplicate[] = [
    {
        trackId: 'video',
        title: 'Song',
        artistName: 'Band',
        albumTitle: 'Album',
        durationMilliseconds: 216_000,
        hasAudio: false,
        hasVideo: true,
        directoryPath: 'Band/Videos',
        baseName: 'Song (Official Video)',
        mergeKind: 'AudioAndVideo',
    },
    {
        trackId: 'copy',
        title: 'Song',
        artistName: 'Band',
        durationMilliseconds: 214_000,
        hasAudio: true,
        hasVideo: false,
        directoryPath: 'Loose',
        baseName: 'Song',
        mergeKind: 'SameKind',
    },
]
const sampleTrackDistinctions: TrackDistinction[] = [
    {
        trackId: 'live',
        title: 'Song (Live)',
        artistName: 'Band',
        durationMilliseconds: 260_000,
        hasAudio: true,
        hasVideo: true,
        origin: 'Dismissed',
        markedAt: sampleTime,
    },
]
const sampleSplitFiles: TrackSplitFile[] = [
    {
        id: 'flac',
        kind: 'Audio',
        relativePath: 'Band/Album/01 Song.flac',
        movesToNewTrack: false,
        newRelativePath: 'Band/Album/01 Song.flac',
        sizeBytes: 31_000_000,
    },
    {
        id: 'mkv',
        kind: 'Video',
        relativePath: 'Band/Album/01 Song.mkv',
        movesToNewTrack: true,
        newRelativePath: 'Band/Album/01 Song (Video).mkv',
        sizeBytes: 120_000_000,
    },
]
const sampleSplitChosen: ReadonlySet<string> = new Set(['mkv'])
const sampleTrashSummary: TrashSummary = { count: 3, totalSizeBytes: 546_000, retentionDays: 30 }
const sampleImportFolder: ImportFolderStatus = {
    path: '/import',
    state: 'Watching',
    fileEvents: true,
    waitingCount: 2,
    failedCount: 1,
    lastCheckedAt: '2026-11-15T19:30:00Z',
}
const sampleImport = (id: string, fileName: string, changes: Partial<Import>): Import => ({
    id,
    origin: 'Upload',
    fileName,
    kind: fileName.endsWith('.mkv') ? 'Video' : 'Audio',
    sizeBytes: 38_000_000,
    receivedBytes: 38_000_000,
    status: 'Imported',
    createdAt: sampleTime,
    updatedAt: sampleTime,
    ...changes,
})
const sampleImports: Import[] = [
    sampleImport('uploading', 'Concert.mkv', { receivedBytes: 14_000_000, status: 'Uploading' }),
    sampleImport('processing', 'Song.flac', { status: 'Processing', stage: 'Moving' }),
    sampleImport('imported', 'upload.mp3', {
        targetPath: 'Band/Album/03 Song.mp3',
        trackId: 'track',
        duplicateTrackId: 'other',
        lookup: { status: 'Matched', score: 92 },
    }),
    sampleImport('rejected', 'Bought.m4a', { status: 'Rejected', errorCode: 'protected' }),
]
const sampleThemeFile = (hash: string, extension: string, id = 'aurora') =>
    `/api/v1/themes/${id}/files/${hash.repeat(32)}.${extension}`
const sampleThemes: Theme[] = [
    {
        id: 'aurora',
        name: 'Aurora',
        author: 'WaveMP',
        version: '1.2.0',
        themeApi: 5,
        variants: ['Light', 'Dark'],
        stylesheetUrl: sampleThemeFile('a', 'css'),
        previews: [
            { variant: 'Light', url: sampleThemeFile('b', 'png') },
            { variant: 'Dark', url: sampleThemeFile('c', 'png') },
        ],
        sizeBytes: 182_000,
        installedAt: sampleTime,
        status: 'Current',
        problems: [],
    },
    {
        id: 'borealis',
        name: 'Borealis',
        author: 'WaveMP',
        version: '0.9.0',
        themeApi: 5,
        variants: ['Dark'],
        stylesheetUrl: sampleThemeFile('d', 'css', 'borealis'),
        previews: [{ variant: 'Dark', url: sampleThemeFile('e', 'png', 'borealis') }],
        sizeBytes: 96_000,
        installedAt: sampleTime,
        status: 'Outdated',
        problems: [
            {
                code: 'manifest.unsupported_api_version',
                path: 'manifest.json',
                field: 'themeApi',
                min: 5,
                max: 7,
            },
            { code: 'css.layer', path: 'theme.css', line: 48 },
        ],
    },
    {
        id: 'corona',
        name: 'Corona',
        author: 'WaveMP',
        version: '0.4.0',
        themeApi: 5,
        variants: ['Light'],
        stylesheetUrl: sampleThemeFile('f', 'css', 'corona'),
        previews: [{ variant: 'Light', url: sampleThemeFile('0', 'png', 'corona') }],
        sizeBytes: 64_000,
        installedAt: sampleTime,
        status: 'Blocked',
        problems: [
            { code: 'svg.not_cleaned', path: 'images/play.svg' },
            { code: 'css.at_rule_not_allowed', path: 'theme.css', line: 48 },
        ],
    },
]
const sampleThemeErrors: ThemePackageError[] = [
    { code: 'css.external_url', path: 'theme.css', line: 12 },
    { code: 'svg.script', path: 'images/play.svg' },
    {
        code: 'manifest.unsupported_api_version',
        path: 'manifest.json',
        field: 'themeApi',
        min: 5,
        max: 5,
    },
    { code: 'package.too_large', max: 33_554_432 },
]
const sampleCacheUsage: CacheUsage = {
    isAvailable: true,
    sizeBytes: 1_240_000_000,
    entryCount: 5_321,
    maxSizeBytes: 2_000_000_000,
    covers: { sizeBytes: 1_240_000_000, entryCount: 5_321 },
    transcodes: { sizeBytes: 0, entryCount: 0 },
    artistLookups: { sizeBytes: 0, entryCount: 0 },
}
const sampleLyricsLookups: LyricsLookupSummary = {
    notFoundCount: 128,
    instrumentalCount: 14,
    lookUpAgainAfterMinutes: 43_200,
}
const sampleTranscodingStatus: TranscodingStatus = {
    available: true,
    ffmpegAvailable: true,
    cacheAvailable: true,
    runningJobs: 1,
    maxParallelJobs: 2,
    hardware: {
        state: 'Unavailable',
        accelerator: 'None',
        reason: 'no_device',
        detectedAt: sampleTime,
    },
}
const sampleTranscodeJobs = computed<TranscodeJob[]>(() => {
    const track = sampleTracks(t).find((item) => item.hasVideo)
    return sample<TranscodeJob[]>([
        {
            id: 'sample-transcode',
            trackId: track?.id,
            track,
            media: 'Video',
            accelerator: 'None',
            startSegment: 0,
            completedSegments: 12,
            segmentCount: 40,
            startedAt: sampleTime,
            lastAccessAt: sampleTime,
            speed: 0.7,
            slowerThanRealTime: true,
        },
        {
            id: 'sample-transcode-fast',
            trackId: track?.id,
            track,
            media: 'Audio',
            accelerator: 'None',
            startSegment: 0,
            completedSegments: 30,
            segmentCount: 40,
            startedAt: sampleTime,
            lastAccessAt: sampleTime,
            speed: 6.2,
            slowerThanRealTime: false,
        },
    ])
})
</script>

<template>
    <div data-part="dev-components">
        <header data-part="dev-header">
            <h1 data-part="dev-title">{{ t('dev.title') }}</h1>
            <p data-part="dev-intro">{{ t('dev.intro') }}</p>
            <div data-part="dev-language" role="group" :aria-label="t('dev.language')">
                <BaseButton
                    v-for="locale in supportedLocales"
                    :key="locale"
                    :label="languageName(locale)"
                    :pressed="i18n.locale.value === locale"
                    @click="switchLanguage(locale)"
                />
            </div>
            <div data-part="dev-theme">
                <BaseSegmentedControl
                    :model-value="devTheme"
                    item="dev-theme"
                    :label="t('dev.theme')"
                    :options="devThemeOptions"
                    @update:model-value="switchTheme($event, devVariant)"
                />
                <BaseSegmentedControl
                    :model-value="devVariant"
                    item="dev-theme-variant"
                    :label="t('dev.themeVariant')"
                    :options="devVariantOptions"
                    :disabled="devVariantOptions.length < 2"
                    @update:model-value="switchTheme(devTheme, $event)"
                />
            </div>
        </header>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.buttons') }}</h2>
            <div data-part="dev-samples">
                <BaseButton :label="t('dev.samples.button')" />
                <BaseButton variant="primary" icon="add" :label="t('dev.samples.primary')" />
                <BaseButton :label="t('dev.samples.disabled')" disabled />
                <BaseButton :label="t('dev.samples.pressed')" :pressed="true" />
                <BaseButton variant="icon" icon="settings" :label="t('actions.settings')" />
                <BaseButton variant="icon" icon="edit" :label="t('actions.edit')" :pressed="true" />
                <BaseButton
                    variant="icon"
                    icon="view-details"
                    dropdown
                    :label="t('toolbar.view')"
                />
            </div>
            <div data-part="dev-samples" data-tone="dark">
                <BaseRoundButton icon="back" :label="t('nav.back')" />
                <BaseRoundButton icon="forward" :label="t('nav.forward')" :pressed="true" />
                <BaseRoundButton icon="back" :label="t('dev.samples.disabled')" disabled />
                <BaseButton part="btn-play" variant="round" icon="play" :label="t('player.play')" />
                <BaseButton
                    part="btn-play"
                    variant="round"
                    icon="pause"
                    :label="t('player.pause')"
                    state="playing"
                />
                <BaseButton
                    part="btn-play"
                    variant="round"
                    icon="play"
                    :label="t('dev.samples.disabled')"
                    disabled
                />
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.tabs') }}</h2>
            <div data-part="dev-samples" data-tone="dark">
                <BaseTabs :items="tabs" :label="t('nav.main')" active="library" />
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.tree') }}</h2>
            <div data-part="dev-samples">
                <div data-part="dev-sample">
                    <BaseTree
                        v-model:expanded="treeExpanded"
                        :nodes="treeNodes"
                        :label="t('sidebar.label')"
                        active="songs"
                    />
                </div>
                <div data-part="dev-sample">
                    <BaseTree
                        v-model:expanded="treeCollapsed"
                        :nodes="treeNodes"
                        :label="t('sidebar.label')"
                    />
                </div>
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.list') }}</h2>
            <p data-part="placeholder-notice" data-state="placeholder" role="note">
                <BaseIcon name="info" />
                <span data-part="label">{{ t('library.placeholderNotice') }}</span>
            </p>
            <TrackGroupList
                v-model:selected="selectedTrack"
                :groups="sampleGroups"
                :label="t('library.songs')"
                state="placeholder"
                group-jump
                @group-jump="groupOverviewOpen = true"
            />
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.library') }}</h2>
            <div data-part="view" data-view="library" data-section="albums">
                <TileList :tiles="tiles" :label="t('library.albums')" />
                <LoadMore />
                <LoadMore loading />
            </div>
            <div data-part="view" data-view="library" data-section="artists">
                <LoadPrevious :load="loadNothing" anchor="[data-part='tile-item']" />
                <LoadPrevious :load="loadNothing" loading anchor="[data-part='tile-item']" />
                <TileGroupList
                    :groups="tileGroups"
                    :label="t('library.artists')"
                    group-jump
                    @group-jump="letterOverviewOpen = true"
                />
            </div>
            <div data-part="view" data-view="library-album">
                <DetailHeader
                    :title="t('placeholders.album', { number: 1 })"
                    :back="{ name: 'library-section', params: { section: 'albums' } }"
                >
                    <template #media>
                        <BaseCover :src="sampleCover" />
                    </template>
                    <MetaItem field="artist" :label="t('list.artist')">
                        <BaseLink
                            :to="{ name: 'library-artist', params: { id: 'sample-artist-1' } }"
                        >
                            {{ t('placeholders.artist', { number: 1 }) }}
                        </BaseLink>
                    </MetaItem>
                    <MetaItem field="year" :label="t('list.year')">{{
                        format.year(2006)
                    }}</MetaItem>
                    <MetaItem field="tracks" :label="t('list.songs')">{{
                        format.number(4)
                    }}</MetaItem>
                    <template #actions>
                        <BaseButton
                            data-item="edit-metadata"
                            icon="edit"
                            :label="t('trackMetadata.edit')"
                        />
                    </template>
                </DetailHeader>
                <section data-part="section" data-item="files">
                    <h2 data-part="section-title">{{ t('track.filesTitle') }}</h2>
                    <TrackFileList :files="files" :label="t('files.label')" />
                    <TrackFileList :files="files" :label="t('files.label')" deletable />
                </section>
                <section data-part="section" data-item="cover-source" data-owner="track">
                    <h3 data-part="section-title">{{ t('coverSource.title') }}</h3>
                    <p data-part="form-note" data-item="cover-source-hint">
                        {{ t('coverSource.hintTrack') }}
                    </p>
                    <div data-part="cover-current-list">
                        <figure data-part="cover-current" data-shown="album" data-own="embedded">
                            <BaseCover :src="sampleCover" />
                            <figcaption data-part="label">
                                {{ t('coverSource.shown.album') }}
                            </figcaption>
                        </figure>
                        <figure data-part="cover-own">
                            <BaseCover :src="sampleCover" />
                            <figcaption data-part="label">
                                {{ t('coverSource.own.embedded') }}
                            </figcaption>
                        </figure>
                    </div>
                    <div data-part="image-source" data-state="idle" role="group">
                        <figure data-part="cover-source" data-state="chosen-release">
                            <figcaption data-part="label">
                                {{ t('coverSource.chosen.release') }}
                            </figcaption>
                        </figure>
                        <div data-part="view-actions">
                            <BaseButton
                                data-item="keep-embedded"
                                icon="change-cover"
                                :label="t('coverSource.keepEmbedded')"
                            />
                            <BaseButton
                                data-item="save-cover"
                                icon="change-cover"
                                :label="t('coverSource.save')"
                            />
                        </div>
                    </div>
                    <div
                        data-part="picture-search"
                        data-owner="track"
                        data-state="ready"
                        role="group"
                        aria-labelledby="dev-picture-search"
                    >
                        <h4 id="dev-picture-search" data-part="online-section-title">
                            {{ t('pictureSearch.title') }}
                        </h4>
                        <div data-part="view-actions">
                            <BaseButton
                                data-item="search-pictures"
                                icon="search-online"
                                :label="t('pictureSearch.again')"
                            />
                        </div>
                        <div
                            data-part="picture-candidate-list"
                            role="radiogroup"
                            aria-labelledby="dev-picture-search"
                        >
                            <span data-part="indicator" aria-hidden="true"></span>
                            <button
                                v-for="(release, index) in sampleReleasePictures"
                                :key="release.id"
                                type="button"
                                data-part="picture-candidate"
                                role="radio"
                                data-provider="cover-art-archive"
                                :data-state="release.state"
                                :aria-checked="index === 0 ? 'true' : 'false'"
                                :aria-disabled="release.missing ? 'true' : undefined"
                                :tabindex="index === 0 ? 0 : -1"
                            >
                                <BaseCover :src="release.missing ? null : sampleCover" />
                                <span data-part="picture-candidate-title">{{ release.title }}</span>
                                <span data-part="picture-candidate-artist">{{
                                    release.artist
                                }}</span>
                                <span data-part="picture-candidate-detail">{{
                                    release.detail
                                }}</span>
                                <span v-if="release.missing" data-part="picture-candidate-note">
                                    {{ t('pictureSearch.noCover') }}
                                </span>
                            </button>
                        </div>
                    </div>
                </section>
                <section data-part="section" data-item="song-segments">
                    <h3 data-part="section-title">{{ t('trackSongSegments.title') }}</h3>
                    <div data-part="song-segments" data-state="ready">
                        <p data-part="form-note">{{ t('trackSongSegments.hint') }}</p>
                        <div
                            v-for="sample in sampleSongSegments"
                            :key="sample.kind"
                            data-part="song-segment"
                            :data-kind="sample.kind"
                            :data-state="sample.state"
                            role="group"
                        >
                            <div data-part="song-segment-header">
                                <BaseIcon :name="sample.icon" />
                                <h4 data-part="song-segment-title">{{ t(sample.titleKey) }}</h4>
                                <span data-part="song-segment-status" :data-state="sample.state">
                                    <BaseIcon
                                        v-if="sample.state === 'unsure'"
                                        name="song-segment-notice"
                                    />
                                    <span data-part="label">{{
                                        t(`trackSongSegments.states.${sample.state}`, {
                                            method: t(sample.methodKey),
                                            percent: format.number(sample.percent),
                                        })
                                    }}</span>
                                </span>
                            </div>
                            <div data-part="song-strip" role="img" :aria-label="sample.summary">
                                <span
                                    v-for="(piece, index) in sample.pieces"
                                    :key="index"
                                    data-part="song-strip-piece"
                                    :style="{
                                        '--wmp-piece-start': piece.start,
                                        '--wmp-piece-length': piece.length,
                                    }"
                                ></span>
                                <span
                                    v-if="sample.playhead !== null"
                                    data-part="song-strip-playhead"
                                    :style="{ '--wmp-playhead': sample.playhead }"
                                ></span>
                            </div>
                            <p data-part="song-strip-legend">{{ sample.summary }}</p>
                            <div data-part="field-row">
                                <BaseTextField
                                    :model-value="sample.start"
                                    data-field="song-start"
                                    :label="t('trackSongSegments.start')"
                                    inputmode="decimal"
                                />
                                <BaseTextField
                                    :model-value="''"
                                    data-field="song-end"
                                    :label="t('trackSongSegments.end')"
                                    :placeholder="format.number(241.3)"
                                    inputmode="decimal"
                                />
                            </div>
                            <div data-part="view-actions">
                                <BaseButton
                                    icon="preview"
                                    data-item="preview-song-start"
                                    :label="t('trackSongSegments.previewStart')"
                                    :pressed="sample.playhead !== null"
                                />
                                <BaseButton
                                    icon="preview"
                                    data-item="preview-song-end"
                                    :label="t('trackSongSegments.previewEnd')"
                                />
                            </div>
                        </div>
                        <div data-part="view-actions">
                            <BaseButton
                                icon="analyze-again"
                                data-item="analyze-song"
                                :label="t('trackSongSegments.analyzeAgain')"
                            />
                        </div>
                    </div>
                </section>
            </div>
            <div data-part="view" data-view="library-artist">
                <DetailHeader
                    :title="t('placeholders.artist', { number: 1 })"
                    :back="{ name: 'library-section', params: { section: 'artists' } }"
                >
                    <template #media>
                        <BaseCover data-kind="artist" :src="sampleCover" />
                    </template>
                    <MetaItem field="albums" :label="t('list.albums')">{{
                        format.number(3)
                    }}</MetaItem>
                    <ArtistCredit :credit="sampleArtistCredit" />
                    <template #actions>
                        <BaseButton
                            data-item="artist-picture"
                            icon="change-cover"
                            :label="t('artistPictures.change')"
                        />
                    </template>
                </DetailHeader>
                <BaseCover data-kind="artist" :src="sampleCover" />
                <BaseCover data-kind="artist" :placeholder="false">
                    <BaseIcon name="artist" />
                </BaseCover>
            </div>
            <div data-part="view" data-view="playlist">
                <DetailHeader :title="t('placeholders.playlist', { number: 1 })">
                    <template #media>
                        <span
                            data-part="playlist-cover"
                            data-count="5"
                            data-state="rotating"
                            aria-hidden="true"
                        >
                            <span
                                v-for="tile in 4"
                                :key="tile"
                                data-part="playlist-cover-tile"
                                :data-index="tile - 1"
                                :data-state="tile === 2 ? 'changing' : undefined"
                            >
                                <span data-part="playlist-cover-slide" data-state="active">
                                    <BaseCover :src="sampleCover" />
                                </span>
                                <span
                                    v-if="tile === 2"
                                    data-part="playlist-cover-slide"
                                    data-state="entering"
                                    data-from="end"
                                >
                                    <BaseCover />
                                </span>
                            </span>
                        </span>
                    </template>
                    <MetaItem field="tracks" :label="t('list.songs')">{{
                        format.number(playlistRows.length)
                    }}</MetaItem>
                    <template #actions>
                        <BaseButton data-item="rename" icon="edit" :label="t('playlists.rename')" />
                        <BaseButton
                            data-item="cover"
                            icon="change-cover"
                            :label="t('playlists.changeCover')"
                        />
                    </template>
                </DetailHeader>
                <PlaylistTrackList
                    :rows="playlistRows"
                    :label="t('placeholders.playlist', { number: 1 })"
                    sortable
                />
            </div>
            <div data-part="view" data-view="smart-playlist-edit" data-state="create">
                <form data-part="form" data-kind="smart-playlist" @submit.prevent>
                    <section data-part="section" data-item="templates">
                        <h3 data-part="section-title">{{ t('smartPlaylists.templatesTitle') }}</h3>
                        <div data-part="smart-templates">
                            <BaseButton
                                data-item="four-stars-and-more"
                                data-state="applied"
                                icon="create-smart-playlist"
                                :label="t('smartPlaylists.templates.fourStarsAndMore')"
                            />
                            <BaseButton
                                data-item="never-played"
                                icon="create-smart-playlist"
                                :label="t('smartPlaylists.templates.neverPlayed')"
                            />
                        </div>
                    </section>
                    <section data-part="section" data-item="rules">
                        <h3 data-part="section-title">{{ t('smartPlaylists.rulesTitle') }}</h3>
                        <ol data-part="smart-rules">
                            <SmartPlaylistRuleRow
                                v-for="(rule, index) in smartRules"
                                :key="rule.key"
                                :rule="rule"
                                :index="index"
                                :errors="index === 1 ? { numberTo: t('validation.required') } : {}"
                            />
                        </ol>
                    </section>
                </form>
            </div>
            <div data-part="view" data-view="smart-playlist">
                <section data-part="smart-summary" :aria-label="t('smartPlaylists.rulesTitle')">
                    <p data-part="smart-summary-intro">
                        {{ t('smartPlaylists.summary.match.all') }}
                    </p>
                    <ul data-part="smart-summary-rules">
                        <li data-part="smart-summary-rule" data-reference="linked">
                            <span data-part="label">
                                {{
                                    t('smartPlaylists.summary.is', {
                                        field: t('smartPlaylists.fields.genre'),
                                        value: 'Rock',
                                    })
                                }}
                            </span>
                        </li>
                        <li data-part="smart-summary-rule" data-reference="unlinked">
                            <span data-part="label">
                                {{
                                    t('smartPlaylists.summary.is', {
                                        field: t('smartPlaylists.fields.artist'),
                                        value: 'K.Flay',
                                    })
                                }}
                            </span>
                            <span data-part="smart-summary-note">
                                <BaseIcon name="rule-unlinked" />
                                <span data-part="label">{{ t('smartPlaylists.unlinked') }}</span>
                            </span>
                        </li>
                    </ul>
                    <p data-part="smart-summary-order">
                        {{
                            t('smartPlaylists.summary.sorted', {
                                sort: t('smartPlaylists.sorts.artist'),
                                direction: t('smartPlaylists.direction.asc'),
                            })
                        }}
                    </p>
                </section>
            </div>
            <div data-part="dev-samples">
                <ul data-part="playlist-choices" :aria-label="t('playlists.addDialog.listLabel')">
                    <li>
                        <button type="button" data-part="playlist-choice">
                            <BaseCover :placeholder="false">
                                <BaseIcon name="playlist" />
                            </BaseCover>
                            <span data-part="label">{{
                                t('placeholders.playlist', { number: 1 })
                            }}</span>
                            <span data-part="playlist-choice-count">{{
                                t('library.songCount', { count: 3 })
                            }}</span>
                        </button>
                    </li>
                    <li>
                        <button type="button" data-part="playlist-choice" data-state="busy">
                            <BaseCover :src="sampleCover" />
                            <span data-part="label">{{
                                t('placeholders.playlist', { number: 2 })
                            }}</span>
                            <span data-part="playlist-choice-count">{{
                                t('library.songCount', { count: 12 })
                            }}</span>
                        </button>
                    </li>
                </ul>
            </div>
            <div data-part="dev-samples">
                <BaseButton
                    part="sort"
                    variant="icon"
                    icon="sort"
                    dropdown
                    :label="t('toolbar.sort')"
                    aria-haspopup="menu"
                    @click="openSortSample"
                />
            </div>
            <BaseContextMenu
                ref="sortSampleMenu"
                :items="sortSampleItems"
                :label="t('sort.menu')"
            />
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.home') }}</h2>
            <div data-part="view" data-view="library" data-section="songs">
                <LibraryScopeSwitch />
                <!-- The filter by media folder shows only with several folders in the store; its markup. -->
                <div data-part="source-filter">
                    <BaseSelect
                        v-model="sampleSourceFilter"
                        :label="t('library.sourceFilter.label')"
                        :options="sampleSourceOptions"
                    />
                </div>
                <ShuffleAllButton />
            </div>
            <div data-part="view" data-view="library-album">
                <ScopeNote
                    :message="t('collection.scope.albumNote')"
                    :to="{ name: 'library-section', params: { section: 'albums' } }"
                    :link-label="t('collection.scope.wholeAlbum')"
                />
            </div>
            <div data-part="view" data-view="home">
                <HomeRadio :stations="sampleRadioStations" />
                <GenreChips :genres="sampleGenres" />
                <MoodChips :moods="sampleMoods" />
                <HomeShelf
                    item="recently-added"
                    :title="t('library.recentlyAdded')"
                    :tiles="tiles"
                    :to="{ name: 'library' }"
                >
                    <template #actions>
                        <BaseButton data-item="play" icon="play-now" :label="t('library.play')" />
                    </template>
                </HomeShelf>
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.sliders') }}</h2>
            <div data-part="dev-samples">
                <div v-for="(_, index) in sliders" :key="index" data-part="dev-sample">
                    <BaseSlider
                        :model-value="sliders[index] ?? 0"
                        :label="t('dev.samples.slider', { value: index + 1 })"
                        :value-text="format.percent(sliders[index] ?? 0)"
                        @update:model-value="sliders[index] = $event"
                    />
                </div>
                <div data-part="dev-sample">
                    <BaseSlider
                        v-model="disabledSlider"
                        :label="t('dev.samples.sliderDisabled')"
                        disabled
                    />
                </div>
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.equalizer') }}</h2>
            <div data-part="dev-sample">
                <EqualizerPanel
                    :enabled="equalizerOn"
                    preset="Custom"
                    :preamp-db="equalizerPreamp"
                    :gains-db="equalizerGains"
                    :bands="fallbackEqualizerBands"
                    :min-gain-db="fallbackMinGainDb"
                    :max-gain-db="fallbackMaxGainDb"
                    @enable="equalizerOn = $event"
                    @band="(index, db) => (equalizerGains[index] = db)"
                    @preamp="equalizerPreamp = $event"
                />
            </div>
            <div data-part="dev-sample">
                <EqualizerPanel
                    :enabled="false"
                    preset="Flat"
                    :preamp-db="0"
                    :gains-db="flatCurve()"
                    :bands="fallbackEqualizerBands"
                    :min-gain-db="fallbackMinGainDb"
                    :max-gain-db="fallbackMaxGainDb"
                    :available="false"
                />
            </div>
            <div data-part="dev-sample">
                <EqualizerPanel
                    :enabled="true"
                    preset="Flat"
                    :preamp-db="0"
                    :gains-db="flatCurve()"
                    :bands="fallbackEqualizerBands"
                    :min-gain-db="fallbackMinGainDb"
                    :max-gain-db="fallbackMaxGainDb"
                    background-audio
                />
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.fields') }}</h2>
            <div data-part="dev-samples">
                <BaseTextField v-model="textEmpty" :label="t('dev.samples.textField')" />
                <BaseTextField v-model="textFilled" :label="t('dev.samples.textField')" />
                <BaseTextField v-model="textFilled" :label="t('dev.samples.disabled')" disabled />
                <BaseSearchField
                    v-model="searchEmpty"
                    :label="t('toolbar.search')"
                    :placeholder="t('toolbar.searchPlaceholder')"
                    :clear-label="t('toolbar.clearSearch')"
                />
                <BaseSearchField
                    v-model="searchFilled"
                    :label="t('toolbar.search')"
                    :placeholder="t('toolbar.searchPlaceholder')"
                    :clear-label="t('toolbar.clearSearch')"
                />
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.forms') }}</h2>
            <div data-part="dev-samples">
                <ProfileSummary
                    :name="firstProfile.name"
                    :initials="firstProfile.initials"
                    :color="firstProfile.color"
                />
            </div>
            <ThemePicker
                :model-value="devTheme"
                :themes="themes"
                :label="t('settings.theme')"
                appearance="system"
                :system-dark="devVariant === 'dark'"
                @update:model-value="switchTheme($event, devVariant)"
            />
            <form data-part="form" @submit.prevent>
                <BaseTextField
                    v-model="textFilled"
                    :label="t('dev.samples.textField')"
                    :hint="t('dev.samples.hint')"
                    required
                    :maxlength="50"
                />
                <BaseTextField
                    v-model="textInvalid"
                    :label="t('dev.samples.textField')"
                    :error="t('dev.samples.error')"
                />
                <BaseSelect
                    v-model="selected"
                    :label="t('dev.samples.selectLabel')"
                    :options="selectOptions"
                    :hint="t('dev.samples.hint')"
                />
                <BaseSelect
                    v-model="selected"
                    :label="t('dev.samples.selectLabel')"
                    :options="selectOptions"
                    :error="t('dev.samples.error')"
                />
                <BaseSegmentedField
                    v-model="selected"
                    item="sample"
                    :label="t('dev.samples.selectLabel')"
                    :options="selectOptions"
                    :hint="t('dev.samples.hint')"
                />
                <BaseSegmentedField
                    v-model="selected"
                    item="sample"
                    :label="t('dev.samples.selectLabel')"
                    :options="selectOptions"
                    :error="t('dev.samples.error')"
                />
                <BaseSegmentedField
                    v-model="selected"
                    item="sample"
                    :label="t('dev.samples.selectLabel')"
                    :options="selectOptions"
                    disabled
                />
                <BaseColorPicker
                    v-model="color"
                    :label="t('dev.samples.colorLabel')"
                    :options="colorOptions"
                />
                <ArtistTokenField
                    v-model="artistsSample"
                    data-field="artist"
                    :label="t('trackMetadata.fields.artists')"
                    :hint="t('trackMetadata.artistsHint')"
                    :preview="artistPreview"
                    roles
                />
                <ArtistTokenField
                    v-model="albumArtistsSample"
                    data-field="album-artist"
                    :label="t('trackMetadata.fields.albumArtists')"
                    :error="t('dev.samples.error')"
                />
                <ArtistTokenField
                    v-model="albumArtistsSample"
                    data-field="album-artist"
                    :label="t('trackMetadata.fields.albumArtists')"
                    disabled
                />
                <div data-part="field-row">
                    <BaseTextField
                        v-model="yearSample"
                        :label="t('trackMetadata.fields.year')"
                        inputmode="numeric"
                        :maxlength="4"
                    />
                    <BaseTextField
                        v-model="numberSample"
                        :label="t('trackMetadata.fields.trackNumber')"
                        inputmode="numeric"
                        :maxlength="4"
                    />
                    <BaseTextField
                        v-model="numberSample"
                        :label="t('trackMetadata.fields.discNumber')"
                        inputmode="numeric"
                        :maxlength="4"
                        disabled
                    />
                </div>
                <p data-part="form-note">{{ t('trackMetadata.emptyRemoves') }}</p>
            </form>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.admin') }}</h2>
            <div data-part="view" data-view="admin-users">
                <div data-part="view-actions">
                    <BaseButton variant="primary" icon="add" :label="t('adminUsers.add')" />
                </div>
                <UserList :users="sampleUsers" />
                <section data-part="section" data-item="api-keys">
                    <h2 data-part="section-title">{{ t('apiKeys.admin.title') }}</h2>
                    <ApiKeyList
                        :keys="sampleApiKeys"
                        :label="t('apiKeys.admin.list')"
                        :empty-text="t('apiKeys.admin.empty')"
                        show-profile
                        busy="api-key-2"
                    />
                    <ApiKeyList
                        :keys="[]"
                        :label="t('apiKeys.list')"
                        :empty-text="t('apiKeys.empty')"
                    />
                    <ApiKeyPermissionFields
                        v-model="sampleApiKeyPermissions"
                        :permissions="[
                            'ReadLibrary',
                            'ControlPlayback',
                            'ManageCollection',
                            'Upload',
                            'Admin',
                        ]"
                    />
                    <ApiKeyPermissionFields
                        :permissions="['ReadLibrary']"
                        :error="t('apiKeys.errors.noPermission')"
                    />
                </section>
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.administration') }}</h2>
            <div data-part="view" data-view="admin-library">
                <AdminNav />
                <section data-part="section">
                    <h2 data-part="section-title">{{ t('adminSources.title') }}</h2>
                    <div data-part="view-actions">
                        <BaseButton
                            variant="primary"
                            icon="add"
                            data-item="add-source"
                            :label="t('adminSources.add')"
                        />
                    </div>
                    <MediaSourceList :sources="sampleSources" />
                </section>
                <section data-part="section">
                    <h2 data-part="section-title">{{ t('adminLibrary.scanTitle') }}</h2>
                    <ScanPanel :scan="null" activity="idle" />
                    <ScanPanel :scan="sampleDiscovering" activity="running" />
                    <ScanPanel :scan="sampleProcessing" activity="running" />
                    <ScanSummary :scan="sampleFinished" />
                    <ScanIssues :issues="sampleIssues" :failed="3" open />
                    <ScanIssues :issues="sampleSourceIssues" :failed="2" open />
                </section>
                <section data-part="section">
                    <h2 data-part="section-title">{{ t('adminLibrary.historyTitle') }}</h2>
                    <ScanHistory :scans="sampleHistory" has-more />
                </section>
                <section data-part="section" data-item="search-services">
                    <h2 data-part="section-title">{{ t('searchServices.title') }}</h2>
                    <SearchServiceList v-model:rows="sampleSearchServices" />
                </section>
                <section data-part="section">
                    <h2 data-part="section-title">{{ t('adminLibrary.settingsTitle') }}</h2>
                    <form data-part="form" @submit.prevent>
                        <BaseCheckbox
                            v-model="checkboxOn"
                            :label="t('adminLibrary.fileWatcher')"
                            :hint="t('adminLibrary.fileWatcherHint')"
                        />
                        <BaseCheckbox
                            v-model="checkboxOff"
                            :label="t('dev.samples.textField')"
                            :error="t('dev.samples.error')"
                        />
                        <BaseProgress :label="t('adminLibrary.progressLabel')" :value="0.4" />
                        <BaseProgress :label="t('adminLibrary.progressLabel')" />
                    </form>
                </section>
                <section data-part="section" data-item="lyrics-lookups">
                    <h2 data-part="section-title">{{ t('lyricsLookups.title') }}</h2>
                    <LyricsLookupResults :summary="sampleLyricsLookups" result="forgotten" />
                    <LyricsLookupResults :summary="null" />
                </section>
            </div>
            <div data-part="view" data-view="admin-jobs">
                <JobList :jobs="sampleIdleJob" />
                <JobList :jobs="sampleRunningJob" />
                <JobList :jobs="sampleCoverJob" />
                <JobList :jobs="sampleSongAnalysisJob" />
            </div>
            <div data-part="view" data-view="admin-cache">
                <section data-part="section" data-item="usage">
                    <h2 data-part="section-title">{{ t('adminCache.usageTitle') }}</h2>
                    <CacheUsagePanel :usage="sampleCacheUsage" />
                    <BaseMeter :label="t('adminCache.usageLabel')" :value="0.95" />
                </section>
            </div>
            <div data-part="view" data-view="admin-backups">
                <section data-part="section" data-item="status">
                    <h2 data-part="section-title">{{ t('adminBackups.statusTitle') }}</h2>
                    <BackupStatusPanel :job="sampleBackupJob" :summary="sampleBackupSummary" />
                </section>
                <section data-part="section" data-item="backups">
                    <h2 data-part="section-title">{{ t('adminBackups.backupsTitle') }}</h2>
                    <BackupList
                        :backups="sampleBackups"
                        deleting="wavemp-20261115T193000Z-manual"
                    />
                    <BackupList :backups="[]" />
                </section>
            </div>
            <div data-part="view" data-view="admin-trash">
                <section data-part="section" data-item="status">
                    <h2 data-part="section-title">{{ t('adminTrash.statusTitle') }}</h2>
                    <TrashStatusPanel :summary="sampleTrashSummary" />
                </section>
                <section data-part="section" data-item="trash">
                    <h2 data-part="section-title">{{ t('adminTrash.filesTitle') }}</h2>
                    <TrashList :files="sampleTrashedFiles" busy="deleted" />
                </section>
                <section data-part="section" data-item="delete-track">
                    <h2 data-part="section-title">{{ t('trackDeletion.titleSong') }}</h2>
                    <TrackDeletionSummary
                        :deletion="null"
                        :title="t('placeholders.track', { number: 1 })"
                    />
                    <TrackDeletionSummary
                        :deletion="sampleTrackDeletion"
                        :title="t('placeholders.track', { number: 1 })"
                    />
                </section>
                <section data-part="section" data-item="library-cleanup">
                    <h2 data-part="section-title">{{ t('libraryCleanup.title') }}</h2>
                    <p data-part="cleanup-status">{{ t('libraryCleanup.loading') }}</p>
                    <LibraryCleanupCategories
                        :overview="sampleLibraryCleanup"
                        :selected="['UnusedPictures']"
                        :expanded="['UnusedPictures']"
                    >
                        <template #files="{ id }">
                            <LibraryCleanupFileList
                                :id="id"
                                :files="sampleCleanupFiles"
                                :total="2"
                                status="ready"
                            />
                        </template>
                    </LibraryCleanupCategories>
                    <LibraryCleanupSummary :categories="sampleLibraryCleanup.categories" />
                    <LibraryCleanupResults :result="sampleCleanupResult" />
                </section>
                <section data-part="section" data-item="merge-tracks">
                    <h2 data-part="section-title">{{ t('trackMerge.title') }}</h2>
                    <TrackMergeSummary :merge="null" />
                    <TrackMergeSummary :merge="sampleTrackMerge" />
                </section>
                <section data-part="section" data-item="split-track">
                    <h2 data-part="section-title">{{ t('trackSplit.title') }}</h2>
                    <p data-part="split-status">{{ t('trackSplit.loading') }}</p>
                    <p data-part="split-text">
                        {{
                            t('trackSplit.text', { title: t('placeholders.track', { number: 1 }) })
                        }}
                    </p>
                    <TrackSplitFiles :files="sampleSplitFiles" :chosen="sampleSplitChosen" />
                    <p data-part="split-hint">{{ t('trackSplit.hint') }}</p>
                </section>
                <section data-part="section" data-item="duplicates">
                    <h2 data-part="section-title">{{ t('trackMerge.duplicatesTitle') }}</h2>
                    <TrackDuplicateList
                        :duplicates="sampleTrackDuplicates"
                        :label="t('trackMerge.duplicatesTitle')"
                        busy-id="copy"
                    />
                    <p data-part="split-hint">{{ t('trackSplit.hint') }}</p>
                </section>
                <section data-part="section" data-item="distinctions">
                    <h2 data-part="section-title">{{ t('trackMerge.distinctionsTitle') }}</h2>
                    <TrackDuplicateList
                        :distinctions="sampleTrackDistinctions"
                        :label="t('trackMerge.distinctionsTitle')"
                    />
                </section>
            </div>
            <div data-part="view" data-view="admin-import-folder">
                <section data-part="section" data-item="status">
                    <h2 data-part="section-title">{{ t('adminImportFolder.statusTitle') }}</h2>
                    <ImportFolderStatusPanel :status="sampleImportFolder" />
                    <ImportFolderStatusPanel
                        :status="{ ...sampleImportFolder, state: 'Missing' }"
                    />
                </section>
            </div>
            <div data-part="view" data-view="media-import">
                <section data-part="section" data-item="upload">
                    <h2 data-part="section-title">{{ t('imports.uploadTitle') }}</h2>
                    <ImportDropZone />
                    <ImportDropZone busy />
                    <ImportRefusalList
                        :refused="[{ key: 1, fileName: 'notes.txt', reason: 'unsupportedFormat' }]"
                    />
                </section>
                <section data-part="section" data-item="imports">
                    <h2 data-part="section-title">{{ t('imports.listTitle') }}</h2>
                    <ImportList :items="sampleImports" :stopped="new Set(['uploading'])" />
                </section>
            </div>
            <div data-part="view" data-view="admin-themes">
                <section data-part="section" data-item="theme-upload">
                    <h2 data-part="section-title">{{ t('adminThemes.uploadTitle') }}</h2>
                    <ThemeErrorList :errors="sampleThemeErrors" />
                </section>
                <section data-part="section" data-item="themes">
                    <h2 data-part="section-title">{{ t('adminThemes.themesTitle') }}</h2>
                    <ThemeList :themes="sampleThemes" busy="aurora" />
                    <ThemeList :themes="[]" />
                </section>
            </div>
            <div data-part="view" data-view="settings">
                <section data-part="section" data-item="scrobbling">
                    <h2 data-part="section-title">{{ t('scrobbling.title') }}</h2>
                    <ScrobbleList :services="sampleScrobbleServices" busy="LastFm" />
                    <ScrobbleList :services="[]" />
                </section>
                <section data-part="section" data-item="services">
                    <h2 data-part="section-title">{{ t('services.adminTitle') }}</h2>
                    <ul data-part="service-list" :aria-label="t('services.list')">
                        <ServiceKeyItem
                            v-for="key in sampleServiceKeys"
                            :key="key.service ?? ''"
                            :service="key.service ?? 'FanartTv'"
                            :service-key="key"
                            :values="sampleGuideValues"
                        />
                        <ServiceKeyItem service="FanartTv" />
                    </ul>
                </section>
                <section data-part="section" data-item="streaming">
                    <h2 data-part="section-title">{{ t('streaming.settingsTitle') }}</h2>
                    <ul data-part="service-list" :aria-label="t('streaming.settingsList')">
                        <ServiceKeyItem
                            service="Spotify"
                            scope="profile"
                            :values="sampleGuideValues"
                        >
                            <div
                                data-part="streaming-connection"
                                data-item="spotify"
                                data-state="connected"
                            >
                                <span data-part="service-meta">
                                    <span data-part="badge" data-state="connected">
                                        <span data-part="label">{{
                                            t('streaming.states.connected')
                                        }}</span>
                                    </span>
                                </span>
                            </div>
                        </ServiceKeyItem>
                        <ServiceKeyItem service="AppleMusic" :values="sampleGuideValues" />
                    </ul>
                </section>
            </div>
            <div data-part="view" data-view="streaming" data-source="spotify">
                <p data-part="streaming-notice" data-source="spotify">
                    {{ t('streaming.notice', { service: 'Spotify' }) }}
                </p>
                <div data-part="streaming-panel" data-item="spotify" data-state="connected">
                    <StreamingRemote :now="sampleStreamingNow" service="Spotify" />
                    <section data-part="section" data-item="streaming-library">
                        <div data-part="streaming-detail">
                            <h2 data-part="section-title">{{ sampleStreamingRows[0]?.title }}</h2>
                        </div>
                        <StreamingList
                            :rows="sampleStreamingRows"
                            :label="t('streaming.collections.playlists')"
                            current="spotify:track:t1"
                            more
                        />
                    </section>
                </div>
                <StreamingTransport service="spotify" />
            </div>
            <div data-part="view" data-view="settings">
                <section data-part="section" data-item="devices">
                    <h2 data-part="section-title">{{ t('devices.settings.title') }}</h2>
                    <KnownDeviceList
                        :devices="sampleKnownDevices"
                        current-id="this"
                        busy="living-room"
                        :errors="{ tv: t('validation.required') }"
                    />
                    <KnownDeviceList :devices="[]" current-id="this" />
                </section>
                <section data-part="section" data-item="appearance">
                    <DeviceThemeList
                        :devices="sampleThemedDevices"
                        current-id="this"
                        busy="living-room"
                        :message="{
                            tone: 'success',
                            text: t('settings.deviceThemes.resetDone', {
                                device: t('dev.deviceSamples.tv'),
                            }),
                        }"
                    />
                    <DeviceThemeList :devices="[]" current-id="this" status="error" />
                </section>
            </div>
            <div data-part="view" data-view="admin-files">
                <section data-part="section" data-item="songs">
                    <h2 data-part="section-title">{{ t('adminFiles.songsTitle') }}</h2>
                    <FileSelectionFilters
                        v-model:search="fileSearch"
                        v-model:filter="fileFilter"
                        v-model:sort="fileSort"
                    />
                    <FileSelectionList :items="fileSummaries" :label="t('adminFiles.listLabel')" />
                </section>
            </div>
            <div data-part="view" data-view="admin-checks">
                <section data-part="section" data-item="check-status">
                    <h2 data-part="section-title">{{ t('adminChecks.title') }}</h2>
                    <LibraryCheckStatus :summary="libraryIssueSummary" :job="null" />
                </section>
                <section data-part="section" data-item="issues">
                    <h2 data-part="section-title">{{ t('adminChecks.issuesTitle') }}</h2>
                    <LibraryIssueFilters
                        v-model:search="issueSearch"
                        v-model:filter="issueFilter"
                        v-model:sort="issueSort"
                        :summary="libraryIssueSummary"
                    />
                    <LibraryIssueList :items="libraryIssues" :label="t('adminChecks.listLabel')" />
                </section>
            </div>
            <div data-part="view" data-view="admin-organize">
                <div data-part="organize-availability" data-state="read-only">
                    <BaseAlert tone="info" :message="t('organize.blocked.readOnly')" />
                </div>
                <OrganizeProgress :operation="runningOperation" />
                <section data-part="section" data-item="own-albums">
                    <h2 data-part="section-title">{{ t('ownAlbums.title') }}</h2>
                    <OwnAlbumList :albums="ownAlbums" />
                    <OwnAlbumChoiceList :albums="ownAlbums" />
                </section>
                <section data-part="section" data-item="auto-organize-queue">
                    <h2 data-part="section-title">{{ t('organize.queue.title') }}</h2>
                    <div data-part="auto-organize" data-state="on">
                        <p data-part="form-note" data-item="auto-organize-setting" data-state="on">
                            <span data-part="label">{{ t('organize.queue.settingOn') }}</span>
                        </p>
                        <AutoOrganizeQueueList :entries="autoOrganizeQueue" />
                    </div>
                </section>
                <section data-part="section" data-item="organize-log">
                    <h2 data-part="section-title">{{ t('organize.log.title') }}</h2>
                    <OrganizeLog
                        :operations="organizeOperations"
                        :has-more="false"
                        :loading="false"
                        can-undo
                    />
                </section>
                <section data-part="section" data-item="organize-preview">
                    <OrganizePreviewPanel
                        v-model:filter="organizeFilter"
                        v-model:skip-conflicts="skipOrganizeConflicts"
                        :operation="organizePreview"
                        :items="organizeItems"
                        :total="organizeItems.length"
                    />
                </section>
                <section data-part="section" data-item="file-layout">
                    <h2 data-part="section-title">{{ t('organize.settings.title') }}</h2>
                    <TemplateField v-model="layoutTemplate" />
                    <TemplatePreviewList :paths="templatePaths" samples />
                </section>
            </div>
            <div data-part="view" data-view="admin-own-album" data-state="edit">
                <OwnAlbumCoverField />
                <section data-part="section" data-item="cover-source">
                    <h2 data-part="section-title">{{ t('coverSource.title') }}</h2>
                    <ImageSourceField>
                        <figure data-part="cover-source" data-state="chosen">
                            <BaseCover />
                        </figure>
                    </ImageSourceField>
                    <section
                        data-part="picture-versions"
                        data-state="ready"
                        aria-labelledby="dev-picture-versions"
                    >
                        <h3 id="dev-picture-versions" data-part="picture-versions-title">
                            {{ t('pictureVersions.title') }}
                        </h3>
                        <p data-part="form-note" data-item="picture-versions-hint">
                            {{ t('pictureVersions.hint') }}
                        </p>
                        <ul data-part="picture-version-list">
                            <li
                                v-for="version in pictureVersionSamples"
                                :key="version.id"
                                data-part="picture-version"
                                :data-state="version.current ? 'current' : 'kept'"
                                :aria-current="version.current ? 'true' : undefined"
                            >
                                <BaseCover />
                                <span data-part="picture-version-info">
                                    <span data-part="picture-version-date">{{ version.date }}</span>
                                    <span data-part="picture-version-details">
                                        {{ version.details }}
                                    </span>
                                </span>
                                <span v-if="version.current" data-part="picture-version-state">
                                    {{ t('pictureVersions.current') }}
                                </span>
                                <BaseButton
                                    v-else
                                    data-item="restore-picture"
                                    icon="restore-picture"
                                    :label="t('pictureVersions.restore')"
                                />
                            </li>
                        </ul>
                        <BaseButton
                            data-item="more-picture-versions"
                            :label="t('pictureVersions.more')"
                        />
                    </section>
                </section>
                <section data-part="section" data-item="lyrics-versions">
                    <h2 data-part="section-title">{{ t('trackLyrics.title') }}</h2>
                    <section
                        data-part="lyrics-versions"
                        data-state="ready"
                        aria-labelledby="dev-lyrics-versions"
                    >
                        <h3 id="dev-lyrics-versions" data-part="lyrics-versions-title">
                            {{ t('lyricsVersions.title') }}
                        </h3>
                        <p data-part="form-note" data-item="lyrics-versions-hint">
                            {{ t('lyricsVersions.hint') }}
                        </p>
                        <ul data-part="lyrics-version-list">
                            <li
                                v-for="version in lyricsVersionSamples"
                                :key="version.id"
                                data-part="lyrics-version"
                                :data-state="version.current ? 'current' : 'kept'"
                                :data-type="version.type"
                                :data-origin="version.origin"
                                :aria-current="version.current ? 'true' : undefined"
                            >
                                <span data-part="lyrics-version-info">
                                    <span data-part="lyrics-version-date">{{ version.date }}</span>
                                    <span data-part="lyrics-version-details">
                                        {{ version.details }}
                                    </span>
                                </span>
                                <blockquote data-part="lyrics-version-preview">
                                    <span
                                        v-for="(line, index) in version.preview"
                                        :key="index"
                                        data-part="lyrics-version-line"
                                        >{{ line }}</span
                                    >
                                </blockquote>
                                <span v-if="version.current" data-part="lyrics-version-state">
                                    {{ t('lyricsVersions.current') }}
                                </span>
                                <BaseButton
                                    v-else
                                    data-item="restore-lyrics"
                                    icon="restore-lyrics"
                                    :label="t('lyricsVersions.restore')"
                                />
                            </li>
                        </ul>
                    </section>
                </section>
                <section data-part="section" data-item="own-album-tracks">
                    <h2 data-part="section-title">{{ t('ownAlbums.tracks.title') }}</h2>
                    <OwnAlbumTrackList :tracks="ownAlbumTracks" />
                    <TrackPickerList
                        :tracks="pickerTracks"
                        :chosen-ids="[pickerTracks[0]?.id ?? '']"
                        :exclude-ids="[pickerTracks[1]?.id ?? '']"
                    />
                </section>
            </div>
            <div data-part="view" data-view="playlists">
                <div data-part="playlist-import" data-state="preview">
                    <PlaylistImportSource />
                    <PlaylistImportPlaylists
                        v-model:choices="importChoices"
                        :playlists="importPlaylists"
                    />
                    <PlaylistImportPlaylists
                        v-model:choices="singleImportChoices"
                        :playlists="singleImportPlaylists"
                    />
                    <PlaylistImportResults :items="importedPlaylists" />
                </div>
                <div data-part="playlist-import" data-variant="service" data-state="choose">
                    <ServicePlaylistList
                        :playlists="servicePlaylists"
                        :chosen="chosenServicePlaylists"
                        service-name="Spotify"
                    />
                </div>
                <div data-part="playlist-import" data-variant="service" data-state="preview">
                    <div data-part="import-statistics" data-state="available">
                        <h3 data-part="section-title">
                            {{ t('playlistImport.statistics.title') }}
                        </h3>
                        <BaseCheckbox
                            v-model="checkboxOn"
                            data-field="take-plays"
                            :label="t('playlistImport.statistics.plays', { plays: 12, songs: 4 })"
                            :hint="t('playlistImport.statistics.playsHint')"
                        />
                    </div>
                </div>
                <div data-part="playlist-import" data-state="mapping">
                    <PlaylistImportMapping
                        :mapping="importMapping"
                        :presets="importPresets"
                        :preset-message="t('playlistImport.mapping.presetDeleted')"
                    />
                </div>
            </div>
            <div data-part="view" data-view="settings-library-import" data-state="done">
                <section data-part="section" data-item="library-import-parts">
                    <h2 data-part="section-title">{{ t('libraryImport.partsTitle') }}</h2>
                    <div data-part="library-import-parts">
                        <BaseCheckbox
                            v-model="checkboxOn"
                            data-field="import-ratings"
                            :label="t('libraryImport.parts.ratings', { count: 12 })"
                            :hint="t('libraryImport.parts.ratingsHint', { count: 40 })"
                        />
                    </div>
                </section>
                <section data-part="section" data-item="library-playlists">
                    <ul data-part="library-import-playlists">
                        <li data-part="library-import-playlist" data-state="imported">
                            <BaseLink data-field="playlist-name" to="/playlists">{{
                                t('placeholders.playlist', { number: 1 })
                            }}</BaseLink>
                            <span data-part="label" data-field="playlist-counts">{{
                                t('libraryImport.playlistCounts', {
                                    songs: 3,
                                    inLibrary: 2,
                                    wanted: 1,
                                })
                            }}</span>
                            <span data-part="badge" data-state="imported">
                                <span data-part="label">{{
                                    t('libraryImport.playlistStates.imported')
                                }}</span>
                            </span>
                        </li>
                        <li data-part="library-import-playlist" data-state="exists">
                            <span data-part="label" data-field="playlist-name">{{
                                t('placeholders.playlist', { number: 2 })
                            }}</span>
                            <span data-part="label" data-field="playlist-counts">{{
                                t('libraryImport.playlistCounts', {
                                    songs: 8,
                                    inLibrary: 8,
                                    wanted: 0,
                                })
                            }}</span>
                            <span data-part="badge" data-state="exists">
                                <span data-part="label">{{
                                    t('libraryImport.playlistStates.exists')
                                }}</span>
                            </span>
                        </li>
                    </ul>
                </section>
                <section data-part="section" data-item="library-unmatched">
                    <ul data-part="library-import-songs">
                        <li data-part="library-import-song">
                            <span data-part="label" data-field="title">{{
                                t('placeholders.track', { number: 7 })
                            }}</span>
                            <span data-part="label" data-field="artist">{{
                                t('placeholders.artist', { number: 2 })
                            }}</span>
                            <span data-part="label" data-field="album">{{
                                t('placeholders.album', { number: 2 })
                            }}</span>
                        </li>
                    </ul>
                </section>
            </div>
            <div data-part="view" data-view="admin-wanted">
                <section data-part="section" data-item="wanted">
                    <h2 data-part="section-title">{{ t('wantedTracks.title') }}</h2>
                    <WantedTrackFilters
                        v-model:search="wantedSearch"
                        v-model:state="wantedState"
                        v-model:sort="wantedSort"
                    />
                    <WantedTrackList
                        :items="wantedSamples"
                        :label="t('wantedTracks.listLabel')"
                        :pending="wantedPending"
                    />
                </section>
            </div>
            <div data-part="view" data-view="admin-review">
                <section data-part="section" data-item="protected-files">
                    <h2 data-part="section-title">{{ t('reviewInbox.protected.title') }}</h2>
                    <p data-part="form-note" data-item="protected-files">
                        {{ t('reviewInbox.protected.hint') }}
                    </p>
                    <ProtectedFileList
                        :files="sampleProtectedFiles"
                        :label="t('reviewInbox.protected.listLabel')"
                    />
                </section>
                <section data-part="section" data-item="review">
                    <h2 data-part="section-title">{{ t('reviewInbox.listTitle') }}</h2>
                    <ReviewFilters
                        v-model:search="reviewSearch"
                        v-model:filter="reviewFilter"
                        v-model:sort="reviewSort"
                    />
                    <ReviewBulkBar
                        :selected-count="reviewSelected.size"
                        :selectable-count="2"
                        :editing="true"
                    />
                    <div data-part="review-workspace" data-state="editing">
                        <ReviewList
                            :items="reviewSamples"
                            :reviewed="reviewDone"
                            :selected="reviewSelected"
                            :label="t('reviewInbox.listLabel')"
                        />
                        <ReviewBatchEditor
                            :track-ids="reviewBatch.tracks.map((track) => track.trackId ?? '')"
                            :sample="reviewBatch"
                        />
                    </div>
                </section>
            </div>
            <div data-part="view" data-view="admin-review-track">
                <ReviewActions form-id="dev-review-form" :can-save="true" />
                <ReviewNav :index="1" :count="3" :has-previous="true" :has-next="true" />
                <div data-part="empty-state" data-state="finished">
                    <p data-part="empty-state-title">{{ t('reviewInbox.finished') }}</p>
                    <p data-part="empty-state-text">{{ t('reviewInbox.finishedText') }}</p>
                </div>
            </div>
            <div data-part="view" data-view="admin-track-files">
                <section
                    v-for="category in fileCategories"
                    :key="category"
                    data-part="section"
                    :data-item="category"
                >
                    <h2 :id="`dev-file-choices-${category}`" data-part="section-title">
                        {{ t(`adminFiles.categories.${category}`) }}
                    </h2>
                    <FileChoiceGroup
                        :category="category"
                        :choices="fileChoices(fileSelection[category], files)"
                        :labelledby="`dev-file-choices-${category}`"
                    />
                </section>
            </div>
            <div data-part="online-search" data-owner="track" data-state="ready">
                <section data-part="online-section" data-item="matches">
                    <h3 id="dev-online-matches" data-part="online-section-title">
                        {{ t('onlineMetadata.matches') }}
                    </h3>
                    <OnlineMatchList
                        v-model="onlineSelected"
                        owner="track"
                        :matches="onlineMatches"
                        labelledby="dev-online-matches"
                    />
                </section>
                <section data-part="online-section" data-item="compare">
                    <h3 data-part="online-section-title">{{ t('onlineMetadata.compare') }}</h3>
                    <OnlineCompareTable
                        v-model:use-cover="onlineUseCover"
                        owner="track"
                        :id="null"
                        :has-cover="false"
                        :rows="onlineRows"
                        :chosen="onlineChosen"
                        :tags-writable="true"
                        :show-cover="true"
                        cover-state="missing"
                        :cover-url="null"
                    />
                </section>
            </div>
            <div data-part="online-search" data-owner="lyrics" data-state="ready">
                <form
                    data-part="online-search-form"
                    :aria-label="t('trackLyrics.search.formLabel')"
                    @submit.prevent
                >
                    <BaseTextField
                        data-field="title"
                        :label="t('trackLyrics.search.titleLabel')"
                        :model-value="t('placeholders.track', { number: 2 })"
                    />
                    <BaseTextField
                        data-field="artist"
                        :label="t('trackLyrics.search.artistLabel')"
                        :model-value="t('placeholders.artist', { number: 1 })"
                    />
                    <BaseButton
                        type="submit"
                        data-item="search"
                        icon="search-online"
                        :label="t('trackLyrics.search.search')"
                    />
                    <p data-part="form-note" data-item="artist-hint">
                        {{ t('trackLyrics.search.artistHint') }}
                    </p>
                </form>
                <section data-part="online-section" data-item="matches">
                    <h3 id="dev-lyrics-matches" data-part="online-section-title">
                        {{ t('trackLyrics.search.matches') }}
                    </h3>
                    <LyricsMatchList
                        v-model="lyricsSelected"
                        :matches="lyricsMatches"
                        labelledby="dev-lyrics-matches"
                    />
                    <p data-part="form-note" data-item="other-version">
                        {{ t('trackLyrics.search.otherVersionHint') }}
                    </p>
                </section>
            </div>
            <div data-part="form" data-item="lyrics-upload">
                <BaseTextArea
                    v-model="sampleLyricsText"
                    data-field="lyrics-text"
                    :label="t('trackLyrics.upload.textLabel')"
                    :hint="t('trackLyrics.upload.synchronized')"
                    :rows="4"
                />
                <BaseTextArea
                    data-field="lyrics-text-disabled"
                    :label="t('trackLyrics.upload.textLabel')"
                    :error="t('trackLyrics.upload.empty')"
                    :rows="3"
                    disabled
                />
            </div>
            <div data-part="artist-picture-editor" data-state="online">
                <section data-part="online-section" data-item="sources">
                    <h3 data-part="online-section-title">
                        {{ t('artistPictures.sources.title') }}
                    </h3>
                    <ol data-part="picture-sources">
                        <li
                            v-for="source in samplePictureSources"
                            :key="source"
                            data-part="picture-source"
                            :data-source="source"
                            :data-state="
                                source === 'uploaded'
                                    ? 'active'
                                    : source === 'local'
                                      ? 'missing'
                                      : 'available'
                            "
                            :aria-current="source === 'uploaded' ? 'true' : undefined"
                        >
                            <span data-part="picture-source-name">
                                {{ t(`artistPictures.sources.names.${source}`) }}
                            </span>
                            <span data-part="picture-source-state">
                                {{
                                    source === 'uploaded'
                                        ? t('artistPictures.sources.shown')
                                        : source === 'local'
                                          ? t('artistPictures.sources.missing.local')
                                          : t('artistPictures.sources.hiddenBy.uploaded')
                                }}
                            </span>
                        </li>
                    </ol>
                </section>
                <section data-part="online-section" data-item="matches" data-state="ready">
                    <h3 id="dev-artist-matches" data-part="online-section-title">
                        {{ t('artistPictures.online.matches') }}
                    </h3>
                    <ArtistMatchList
                        v-model="sampleArtistMatch"
                        :matches="sampleArtistMatches"
                        labelledby="dev-artist-matches"
                    />
                </section>
                <section data-part="online-section" data-item="candidates" data-state="ready">
                    <h3 id="dev-picture-candidates" data-part="online-section-title">
                        {{ t('artistPictures.online.candidates') }}
                    </h3>
                    <div
                        data-part="picture-candidate-list"
                        role="radiogroup"
                        aria-labelledby="dev-picture-candidates"
                    >
                        <span data-part="indicator" aria-hidden="true"></span>
                        <button
                            v-for="(candidate, index) in samplePictureCandidates"
                            :key="candidate.id"
                            type="button"
                            data-part="picture-candidate"
                            role="radio"
                            :data-provider="candidate.provider"
                            :data-state="index === 0 ? 'selected' : undefined"
                            :aria-checked="index === 0 ? 'true' : 'false'"
                            :tabindex="index === 0 ? 0 : -1"
                        >
                            <BaseCover :src="sampleCover" />
                            <span data-part="picture-candidate-provider">
                                {{
                                    candidate.provider === 'Wikimedia'
                                        ? t('artistPictures.providers.wikimedia')
                                        : t('artistPictures.providers.fanartTv')
                                }}
                            </span>
                            <span v-if="candidate.author" data-part="picture-candidate-author">
                                {{ candidate.author }}
                            </span>
                            <span v-if="candidate.license" data-part="picture-candidate-license">
                                {{ candidate.license }}
                            </span>
                            <span v-if="candidate.size" data-part="picture-candidate-size">
                                {{
                                    t('artistPictures.online.size', {
                                        width: format.number(1280),
                                        height: format.number(960),
                                    })
                                }}
                            </span>
                        </button>
                    </div>
                    <ArtistCredit :credit="sampleArtistCredit" />
                </section>
            </div>
            <div data-part="artist-alias-editor" data-state="ready">
                <ul data-part="alias-list" :aria-label="t('artistAliases.title')">
                    <li
                        v-for="alias in sampleArtistAliases"
                        :key="alias.name"
                        data-part="alias"
                        :data-source="alias.source"
                    >
                        <span data-part="alias-name">{{ alias.name }}</span>
                        <span data-part="alias-source">
                            {{
                                alias.source === 'admin'
                                    ? t('artistAliases.sources.admin')
                                    : t('artistAliases.sources.musicbrainz')
                            }}
                        </span>
                    </li>
                </ul>
            </div>
            <div data-part="view" data-view="admin-transcoding">
                <section data-part="section" data-item="status">
                    <h2 data-part="section-title">{{ t('adminTranscoding.statusTitle') }}</h2>
                    <TranscodingStatusPanel :status="sampleTranscodingStatus" />
                </section>
                <section data-part="section" data-item="jobs">
                    <h2 data-part="section-title">{{ t('adminTranscoding.jobs') }}</h2>
                    <TranscodeJobList :jobs="sampleTranscodeJobs" />
                    <TranscodeJobList :jobs="[]" />
                </section>
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.dialog') }}</h2>
            <div data-part="dev-samples">
                <BaseButton :label="t('dev.samples.openDialog')" @click="dialogOpen = true" />
                <BaseButton :label="t('shortcuts.title')" @click="shortcutsOpen = true" />
                <BaseButton
                    :label="t('dev.samples.openGroupOverview')"
                    @click="groupOverviewOpen = true"
                />
                <BaseButton
                    :label="t('dev.samples.openLetterOverview')"
                    @click="letterOverviewOpen = true"
                />
            </div>
            <ShortcutOverview v-model:open="shortcutsOpen" :shortcuts="defaultShortcuts" />
            <GroupOverview
                v-model:open="groupOverviewOpen"
                :groups="overviewGroups"
                :current="25"
                unit="songs"
                @choose="groupOverviewOpen = false"
            />
            <GroupOverview
                v-model:open="letterOverviewOpen"
                :groups="letterGroups"
                :current="30"
                unit="artists"
                @choose="letterOverviewOpen = false"
            />
            <BaseDialog v-model:open="dialogOpen" :title="t('dev.samples.dialogTitle')">
                <p>{{ t('dev.samples.dialogText') }}</p>
                <template #footer>
                    <BaseButton :label="t('actions.cancel')" @click="dialogOpen = false" />
                    <BaseButton
                        variant="primary"
                        :label="t('actions.confirm')"
                        @click="dialogOpen = false"
                    />
                </template>
            </BaseDialog>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.contextMenu') }}</h2>
            <div data-part="dev-samples">
                <BaseButton
                    :label="t('dev.samples.openContextMenu')"
                    aria-haspopup="menu"
                    @click="openMenuAtElement"
                />
                <div data-part="dev-context-area" @contextmenu.prevent="openMenuAtPointer">
                    {{ t('dev.samples.contextMenuArea') }}
                </div>
            </div>
            <BaseContextMenu
                ref="menu"
                :items="menuItems"
                :label="t('dev.samples.openContextMenu')"
            />
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.alerts') }}</h2>
            <div data-part="dev-samples">
                <BaseAlert tone="error" :message="t('dev.samples.alertError')" />
                <BaseAlert tone="success" :message="t('dev.samples.alertSuccess')" />
                <BaseAlert tone="info" :message="t('dev.samples.alertInfo')" />
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.profiles') }}</h2>
            <div data-part="dev-sample">
                <ProfileSelect
                    :profiles="sampleProfiles"
                    state="ready"
                    current-id="first"
                    :error="t('profiles.selectError')"
                />
            </div>
            <div data-part="dev-samples">
                <div data-part="dev-sample">
                    <p data-part="dev-sample-title">{{ t('dev.samples.firstStart') }}</p>
                    <ProfileSelect :profiles="[adminProfile]" state="ready" />
                </div>
                <div data-part="dev-sample">
                    <p data-part="dev-sample-title">{{ t('dev.samples.loadError') }}</p>
                    <ProfileSelect :profiles="[]" state="error" />
                </div>
                <div data-part="dev-sample">
                    <p data-part="dev-sample-title">{{ t('dev.samples.pinEntry') }}</p>
                    <ProfileSelect
                        :profiles="sampleProfiles"
                        state="ready"
                        :pin-profile="sampleProfiles[1]"
                        :pin-error="t('pin.wrong')"
                    />
                </div>
                <div data-part="dev-sample">
                    <p data-part="dev-sample-title">{{ t('dev.samples.pinPad') }}</p>
                    <PinPad v-model="samplePin" :label="t('pin.field')" />
                </div>
                <div data-part="dev-sample">
                    <p data-part="dev-sample-title">{{ t('dev.samples.avatarPresets') }}</p>
                    <div data-part="avatar-editor" data-state="preset">
                        <ProfileAvatar
                            :initials="firstProfile.initials"
                            :color="firstProfile.color"
                            :image="sampleCover"
                        />
                        <AvatarPresetPicker
                            v-model="samplePreset"
                            :label="t('avatars.presetList')"
                            :presets="samplePresets"
                            :pictures="samplePresetPictures"
                        />
                    </div>
                </div>
                <div data-part="dev-sample">
                    <p data-part="dev-sample-title">{{ t('dev.samples.avatarCrop') }}</p>
                    <div data-part="avatar-editor" data-state="upload">
                        <AvatarCropper
                            v-model="sampleCrop"
                            :src="sampleCover"
                            :picture="sampleCropPicture"
                        />
                    </div>
                </div>
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.header') }}</h2>
            <AppHeader active-tab="library" :profile="firstProfile" :location="libraryLocation" />
            <ReviewInboxButton :poll="false" />
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.toolbar') }}</h2>
            <AppToolbar :location="libraryLocation" />
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.sidebar') }}</h2>
            <div data-part="dev-sample">
                <AppSidebar :location="libraryLocation" />
            </div>
            <div data-part="dev-sample">
                <p data-part="dev-sample-title">{{ t('dev.sidebarCollapsed') }}</p>
                <AppSidebar :location="libraryLocation" collapsed />
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.transport') }}</h2>
            <div v-for="transport in transports" :key="transport.id" data-part="dev-sample">
                <p data-part="dev-sample-title">{{ transport.label }}</p>
                <AppTransport
                    :state="transport.state"
                    :expanded="transport.expanded"
                    :resume="transport.resume"
                    :stage="transport.stage"
                    :devices="transport.id === 'remote' ? remoteDevices : localDevices"
                />
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.compactPlayer') }}</h2>
            <div data-part="dev-samples">
                <div data-part="dev-sample">
                    <p data-part="dev-sample-title">{{ t('dev.compactPlayerSamples.inline') }}</p>
                    <CompactPlayer kind="inline" :state="idle" />
                </div>
                <div data-part="dev-sample">
                    <p data-part="dev-sample-title">{{ t('dev.compactPlayerSamples.window') }}</p>
                    <CompactPlayer
                        kind="window"
                        :state="{ ...idle, ...track, playback: 'playing' }"
                    />
                </div>
                <div data-part="dev-sample" data-kind="wide">
                    <p data-part="dev-sample-title">{{ t('dev.compactPlayerSamples.wide') }}</p>
                    <CompactPlayer
                        kind="window"
                        :state="{ ...idle, ...track, playback: 'paused' }"
                        video
                    />
                </div>
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.bottomNav') }}</h2>
            <div data-part="dev-sample">
                <AppBottomNav active-tab="library" />
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.recaps') }}</h2>
            <div data-part="view" data-view="recap">
                <RecapNav />
                <RecapPeriodPicker
                    v-model="sampleRecapPeriod"
                    v-model:custom="sampleRecapRange"
                    invalid
                />
                <div data-part="recap-layout">
                    <div data-part="recap-stage">
                        <RecapStory
                            :slides="sampleRecapSlides"
                            design="aurora"
                            :label="t('recap.title')"
                        />
                    </div>
                    <div data-part="recap-panel">
                        <RecapExport
                            :slides="sampleRecapSlides"
                            :index="0"
                            design="aurora"
                            :story="null"
                            file-stem="dev"
                        />
                    </div>
                </div>
                <div data-part="dev-samples">
                    <div
                        v-for="design in ['aurora', 'frost', 'prism']"
                        :key="design"
                        data-part="recap-story"
                        :data-recap-design="design"
                        data-decoration="glow"
                    >
                        <span data-part="recap-backdrop"></span>
                        <div data-part="recap-slides">
                            <RecapStorySlide
                                v-for="slide in sampleRecapSlides"
                                :key="slide.kind"
                                :slide="slide"
                            />
                        </div>
                    </div>
                </div>
            </div>
            <div data-part="view" data-view="statistics">
                <StatisticsChart
                    :bars="sampleRecapBars"
                    :label="t('statistics.timeline')"
                    interactive
                />
                <StatisticsTable
                    labelledby="dev-statistics"
                    :columns="sampleStatisticsColumns"
                    :rows="sampleStatisticsRows"
                />
                <RecapShareList :shares="sampleRecapShares" />
                <RecapShareList :shares="sampleRecapShares" own />
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.states') }}</h2>
            <div data-part="dev-samples">
                <div data-part="dev-sample">
                    <div data-part="view" data-view="library" data-section="albums">
                        <LibraryEmpty />
                    </div>
                </div>
                <div data-part="dev-sample">
                    <NowPlayingView />
                </div>
                <div data-part="dev-sample">
                    <div data-part="view" data-view="now-playing">
                        <NowPlayingStage
                            :track="sampleQueue[sampleQueueIndex]?.track"
                            :mode="sampleViewMode"
                            :view="
                                stageViewOf(
                                    sampleViewMode,
                                    sampleQueue[sampleQueueIndex]?.track.hasVideo === true,
                                    'ready',
                                )
                            "
                            video-state="ready"
                            @select-mode="sampleViewMode = $event"
                        />
                        <PlayQueue
                            :items="sampleQueue"
                            :current-index="sampleQueueIndex"
                            @play="
                                (key) =>
                                    (sampleQueueIndex = sampleQueue.findIndex(
                                        (item) => item.key === key,
                                    ))
                            "
                        >
                            <AutoplayList
                                :entries="sampleAutoplay"
                                :loading="false"
                                @remove="
                                    (key) =>
                                        (sampleAutoplay = sampleAutoplay.filter(
                                            (entry) => entry.key !== key,
                                        ))
                                "
                            />
                        </PlayQueue>
                    </div>
                </div>
                <div data-part="dev-sample">
                    <div data-part="view" data-view="now-playing">
                        <NowPlayingStage
                            :track="sampleVideoTrack"
                            :mode="sampleViewMode"
                            :view="stageViewOf(sampleViewMode, true, 'failed')"
                            video-state="failed"
                            :video-diagnostics="sampleVideoDiagnostics()"
                            @select-mode="sampleViewMode = $event"
                        />
                    </div>
                </div>
                <div data-part="dev-sample">
                    <div data-part="view" data-view="now-playing">
                        <div data-part="stage">
                            <VisualizationControls
                                :presets="sampleVisualizationPresets"
                                :preset="sampleVisualizationPreset"
                                :color-schemes="sampleVisualizationColorSchemes"
                                :color-scheme="sampleVisualizationColorScheme"
                                :settings="sampleVisualization"
                                fullscreen-available
                                @select-preset="sampleVisualizationPreset = $event"
                                @select-color-scheme="sampleVisualizationColorScheme = $event"
                                @select-module="
                                    sampleVisualization = { ...sampleVisualization, module: $event }
                                "
                                @toggle-auto-change="
                                    sampleVisualization = {
                                        ...sampleVisualization,
                                        autoChange: !sampleVisualization.autoChange,
                                    }
                                "
                            />
                        </div>
                    </div>
                </div>
                <div data-part="dev-sample">
                    <div data-part="view" data-view="now-playing">
                        <div data-part="stage">
                            <FullscreenControls system />
                        </div>
                    </div>
                </div>
                <div data-part="dev-sample">
                    <div data-part="view" data-view="now-playing">
                        <NowPlayingStage
                            :track="sampleLyricsTrack"
                            :mode="sampleLyricsMode"
                            :view="stageViewOf(sampleLyricsMode, false, 'ready', true)"
                            :lyrics="sampleTrackLyrics"
                            :position="sampleLyricsPosition"
                            :duration="24"
                            @select-mode="sampleLyricsMode = $event"
                        />
                    </div>
                </div>
                <div data-part="dev-sample">
                    <div data-part="view" data-view="now-playing">
                        <NowPlayingStage
                            :track="sampleLyricsTrack"
                            mode="Lyrics"
                            :view="stageViewOf('Lyrics', false, 'ready', true)"
                            :lyrics="sampleOtherLyrics"
                            :position="4"
                            :duration="24"
                        />
                    </div>
                </div>
                <div data-part="dev-sample">
                    <PlayQueue :items="sampleQueue.slice(0, 2)" :current-index="1">
                        <AutoplayList :entries="[]" :loading="true" />
                    </PlayQueue>
                </div>
                <div data-part="dev-sample">
                    <PlayQueue :items="sampleQueue.slice(0, 2)" :current-index="1">
                        <AutoplayList
                            :entries="sampleRadio"
                            :loading="false"
                            :radio="{ station: { kind: 'Personal' } }"
                        />
                    </PlayQueue>
                </div>
                <div data-part="dev-sample">
                    <PlayQueue :items="sampleQueue.slice(0, 2)" :current-index="1">
                        <AutoplayList
                            :entries="sampleAutoplay"
                            :loading="false"
                            :radio="{ station: { kind: 'Personal' } }"
                            :remote-device="t('dev.deviceSamples.desktop')"
                        />
                    </PlayQueue>
                </div>
                <div data-part="dev-sample">
                    <PlayQueue :items="sampleQueue.slice(0, 2)" :current-index="1">
                        <AutoplayList
                            :entries="sampleAutoplay"
                            :loading="false"
                            :remote-device="t('dev.deviceSamples.desktop')"
                        />
                    </PlayQueue>
                </div>
                <div data-part="dev-sample">
                    <QueuePane
                        :items="sampleQueue"
                        :current-index="sampleQueueIndex"
                        @play="
                            (key) =>
                                (sampleQueueIndex = sampleQueue.findIndex(
                                    (item) => item.key === key,
                                ))
                        "
                    />
                </div>
                <div data-part="dev-sample">
                    <PlaylistsView />
                </div>
                <div data-part="dev-sample">
                    <NotFoundView />
                </div>
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.previews') }}</h2>
            <div data-part="dev-previews">
                <figure data-part="dev-preview" data-device="mobile">
                    <figcaption data-part="dev-sample-title">
                        {{ t('dev.previews.mobile') }}
                    </figcaption>
                    <iframe
                        data-part="dev-frame"
                        data-device="mobile"
                        src="/library/songs"
                        :title="t('dev.previews.mobile')"
                    ></iframe>
                </figure>
                <figure data-part="dev-preview" data-device="desktop">
                    <figcaption data-part="dev-sample-title">
                        {{ t('dev.previews.desktop') }}
                    </figcaption>
                    <iframe
                        data-part="dev-frame"
                        data-device="desktop"
                        src="/library/songs"
                        :title="t('dev.previews.desktop')"
                    ></iframe>
                </figure>
            </div>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.parts') }}</h2>
            <ul data-part="dev-part-list" :aria-label="t('dev.table.part')">
                <li v-for="part in parts" :key="part" data-part="dev-part">
                    <code>{{ part }}</code>
                </li>
            </ul>
        </section>

        <section data-part="dev-section">
            <h2 data-part="dev-section-title">{{ t('dev.sections.icons') }}</h2>
            <table data-part="dev-table">
                <thead>
                    <tr>
                        <th scope="col">{{ t('dev.table.preview') }}</th>
                        <th scope="col">{{ t('dev.table.slot') }}</th>
                        <th scope="col">{{ t('dev.table.file') }}</th>
                    </tr>
                </thead>
                <tbody>
                    <tr v-for="slot in iconSlotNames" :key="slot">
                        <td><BaseIcon :name="slot" /></td>
                        <td>
                            <code>{{ slot }}</code>
                        </td>
                        <td>
                            <code>{{ iconSlots[slot].file }}</code>
                        </td>
                    </tr>
                </tbody>
            </table>
        </section>
    </div>
</template>

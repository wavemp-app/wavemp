# Playback

WaveMP plays the queue from start to end by itself: when a song ends, the next one starts right away, without a gap,
or fades in while the song before fades out when **Crossfade** is on. This works the same with shuffle on or off,
for songs your browser plays directly and for songs the server converts for it.

## Full screen

The video and the visualization of the current song can fill the whole screen on every device, also on the iPhone
and in the web app added to the Home Screen: with the full screen button on Now Playing and in the expanded player
on a smartphone, the **Full screen** entry of the song menu or the key F. See
[Seeking in the video](video-seek.md#full-screen) for how it works on each device.

## iPhone, iPad and Safari

Safari, and every browser on an iPhone or iPad, lets a website start music only after you tapped or clicked on it.
WaveMP asks for this permission with your first tap or click in the app, whatever you tap, so all following songs
can start by themselves, also in the web app added to the Home Screen and while WaveMP is in the background.

## When the browser does not let a song start

If the browser still refuses to start a song by itself, WaveMP does not simply look paused. The player shows the
song, and a notice above the player bar says:

> The browser did not let the song start by itself. Press play to continue.

Press play and the song starts; the notice disappears, and the following songs play on by themselves.

## Headphones, calls and other apps

When you take your headphones out, for example AirPods on an iPhone, WaveMP pauses, as music apps do. The same
happens when a call comes in, Siri listens or another app starts to play: the song waits paused at its place,
also during a crossfade and for songs the server converts. The pause button on the lock screen, in the Control
Center and on your headphones pauses WaveMP as well, and their play button starts it again.

Press play, in WaveMP, on the lock screen or on your headphones, and the song goes on where it stopped, with
sound. WaveMP never shows a song as playing while nothing can be heard.

If the system keeps the audio processing of WaveMP interrupted after a call or another app, the music goes on
without the equalizer, crossfade and visualization; your next tap in WaveMP brings them back, without reloading
the app. Should the sound still not come back by itself, the song waits paused, and a notice above the player bar
says:

> The sound was interrupted and could not be restored by itself. Press play to continue.

Press play and the song goes on with sound; the notice disappears.

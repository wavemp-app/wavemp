# Themes

A theme sets the whole look of WaveMP, from its colors to the layout on the desktop. WaveMP ships with eleven
themes; admins can add their own.

## Choosing a theme

Open **Settings** from the profile menu. Under **Appearance**, pick a theme from the tiles: each tile shows a preview
and names the variants of the theme (**Light**, **Dark** or **Light and dark**). WaveMP switches to the new theme at
once and saves it for your profile, so every device of the profile shows it.

Some themes come in a light and a dark variant. **Light or dark** below the tiles chooses between them:

- **System** follows the light or dark mode of the device, also when it changes while WaveMP is open.
- **Light** or **Dark** keeps one variant.

For a theme with one variant only, **Light or dark** has no effect.

## A theme for this device only

A profile can show a different theme on each device, for example *Daylight* on the Windows PC, *Pinstripe* on the Mac
and *Petal* on the iPhone. **Theme for** above the tiles chooses what the tiles and **Light or dark** change:

- **All devices** (the default): the theme of the profile. Every device without a theme of its own shows it.
- **This device**: a theme and its variant only for the browser or app you are using right now. The device starts
  with the theme of the profile and keeps its own choice from then on; the other devices keep theirs. Switching back
  to **All devices** lets the device show the theme of the profile again.

WaveMP stores the choice on the server, so it stays after a restart or after clearing the cache of the browser, and
the device shows its theme from the first moment it opens. A device is the browser or app that opened WaveMP with
your profile (as listed under **Devices** in the settings); a browser and the app added to the Home Screen of the same
iPhone or iPad count as two devices, as do two browsers on one computer.

**Devices with their own theme** below **Light or dark** lists every device of the profile that uses a theme of its
own, with that theme. **Use the theme of the profile** next to a device lets it show the theme of the profile again;
an open device follows at once. A device you forget under **Devices** loses its own theme as well.

Uploaded themes can be chosen for one device like the shipped ones. If such a theme is deleted, the devices that used
it show the theme of the profile again.

## The installed app on iPhone and iPad

When WaveMP is added to the Home Screen, its status bar has the color of the theme, so the status bar and the bar at
the top of WaveMP look like one surface.

- **iPhone:** the status bar takes the color of a new theme at once.
- **iPad:** iPadOS colors the status bar of an installed web app only when the app starts. After you choose another
  theme or variant in the settings, WaveMP therefore starts once more by itself, about a second after the change is
  saved. The settings page stays open, and the queue waits paused where you were. If music is playing, WaveMP waits:
  the settings say that the status bar follows once the music is paused, and WaveMP starts again as soon as you pause
  or the music stops. In Safari (not added to the Home Screen) nothing restarts.

## Own themes

Admins can add themes as ZIP packages under **Administration > Themes**; every profile can then choose them like the
shipped ones. If an uploaded theme is deleted, the profiles that used it get the default theme (*Midnight*), and the devices that
used it as their own theme show the theme of their profile again.
[THEMING.md](../../THEMING.md) describes how to write a theme.

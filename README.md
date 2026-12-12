# Aureole — unofficial RGB lighting controller for BIOSTAR boards

[![CI](https://github.com/oguzhankinali/aureole-rgb/actions/workflows/build.yml/badge.svg)](https://github.com/oguzhankinali/aureole-rgb/actions/workflows/build.yml) [![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

**Aureole** is a Windows app that drives the onboard ARGB lighting of **BIOSTAR** motherboards from your PC: 33 effects, color palettes, music and screen sync, and a tray icon, without the vendor's utility running in the background.

> **Unofficial project.** It is not made, endorsed or supported by BIOSTAR or ENE. BIOSTAR, Vivid LED DJ and ENE are trademarks of their owners. No vendor software, driver, firmware, logo or decompiled code is part of this repository.

![Effects tab](docs/screenshots/effects.png)

## Compatibility — please read

| Board | Controller | Status |
|---|---|---|
| BIOSTAR B850MT2-E DJ | ENE "BIOSTAR MSFT 6K7732", USB `04FB:A072` | **Tested** on real hardware (one PC, one ARGB fan ring) |
| Other BIOSTAR boards with the same controller | same USB ID | **Untested.** They may be detected, but the lamp layout and limits are only verified for the board above |
| Any other device | – | Not supported |

The app scans for devices that describe themselves as HID LampArray (read-only) and shows what it found on the **Application** tab. A device is only driven if it has a profile: the built-in one, or a community profile you add as a small JSON file (see [Adding a device profile](docs/device-profiles.md)). Community profiles are clearly marked as not verified, and writing one needs that board for testing; see [Contributing](#contributing).

## Features

- 33 effects in six groups (solid, wave, motion, sparkle, music, screen) with live on-screen previews.
- 17 palettes plus a custom palette, or your own primary/secondary colors.
- Music sync: Spectrum, Bass Pulse, Beat Flash, VU Meter, Beat Ripple and Treble Sparkle react to system audio. Only volume levels are analyzed; **audio is never recorded or sent anywhere**. A beat sensitivity slider adapts it to your music.
- Screen Sync: the ring follows the colors around the edges of your main screen. Aureole looks at a tiny thumbnail about 20 times per second and keeps only 24 averaged colors; **no screenshot is stored or sent**. Protected video and some exclusive full-screen games appear black to Windows screen copying.
- Community device profiles: add other LampArray controllers with a small JSON file, see [Adding a device profile](docs/device-profiles.md).
- Tabbed interface in English and Turkish. Only the options an effect actually uses are shown.
- Tray icon, optional start with Windows (per user), optional start minimized, optional resume after sleep. Settings save automatically.
- Lighting is always handed back to the board's controller before the PC sleeps, signs out, or the app closes.

| Colors | Application |
|---|---|
| ![Colors tab](docs/screenshots/colors.png) | ![Application tab](docs/screenshots/application.png) |

## Requirements

- Windows 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download) to build from source (there is no prebuilt release yet)
- The board's lighting in its normal breathing mode, and no other RGB software running (including the vendor's Vivid LED DJ and Windows Dynamic Lighting)

## Build and run

```powershell
dotnet test Tests/Tests.csproj
dotnet run --project Studio/Studio.csproj
```

Tick the authorization box and press **Start lighting**. Aureole never takes control of the lights on its own unless you enable "Start lighting when Aureole opens".

## Safety

What the app does to your hardware:

- Writes only standard HID LampArray reports (color updates and the "autonomous mode" switch).
- Reads two controller register blocks over WinUSB to check the starting state. It **never writes** registers, vendor HID commands or firmware.
- Limits each lamp to R+G+B ≤ 288 (white tops out at 96/96/96). This is a conservative software limit, **not** a measured current limit or a safety guarantee. A software tool cannot read or change the voltage or current of your lighting header.
- Refuses to start if the controller is not in the expected state, or if another instance or Recovery tool is active.
- On stop, close, sleep or sign-out it hands control back and verifies the controller state.

If something goes wrong (crash, forced kill, USB failure), close all RGB tools and run the recovery tool, then check your lights:

```powershell
dotnet run --project Recovery/Recovery.csproj
```

Type `RESTORE` when asked. Restoring the breathing mode in the BIOS also works.

If you notice unusual heat or smell from your PC, power it off and unplug it. That is not something a lighting app can diagnose.

## Privacy

No network access, no telemetry, no account. Settings and logs are stored in `%LOCALAPPDATA%\Aureole`. Logs contain device state and frame timing, never audio or screen content. Music sync reads only loudness levels; Screen Sync reads only averaged edge colors, and both run only while their effect is selected.

## Project layout

| Project | Purpose |
|---|---|
| `Core` | Effects, palettes, device profiles, session logic. No hardware or UI dependencies. |
| `Infrastructure` | HID and WinUSB access, audio capture, screen color reader, Windows startup entry. |
| `Studio` | WPF application (MVVM), tray icon, localization. |
| `Recovery` | Console tool that returns lighting to the controller. |
| `Tests` | xUnit tests, including byte-exact checks of the packets sent to the device. |

Effects are pure functions of position, phase and options, so they are previewed and tested without hardware.

## Contributing

Issues and pull requests are welcome. The most useful contribution is a **device profile** (USB IDs, lamp count and order, update interval) for another BIOSTAR board, together with a test report from that board. Please do not attach vendor files or decompiled code.

## AI tools

AI tools (such as Claude and Gemini) were used during this project, for example for drafting code, writing tests and documentation. Design decisions and hardware testing were done by the maintainer. Hardware behavior was verified only on the board listed in the compatibility table.

## Third-party components

| Component | License |
|---|---|
| [HidSharp](https://www.nuget.org/packages/HidSharp) | Apache-2.0 |
| [NAudio](https://www.nuget.org/packages/NAudio.Wasapi) | MIT |

## License

MIT. See [LICENSE](LICENSE). The software is provided as is, without warranty; use it at your own risk.

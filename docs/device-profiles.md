# Adding a device profile

Aureole drives lighting controllers that speak the standard HID LampArray protocol. The built-in profile (BIOSTAR B850MT2-E DJ) was verified on real hardware. Other devices can be described in a small JSON file, without changing any code.

## How it works

1. Save a file like [device-profile.example.json](device-profile.example.json) as `%LOCALAPPDATA%\Aureole\devices\<name>.json` and restart Aureole.
2. Aureole scans for LampArray devices (read-only). If one matches the USB ID in your file, that profile is used. The Application tab lists every device with its profile status.
3. Profiles from files are always shown as **community profile, not verified**. Lighting still only starts after you tick the authorization box and press Start.
4. A built-in profile always wins over a file with the same USB ID. A file with a mistake is rejected and the reason is written to `%LOCALAPPDATA%\Aureole\app.log`.

## Safety net

Before anything is sent, Aureole opens the device and checks that its reported lamp count and timing match the profile. If they do not, the session stops without sending a lighting frame. Per-lamp color sums are capped by `channelBudget`. Still, a wrong profile can make lights behave oddly, so please test with care.

## Fields

| Field | Meaning |
| --- | --- |
| `displayName` | Name shown in the app. |
| `vendorId`, `productId` | USB IDs as hexadecimal text (`"04FB"`). |
| `hidInterface` | Text that must appear in the HID interface path, for example `mi_02`. |
| `family` | `GenericLampArray` (no extra checks) or `Ene6K7732` (read-only state checks for ENE 6K7732 controllers). |
| `lampCount` | Number of lamps the device reports. |
| `minUpdateIntervalUs` | Minimum update interval the device reports, in microseconds. |
| `featureReportLength` | Length of the device's LampArray attribute report. |
| `multiUpdateBatch` | Lamps per multi-update packet (must fit: 3 + 6 x batch <= report length). |
| `channelBudget` | Maximum red + green + blue per lamp (software limit, 1 to 765). |
| `transmitIds` | Lamp IDs in the order they are sent, a multiple of `multiUpdateBatch`. |
| `layouts` | At least a `Ring20` layout (the default); optionally `Legacy24`. Each has `description`, `spacing` (`even` or `byLampId`) and `ids`. |

Found values that work (or do not)? Please open a "Device test report" issue. Do not attach vendor software, drivers or firmware.

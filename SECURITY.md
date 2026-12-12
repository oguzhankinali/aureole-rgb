# Security and safety

## Reporting a problem

If you find a security issue, please use GitHub's private vulnerability reporting (the **Security** tab of this repository, "Report a vulnerability") instead of a public issue.

Aureole has no network access, no telemetry and no accounts. It reads and writes only standard HID LampArray reports to the lighting controller, plus its own settings and logs under `%LOCALAPPDATA%\Aureole`.

## Hardware safety

Aureole is unofficial software provided as is, without warranty (see the MIT license). It was verified only on the BIOSTAR B850MT2-E DJ. Per-lamp color sums are capped by a software limit; this is a precaution, not a measured electrical limit.

If something looks wrong with your hardware (unusual heat, smell, instability), stop using the app and power the PC off. For lights stuck in an odd state, close all RGB tools, run `Aureole.Recovery.exe` and type `RESTORE`, or switch breathing back on in the BIOS.

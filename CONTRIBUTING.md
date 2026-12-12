# Contributing to Aureole

Thanks for helping. The most useful contribution is a **device test report**: use the "Device test report" issue form and tell us what the Application tab shows on your board.

## Ground rules

- **Hardware safety comes first.** Aureole only sends standard HID LampArray reports. Changes must not add firmware writes, blind register writes, vendor-specific commands or WinUSB writes.
- **Do not submit vendor software, drivers, firmware dumps or decompiled code**, and do not describe how to extract them. Only observations you made with your own hardware and standard tools are welcome.
- Keep the restore guarantee: whenever lighting stops (normally, on error, before sleep, on sign-out), the controller must be handed back and verified.

## Building and testing

You need the .NET 10 SDK on Windows.

```powershell
dotnet build Studio/Studio.csproj
dotnet test Tests/Tests.csproj
```

Tests never touch hardware. `Core` has no hardware or UI dependencies, so effects and settings logic can be tested with plain unit tests.

## Code style

- Small, readable classes, one main type per file, no dependency-injection container, no abstractions without a second use.
- Effects are pure functions of position, phase and options.
- UI texts go into both `EnglishTexts` and `TurkishTexts` (a missing Turkish text falls back to English).
- Use [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, `docs:` ...).

## Pull requests

Keep them focused, describe what you tested and on which board, and make sure CI is green.

# BIOSTAR RGB Studio v1.3 — consolidated release candidate

Windows 11 / .NET 10 SDK. Tested hardware lineage: B850MT2-E DJ / 04FB:A072, ENE controller, 220 logical lamps. **This release is source code, not a prebuilt executable.** Its predecessor v1.2 built successfully and passed 18 tests on the owner's PC. This new release has not been compiled or exercised on hardware in the generation environment.

## Run

```powershell
dotnet test Tests/Tests.csproj
```

```powershell
dotnet run --project Studio/Studio.csproj
```

Close other RGB utilities, turn off Windows Dynamic Lighting, and ensure red BIOS breathing is active. Authorize changes and click Start. Use Stop or close normally to request autonomous lighting. The application never starts hardware control automatically. If restoration is not confirmed, close all RGB utilities and use `dotnet run --project Recovery/Recovery.csproj` (type RESTORE), or restore breathing in BIOS. Forced termination, driver or USB failures may prevent restoration.

## Design decisions

- Ring20 profile inferred from the existing isolated-lamp video: 22,0,1,67,78,87,96,105,114,122,130,138,146,154,162,170,178,186,194,202. Uniform slot coordinates, not camera-derived angles. The four other candidate IDs (2,66,74,106) remain in the exact verified 24-ID wire order, but are black under Ring20. Legacy24 geometry is selectable and retains old ID order; the original v1.2 project is the exact visual fallback. The optical profile is a strong candidate, not a universal topology proof.
- Static uses Report 5 over 0..219, on change and at most a one-second keep-alive cadence when unchanged. Breathing and spatial effects use three Report 4 packets with eight IDs each. Earlier 220-ID range updates took ~39–40 ms, with visibly stepped breathing, whereas 24-ID updates reached 50 submitted FPS. No assumption that optical FPS equals submitted FPS.
- Fixed per-color normalization before slider/envelope; all channels support 0–255 with a numerical per-lamp R+G+B cap of 288. Pure channels can reach 255; white tops out at 96/96/96. This is NOT a current measurement, rating or safety guarantee. Only full red was physically verified in the prior brightness lab; full green/blue/mixed colors have not received independent electrical verification. Default 80% for new settings; v1.2 brightness is preserved when imported. Some mixed colors will look dimmer at the same slider setting than v1.2 because the dead zone is gone.
- Integrated animation phase; reverse changes velocity instead of negating accumulated phase. New effects start at a defined phase. Breathing uses cosine^2.2 on its envelope, no gamma on HEX values and no temporal dithering. Meteor uses continuous head/tail with 1 or 2 repeats; Scanner uses wrapped distance. Aurora/Chase palette/formulas retained. Optional hue interpolation for two custom colors.
- High-resolution Windows waitable timer with checked return codes, finite wait, native handle ownership, fallback, cancellation and short spin. Commit start-to-start interval at least 20 ms (or 33.33 ms for 30 FPS), no catch-up burst. Staging leads the commit; actual timings logged, not guaranteed. Timer fallback can use more CPU.
- Initial sparse frame uses proven committed black clear. Static→animated uses one staged Report 5 clear plus three Report 4 packets (mixed staging not yet verified physically). If a transition misbehaves, enable Advanced → Compatibility: separate black clear; this uses the previously verified clear, at the cost of a possible brief black transition.
- Dedicated hardware worker, single-process/named-mutex exclusion, descriptor and register preflight, budget checks in packet builder, no blind vendor writes. Original failure and restoration failure preserved separately. Normal cancellation finishes a staged frame then attempts restoration. Five-second UI close deadline does NOT cancel a blocked native HID call; a warning indicates restoration is unconfirmed. Recovery uses same mutex. No MI_01 commands, firmware changes, kernel driver installation or Windows security changes.
- Settings copied from V12 when available; old custom order retained as LegacyOrder, new Ring20 order independent. v1.2 settings file untouched. Settings save via temporary file and same-directory replacement. Invalid HEX rolls back; dropdown highlight uses explicit light background and dark text. Dynamic 20/24-slot preview reuses brushes. Preview reflects last submitted logical RGB sample twice per second; it is not a high-refresh physical simulation.
- Tests: renderer, profiles/migration, color bounds/monotonicity, phase continuity, packet layout, fake transport pacing and mode transitions, cancellation and restoration failures. CI builds WPF and Recovery, and runs Core tests. No actual .NET build or xUnit run was possible in the generation environment.

## Minimal acceptance (normal GUI, no videos needed)

1. Run tests and launch. Start Aurora at default settings; observe submitted FPS and whether lights are missing. Use Legacy24 only if needed.
2. Switch to Breathing, select red and then a mixed color, adjust speed/brightness. Check the fade is continuous and maximum brightness responds. Move through Rainbow, Meteor, Scanner and Chase; change direction/speed and look for flashes. Set 30/50 FPS if desired.
3. Switch Static→Aurora and back once. Stop, verify BIOS breathing, restart and close normally. Do not touch powered internal components or cables.

If a problem occurs, note the effect and settings. Logs are in `%LOCALAPPDATA%\BiostarRgbStudioV13`. No video or additional firmware experiments are required for this release.

# LUMOS-App-Clock

Clock, alarms, world time, stopwatch, and timer application for [LUMOS](https://github.com/Open-System-Query/LUMOS).

[![License: GPL-3.0-only](https://img.shields.io/badge/License-GPL--3.0--only-blue.svg)](LICENSE)

<p>
  <img src="docs/media/preview.png" alt="LUMOS Clock" width="280" />
</p>

---

## Features

- Four views: Alarms, World clock, Stopwatch with lap tracking, and countdown Timer.
- Plays alarm and timer alerts through the LUMOS audio service.
- Updates the Clock live tile on Start.

## Manifest

| Field | Value |
| --- | --- |
| **App ID** | `clock` |
| **Category** | Utilities |
| **Permissions** | `hardware.audio` |
| **SDK Services** | `Audio`, `System` |

## Building

Built independently against `LUMOS.Sdk` and packaged as a `.lumos` app:

```sh
# Standalone check
dotnet build Source/LUMOS.App.Clock/LUMOS.App.Clock.csproj -c Release

# Package and install over USB
ldb pack . ./clock.lumos
ldb install ./clock.lumos
```

## License

GPL-3.0-only. See [LICENSE](LICENSE).

# PURE Flasher

Browser flasher for **MeshCore**, **Meshtastic** and all **ESP32** variants.
Runs completely client side via the Web Serial interface - no Python, no
esptool, no installation. Firmware and board never leave the machine.

## What it can do

* **Local file** - pick your own `.bin` or drop it on the page
* **MeshCore** - load releases directly from `meshcore-dev/MeshCore` (Companion /
  Repeater / Room Server, all boards), the offset is set automatically
* **Meshtastic** - enter the board (e.g. `heltec-v3`), the matching manifest
  from nightly.meshtastic.org is loaded
* **UF2** - hint for nRF52/RP2040 (there the `.uf2` has to be dragged onto the
  board drive) plus links to the official flashers
* Chip detection, progress bar, log
* **Language DE/EN** - the switch in the top right corner; the default follows
  the system language of the browser, `?lang=de` / `?lang=en` forces one

## Flash mode per device

Every device type has a **mode** field next to its selection:

| Mode | Offset | What is written |
|------|--------|-----------------|
| **Full flash** | `0x0` | bootloader + partitions + app - the flash is erased first |
| **Update flash** | `0x10000` | only the app, bootloader and partitions stay untouched |

The mode sets the offset, the erase behaviour and filters the file list, so
file, offset and mode can no longer contradict each other:

* **ESP32**: a local `.bin`; the offset follows the mode, not the file name
* **MeshCore**: *Full flash* lists only the `*-merged.bin`, *Update flash* only
  the app binaries
* **Meshtastic**: *Full flash* lists only the `factory` file, *Update flash*
  only the app partitions (`app0`/`app1`/`ota`)

A manually typed offset always wins - then the hint says so.

## Notes on the sources

`nightly.meshtastic.org` sends no CORS headers, so the browser would block
the index and the manifests. The flasher therefore tries three ways:

1. the direct URL
2. the local hub (`/api/firmware/file?url=...`) - works when the hub runs
3. a public text proxy (JSON only)

The firmware **binaries** are only available through way 2, so for Meshtastic
the hub should be running.

## File offsets

| File | Offset |
|------|--------|
| `*-merged.bin` (bootloader + partitions + app) | `0x0` |
| plain app binary (`*-<hash>.bin`) | `0x10000` |
| Meshtastic `.factory.bin` | `0x0` |
| Meshtastic `app0` | `0x10000` |

## Requirements

* Chrome or Edge (desktop) - Web Serial is not supported by Firefox/Safari
* `https://` or `http://localhost` - Web Serial needs a secure context.
  On Codeberg Pages that is automatically fulfilled.
* Windows driver for CP210x (Silicon Labs) resp. CH340/CH9102 (WCH).
  ESP32-S3/C3 with native USB come with Windows.

## Get the device into bootloader mode

If the flash fails with *"Failed to initialize"*: hold **BOOT**, tap **RESET**,
release **BOOT**, then flash again.

## Run locally

```
python -m http.server 8080
# then open http://localhost:8080
```

## On Codeberg Pages

The flasher is published from the **pages branch**, which Codeberg Pages
serves directly. `.nojekyll` is included so the `lib/` files are not touched.
Push both branches with `sync.cmd` from the repository root.

## Hub version (`version.json`)

Next to `index.html` there is a `version.json`:

```json
{ "version": "1.0.6", "url": "https://github.com/RocketDevil/WARDRIVE-HUB/releases/download/v1.0.6/WardriveHub-1.0.6.zip", "notes": "..." }
```

The flasher page loads it on startup and shows the current hub version with a
download link. The same file is the **update source of the hub**: enter it in
the hub settings under *Version & Updates -> Update URL* and the hub reports
itself when a new version is available.

It is written by `wardrive-hub\build-release.cmd <version>`.

## Licenses

* own code: MIT
* `lib/esptool-js.bundle.js`: Espressif esptool-js, Apache-2.0
  (https://github.com/espressif/esptool-js) - vendored so that the flasher
  also works offline
* the firmware itself belongs to the respective projects (MeshCore: MIT,
  Meshtastic: GPL-3.0)

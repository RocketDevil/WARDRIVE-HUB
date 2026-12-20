<div align="center">

# PURE UPLOADER HUB

**Wardrive &middot; ADS-B &middot; Mesh/LoRa &middot; Upload &middot; ESP32 Flashing**

[![Codeberg](https://img.shields.io/badge/Codeberg-RocketDevil%2FWARDRIVE--HUB-00e5ff)](https://codeberg.org/RocketDevil/WARDRIVE-HUB)
[![Flasher](https://img.shields.io/badge/Flasher-Codeberg%20Pages-00e5ff)](https://rocketdevil.codeberg.page/WARDRIVE-HUB/)
[![License](https://img.shields.io/badge/License-MIT-ffb300)](LICENSE)

A self-hosted dashboard for wardrivers: import your WiGLE CSVs, see them on the
map, and push them to 14 upload services - plus a browser-based ESP32 flasher
and a built-in update mechanism.

</div>

---

## Where to find it

| | |
|---|---|
| **Codeberg** (current home) | <https://codeberg.org/RocketDevil/WARDRIVE-HUB> |
| Flasher (live) | <https://rocketdevil.codeberg.page/WARDRIVE-HUB/> |
| **Download (ZIP)** | <https://github.com/RocketDevil/WARDRIVE-HUB/releases/download/v1.0.6/WardriveHub-1.0.6.zip> |
| Download (ZIP, zweite Quelle) | <https://codeberg.org/RocketDevil/WARDRIVE-HUB/releases/download/v1.0.6/WardriveHub-1.0.6.zip> |
| Release notes | <https://codeberg.org/RocketDevil/WARDRIVE-HUB/releases> (Codeberg) and <https://github.com/RocketDevil/WARDRIVE-HUB/releases> (GitHub) |
| GitHub (mirror) | <https://github.com/RocketDevil/WARDRIVE-HUB> |

The package is a **GitHub release asset** (the primary download): GitHub has
no size limit for release assets, while Codeberg's API truncates them at about
35 MB (the package is 43.6 MB). The very same ZIP is also attached to the
**Codeberg release** as a second source - that one has to be uploaded through
the web form, which does not truncate. The `version.json` the hub reads stays
on Codeberg Pages - only the file it points at lives on GitHub, so the pages
branch never grows by another 45 MB with every release. The *Source code (ZIP)*
/ *TAR.GZ* entries on a release page are the automatic repository archive, not
the program.

---

## Screenshots

| Dashboard | Map |
|---|---|
| ![Dashboard](images/hub-dashboard.png) | ![Map](images/hub-map.png) |

| Uploader | Flasher |
|---|---|
| ![Uploader](images/hub-uploader.png) | ![Flasher](images/flasher.png) |

---

## Quick start

**1. Download** the package (self-contained, no .NET required):
<https://github.com/RocketDevil/WARDRIVE-HUB/releases/download/v1.0.6/WardriveHub-1.0.6.zip>

**2. Run** it:

```
WardriveHub-1.0.6.zip -> extract -> run.cmd
```

The browser opens at <http://localhost:8787>.

**3. Configure** the upload targets in *Settings*, then scan your CSV folder in
the *Dashboard*. That is it - the originals can be deleted afterwards, the hub
keeps an archive and the map keeps working.

For access from your phone on the same network, use `run-lan.cmd` and open
`http://<pc-ip>:8787`.

---

## What is in this repository

| Folder | What it is |
|---|---|
| [`wardrive-hub/`](wardrive-hub/) | The hub itself - ASP.NET Core 8, no external packages. Import, map, uploader, settings, flasher page, cell helper for t0stbrot.net. |
| [`wardrive-flasher/`](wardrive-flasher/) | The standalone flasher that is published to the pages branch. Flashes MeshCore, Meshtastic and any ESP32 via Web Serial - no Python, no esptool, nothing installed. |
| [`sync.cmd`](sync.cmd) | Pushes `main` and `pages` to both forges and prints the status of the live URLs. |

Detailed documentation:

* [Hub guide](wardrive-hub/README.md) - data formats, targets, limits, API
* [Flasher guide](wardrive-flasher/README.md) - offsets, boot mode, boards

---

## Features

**Data**
* WiGLE 1.6 and Wigle 1.x CSVs, generic CSV, and the common variants
* Archive per track: original bytes, canonical WiGLE 1.6, GPS points, networks
* Map with heatmap, individual points, aircraft and mesh overlays, cell measurements
* ADS-B parser compatible with the Muninn reference implementation (7/7 fixtures)
* MeshCore / Meshtastic node parser, serial or file or URL

**Upload**
* 14 targets: WiGLE, WDGWars, Wardrift, OpenCellID, BeaconDB, THUGS(red),
  WarDrivingMapper, wardriving.cc, OpenWardrive and more
* Per-target format, credentials and options, credential test button
* Multi-file upload, favorites, CSV merge, daily budget and credit tracking
* **Converter**: turn a `.jsonl` (one JSON object per line) into any target
  payload - pick the format, pick the target, the page shows green when the
  API key is stored and red with a link to the settings when it is missing
* Limits are enforced exactly like the services do: 9 MB per file, 180 000
  rows, 240 MB per account and UTC day

**Flasher**
* MeshCore, Meshtastic and plain ESP32 binaries, correct offsets per file
* Chip detection, progress bar, erase-before-flash option
* Works in Chrome/Edge over Web Serial - the firmware never leaves the machine
* DE/EN language switch, also on the Codeberg Pages version

**Updates**
* The hub checks a `version.json` and shows an update banner on every page
* *Install & restart* downloads the ZIP, swaps the program files and
  restarts - your credentials and tracks are never touched

---

## Why the hub is local

The upload services (`api.wigle.net`, `wdgwars.pl`, `wardrift.net`,
`api.beacondb.net`, `t0stbrot.net`) do not send `Access-Control-Allow-Origin`,
so a pure browser uploader is blocked by CORS. The hub therefore runs on your
own machine and performs the uploads server side. Only the flasher and the
version file are hosted on Codeberg Pages.

## Where your data lives

By default in `%APPDATA%\WardriveHub\`, or - if the environment variable
`WARDROVE_HUB_DATA` is set - wherever you point it. Put a file named
`portable.dat` next to the executable to keep everything next to the program
(handy for a USB stick). An update only replaces the program files, never the
data.

## Issues and ideas

Something broken, or something missing? Both are welcome.

* **Got an issue?** Use the *bug report* template and send it in.
* **Got an idea to add to the hub?** Use the *feature request* template and send it in too.

Both are two clicks on the "New issue" button:
<https://codeberg.org/RocketDevil/WARDRIVE-HUB/issues/new/choose>

The templates ask for the things that actually help:

| In the bug report | In the feature request |
|---|---|
| Hub version (*Settings -> Version & Updates*) and your OS | What area is it about? |
| What you did, what you expected, what happened instead | What should the hub be able to do? |
| The relevant log excerpt - **all keys redacted** | Why would that be useful? |
| For parser problems: a few lines of the input file | Links, screenshots, examples |

One rule for both: **leave API keys and tokens out of the issue.** They belong
in your local data folder, not in a public thread.

Pull requests are welcome too - [CONTRIBUTING.md](CONTRIBUTING.md) has the
details and the checklist.

**Two forges:** the project lives on Codeberg and is mirrored to GitHub. The
issues and pull requests should go to Codeberg - the GitHub account is
currently suspended, so anything sent there is not seen.

`sync.cmd` pushes both branches (`main` and `pages`) to both forges and prints
the status of the live URLs. The GitHub side fails until the account is
restored; nothing is lost, the mirror catches up with the next run.

## License

MIT - see [LICENSE](LICENSE). Bundled third-party code keeps its own license:
`esptool-js` (Apache-2.0), `esp-web-tools` (Apache-2.0).

# PURE Flasher

Browser-Flasher fuer **MeshCore**, **Meshtastic** und alle **ESP32**-Varianten.
Laeuft komplett clientseitig ueber die Web-Serial-Schnittstelle - kein Python,
kein esptool, keine Installation. Firmware und Board werden nie von der Maschine
verlassen.

## Was es kann

* **Lokale Datei** - eigene `.bin` auswaehlen oder auf die Flaeche ziehen
* **MeshCore** - Releases von `meshcore-dev/MeshCore` direkt laden (Companion /
  Repeater / Room Server, alle Boards), Offset wird automatisch gesetzt
* **Meshtastic** - Index von `release.meshtastic.org`, je Board die passenden
  Dateien inkl. Partitions-Offsets
* **UF2** - Hinweis fuer nRF52/RP2040 (dort muss die `.uf2` auf das
  Board-Laufwerk gezogen werden) plus Links zu den offiziellen Flashern
* Chip-Erkennung, Fortschrittsbalken, Log
* **Sprache DE/EN** - der Umschalter oben rechts; Standard folgt der
  Systemsprache des Browsers, `?lang=de` / `?lang=en` erzwingt eine Sprache

## Datei-Offsets

| Datei | Offset |
|-------|--------|
| `*-merged.bin` (Bootloader + Partitions + App) | `0x0` |
| reine App-Binary (`*-<hash>.bin`) | `0x10000` |
| Meshtastic `.factory.bin` | `0x0` |
| Meshtastic `app0` | `0x10000` |

## Voraussetzungen

* Chrome oder Edge (Desktop) - Web Serial wird nicht von Firefox/Safari
  unterstuetzt
* `https://` oder `http://localhost` - Web Serial braucht einen sicheren Kontext.
  Auf GitHub Pages ist das automatisch erfuellt.
* Windows-Treiber fuer CP210x (Silicon Labs) bzw. CH340/CH9102 (WCH).
  ESP32-S3/C3 mit native USB kommen mit Windows zurecht.

## Geraet in den Bootloader-Modus bringen

Faellt der Flash mit *"Failed to initialize"* durch: **BOOT** halten, **RESET**
tappen, **BOOT** loslassen, dann erneut flashen.

## Lokal starten

```
python -m http.server 8080
# dann http://localhost:8080 aufrufen
```

## Auf GitHub Pages

Repository unter *Settings -> Pages* auf *Deploy from a branch* stellen
(`main` / root). Die Datei `.nojekyll` ist schon dabei, damit die
`lib/`-Dateien nicht von Jekyll angefasst werden.

## Hub-Version (`version.json`)

Neben `index.html` liegt eine `version.json`:

```json
{ "version": "1.0.1", "url": "https://github.com/<user>/<repo>/releases/download/v1.0.1/WardriveHub-1.0.1.zip", "notes": "..." }
```

Die Flasher-Seite laedt sie beim Start und zeigt oben die aktuelle Hub-Version
mit Download-Link. Dieselbe Datei ist die **Update-Quelle des Hubs**: in den
Hub-Einstellungen unter *Version & Updates -> Update-URL* eintragen, dann
meldet der Hub selbst, wenn eine neue Version vorliegt.

Geschrieben wird sie von `wardrive-hub\build-release.cmd <version>`.

## Lizenzen

* eigener Code: MIT
* `lib/esptool-js.bundle.js`: Espressif esptool-js, Apache-2.0
  (https://github.com/espressif/esptool-js) -/vendorisiert, damit der Flasher
  auch offline funktioniert
* Firmware selbst gehoert den jeweiligen Projekten (MeshCore: MIT,
  Meshtastic: GPL-3.0)

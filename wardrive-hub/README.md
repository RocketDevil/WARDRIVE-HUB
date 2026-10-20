# PURE UPLOADER HUB

Lokales Web-Tool (ASP.NET Core 8, laeuft auf `http://localhost:8787`) fuer
Wardrive-CSVs, ADS-B-Flugzeuge und LoRa-Mesh-Knoten:

* **Import** - CSVs einmalig einlesen, in der App archivieren
* **Karte** - gefahrene Strecken als Heatmap, dazu Flugzeuge und Mesh-Knoten
* **Uploader** - denselben Track an mehrere Datenbanken senden, zur Auswahl
* **Flasher** - MeshCore/Meshtastic/ESP32-Firmware im Browser flashen
* **Settings** - Credentials, Quellen, COM-Ports, Optionen

Der wichtigste Punkt: die App kopiert die CSV **einmalig** in ihre eigene
Datenbank. Danach kannst du die Original-Datei loeschen - Karte, Statistik und
Upload laufen weiter, weil Rohdaten, GPS-Punkte und die kanonische
Wigle-1.6-Datei im Projekt gespeichert sind.

---

## Drei Datenarten

Umschalter oben auf Dashboard, Uploader und Karte:

| Datenart | Quelle | Ziele |
|----------|--------|-------|
| **Wardrive** | CSV-Ordner | WiGLE, WDGWars, Wardrift, OpenCellID, beaconDB, THUGS, WarDrivingMapper, wardriving.cc, OpenWardrive, lokaler Testserver |
| **ADS-B** | dump1090/readsb-URL, Datei (.json/.log/.sbs) oder Mayhem-Konsole (COM) | WDGWars (Flugzeuge), Wardrift (Flugzeuge) |
| **Mesh / LoRa** | MeshCore-/Meshtastic-JSON (Datei, URL oder Konsole) | WDGWars (Mesh-Nodes) |

### ADS-B

Gelesen werden `{"now":…,"aircraft":[…]}` (readsb/tar1090/dump1090),
`{"ac":[…]}` (ADS-B Exchange v2), `{"acList":[…]}` (VRS), SBS-CSV (`.log`)
und das Mayhem-Log (`ADSB.TXT`).

Zwei Ziele:
* **WDGWars** - signierte Envelope: `data = base64(json)`, `nonce` = 16 Hex-Zeichen,
  `sig = HMAC-SHA256(apiKey, nonce + data)` als Hex. Der Key wird mit dem
  CSV-Upload geteilt.
* **Wardrift** - gzip-JSON an `/v1/ingest/signals` (`{"now":…,"aircraft":[…]}`).

Ein Ausreisserfilter (500 km vom Median) verhindert, dass WDGWars den ganzen
Batch mit *"Geographic span too large"* ablehnt.

### Mesh

Gelesen werden MeshCore-Kontaktlisten, Meshtastic-NodeInfos
(`{"nodes":{…}}`), `map.meshcore.io`-Exporte und Offline-Ping-Logs.

Der Upload nutzt den Slot `meshcore_nodes` in derselben signierten Envelope.
Wichtig: `type` ist immer `MESHCORE`, `network` ist `meshcore` oder
`meshtastic`, `node_id` sind 8-16 Hex-Zeichen klein, und die Rolle gehoert in
`node_type` - sonst akzeptiert der Server den Upload, importiert aber nichts.

### COM-Ports

Die Erkennung laeuft ueber `Get-PnpDevice -Class Ports` (funktioniert auch bei
Geraeten, die WMI als "Unknown" fuehrt) und liefert Port, VID/PID und einen
Chip-Hinweis: CP210x, CH340/CH9102, FTDI, Espressif nativ, Nordic nRF52,
RP2040, Mayhem.

---


## Starten

```
run.cmd
```

Der Browser geht automatisch auf <http://localhost:8787>. Beenden mit `Strg+C`.

Anderer Port:

```
set WARDROVE_HUB_PORT=9000
run.cmd
```

oder direkt:

```
dotnet run --urls http://localhost:8787
```

Fertigbauen (ohne SDK noetig, eigenstaendige .exe):

```
build.cmd
publish\wardrive-hub.exe --urls http://localhost:8787
```

Zugriff vom Handy im WLAN (alle Netzwerkkarten, Port bleibt 8787):

```
run-lan.cmd
```

---

## Ablauf

1. **Einstellungen** - CSV-Ordner eintragen (Standard:
   `J:\PURE WARDRIVER\Wigle CVS SAFES`), bei den Zielen die Credentials
   hinterlegen, "Testen" klicken.
2. **Dashboard** - "CSV-Ordner scannen". Die CSVs werden eingelesen und in
   `data\tracks` archiviert. Mit "Original loeschen" raeumt die App die
   Quelldateien danach weg.
3. **Karte** - alle Strecken ansehen, einzelne Tracks ein-/ausblenden,
   Netz-Punkte mit SSID/BSSID/RSSI anklicken.
4. **Uploader** - Tracks und Ziele waehlen, "Upload starten". Fortschritt und
   Antworten der Dienste stehen im Protokoll.

Zum Ausprobieren ohne echte Daten: `mock-server.cmd` starten und das Ziel
**Lokaler Testserver** waehlen. Der Eingang landet in `data\mock\incoming`.

---

## Ziele

Fast jede Datenbank nimmt die **Wigle-1.6-CSV** direkt - das ist das
kanonische Format der App. Was abweicht, erzeugt der Background-Converter im
Hintergrund (Dateien landen in `data\converted` und werden beim naechsten
Upload wiederverwendet).

| Ziel | Format | Auth | Anmerkung |
|------|--------|------|-----------|
| WiGLE | Wigle 1.6 CSV | HTTP Basic (Name + Token) | direkt, 180 MB/Datei |
| WDGWars | Wigle 1.6 CSV | `X-API-Key` | direkt, beide Headerzeilen Pflicht, ~10 000 Zeilen/Teil |
| Wardrift | Wigle 1.6 CSV **oder** JSON | `X-API-Key` | Modus umschaltbar (`csv` / `json`) |
| OpenCellID | Cell-CSV (`mcc,mnc,lac,cellid,lon,lat,...`) | Feld `key` | nur Mobilfunk-Zellen, Feld heisst `datafile` |
| beaconDB | JSON `items[]` | keins | Nachfolger von Mozilla MLS, WiFi+BLE+Zelle |
| THUGS(red) Wardrive | JSON `observations[]` | `Bearer wdrv_...` | max. 500 Zeilen / 1 MB je Request - **DK-Fokus** (Details unten) |
| WarDrivingMapper | JSON `records[]` | `Bearer <key>` | max. 500 Zeilen / 256 KB je Request |
| wardriving.cc | JSON-Array | `Bearer` (optional) | anonym auch moeglich |
| OpenWardrive | Wigle 1.6 CSV | `Bearer` | Dienst derzeit ausser Betrieb (503) |
| Lokaler Testserver | Wigle 1.6 CSV | keins | zum Testen, `mock-server.cmd` |

Neue Ziele kommen in `Services/TargetRegistry.cs` (Eintrag) und
`Services/TargetUploader.cs` (Payload + HTTP-Aufruf).

### THUGS(red) Wardrive - geprueft, aber DK-lastig

Messung gegen die live API (Bounding-Box-Abfragen, 2026-10-19):

| Gebiet | Access Points |
|--------|---------------|
| Daenemark | 100.000+ (Antwort-Cap) |
| Wien | 78.064 |
| Malmoe | 28.701 |
| **Deutschland gesamt** | **1** (Berlin, Koeln, Stuttgart, Ruhrgebiet: je 0) |
| CH/NL/BE/PL/CZ/NO/FI/UK/FR/IT/US | 0 |

* Das Archiv ist ein Hobby-Projekt der daenischen Community THUGS(red)
  (395.882 APs, 76 Uploads, 9 Mitwirkende). Die Stats-Seite fuehrt
  "Outside Denmark" mit ~120.000 Netzwerken als eigene Region.
* Der groesste Teil kommt von **einem** Mitwirkenden (`B3SK4R`), dessen
  Fahrten DK, AT und SE abdecken - an seinen SSIDs sieht man sein Auto.
* **Keine Geo-Sperre:** die Ingest-API prueft nur BSSID/Position/0,0.
  Deutsche Daten werden also angenommen und erscheinen als "Outside Denmark",
  aber ohne Postleitzahl/Kommune-Metadaten, weil die Geokodierung
  daenisch aufgebaut ist.
* Fuer komplette CSV-Dateien sieht die Doku den Web-Uploader
  (`/uploads/new`, mit Moderation) vor, nicht die Live-API - die ist fuer
  Rigs gedacht.

Fazit: technisch moeglich, aber der Nutzen fuer deutsches Coverage ist
gering. Die wirksamen Ziele fuer DE-Daten sind WiGLE, WDGWars, Wardrift,
beaconDB und OpenCellID.

---

## CSV-Formate

Beim Import wird das Format automatisch erkannt:

* **WiGLE 1.6** - Pre-Header `WigleWifi-1.6,...` + Header
  `MAC,SSID,AuthMode,FirstSeen,Channel,Frequency,RSSI,CurrentLatitude,...`
* **WiGLE v1** - Header `WigleFi,TestDate,Time,SSID,BSSID,RadioMode,Channel,Latitude,...`
  (wird auf 1.6 umgerechnet: Kanal -> Frequenz, `Type` -> `AuthMode`, Datum+Zeit -> `FirstSeen`)
* **generisch** - freie Header mit Latitude/Longitude (Alias-Tabelle in
  `Services/CsvParser.cs`)

Nicht parsebare Dateien werden uebersprungen, nicht zerstoert.

### Tracks zusammenfuehren

Im Uploader lassen sich mehrere Tracks zu **einer** CSV zusammenfuehren
(Button "Zusammenfuehren", optional ohne Duplikate). Das arbeitet auf dem
kanonischen Wigle-1.6-Stand und geht daher auch, wenn die Original-CSVs
schon geloescht sind. Idee uebernommen von
[Ringmast4r/csv-merger](https://github.com/Ringmast4r/csv-merger) (MIT).

---

## Flasher

Unter **Flasher** flashst du MeshCore-/Meshtastic-/ESP32-Firmware direkt aus
dem Browser - via Web Serial, ohne Python und ohne esptool.

* **Lokale Datei** - eigene `.bin` ziehen
* **MeshCore** - Releases von `meshcore-dev/MeshCore` laden, Board waehlen
* **Meshtastic** - Index von `release.meshtastic.org`, je Board die Dateien
  inkl. Partitions-Offsets
* **UF2** - nRF52/RP2040 brauchen den Drag-&-Drop-Weg
* **ESP Web Tools** - der offizielle Espressif-Flasher, liegt lokal im Projekt
  (`wwwroot\lib/esp-web-tools`, Apache-2.0)

**Offset frei waehlbar**: Standard `0x0` (zusammengebaute Images), `0x10000`
fuer reine App-Binaries, oder ein beliebiger Wert - Hex (`0x10000`) oder
Dezimal. "Offset automatisch waehlen" schlaegt die Vorgabe je Datei.

**Andere Flasher** (Reiter/Netz): ESPConnect (The Last Outpost Workshop),
MeshCore Flasher, Meshtastic Flasher, HaleHound, ESP Web Tools.

Firmware-Downloads laufen ueber den Hub (`/api/firmware/file?url=...`): der
Browser darf GitHub wegen CORS nicht direkt holen, der Hub laedt sie und
streamt sie durch.

Voraussetzung: Chrome/Edge und `https://` oder `http://localhost` (Web Serial
braucht einen sicheren Kontext). Fuer CP210x/CH340 muss der Windows-Treiber
installiert sein; ESP32-S3 mit native USB bringt Windows mit.

**Eigenes Repo:** `J:\PURE UPLOADER\wardrive-flasher` ist die standalone
Variante (nur HTML/CSS/JS + vendorisiertes `esptool-js`), direkt fuer
GitHub Pages geeignet. Pushen:

```
cd J:\PURE UPLOADER\wardrive-flasher
git init
git add .
git commit -m "PURE Flasher: MeshCore/Meshtastic/ESP32 im Browser"
gh repo create pure-flasher --public --source=. --push
```

Dann in den Repo-Einstellungen *Pages* auf *Deploy from a branch* stellen.

## Favoriten-Upload (Multi-Datei)

Im Uploader gibt es oben die Zeile **Favoriten-Upload**: eine Zeile =
eine Kombination aus Dateien und Zielen. Beim Start geht alles in einem Zug
raus - und jedes Ziel nimmt nur die Daten, die zu seiner Datenart passen:

```
Favorit "Wardrive + ADSB together"
  Dateien:  1 CSV (Wigle-Tracks) + ADS-B-Quelle (JSON)
  Ziele:    WiGLE, WDGWars, WDGWars (Flugzeuge), beaconDB
  -> WiGLE bekommt die CSV, WDGWars (Flugzeuge) die JSON, beaconDB die CSV
```

Quellen pro Zeile: Wigle-CSV (beliebige Tracks), ADS-B-Quelle, Mesh-Quelle.
Optionen: Original-CSV danach loeschen, oder nur konvertieren (ohne zu senden).
Gespeichert in `data\config.json` unter `favorites`.

---

## Oberflaeche

Vier Seiten plus Flasher, alle mit **Sprachumschaltung DE/EN**:

* Die Sprache folgt **automatisch der Systemsprache** des Browsers. Der
  Schalter `DE | EN` in der Kopfzeile ueberschreibt das dauerhaft
  (localStorage). Mit `?lang=en` / `?lang=de` laesst sich eine Sprache
  erzwingen.
* **Dashboard** - zwei Ansichten: *Kategorien* (eine Datenart im Fokus) und
  **Full Dash** (alle drei Kategorien nebeneinander in drei Spalten: Kennzahlen,
  Quelle, Datensaetze und Ziele je Kategorie).
* **Uploader** - Ziele und Tracks waehlen, Favoriten-Upload, Multi-File-Upload.
* **Karte** - Tracks, Heatmap, Flugzeuge und Mesh-Knoten je nach Kategorie.
* **Zellen** - Zellhelfer (siehe unten).
* **Flasher** - Firmware flashen.

### Multi-File-Upload

Rechts neben der Datenart-Umschaltung: mehrere Dateien auf einmal per
Drag&Drop oder Dateiauswahl.

* **Wardrive** - jede Datei wird ein eigener Track (Import wie aus dem Ordner)
* **ADS-B / Mesh** - alle Dateien werden zu *einer* Quelle zusammengefuegt
  (z.B. mehrere tar1090-History-Chunks), je ICAO bzw. Node-ID gewinnt der
  bessere Datensatz (Position vor allem, dann der juengste)

Die frisch importierten Tracks werden danach direkt vorausgewahlt - ein Klick
auf "Upload starten" reicht.

---

## Zellturm-Daten: t0stbrot.net

[docs@t0stbrot.net](https://docs.t0stbrot.net/) ist eine freie Community-Datenbank
fuer Mobilfunk-Zelltuerme (Provider, Tuerme, Messungen) neben IPv4/IPv6- und
DNS-APIs. Beitragen geht dort nur ueber das Webformular, also ist die
Anbindung eine **lese-Anbindung**:

* **Kartenlayer "Zellmessungen"** - `GET /api/public/cells/measurements/query.geojsonl`
  liefert alle Messungen (MCC/MNC/CID/LAC/PCI/ARFCN/dBm) als NDGeoJSON. In der
  Karte nach PLMN filtern (Voreinstellung 262/1 = Telekom Deutschland) - man
  sieht damit direkt, wo jemand mit einem Zellsscanner gefahren ist.
* **Turm & Provider nachschlagen** - im Popup einer Zelle (Wigle-Zellschluessel
  `MCCMNC_LAC_CellID`) liefert `GET /api/public/cells/info/lte` den Provider
  ("Telekom.de"), den Turm ("eNB 479") und dessen Position.

Beide Endpunkte sind oeffentlich und ohne Key. `t0stbrot.net` nennt seine
Endpunkte selbst als "nicht 100 % stabil" - deshalb faellt ein Ausfall der
Anbindung nicht weiter auf.

### Zellhelfer (Beitrag zu t0stbrot.net)

Unter **Zellen** sammelt der Hub alle Mobilfunk-Zellen aus den importierten
Wigle-CSVs (Typ GSM/WCDMA/LTE/NR, Schluessel `MCCMNC_LAC_CellID`) und macht
daraus die fertigen Formularwerte:

* **PLMN-Liste** - die Anbieter fuer das Formularfeld, getrennt durch `;`
* **Je Zelle** - Cell-ID, LAC, Standard (GSM/UMTS/LTE/NR), Position, dBm
* **"Pruefen"** - fragt t0stbrot.net ab, welche Zellen dort **schon** einem
  Turm zugeordnet sind. Nur die restlichen sind einen Beitrag wert.
* **"Kopieren"** - der fertige Block zum Abtippen

Der Bogen bei t0stbrot.net laeuft ueber die Weboberflaeche (Karte
rechtsklicken &rarr; *Create Tower*). Der Hub automatisiert die Seite
**nicht**, er liefert nur die Werte zum Eintragen.

---

## Grenzwerte (wie die Dienste selbst)

| Limit | Wert | Wo |
|-------|------|-----|
| Dateigroesse | 9 MB (Dienstlimit 10 MiB) | je Ziel einstellbar (`maxFileMb`) |
| Zeilen je Datei | 180 000 (Limit 200 000) | `maxRows` |
| Tagesbudget | 240 MB je Konto und UTC-Tag (Limit 256 MiB) | `dayBudgetMb` |

Das Tagesbudget wird je Konto (Bereich) und UTC-Tag in `data\budget.json`
gezaehlt - ein Neustart setzt es nicht zurueck. Wird es erreicht, bleiben die
restlichen Dateien liegen und der Auftrag meldet es.

Ausserdem: bereits gesendete Flugzeuge werden je Ziel und UTC-Tag gemerkt
(`data\sent.json`) - Wardrift schreibt ein Flugzeug nur einmal pro Tag gut.

---

## Referenzen und Parität

Die Umsetzung orientiert sich an drei Projekten von
[Yggdrasil-AI-labs](https://github.com/Yggdrasil-AI-labs) (alle MIT):

* **Muninn** (`adsb-to-wdgwars`) - ADS-B -> WDGWars
* **Heimdall** (`meshcore-to-wdgwars`) - Mesh -> WDGWars
* **gungnir** - HMAC-Transport, Retry, Cooldown

Der eingebaute ADS-B-Parser laeuft gegen die **Original-Testvektoren** von
Muninn (`tests/fixtures`, 7 Formate: dump1090, NDJSON, SBS, VRS, Stratux,
Mayhem, tar1090.gz). Ergebnis: **7 von 7 Fixtures byte-identisch** - der
Selbsttest laeuft in den Einstellungen oder per `GET /api/selftest/adsb`.

Uebernommene Details:

* **Envelope**: `data = base64(json)`, `nonce` = 16 Hex-Zeichen,
  `sig = HMAC-SHA256(apiKey, nonce + data)` als Hex
* **Retry**: 3 Versuche, Backoff 2/4/8 s bei 5xx und Netzwerkfehlern,
  `409 sequence_conflict` wird mit denselben Bytes wiederholt, 4xx nie
* **Silent-Drop**: ein `200 {"ok":true}` ohne jeden Zaehler gilt als Fehler
* **Flugzeug-Records**: `icao` (6 Hex gross), `callsign`, `lat`, `lon`,
  `alt_ft`, `speed_kt`, `heading`, `first_seen`, `type` = `ADSB`
* **Mesh-Records**: `node_id` (8-16 Hex klein), `node_type`, `name`, `lat`,
  `lon`, `rssi`, `first_seen`, `type` = `MESHCORE`, `network` = `meshcore`|`meshtastic`
* **Ausreisserfilter**: Positionen mehr als 500 km vom Median fliegen raus
* **JSON-Export**: `GET /api/live/adsb/export` liefert die dump1090-fa-JSON -
  genau die Datei, die das **WDGWars-Webformular** per Drag&Drop annimmt

---

```
data\
  config.json                 Einstellungen inkl. Credentials (lokale Datei)
  budget.json                 Tagesbudget je Konto und UTC-Tag
  sent.json                   bereits gesendete Flugzeuge je Tag
  tracks\
    index.json                Track-Metadaten
    <id>.raw.gz               Original-CSV (byte-identisch)
    <id>.wigle16.gz           kanonische WiGLE-1.6-CSV
    <id>.pts.bin              GPS-Punkte fuer die Karte
    <id>.net.gz               Netz-Infos (MAC/SSID/RSSI) fuer die Popups
  converted\<track>\<ziel>\  erzeugte Ziel-Payloads (Cache des Converters)
  firmware\                   lokal bereitgestellte Firmware fuer ESP Web Tools
  mock\incoming\              Eingang des lokalen Testservers
```

`data\config.json` enthaelt die API-Keys im Klartext. Sie wird nie an den
Browser zurueckgegeben (die Oberflaeche zeigt nur "gespeichert") und ist
durch `.gitignore` ausgeschlossen.

---

## Verteilung & Updates

### Release bauen

```
build-release.cmd 1.0.1 ^
  https://github.com/<user>/<repo>/releases/download ^
  https://<user>.github.io/<repo>/version.json
```

Argument 2 ist die Basis, unter der die Releases liegen (dorthin kommt das
ZIP), Argument 3 die URL der `version.json` auf der Page (die landet im
Hub unter *Einstellungen -> Version & Updates -> Update-URL*). Ohne die
beiden Argumente werden Platzhalter verwendet.

Erzeugt in `release\`:

| Datei | Inhalt |
|-------|--------|
| `WardriveHub\` | der ganze Programmordner (self-contained, kein .NET noetig) |
| `WardriveHub-1.0.1.zip` | Update-Paket (ca. 44 MB) |
| `version.json` | Versionsdatei fuer den Update-Check |

Die Version wird beim Publish gestempelt (`-p:Version=...`), die `.csproj`
bleibt unberuehrt. Laufzeitdaten (Credentials, Tracks, Budget) sind **nicht**
im ZIP - die liegen in `%APPDATA%\WardriveHub\` und bleiben beim Update erhalten.

### Update-Check einrichten

Die Versionsdatei liegt normalerweise neben dem Flasher auf GitHub Pages:

```
https://<user>.github.io/<repo>/version.json
```

Inhalt:

```json
{ "version": "1.0.1", "url": "https://github.com/<user>/<repo>/releases/download/v1.0.1/WardriveHub-1.0.1.zip", "notes": "..." }
```

Diese URL in **Einstellungen -> Version & Updates -> Update-URL** eintragen
und *Speichern*. Ab dann prueft der Hub bei jedem Seitenaufruf (Cache 10 min)
die Version und zeigt oben einen Banner:

```
UPDATE VERFUEGBAR   1.0.1 ist da - installiert: 1.0.0   [Installieren & neu starten] [manuell] [X]
```

* **Installieren & neu starten** - laedt das ZIP, legt es in
  `data\update\stage`, startet `apply-update.cmd`, das auf das Ende des
  laufenden Prozesses wartet, die Dateien ueber den Programmordner kopiert
  und den Hub neu startet.
* **manuell** - oeffnet den Download-Link im Browser.

Die Pruefung laeuft serverseitig (`GET /api/update/check`), der Browser muss
die Versionsdatei also gar nicht selbst laden. Ist keine Update-URL gesetzt,
passiert nichts (der Button *Nach Update suchen* meldet dann einen Fehler).

### GitHub Pages

`wardrive-flasher\` ist eine eigenstaendige, statische Seite (Flasher +
`version.json`). Repository auf *Settings -> Pages -> Deploy from a branch*
stellen, `.nojekyll` ist dabei. Der Flasher laeuft komplett im Browser
(Web Serial) - keine Installation, kein Python.

Der Hub selbst laeuft **nicht** auf GitHub Pages: `api.wigle.net`,
`wdgwars.pl`, `wardrift.net`, `api.beacondb.net` und `t0stbrot.net` senden
kein `Access-Control-Allow-Origin`, ein reiner Browser-Uploader waere dort
blockiert. Der Hub bleibt deshalb lokal (oder auf einem eigenen Server) und
nimmt die Uploads serverseitig vor.

### Daten und Updates

| Ort | Inhalt |
|-----|--------|
| `%APPDATA%\WardriveHub\` | Credentials, Tracks, Budget, Credits - bleibt beim Update erhalten |
| `WARDROVE_HUB_DATA` | Umgebungsvariable: damit liegt der Datenordner woanders, z.B. auf einem anderen Laufwerk |
| `data\update\stage\` | zwischenzeitlich geladenes Update-ZIP |
| Programmordner | nur Programmdateien - wird beim Update ersetzt |

Fuer einen USB-Stick: Datei `portable.dat` neben die Exe legen, dann liegen
die Daten in `data\` daneben und wandern beim Start nicht nach `%APPDATA%`.

---

* .NET 8 / ASP.NET Core Minimal API, keine externen Pakete
* Frontend: Vanilla JS + Leaflet 1.9.4 (+ leaflet.heat, MapLibre optional)
* Karte: Esri Dark Gray Canvas (ohne Key), OpenFreeMap-Vektor und OSM als Ebenen
* Punkte werden als Binärpuffer (`PTS1`) ausgeliefert - schnell bei vielen Punkten
* Style-Mix aus wdgwars.pl (Orbitron / Share Tech Mono, Cyan, Scanlines) und dem
  RocketGod-wdgwars-uploader-WebUI (Eck-Ticks, Verlaufstexte, Grid-Overlay)

### API (lokal)

| Endpunkt | Zweck |
|----------|-------|
| `GET /api/targets` | Ziel-Liste mit Credential-Status und Datenart |
| `GET/PUT /api/settings` | Einstellungen (Secrets maskiert) |
| `POST /api/settings/test` | Credential-Test je Ziel |
| `GET /api/ports` | erkannte COM-Ports mit VID/PID |
| `GET /api/selftest/adsb` | Parity-Test gegen die Muninn-Fixtures |
| `GET /api/budget` | Tagesbudget je Konto |
| `GET /api/sent` | heute bereits gesendete Datensaetze |
| `POST /api/scan/adsb` | ADS-B-Quelle einlesen |
| `POST /api/scan/mesh` | Mesh-Quelle einlesen |
| `GET /api/live/adsb` | letzter Flugzeug-Scan |
| `GET /api/live/adsb/export` | dump1090-fa JSON (Webformular) |
| `GET /api/live/mesh` | letzter Mesh-Scan |
| `GET /api/firmware/file?url=` | Firmware-Proxy (CORS) |
| `GET /api/firmware/manifest` | Manifest fuer ESP Web Tools |
| `GET /api/tracks` | importierte Tracks |
| `POST /api/tracks/import` | Ordner scannen |
| `POST /api/tracks/import-files` | Datei-Upload |
| `POST /api/tracks/merge` | mehrere Tracks zusammenfuehren |
| `DELETE /api/tracks/{id}` | Track loeschen |
| `GET /api/tracks/{id}/points` | GPS-Punkte (binär) |
| `GET /api/map/points` | alle Punkte fuer die Heatmap (binär) |
| `POST /api/upload` | Auftrag starten (`kind: wardrive \| adsb \| mesh`) |
| `GET /api/upload/status` | Fortschritt + Protokoll |
| `GET /api/version` | installierte Version, Datenpfad, Update-URL |
| `GET /api/update/check` | Versionsdatei pruefen (`?force=true` ohne Cache) |
| `POST /api/update/apply` | Update herunterladen, Programme ersetzen, neu starten |

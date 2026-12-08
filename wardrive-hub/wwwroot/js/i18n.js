// =====================================================================
// Sprachumschaltung DE / EN
// - Standard folgt der Systemsprache des Browsers
// - der Umschalter in der Kopfzeile ueberschreibt das dauerhaft
// =====================================================================

const I18N = {
  // Navigation
  'Dashboard': 'Dashboard',
  'Uploader': 'Uploader',
  'Karte': 'Map',
  'Zellen': 'Cells',
  'Zellhelfer · Beitrag fuer t0stbrot.net': 'Cell helper · contribution for t0stbrot.net',
  'Zellhelfer &middot; Beitrag fuer t0stbrot.net': 'Cell helper &middot; contribution for t0stbrot.net',
  'Zellhelfer · Contribution fuer t0stbrot.net': 'Cell helper · contribution for t0stbrot.net',
  'Aus den importierten Wigle-CSVs werden alle Mobilfunk-Zellen gesammelt (Typ GSM/WCDMA/LTE/NR). Mit':
    'All mobile network cells are collected from the imported Wigle CSVs (type GSM/WCDMA/LTE/NR). With',
  '"Pruefen"': '"Check"',
  'So trage ich es bei t0stbrot.net ein: Karte rechtsklicken →':
    'This is how I enter it at t0stbrot.net: right-click the map →',
  '→ Position bestaetigen, dann PLMN und Namen eintragen. Die Werte unten sind kopierfertig - die Seite selbst wird nicht automatisiert.':
    '→ confirm the position, then enter PLMN and name. The values below are ready to copy - the page itself is not automated.',
  '3 Zellen in 2 PLMN': '3 cells in 2 PLMNs',
  'Zellen aus deinen Scans': 'Cells from your scans',
  'Scans auswerten': 'Evaluate scans',
  'Alle pruefen': 'Check all',
  'Dein Name': 'Your name',
  'Beitragende(r)': 'Contributor',
  'PLMN-Liste kopieren': 'Copy PLMN list',
  'Karte oeffnen': 'Open map',
  'Formular-Schnellfuellung': 'Quick form fill',
  'Beitrag kopieren': 'copy',
  'kopieren': 'copy',
  "So geht's": "How it works",
  'CSVs erzeugen': 'Create the CSVs',
  'Der ESP32 legt beim Scan eine Wigle-CSV ab (Typ GSM/WCDMA/LTE/NR, MAC =':
    'The ESP32 writes a Wigle CSV while scanning (type GSM/WCDMA/LTE/NR, MAC =',
  'CSVs importieren': 'Import the CSVs',
  '"CSV-Ordner scannen". Ab dann sind die Daten im Hub - die Original-Datei kann weg.':
    '"Scan CSV folders" in the dashboard. After that the data is in the hub - the original file can go.',
  'Zellen auswerten': 'Evaluate the cells',
  '"Scans auswerten" holt alle Zellen aus den importierten Tracks.':
    '"Evaluate scans" collects all cells from the imported tracks.',
  '"Alle pruefen" fragt t0stbrot.net, welche Zellen dort schon einem Turm zugeordnet sind. Nur die restlichen sind einen Beitrag wert.':
    '"Check all" asks t0stbrot.net which cells are already assigned to a tower there. Only the rest are worth a contribution.',
  'Name eintragen': 'Enter your name',
  'Dein Name erscheint als Beitragender. Wird lokal gemerkt.':
    'Your name shows up as the contributor. It is stored locally.',
  'Turm eintragen': 'Add the tower',
  'die Karte rechtsklicken →': 'right-click the map →',
  '→ Position bestaetigen, dann PLMN-Liste und Name aus dem Block unten einfuegen.':
    '→ confirm the position, then paste the PLMN list and name from the block below.',
  'Die Seite bei t0stbrot.net wird': 'The page at t0stbrot.net is',
  'automatisiert - der Hub liefert nur die fertigen Werte zum Abtippen. Zusaetzlich laesst sich der Kartenlayer':
    'not automated - the hub only provides the finished values to type in. You can also load the map layer',
  'Zellmessungen': 'Cell measurements',
  'laden, um zu sehen, wo ueberhaupt schon gemessen wurde.':
    'to see where measurements have actually been taken.',
  'Alles zum Abtippen: Anbieter (PLMN) fuer das Formularfeld, dein Name und je Zelle die technischen Werte.':
    'Everything to type in: providers (PLMN) for the form field, your name and the technical values per cell.',
 '{0} Zellen in {1} PLMN': '{0} cells in {1} PLMNs',
  '{0} von {1} Zellen sind dort schon erfasst': '{0} of {1} cells are already recorded there',
  'Fehler: ': 'Error: ',
  'PLMN': 'PLMN',
  'Cell-ID': 'Cell ID',
  'Standard': 'Standard',
  'Status': 'Status',
  'Beitrag': 'Contribution',
  'neu': 'new',
  'Kopiert': 'Copied',
  'Kopieren nicht moeglich - bitte manuell markieren': 'Copy not possible - please select manually',
  'Pruefen fehlgeschlagen: ': 'Check failed: ',
  'Alle pruefen ': 'Check all ',
  'pruefe ...': 'checking ...',
  'werte aus ...': 'evaluating ...',
  'Zellbeobachtungen in den importierten Tracks': 'cell observations in the imported tracks',
  'Pruefen': 'Check',
  'nicht': 'not',
  'Keine Zellbeobachtungen in den importierten Tracks': 'No cell observations in the imported tracks',
  'noch keine Zellen - erst Tracks importieren, dann "Scans auswerten".':
    'no cells yet - import tracks first, then "Evaluate scans"',
  'Noch keine Zellen - erst Tracks importieren, dann "Scans auswerten".':
    'No cells yet - import tracks first, then "Evaluate scans".',
  'Anbieter (PLMN, getrennt durch ";"): ': 'Providers (PLMN, separated by ";"): ',
  'Beitragende(r): ': 'Contributor: ',
  'PLMN: ': 'PLMN: ',
  'Cell-ID: ': 'Cell ID: ',
  'LAC: ': 'LAC: ',
  'Standard: ': 'Standard: ',
  'Position: ': 'Position: ',
  't0stbrot.net - Create Tower': 't0stbrot.net - Create Tower',
  '# t0stbrot.net - Create Tower': '# t0stbrot.net - Create Tower',
  '# Zellen, die dort noch fehlen:': '# cells that are still missing there:',
  '# Anbieter (PLMN, getrennt durch ";"): ': '# providers (PLMN, separated by ";"): ',
  '# Beitragende(r): ': '# contributor: ',
  '# Cell-ID: ': '# Cell ID: ',
  '# LAC: ': '# LAC: ',
  '# PLMN: ': '# PLMN: ',
  '# Position: ': '# Position: ',
  '# Standard: ': '# Standard: ',
  'Einstellungen': 'Settings',
  'Flasher': 'Flasher',
  'Datenart': 'Category',
  'Bestand': 'Overview',
  'Auftragsliste': 'Upload jobs',
  'Speicherort der Einstellungen': 'Settings file location',
  'Multi-File-Upload': 'Multi-file upload',
  'Dateien hierher ziehen': 'drop files here',

  // Kopfzeilen der Karten
  'Bestand': 'Inventory',
  'Import': 'Import',
  'Upload-Ziele': 'Upload targets',
  'Credentials pflegen →': 'manage credentials →',
  'Letzte Tracks': 'Latest tracks',
  'Upload-Protokoll': 'Upload log',
  'Favoriten-Upload': 'Favourite upload',
  'Auftragsliste': 'Job list',
  'Erkannte Datensaetze': 'Detected records',
  'Erkannte COM-Ports': 'Detected COM ports',
  'Selbsttest': 'Self-test',
  'Andere Flasher': 'Other flashers',
  'Firmware': 'Firmware',
  'Geraet': 'Device',
  'Flashen': 'Flash',
  'Quelle': 'Source',
  'Ziele': 'Targets',
  'Tracks': 'Tracks',
  'Start': 'Start',
  'Optionen': 'Options',
  'Protokoll': 'Log',
  'Zieldateien': 'Target files',
  'Tracks (nur Wigle-CSV)': 'Tracks (Wigle CSV only)',
  'Dateien / Quellen': 'Files / sources',

  // Buttons
  'CSV-Ordner scannen': 'Scan CSV folders',
  'Neue Zeile': 'New row',
  'Bearbeiten': 'Edit',
  'Loeschen': 'Delete',
  'Speichern': 'Save',
  'Abbrechen': 'Cancel',
  'Alle': 'All',
  'Keiner': 'None',
  'Nicht hochgeladen': 'Not uploaded',
  'Bereits hochgeladene ausblenden': 'Hide already uploaded',
  '{0}x hochgeladen': '{0}x uploaded',
  '{0} gewaehlt · {1} sichtbar': '{0} selected · {1} shown',

  // Converter
  'JSONL einlesen · umwandeln · hochladen': 'Read JSONL · convert · upload',
  '1 · Datei': '1 · File',
  '2 · Umwandeln': '2 · Convert',
  '3 · Start': '3 · Start',
  'JSONL hierher ziehen': 'Drop JSONL here',
  '.jsonl / .ndjson / .jsonl.gz · eine JSON-Zeile pro Messung':
    '.jsonl / .ndjson / .jsonl.gz · one JSON line per reading',
  'Erkannt werden die ueblichen Felder:': 'The usual field names are recognized:',
  '. Ohne Position verworfene Zeilen werden beim Umwandeln mitgezaehlt.':
    '. Rows without a position are discarded and counted while converting.',
  'Gilt fuer den Download. Beim Upload baut der Hub das Format automatisch passend zum gewaehlten Ziel.':
    'Applies to the download. On upload the hub builds the format that fits the chosen target.',
  'Datei': 'File',
  'Groesse': 'Size',
  'API keys eintragen': 'Enter API keys',
  'WiGLE 1.6 CSV (kanonisch)': 'WiGLE 1.6 CSV (canonical)',
  'WiGLE v1 CSV (alt)': 'WiGLE v1 CSV (legacy)',
  'OpenCellID CSV (Zellen)': 'OpenCellID CSV (cells)',
  'API-Key hinterlegt': 'API key saved',
  'API-Key fehlt: ': 'API key missing: ',
  'Ziel derzeit nicht verfuegbar': 'Target currently unavailable',
  ' (deaktiviert)': ' (disabled)',
  ' - Key fehlt': ' - key missing',
  'Erst eine Datei waehlen': 'Choose a file first',
  'Kein Ziel gewaehlt': 'No target selected',
  'Nicht unterstuetzter Dateityp: ': 'Unsupported file type: ',
  'Datei gewaehlt: ': 'File selected: ',
  'Konvertiere und lade hoch nach ': 'Converting and uploading to ',
  'Konvertiere nach ': 'Converting to ',
  'Track angelegt: ': 'Track created: ',
  '  (': '  (',
  ' Zeilen)': ' rows)',
  'Hinweis: ': 'Note: ',
  'Auftrag gestartet - Fortschritt im Uploader': 'Job started - progress in the uploader',
  'Ergebnis: ': 'Result: ',
  'Fehler: ': 'Error: ',
  'Bereit - Datei hierher ziehen': 'Ready - drop a file here',
  'Ziele konnten nicht geladen werden: ': 'Could not load the targets: ',
  'Fertig: ': 'Done: ',
  ' heruntergeladen': ' downloaded',
  'Groesse': 'Size',
  'fuer den Upload baut der Hub': 'on upload the hub builds',
  'Fuer alle ausgewaehlten Ziele bereits hochgeladen - nichts zu tun.':
    'Already uploaded to every selected target - nothing to do.',
  'Archiv': 'Archive',
  'Zusammenfuehren': 'Merge',
  'Einpassen': 'Fit',
  'lade Zellmessungen ...': 'loading cell measurements ...',
  'Turm & Provider (t0stbrot)': 'Tower & provider (t0stbrot)',
  'frage ab ...': 'querying ...',
  'keine Info: ': 'no info: ',
  'Turm': 'Tower',
  'Turm zugeordnet': 'tower assigned',
  'kein Turm zugeordnet': 'no tower assigned',
  'Provider': 'Provider',
  '{0} Zellmessungen von': '{0} cell measurements from',
  'Neu laden': 'Reload',
  'Neu scannen': 'Rescan',
  'Quelle einlesen': 'Read source',
  'Quelle einstellen': 'Set source',
  'Upload starten': 'Start upload',
  'Releases laden': 'Load releases',
  'Meshtastic-Index laden': 'Load Meshtastic index',
  'Firmware bereitstellen': 'Provide firmware',
  'Verbinden & Flashen': 'Connect & flash',
  'Nur Chip erkennen': 'Detect chip only',
  'Flash vorher loeschen': 'Erase flash first',
  'Offset automatisch waehlen': 'Pick offset automatically',
  'ADS-B-Parity laufen lassen': 'Run ADS-B parity test',
  'JSON (Webformular)': 'JSON (web form)',
  'Original loeschen': 'Delete original',
  'Original-CSV nach Upload loeschen': 'Delete CSV after upload',
  'Original-CSV direkt nach dem Import loeschen': 'Delete CSV right after import',
  'Nach erfolgreichem Upload die Original-CSV loeschen': 'Delete the original CSV after a successful upload',
  'Nur hochladen': 'Upload only',
  'Nur konvertieren (kein Upload)': 'Convert only (no upload)',
  'Nur konvertieren (nicht senden)': 'Convert only (do not send)',
  'Beim Start automatisch importieren': 'Import automatically on start',
  'Konvertierung im Hintergrund erlauben': 'Allow background conversion',
  'Heatmap anzeigen': 'Show heatmap',
  'Einzelne Netz-Punkte anzeigen': 'Show individual network points',
  'Falls dir dieser Flasher nicht taugt - hier die Alternativen, alle ebenfalls im Browser:':
    'If this flasher does not suit you - here are the alternatives, all in the browser too:',
  'Jedes Ziel nimmt nur die Daten, die zu ihm passen.': 'Each target only takes the data that matches it.',

  // Tabellen-Spalten
  'Name': 'Name',
  'Dateien': 'Files',
  'Ziel': 'Target',
  'Track': 'Track',
  'Punkte': 'Points',
  'Zeit': 'Time',
  'Quelle': 'Source',
  'Status': 'Status',
  'Dateien': 'Files',
  'Groesse': 'Size',
  'Meldung': 'Message',
  'ICAO': 'ICAO',
  'Rufzeichen': 'Callsign',
  'Hoehe': 'Altitude',
  'Speed': 'Speed',
  'Kurs': 'Heading',
  'Position': 'Position',
  'Node-ID': 'Node ID',
  'Name': 'Name',
  'Typ': 'Type',
  'Netz': 'Network',
  'SNR': 'SNR',
  'Port': 'Port',
  'Chip': 'Chip',
  'VID:PID': 'VID:PID',
  'Verwendung': 'Use',
  'Baud': 'Baud',
  'URL': 'URL',
  'Datei': 'File',
  'Offset': 'Offset',
  'Modus': 'Mode',
  'Ordner': 'Folder',
  'Antwort': 'Response',

  // Beschreibungen
  'Die CSVs aus deinen Ordnern werden einmalig eingelesen und in der App gespeichert. Danach kannst du die Original-Dateien loeschen - Karte und Upload laufen weiter.':
    'The CSVs from your folders are read in once and stored in the app. Afterwards you can delete the originals - map and upload keep working.',
  'Eine Zeile = eine Kombination aus Dateien und Zielen. Beim Start geht alles in einem Zug raus:':
    'One row = one combination of files and targets. On start everything goes out in one go:',
  'Wigle 1.6 ist das kanonische Format. Ziele, die etwas anderes brauchen, bekommen ihre eigene Datei vom Background-Converter.':
    'Wigle 1.6 is the canonical format. Targets that need something else get their own file from the background converter.',
  'Der Browser spricht ueber Web Serial direkt mit dem Board - kein Python, kein Treiber-Tool. Funktioniert in Chrome/Edge auf http://localhost (sicherer Kontext). Fuer CP210x/CH340 muss der Windows-Treiber installiert sein, ESP32-S3/nativ bringt Windows mit.':
    'The browser talks to the board directly via Web Serial - no Python, no driver tool. Works in Chrome/Edge on http://localhost (secure context). For CP210x/CH340 the Windows driver must be installed, ESP32-S3/native comes with Windows.',
  'Vergleicht den eingebauten ADS-B-Parser mit den Testvektoren von Muninn (dump1090, NDJSON, SBS, VRS, Stratux, Mayhem, tar1090) - Feld fuer Feld.':
    'Compares the built-in ADS-B parser with the test vectors from Muninn (dump1090, NDJSON, SBS, VRS, Stratux, Mayhem, tar1090) - field by field.',
  'Es werden CP210x, CH340/CH9102, FTDI, Espressif-nativ, Nordic nRF52, RP2040 und Mayhem erkannt.':
    'CP210x, CH340/CH9102, FTDI, Espressif native, Nordic nRF52, RP2040 and Mayhem are detected.',
  'Ordner, aus denen die CSVs gelesen werden (einer pro Zeile)': 'Folders the CSVs are read from (one per line)',
  'Alle *.csv / *.wiglecsv in diesen Ordnern (inkl. Unterordner) werden eingelesen.':
    'All *.csv / *.wiglecsv in these folders (incl. subfolders) are read in.',
  'Die App behält Rohdaten, Punkte und die kanonische Wigle-1.6-Datei - die Strecke bleibt auf der Karte.':
    'The app keeps raw data, points and the canonical Wigle-1.6 file - the route stays on the map.',
  'Der Background-Converter schreibt ziel-spezifische Dateien in data\\converted und nutzt sie beim naechsten Upload erneut.':
    'The background converter writes target-specific files into data\\converted and reuses them on the next upload.',
  'bleiben lokal, werden nie an den Browser zurueckgegeben': 'stay local, are never returned to the browser',
  'Empfaengerposition (optional, als Referenz fuer den Ausreisserfilter)':
    'Receiver position (optional, as a reference for the outlier filter)',
  'Mayhem-Konsole eines PortaPack (VID 1D50). Baud 115200.': 'Mayhem console of a PortaPack (VID 1D50). Baud 115200.',
  'MeshCore/Meshtastic USB-Konsole. Baud 115200.': 'MeshCore/Meshtastic USB console. Baud 115200.',
  'MeshCore: Kontaktliste als JSON.': 'MeshCore: contact list as JSON.',
  'Meshtastic-Webserver: /json/nodes': 'Meshtastic web server: /json/nodes',
  'readsb/tar1090 liefern { "now": …, "aircraft": [ … ] }': 'readsb/tar1090 deliver { "now": …, "aircraft": [ … ] }',
  'Der Background-Converter schreibt ziel-spezifische Dateien in': 'The background converter writes target-specific files into',
  'Dieser Browser unterstuetzt Web Serial nicht - bitte Chrome oder Edge.':
    'This browser does not support Web Serial - please use Chrome or Edge.',
  'Web Serial kann das nicht - dafuer gibt es die offiziellen Flashers.':
    'Web Serial cannot do that - for that there are the official flashers.',
  'nRF52 (T-Echo, RAK, ThinkNode, Station) und RP2040 (PicoW) werden per UF2 geflasht: Board in DFU-/BOOT-Modus starten, das Laufwerk erscheint, .uf2-Datei auf das Laufwerk ziehen.':
    'nRF52 (T-Echo, RAK, ThinkNode, Station) and RP2040 (PicoW) are flashed via UF2: start the board in DFU/BOOT mode, the drive appears, drag the .uf2 file onto the drive.',
  'ESP Web Tools - der offizielle Espressif-Flasher (Apache-2.0, liegt lokal im Projekt). Erkennt den Chip selbst, fragt den Flash vorher ab und zeigt den Fortschritt. Die Firmware muss dafuer als Datei im Hub liegen - der Upload passiert beim Auswaehlen.':
    'ESP Web Tools - the official Espressif flasher (Apache-2.0, bundled with this hub). It detects the chip itself, asks before erasing the flash and shows the progress. The firmware has to be present in the hub as a file - the upload happens on selection.',
  '0x0 = zusammengebaute Images (Bootloader+Partitions+App) &middot; 0x10000 = reine App-Binary &middot; freie Eingabe moeglich.':
    '0x0 = merged images (bootloader+partitions+app) &middot; 0x10000 = app binary only &middot; free input possible.',
  'Keine Favoriten - "Neue Zeile" anlegen.': 'No favourites yet - create one with "New row".',

  // Platzhalter / Auswahloptionen
  'URL (dump1090 / readsb / tar1090)': 'URL (dump1090 / readsb / tar1090)',
  'Datei (aircraft.json, .log, .sbs)': 'File (aircraft.json, .log, .sbs)',
  'Datei (JSON mit Kontakten/Node-Infos)': 'File (JSON with contacts/node infos)',
  'Serielle Konsole (Mayhem / PortaPack)': 'Serial console (Mayhem / PortaPack)',
  'Serielle Konsole': 'Serial console',
  'Automatisch': 'Automatic',
  'Companion': 'Companion',
  'Repeater': 'Repeater',
  'Room Server': 'Room server',
  'Esri Dark Gray Canvas (Standard)': 'Esri Dark Gray Canvas (default)',
  'Vektor (OpenFreeMap, dunkel)': 'Vector (OpenFreeMap, dark)',
  'Kein Konto nötig': 'No account needed',

  // Laufzeittexte
  'bereit': 'ready',
  'nicht gelesen': 'not read',
  'keine Datei gewaehlt': 'no file selected',
  'noch nicht gelaufen': 'not run yet',
  'lade ...': 'loading ...',
  'geflasht:': 'flashed:',
  'nur konvertieren (kein Upload)': 'convert only (no upload)',
  'nichts gelesen': 'not read',
  'Letztes Update': 'Last update',
  'Quelle': 'Source',
  'Daten': 'Data',

  // Kacheln und Status (aus JS erzeugt)
  'Tracks': 'Tracks',
  'GPS-Punkte': 'GPS points',
  'Zeilen': 'Rows',
  'Zellen': 'Cells',
  'Uploads OK': 'Uploads OK',
  'Fehler': 'Errors',
  'Flugzeuge': 'Aircraft',
  'Knoten': 'Nodes',
  'Mit Position': 'With position',
  'OK': 'OK',
  'uebersprungen': 'skipped',
  'laeuft': 'running',
  'wartet': 'pending',
  'unbekannt': 'unknown',
  'unbekannt ': 'unknown ',

  // Weitere statische Texte
  'Noch keine Aktivitaet.': 'No activity yet.',
  'Fortschritt': 'Progress',
  'Aktuell': 'Current',
  'ARCHIV': 'Archive',
  'Ziele waehlen · Daten senden': 'pick targets · send data',
  'Wardrive · Import · Karte · Upload': 'wardrive · import · map · upload',
  'Einstellungen · PURE UPLOADER HUB': 'settings · PURE UPLOADER HUB',
  'Uploader · PURE UPLOADER HUB': 'uploader · PURE UPLOADER HUB',
  'Karte · PURE UPLOADER HUB': 'map · PURE UPLOADER HUB',
  'Flasher · PURE UPLOADER HUB': 'flasher · PURE UPLOADER HUB',
  'Lokaler Testserver': 'Local test server',
  'WDGWars (Flugzeuge)': 'WDGWars (aircraft)',
  'WDGWars (Mesh-Nodes)': 'WDGWars (mesh nodes)',
  'Wardrift (Flugzeuge)': 'Wardrift (aircraft)',
  'Wardrift (Flugzeuge als Datei)': 'Wardrift (aircraft as file)',
  'Nur hochladen': 'Upload only',

  // Ziel-Beschreibungen (kommen aus dem Backend)
  'Der Klassiker. Nimmt die Wigle-1.6-CSV direkt, ohne Konvertierung.':
    'The classic one. Takes the Wigle-1.6 CSV directly, without conversion.',
  'wdgwars.pl - nimmt Wigle 1.6 direkt. Beide Header-Zeilen muessen erhalten bleiben.':
    'wdgwars.pl - takes Wigle 1.6 directly. Both header lines must be preserved.',
  'wardrift.net - Modus CSV (roh, wie dein Skript) oder JSON (Envelope).':
    'wardrift.net - CSV mode (raw, like your script) or JSON (envelope).',
  'Nur Mobilfunk-Zellen. Der Converter schreibt daraus mcc,mnc,lac,cellid,lon,lat...':
    'Mobile network cells only. The converter writes mcc,mnc,lac,cellid,lon,lat...',
  'Nachfolger von Mozilla MLS. Braucht kein Konto - der Konverter baut die Geo-Items.':
    'Successor to Mozilla MLS. Needs no account - the converter builds the geo items.',
  'Daenisches Community-Archiv (395k APs). Schwerpunkt Daenemark, dazu Wien und Malmoe - Deutschland ist praktisch leer. Keine Geo-Sperre: deine Daten werden angenommen, erscheinen aber als \'Outside Denmark\' ohne Ortsangaben. Fuer ganze CSV-Dateien ist der Web-Uploader (Moderation) gedacht, nicht die Live-API.':
    'Danish community archive (395k APs). Focus on Denmark, plus Vienna and Malmoe - Germany is practically empty. No geo lock: your data is accepted, but appears as \'Outside Denmark\' without place details. For whole CSV files the web uploader (moderated) is meant, not the live API.',
  'wdgwars.pl - ADS-B-Flugzeuge ueber die signierte Envelope (HMAC-SHA256). Teilt den API-Key mit dem CSV-Upload. Nur Ziele mit Position werden uebertragen.':
    'wdgwars.pl - ADS-B aircraft via the signed envelope (HMAC-SHA256). Shares the API key with the CSV upload. Only targets with a position are transmitted.',
  'wdgwars.pl - MeshCore- und Meshtastic-Knoten im Slot \'meshcore_nodes\'. Teilt den API-Key mit dem CSV-Upload.':
    'wdgwars.pl - MeshCore and Meshtastic nodes in the \'meshcore_nodes\' slot. Shares the API key with the CSV upload.',
  'wardrift.net - ADS-B-Flugzeuge als gzip-JSON an /v1/ingest/signals. Teilt den API-Key mit dem CSV-Upload. Gutschrift einmal pro UTC-Tag je Flugzeug.':
    'wardrift.net - ADS-B aircraft as gzip JSON to /v1/ingest/signals. Shares the API key with the CSV upload. Credited once per UTC day per aircraft.',
  'wardrift.net - dump1090-JSON per Multipart an /v1/wardrive/logs. Braucht ein Session-Token (Anmeldung im Wardrift-Portal), nicht den API-Key. Dieselbe Datei laesst sich auch per Drag&Drop im WDGWars-Webformular nutzen.':
    'wardrift.net - dump1090 JSON via multipart to /v1/wardrive/logs. Needs a session token (sign in at the Wardrift portal), not the API key. The same file can also be dropped into the WDGWars web form.',
  'Schickt an http://127.0.0.1:8788/hub-upload - zum Ausprobieren, ohne echte Daten zu senden. Start: mock-server.cmd':
    'Sends to http://127.0.0.1:8788/hub-upload - for trying it out without sending real data. Start: mock-server.cmd',
  'Nimmt Wigle-CSV per Multipart. Der Dienst ist derzeit ausser Betrieb.':
    'Takes Wigle CSV via multipart. The service is currently down.',
  'Kleine Datenbank, JSON-Array. Token ist optional.':
    'Small database, JSON array. Token is optional.',
  'wardrivingmapper.com - JSON-Payload, max. 500 Zeilen und 256 KB pro Request.':
    'wardrivingmapper.com - JSON payload, max. 500 lines and 256 KB per request.',

  // Credential-Bezeichnungen und Hilfetexte
  'API Key': 'API key',
  'API Name': 'API name',
  'API Token': 'API token',
  'Session-Token': 'Session token',
  'Device-ID': 'Device ID',
  'Token (optional)': 'Token (optional)',
  'Dort steht der Token als \'Encoded for use\'': 'There the token is shown as \'Encoded for use\'',
  'Unter wigle.net/account -> API Access -> Name': 'At wigle.net/account -> API Access -> Name',
  'Zum WiGLE-Account': 'To the WiGLE account',
  'Unter wdgwars.pl/profile': 'At wdgwars.pl/profile',
  'Zum Profil': 'To the profile',
  'Charakter-Key aus dem Wardrift-Dashboard': 'Character key from the Wardrift dashboard',
  'Im Wardrift-Portal nach dem Anmelden - kein API-Key': 'In the Wardrift portal after signing in - not an API key',
  'Unter opencellid.org -> Profil': 'At opencellid.org -> profile',
  'beaconDB moechte einen beschreibenden User-Agent': 'beaconDB wants a descriptive user agent',
  'Freie Kennung fuer dein Geraet': 'Free identifier for your device',
  'Unter wardrive.thugs.red/tokens erzeugen': 'Create one at wardrive.thugs.red/tokens',
  'Unter wardrivingmapper.com/dashboard': 'At wardrivingmapper.com/dashboard',
  'Registrieren unter wardriving.cc/api/register': 'Register at wardriving.cc/api/register',

  // Chips
  'CP210x (Silicon Labs)': 'CP210x (Silicon Labs)',
  'CH9102 (WCH)': 'CH9102 (WCH)',
  'CH340/CH341 (WCH)': 'CH340/CH341 (WCH)',
  'Espressif nativ (USB-Serial-JTAG)': 'Espressif native (USB-Serial-JTAG)',

  // Flasher
  'Lokale Datei': 'Local file',
  'Noch keine Firmware bereitgestellt.': 'No firmware prepared yet.',
  '.bin / .uf2 hierher ziehen': 'drag .bin / .uf2 here',
  'oder klicken zum Auswaehlen': 'or click to select',
  '(Offset 0) oder App-Binary (Offset 0x10000)': '(offset 0) or app binary (offset 0x10000)',
  '= zusammengebaute Images (Bootloader+Partitions+App) ·': '= merged images (bootloader+partitions+app) ·',
  '= reine App-Binary · freie Eingabe moeglich.': '= app binary only · free input possible.',
  'Der Browser spricht ueber': 'The browser talks to the board directly via',
  'direkt mit dem Board - kein Python, kein Treiber-Tool. Funktioniert in Chrome/Edge auf':
    'the board directly - no Python, no driver tool. Works in Chrome/Edge on',
  '(sicherer Kontext). Fuer CP210x/CH340 muss der Windows-Treiber installiert sein, ESP32-S3/nativ bringt Windows mit.':
    '(secure context). For CP210x/CH340 the Windows driver must be installed, ESP32-S3/native comes with Windows.',
  'Web Serial kann das nicht - dafuer gibt es die offiziellen Flashers.':
    'Web Serial cannot do that - for that there are the official flashers.',
  'flashed: Board in DFU-/BOOT-Modus starten, das Laufwerk erscheint,':
    'flashed: start the board in DFU/BOOT mode, the drive appears,',
  '.uf2-Datei auf das Laufwerk ziehen': 'drag the .uf2 file onto the drive',
  'nRF52 (T-Echo, RAK, ThinkNode, Station) und RP2040 (PicoW) werden per':
    'nRF52 (T-Echo, RAK, ThinkNode, Station) and RP2040 (PicoW) are flashed via',
  'ESP Web Tools - der offizielle Espressif-Flasher (Apache-2.0, liegt lokal im Projekt). Erkennt den Chip selbst, fragt den Flash vorher ab und zeigt den Fortschritt. Die Firmware muss dafuer als Datei im Hub liegen - der Upload passiert beim Auswaehlen.':
    'ESP Web Tools - the official Espressif flasher (Apache-2.0, bundled with this hub). It detects the chip itself, asks before erasing the flash and shows the progress. The firmware has to be present in the hub as a file - the upload happens on selection.',
  'Web-Flasher fuer ESP32 mit Web Serial - gut geeignet, wenn der Hub-Flasher nicht passt.':
    'Web flasher for ESP32 using Web Serial - handy if the hub flasher does not suit you.',
  'Offizieller MeshCore-Flasher: ESP32 per Web Serial, nRF52 per WebUSB-DFU, UF2-Drag&Drop.':
    'Official MeshCore flasher: ESP32 via Web Serial, nRF52 via WebUSB DFU, UF2 drag & drop.',
  'Offizieller Meshtastic-Flasher mit 158 Board-Zielen, Update und Full-Install.':
    'Official Meshtastic flasher with 158 board targets, update and full install.',
  'Flasher fuer das HaleHound-CYD - ESP32-S3, schreibt direkt ins Wigle-Format.':
    'Flasher for the HaleHound CYD - ESP32-S3, writes straight into the Wigle format.',
  'Der offizielle Espressif-Flasher - liegt diesem Hub bereits bei (Reiter "ESP Web Tools").':
    'The official Espressif flasher - already bundled with this hub (tab "ESP Web Tools").',

  // Einstellungen / Dashboard
  'Ordner · Credentials · Ziele': 'folders · credentials · targets',
  'Punkte fuer die Heatmap (max.)': 'points for the heatmap (max.)',
  'und nutzt sie beim naechsten Upload erneut.': 'and reuses them on the next upload.',
  'in diesen Ordnern (inkl. Unterordner) werden eingelesen.':
    'are read in from these folders (incl. subfolders).',
  'Die CSVs werden einmalig eingelesen und gespeichert - danach kannst du die Originale loeschen.':
    'The CSVs are read in once and stored - afterwards you can delete the originals.',
  'Original-CSV nach erfolgreichem Upload loeschen': 'Delete the original CSV after a successful upload',
  'Alle gefahrenen Strecken': 'All driven routes',
  'Wardrive, ADS-B, Mesh / LoRa': 'Wardrive, ADS-B, Mesh / LoRa',
  'Wardrive · ADS-B · Mesh · Karte · Upload': 'wardrive · ADS-B · mesh · map · upload',
  'die CSV an die WiFi-Ziele, die ADS-B-JSON an die Flugzeug-Ziele, die Mesh-Liste an die Mesh-Ziele.':
    'the CSV to the WiFi targets, the ADS-B JSON to the aircraft targets, the mesh list to the mesh targets.',
  'Eine Zeile = eine Kombination aus Dateien und Zielen. Beim Start geht alles in einem Zug raus: die CSV an die WiFi-Ziele, die ADS-B-JSON an die Flugzeug-Ziele, die Mesh-Liste an die Mesh-Ziele. Jedes Ziel nimmt nur die Daten, die zu ihm passen.':
    'One row = one combination of files and targets. On start everything goes out in one go: the CSV to the WiFi targets, the ADS-B JSON to the aircraft targets, the mesh list to the mesh targets. Each target only takes the data that matches it.',
  'Kategorien': 'Categories',
  'auch': 'also',
  'Max. Dateigroesse (MB)': 'Max. file size (MB)',
  'Max. Zeilen je Datei': 'Max. lines per file',
  'Tagesbudget (MB)': 'Daily budget (MB)',
  'donate': 'Donate',
  'nein': 'no',
  'ja (kommerzielle Nutzung erlauben)': 'yes (allow commercial use)',
  '{0} Punkte in {1} Tracks': '{0} points in {1} tracks',
  '{0} Flugzeuge': '{0} aircraft',
  '{0} Knoten': '{0} nodes',

  // Ergaenzungen aus der DOM-Pruefung
  'Noch keine Tracks importiert.': 'No tracks imported yet.',
  'Keine Tracks importiert.': 'No tracks imported.',
  'Keine Tracks - erst im Dashboard importieren.': 'No tracks - import them in the dashboard first.',
  'Wigle-CSV (Tracks)': 'Wigle CSV (tracks)',
  'ADS-B-Quelle (JSON)': 'ADS-B source (JSON)',
  'Mesh-Quelle': 'Mesh source',
  'ADS-B-Quelle': 'ADS-B source',
  'CSV-Ordner': 'CSV folders',
  'Netz-Punkte': 'Network points',
  '0 gewaehlt': '0 selected',
  '1 gewaehlt': '1 selected',
  '{0} gewaehlt': '{0} selected',
  'fehlt: ': 'missing: ',
  ' fehlt': ' missing',
  'geflasht:': 'flashed:',
  'Stand ': 'as of ',
  'Fehler:': 'Error:',
  '(keiner)': '(none)',
  '(keiner)': '(none)',
  'z.B. ABCDE12345': 'e.g. ABCDE12345',
  'der kodierte Token': 'the encoded token',
  '64-stelliger Hex-Key': '64-char hex key',
  'Base32-Key': 'base32 key',
  'Bearer-Token aus dem Portal': 'bearer token from the portal',
  'Max. Dateigroesse (MB) - Dienstlimit 10': 'Max. file size (MB) - service limit 10',
  'Max. Zeilen je Datei - Dienstlimit 200000': 'Max. lines per file - service limit 200,000',
  'Tagesbudget (MB) - Dienstlimit 256': 'Daily budget (MB) - service limit 256',
  'readsb/tar1090 liefern': 'readsb/tar1090 deliver',
  '. Web Serial kann das nicht - dafuer gibt es die offiziellen Flashers.':
    '. Web Serial cannot do that - for that there are the official flashers.',
  '- der offizielle Espressif-Flasher (Apache-2.0, liegt lokal im Projekt). Erkennt den Chip selbst, fragt den Flash vorher ab und zeigt den Fortschritt. Die Firmware muss dafuer als Datei im Hub liegen - der Upload passiert beim Auswaehlen.':
    '- the official Espressif flasher (Apache-2.0, bundled with this hub). It detects the chip itself, asks before erasing the flash and shows the progress. The firmware has to be present in the hub as a file - the upload happens on selection.',

  // --- Update / Version
  'Version & Updates': 'Version & Updates',
  'Installierte Version': 'Installed version',
  'Update-URL (Versionsdatei)': 'Update URL (version file)',
  'Die Datei muss so aussehen:': 'The file must look like this:',
  'Nach Update suchen': 'Check for update',
  'Speicherort': 'Storage location',
  'Update verfuegbar': 'Update available',
  'Installieren & neu starten': 'Install & restart',
  'manuell': 'manual',
  'pruefe ...': 'checking ...',
  'verfuegbar': 'available',
  'aktuell': 'up to date',
  'Daten:': 'Data:',
  '(portabel)': '(portable)',
  'Update laeuft ...': 'Updating ...',
  'Update wird installiert - der Hub startet neu': 'Update is being installed - the hub will restart',
  'Update wird installiert, der Hub startet neu ...': 'Update is being installed, the hub will restart ...',
  'Update fehlgeschlagen: ': 'Update failed: ',
  'ist da - installiert:': 'is available - installed:',
    'Die Laufzeitdaten (Credentials, Tracks, Budget) liegen in %APPDATA%\\WardriveHub\\ - also ausserhalb des Programmordners. Ein Update ersetzt nur die Programmdateien, deine Daten bleiben erhalten. Fuer einen USB-Stick: lege neben der Exe die Datei portable.dat an, dann liegen die Daten in data\\ daneben.':
      'The runtime data (credentials, tracks, budget) lives in %APPDATA%\\WardriveHub\\ - outside of the program folder. An update only replaces the program files, your data is kept. For a USB stick: put the file portable.dat next to the exe, then the data lives in data\\ next to it.',

    // ------------------------------------- Flash-Modus (Full / Update)
    'Full flash': 'Full flash',
    'Update flash': 'Update flash',
    'keine Datei fuer diesen Modus': 'no file for this mode',
    'Offset 0x0 - Image mit Bootloader, Partitionen und App. Flash wird vorher geloescht.':
      'Offset 0x0 - image with bootloader, partitions and app. The flash is erased first.',
    'Offset 0x10000 - nur die App, Bootloader und Partitionen bleiben erhalten.':
      'Offset 0x10000 - only the app, bootloader and partitions stay untouched.',
    'Offset 0x0 - nur die "*-merged.bin" (Bootloader + Partitionen + App).':
      'Offset 0x0 - only the "*-merged.bin" files (bootloader + partitions + app).',
    'Offset 0x10000 - nur die App-Binaries, Bootloader und Partitionen bleiben erhalten.':
      'Offset 0x10000 - only the app binaries, bootloader and partitions stay untouched.',
    'Offset 0x0 - nur die Factory-Datei (Bootloader + Partitionen + App).':
      'Offset 0x0 - only the factory file (bootloader + partitions + app).',
    'Offset 0x10000 - nur die App-Dateien, Bootloader und Partitionen bleiben erhalten.':
      'Offset 0x10000 - only the app files, bootloader and partitions stay untouched.',
    'Quelle blockiert den Browser (kein CORS) - bitte den Hub starten':
      'The source blocks the browser (no CORS) - please start the hub'
  };

// Teil-Ersetzungen: kurze Vorgaenge, die mitten im Text stehen.
// Bewusst getrennt von I18N: eine Ersetzung darf nie wiederholt werden
// ("Typ" -> "Type" enthaelt "Typ" wieder - das waere endlos).
const I18N_PARTIAL = {
  'fehlt: ': 'missing: ',
  'geflasht:': 'flashed:',
  'Fehler:': 'Error:',
  'Stand ': 'as of ',
  'ist da - installiert:': 'is available - installed:'
};


const I18N_LANGS = [
  { id: 'de', label: 'DE' },
  { id: 'en', label: 'EN' }
];

function detectLang() {
  // ?lang=de / ?lang=en erzwingt die Sprache (praktisch fuer Testen und Deeplinks)
  const q = new URLSearchParams(location.search).get('lang');
  if (q && I18N_LANGS.some(l => l.id === q.toLowerCase())) return q.toLowerCase();

  const saved = localStorage.getItem('hub.lang');
  if (saved && I18N_LANGS.some(l => l.id === saved)) return saved;
  const nav = (navigator.language || 'en').toLowerCase();
  if (nav.startsWith('de')) return 'de';
  if (nav.startsWith('en')) return 'en';
  return 'en';
}

function currentLang() {
  if (!window._hubLang) window._hubLang = detectLang();
  return window._hubLang;
}

/**
 * Uebersetzt einen deutschen Quelltext. {0}, {1} ... werden ersetzt.
 * Unbekannte Texte bleiben unveraendert.
 */
function t(text, ...args) {
  let s = String(text);
  if (currentLang() === 'en') {
    const key = s.trim();
    if (I18N[key]) s = I18N[key];
  }
  for (let i = 0; i < args.length; i++) {
    s = s.replace('{' + i + '}', args[i]);
  }
  return s;
}
// Alias fuer Stellen, an denen der Text schon uebersetzt werden soll.
function tr(text, ...args) { return t(text, ...args); }

// Normalisiert Whitespace fuer den Abgleich mit dem Woerterbuch.
function normText(s) {
  return s.replace(/\s+/g, ' ').trim();
}

// Keys, die auch mitten im Text ersetzt werden duerfen. Voraussetzung: die
// Uebersetzung enthaelt selbst keinen anderen Key - sonst wiederholt sich
// die Ersetzung bei jedem Durchlauf ("Typ" -> "Type" -> "Typee" -> ...).
const PARTIAL_KEYS = Object.keys(I18N).filter(k => {
  const v = I18N[k];
  if (typeof v !== 'string') return false;
  // Enthaelt die Uebersetzung den Key selbst, waechst der Text bei jedem
  // Durchlauf ("Typ" -> "Type" -> "Typee" -> ...). Solche Keys nur treffgenau.
  if (v.includes(k)) return false;
  return !Object.keys(I18N).some(k2 => k2 !== k && k2.length > 1 && v.includes(k2));
}).sort((a, b) => b.length - a.length);

const PARTIAL_RE = PARTIAL_KEYS.length
  ? new RegExp('(' + PARTIAL_KEYS.map(k => k.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('|') + ')', 'g')
  : null;

/**
 * Ersetzt alle statischen Texte im Baum durch ihre Uebersetzung.
 * Text in <script> und <style> wird nicht angefasst.
 */
function applyI18n(root) {
  if (currentLang() !== 'en') return;
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT, {
    acceptNode: function (node) {
      const p = node.parentNode;
      if (!p) return NodeFilter.FILTER_REJECT;
      const tag = p.nodeName;
      if (tag === 'SCRIPT' || tag === 'STYLE' || tag === 'CODE' || tag === 'PRE') return NodeFilter.FILTER_REJECT;
      return node.nodeValue.trim().length > 0 ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_REJECT;
    }
  });
  const nodes = [];
  while (walker.nextNode()) nodes.push(walker.currentNode);

  for (const node of nodes) {
    const raw = node.nodeValue;
    const trimmed = raw.trim();
    const lead = raw.slice(0, raw.length - raw.trimStart().length);
    const trail = raw.slice(raw.trimEnd().length);
    const key = normText(trimmed);
    if (I18N[key]) {
      node.nodeValue = lead + I18N[key] + trail;
      continue;
    }
    // Text mit eingebetteten Begriffen: in EINEM Durchgang ersetzen.
    if (PARTIAL_RE) {
      const out = raw.replace(PARTIAL_RE, m => I18N[m] || m);
      if (out !== raw) node.nodeValue = out;
    }
  }

  // Platzhalter und Titel
  root.querySelectorAll('[data-i18n-ph]').forEach(el => {
    const key = el.getAttribute('data-i18n-ph');
    if (I18N[key]) el.placeholder = I18N[key];
  });
  root.querySelectorAll('[placeholder]').forEach(el => {
    const p = el.getAttribute('placeholder');
    if (I18N[p]) el.setAttribute('placeholder', I18N[p]);
    else if (PARTIAL_RE) {
      const out = p.replace(PARTIAL_RE, m => I18N[m] || m);
      if (out !== p) el.setAttribute('placeholder', out);
    }
  });
  root.querySelectorAll('[title]').forEach(el => {
    const t2 = el.getAttribute('title');
    if (I18N[t2]) el.setAttribute('title', I18N[t2]);
  });
}

/**
 * Baut den Sprachumschalter (DE | EN) in das gegebene Element.
 */
function setupLangSwitch(containerId) {
  const box = document.getElementById(containerId);
  if (!box) return;
  box.className = 'langbar';
  box.innerHTML = I18N_LANGS.map(l =>
    `<button data-lang="${l.id}" class="${l.id === currentLang() ? 'active' : ''}">${l.label}</button>`).join('');
  box.querySelectorAll('button').forEach(b => {
    b.addEventListener('click', () => {
      localStorage.setItem('hub.lang', b.dataset.lang);
      window._hubLang = b.dataset.lang;
      location.reload();
    });
  });
}

// =====================================================================
// Sprachumschaltung DE / EN fuer den Standalone-Flasher (GitHub Pages)
// - Standard folgt der Systemsprache des Browsers
// - der Umschalter in der Kopfzeile ueberschreibt das dauerhaft
// - ?lang=de / ?lang=en erzwingt eine Sprache
//
// Zwei Wege fuer die Uebersetzung:
//  1) Textknoten: der deutsche Quelltext ist der Schluessel
//     (unveraendertes Vorgehen wie im Hub)
//  2) data-i18n-html="key": der komplette Inhalt des Elements wird
//     ersetzt - fuer Absaetze mit <b>/<code> oder Entitaten
// =====================================================================

window.I18N = {
  // ---------------------------------------------------------- Kopfzeile
  'Hub-Version:': 'Hub version:',
  'Download': 'Download',

  // ---------------------------------------------------------- Firmware
  'Lokale Datei': 'Local file',
  '.bin hierher ziehen': 'drop the .bin here',
  'oder klicken zum Auswaehlen': 'or click to choose',
  '(Offset 0) oder App-Binary (Offset 0x10000)': '(offset 0) or app binary (offset 0x10000)',
  'Flash vorher loeschen': 'erase flash first',
  'Offset automatisch waehlen': 'choose offset automatically',
  'Releases laden': 'Load releases',
  'GitHub-Releases von meshcore-dev/MeshCore': 'GitHub releases from meshcore-dev/MeshCore',
  'Datei': 'File',
  'Groesse': 'Size',
  'Meshtastic-Index laden': 'Load Meshtastic index',
  'Zieldateien': 'Target files',

  // ---------------------------------------------------------- Flashen
  'Verbinden & Flashen': 'Connect & flash',
  'Nur Chip erkennen': 'Detect chip only',
  'keine Datei gewaehlt': 'no file selected',
  'Andere Flasher': 'Other flashers',
  'Falls dir dieser Flasher nicht taugt - hier die Alternativen, alle ebenfalls im Browser:':
    'If this flasher does not work for you - here are the alternatives, all in the browser as well:',
  'oeffnen': 'open',
  'waehlen': 'select',
  'nur Datei': 'file only',

  // ---------------------------------------------------------- Log-Meldungen
  'UF2-Dateien koennen nicht ueber Web Serial geflasht werden - auf das Board-Laufwerk ziehen.':
    'UF2 files cannot be flashed via Web Serial - drag them onto the board drive.',
  'Firmware gewaehlt: ': 'Firmware selected: ',
  'Firmware geladen: ': 'Firmware loaded: ',
  'lade ': 'loading ',
  'lade Releases ...': 'loading releases ...',
  'lade Index ...': 'loading index ...',
  'kein Release fuer ': 'no release for ',
  'Treffer': 'matches',
  'Fehler: ': 'Error: ',
  'MeshCore-Releases: ': 'MeshCore releases: ',
  'Meshtastic-Index: ': 'Meshtastic index: ',
  'Zieldateien: ': 'Target files: ',
  'Download: ': 'Download: ',
  'Web Serial wird von diesem Browser nicht unterstuetzt (Chrome/Edge noetig)':
    'Web Serial is not supported by this browser (Chrome/Edge required)',
  'Web Serial braucht einen sicheren Kontext - bitte https:// oder http://localhost verwenden':
    'Web Serial needs a secure context - please use https:// or http://localhost',
  'Port wird angefragt ...': 'Requesting port ...',
  'ROM-Handshake ...': 'ROM handshake ...',
  'Chip erkannt: ': 'Chip detected: ',
  'Keine Firmware gewaehlt': 'No firmware selected',
  'schreibe ': 'writing ',
  'Schreiben fertig - Geraet wird neugestartet ...': 'Write finished - device is restarting ...',
  'Flash-Fehler: ': 'Flash error: ',

  // ------------------------------------- Elemente mit data-i18n-html
  'subtitle':
    'MeshCore &middot; Meshtastic &middot; ESP32 &middot; in the browser',  'offset-note':
    '<code>0x0</code> = merged images (bootloader+partitions+app) &middot; ' +
    '<code>0x10000</code> = plain app binary &middot; free entry possible.',
  'uf2-hinweis':
    'nRF52 (T-Echo, RAK, ThinkNode, Station) and RP2040 (PicoW) are flashed via <b>UF2</b>: ' +
    'start the board in DFU/BOOT mode, the drive appears, <b>drag the .uf2 onto the drive</b>. ' +
    'Web Serial cannot do UF2 - for that the official flashers:',
  'webserial-hinweis':
    'Runs completely in the browser via <b>Web Serial</b> - no installation, no data leaves the computer. ' +
    'Requires Chrome/Edge and a secure context address (<code>https://</code> or <code>http://localhost</code>). ' +
    'For CP210x/CH340 the Windows driver must be installed.',

  // ------------------------------------- Flash-Modus (Full / Update)
  'Modus': 'Mode',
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
  'hint-manual': 'Manueller Offset - er hat Vorrang vor dem Modus:',
  'Quelle blockiert den Browser (kein CORS) - bitte den Hub starten':
    'The source blocks the browser (no CORS) - please start the hub'
};

const I18N_LANGS = [
  { id: 'de', label: 'DE' },
  { id: 'en', label: 'EN' }
];

function detectLang() {
  // ?lang=de / ?lang=en erzwingt die Sprache (praktisch fuer Deeplinks)
  const q = new URLSearchParams(location.search).get('lang');
  if (q && I18N_LANGS.some(l => l.id === q.toLowerCase())) return q.toLowerCase();

  const saved = localStorage.getItem('hub.lang');
  if (saved && I18N_LANGS.some(l => l.id === saved)) return saved;

  const nav = (navigator.language || 'de').toLowerCase();
  return nav.startsWith('en') ? 'en' : 'de';
}

function currentLang() {
  if (!window._flasherLang) window._flasherLang = detectLang();
  return window._flasherLang;
}

/** Uebersetzt einen deutschen Quelltext. Unbekannte Texte bleiben unveraendert. */
function t(text, ...args) {
  let s = String(text);
  if (currentLang() === 'en') {
    const key = s.trim();
    if (window.I18N[key]) s = window.I18N[key];
  }
  for (let i = 0; i < args.length; i++) s = s.replace('{' + i + '}', args[i]);
  return s;
}

function normText(s) {
  return s.replace(/\s+/g, ' ').trim();
}

/**
 * Ersetzt alle statischen Texte im Baum durch ihre Uebersetzung.
 * Text in <script>, <style>, <code> und <pre> wird nicht angefasst.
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
    const key = normText(raw.trim());
    if (window.I18N[key]) {
      const lead = raw.slice(0, raw.length - raw.trimStart().length);
      const trail = raw.slice(raw.trimEnd().length);
      node.nodeValue = lead + window.I18N[key] + trail;
    }
  }

  // Elemente, deren kompletter Inhalt ersetzt wird
  root.querySelectorAll('[data-i18n-html]').forEach(el => {
    const key = el.getAttribute('data-i18n-html');
    if (window.I18N[key]) el.innerHTML = window.I18N[key];
  });

  // Platzhalter und Titel
  root.querySelectorAll('[data-i18n-ph]').forEach(el => {
    const key = el.getAttribute('data-i18n-ph');
    if (window.I18N[key]) el.placeholder = window.I18N[key];
  });
  root.querySelectorAll('[placeholder]').forEach(el => {
    const p = el.getAttribute('placeholder');
    if (window.I18N[p]) el.setAttribute('placeholder', window.I18N[p]);
  });
  root.querySelectorAll('[title]').forEach(el => {
    const t2 = el.getAttribute('title');
    if (window.I18N[t2]) el.setAttribute('title', window.I18N[t2]);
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
      window._flasherLang = b.dataset.lang;
      location.reload();
    });
  });
}

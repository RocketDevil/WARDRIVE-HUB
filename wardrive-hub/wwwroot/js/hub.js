// Gemeinsame Helfer fuer alle Seiten.

async function api(path, options = {}) {
  const res = await fetch(path, {
    headers: options.body ? { 'Content-Type': 'application/json' } : undefined,
    ...options
  });
  if (!res.ok) {
    let detail = res.statusText;
    try { const j = await res.json(); detail = j.error || detail; } catch { }
    throw new Error(detail);
  }
  const type = res.headers.get('content-type') || '';
  if (type.includes('application/json')) return await res.json();
  if (type.includes('octet-stream')) return await res.arrayBuffer();
  return await res.text();
}

let toastTimer = null;
function toast(msg, kind = '') {
  const box = document.getElementById('toast');
  if (!box) return;
  box.textContent = msg;
  box.className = 'show ' + kind;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { box.className = kind; }, 4200);
}

function esc(s) {
  return String(s ?? '').replace(/[&<>"']/g, c => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
  }[c]));
}

function fmtBytes(n) {
  if (!n) return '0 B';
  const u = ['B', 'KB', 'MB', 'GB'];
  const i = Math.min(u.length - 1, Math.floor(Math.log(n) / Math.log(1024)));
  return (n / Math.pow(1024, i)).toFixed(i === 0 ? 0 : 1) + ' ' + u[i];
}

function fmtNum(n) {
  return (n ?? 0).toLocaleString('de-DE');
}

// Passt die Schriftgroesse an die Laenge der Zahl an, damit grosse
// Werte (z.B. 388.349) nicht aus der Kachel laufen.
function numSize(v) {
  const len = fmtNum(v).length;
  if (len <= 4) return '38px';
  if (len <= 6) return '31px';
  if (len <= 8) return '25px';
  if (len <= 11) return '20px';
  return '16px';
}

function fmtDate(s) {
  if (!s) return '-';
  const d = new Date(s);
  if (isNaN(d)) return '-';
  return d.toLocaleString('de-DE', { day: '2-digit', month: '2-digit', year: '2-digit', hour: '2-digit', minute: '2-digit' });
}

function fmtTime(s) {
  const d = new Date(s);
  if (isNaN(d)) return '--:--:--';
  return d.toLocaleTimeString('de-DE', { hour12: false });
}

function statusTag(status) {
  const map = {
    Success: ['ok', 'OK'],
    Failed: ['bad', 'Fehler'],
    Skipped: ['warn', 'uebersprungen'],
    Running: ['info', 'laeuft'],
    Pending: ['', 'wartet'],
    Unknown: ['', 'unbekannt']
  };
  const m = map[status] || ['', status || '-'];
  return `<span class="tag ${m[0]}">${m[1]}</span>`;
}

// ------------------------------------------------------------- Update

/**
 * Prueft serverseitig, ob eine neue Version vorliegt, und zeigt einen
 * Hinweis-Balken an. "Installieren & neu starten" laedt die ZIP herunter,
 * ersetzt die Programmdateien und startet den Hub neu.
 */
async function checkUpdate() {
  try {
    const r = await api('/api/update/check');
    if (r && r.available) showUpdateBanner(r);
  } catch (e) { /* Update-Pruefung ist optional */ }
}

function showUpdateBanner(r) {
  if (document.getElementById('update-banner')) return;
  const wrap = document.querySelector('.wrap');
  if (!wrap) return;

  const el = document.createElement('div');
  el.id = 'update-banner';
  el.className = 'updatebar';
  el.innerHTML = `
    <span class="utag">Update verfuegbar</span>
    <span class="utxt"><b>${esc(r.latest)}</b> ist da - installiert: ${esc(r.current)}</span>
    <span class="uspacer"></span>
    <button class="btn sm amber" id="btn-update-install">Installieren &amp; neu starten</button>
    <a class="btn ghost sm" id="btn-update-manual" href="${esc(r.url || '#')}" target="_blank" rel="noopener">manuell</a>
    <button class="btn ghost sm" id="btn-update-hide">X</button>`;
  wrap.prepend(el);
  applyI18n(el);

  el.querySelector('#btn-update-hide').addEventListener('click', () => el.remove());
  el.querySelector('#btn-update-install').addEventListener('click', async () => {
    const btn = el.querySelector('#btn-update-install');
    btn.disabled = true;
    btn.textContent = t('Update laeuft ...');
    try {
      await api('/api/update/apply', { method: 'POST', body: '{}' });
      toast(t('Update wird installiert - der Hub startet neu'), 'ok');
      setTimeout(() => { document.body.innerHTML = '<div style="padding:40px;font-family:monospace">' + t('Update wird installiert, der Hub startet neu ...') + '</div>'; }, 1500);
    } catch (e) {
      toast(t('Update fehlgeschlagen: ') + e.message, 'bad');
      btn.disabled = false;
      btn.textContent = 'Installieren & neu starten';
    }
  });
}

// Aktiven Menuepunkt markieren.
document.addEventListener('DOMContentLoaded', () => {
  const here = location.pathname.split('/').pop() || 'index.html';
  document.querySelectorAll('nav.tabs a').forEach(a => {
    const target = a.getAttribute('href');
    if (target === here || (here === '' && target === 'index.html')) a.classList.add('active');
  });
  setTimeout(checkUpdate, 1500);
});

// ------------------------------------------------------------ Datenarten

const KINDS = [
  { id: 'wardrive', label: 'Wardrive', icon: '📶' },
  { id: 'adsb', label: 'ADS-B', icon: '✈' },
  { id: 'mesh', label: 'Mesh / LoRa', icon: '📡' }
];

function currentKind() {
  // Deep-Link: ?kind=adsb|mesh|wardrive setzt die Datenart.
  const q = new URLSearchParams(location.search).get('kind');
  if (q) {
    const found = KINDS.find(k => k.id === q.toLowerCase() ||
      k.label.toLowerCase() === q.toLowerCase());
    if (found) {
      localStorage.setItem('hub.kind', found.id);
      return found.id;
    }
  }
  const k = localStorage.getItem('hub.kind');
  return KINDS.find(x => x.id === k) ? k : 'wardrive';
}

function setKind(id) {
  localStorage.setItem('hub.kind', id);
  location.reload();
}

// Zeichnet den Umschalter in ein Element mit der ID "kindbar".
function renderKindBar(containerId) {
  const box = document.getElementById(containerId);
  if (!box) return;
  const cur = currentKind();
  box.className = 'kindbar';
  box.innerHTML = KINDS.map(k =>
    `<button data-kind="${k.id}" class="${k.id === cur ? 'active' : ''}">
       <span>${k.icon}</span><span>${k.label}</span>
     </button>`).join('');
  box.querySelectorAll('button').forEach(b => {
    b.addEventListener('click', () => setKind(b.dataset.kind));
  });
}

// Filtert eine Ziel-Liste nach der aktiven Datenart.
function filterTargetsByKind(list) {
  const cur = currentKind();
  const label = KINDS.find(k => k.id === cur).label;
  const match = { wardrive: 'Wardrive', adsb: 'ADS-B', mesh: 'Mesh / LoRa' }[cur];
  return list.filter(t => (t.kinds || []).includes(match));
}

// Multi-File-Upload: mehrere Dateien auf einmal einlesen.
// Wardrive -> Import als Tracks, ADS-B/Mesh -> als eine Quelle zusammenfuehren.
function setupMultiFileUpload(inputId, boxId, kind, onDone) {
  const input = document.getElementById(inputId);
  const box = document.getElementById(boxId);
  if (!input || !box) return;

  const hint = box.querySelector('.mfup-hint');
  const btn = box.querySelector('.mfup-btn');

  async function send(files) {
    if (!files || !files.length) return;
    box.classList.add('busy');
    if (hint) hint.textContent = files.length + ' Datei(en) werden gelesen ...';
    try {
      const fd = new FormData();
      for (const f of files) fd.append('files', f, f.name);
      fd.append('kind', kind || currentKind());
      const r = await fetch('/api/tracks/import-files', { method: 'POST', body: fd });
      const j = await r.json();
      if (hint) {
        hint.textContent = j.note || (j.imported !== undefined
          ? `${j.imported} importiert, ${j.skipped} uebersprungen`
          : 'fertig');
      }
      if (window.toast) {
        const msg = j.note || `${j.imported || 0} Datei(en) importiert`;
        toast(msg, (j.failed || 0) > 0 ? 'bad' : 'ok');
      }
      if (onDone) onDone(j);    } catch (e) {
      if (hint) hint.textContent = 'Fehler: ' + e.message;
    } finally {
      box.classList.remove('busy');
      input.value = '';
    }
  }

  btn.addEventListener('click', () => input.click());
  input.addEventListener('change', () => send([...input.files]));

  ['dragenter', 'dragover'].forEach(ev => box.addEventListener(ev, e => {
    e.preventDefault(); box.classList.add('over');
  }));
  ['dragleave', 'drop'].forEach(ev => box.addEventListener(ev, e => {
    e.preventDefault(); box.classList.remove('over');
  }));
  box.addEventListener('drop', e => {
    const files = [...(e.dataTransfer.files || [])];
    send(files);
  });
}


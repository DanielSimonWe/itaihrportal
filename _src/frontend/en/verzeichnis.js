/* ITAIHR Verzeichnis: alle automatisch importierten und freigegebenen Einträge je Bereich – Suche, Filter, Seitenweise Anzeige */
(() => {
  const EN = document.documentElement.lang === 'en';
  const $ = s => document.querySelector(s);
  const esc = s => String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const T = EN ? {
    jobs: 'Jobs', trainings: 'Training', software: 'Software', ai: 'AI', providers: 'Service providers', news: 'News', events: 'Events',
    all: 'All', allC: 'All countries', search: 'Search title, company, place or keyword', found: n => `${n.toLocaleString('en-GB')} entries`,
    more: 'Show more', feat: 'Featured', ad: 'Ad', none: 'No entries match your filters.', open: { jobs: 'Apply with employer', trainings: 'To the course', software: 'To the vendor', ai: 'View', providers: 'Website', news: 'Read article', events: 'Event page' },
    mode: 'Work model', entry: 'Entry level only', fmt: 'Format', sub: 'Type', online: 'Online only', upcoming: 'Upcoming',
    free: 'free', loading: 'Loading entries …', err: 'The directory could not be loaded.', stand: 'As of', lic: 'Licence', stars: 'GitHub stars',
    oss: 'Open source only', src: 'Source', min: 'min', unverified: 'Unverified',
  } : {
    jobs: 'Jobs', trainings: 'Schulungen', software: 'Software', ai: 'KI', providers: 'Dienstleister', news: 'Nachrichten', events: 'Events',
    all: 'Alle', allC: 'Alle Länder', search: 'Titel, Unternehmen, Ort oder Stichwort suchen', found: n => `${n.toLocaleString('de-DE')} Einträge`,
    more: 'Weitere anzeigen', feat: 'Hervorgehoben', ad: 'Anzeige', none: 'Keine Einträge zu Ihren Filtern.', open: { jobs: 'Beim Arbeitgeber bewerben', trainings: 'Zum Kurs', software: 'Zum Anbieter', ai: 'Ansehen', providers: 'Website', news: 'Artikel lesen', events: 'Zur Veranstaltung' },
    mode: 'Arbeitsmodell', entry: 'Nur Einstieg', fmt: 'Format', sub: 'Art', online: 'Nur online', upcoming: 'Demnächst',
    free: 'kostenlos', loading: 'Einträge werden geladen …', err: 'Das Verzeichnis konnte nicht geladen werden.', stand: 'Stand', lic: 'Lizenz', stars: 'GitHub-Sterne',
    oss: 'Nur Open Source', src: 'Quelle', min: 'Min.',
  };
  const KEYS = ['jobs', 'trainings', 'software', 'ai', 'providers', 'news', 'events'];
  const PAGE = 30, cache = {};
  let key = KEYS.includes(location.hash.slice(1)) ? location.hash.slice(1) : 'jobs', shown = PAGE, counts = {};

  const fmtDate = iso => { if (!iso || iso.length < 10) return ''; const [y, m, d] = iso.split('-'); return EN ? `${d}/${m}/${y}` : `${d}.${m}.${y}`; };
  const load = k => cache[k] || (cache[k] = (window.ITAI && ITAI.hasApi
    ? ITAI.api('/api/dir/' + k)
    : fetch(`data/dir/${k}.json`).then(r => { if (!r.ok) throw new Error(r.status); return r.json(); })));

  function tabs() {
    $('#dirTabs').innerHTML = KEYS.map(k => `<button class="chip" role="tab" aria-selected="${k === key}" data-k="${k}">${esc(T[k])}${counts[k] != null ? ` <span class="dir__n">${counts[k].toLocaleString(EN ? 'en-GB' : 'de-DE')}</span>` : ''}</button>`).join('');
  }
  function opts(sel, vals, label) {
    const cur = sel.value; sel.innerHTML = `<option value="">${esc(label)}</option>` + vals.map(v => `<option${v === cur ? ' selected' : ''}>${esc(v)}</option>`).join('');
  }
  function filtersFor(rows) {
    const c = [...new Set(rows.map(r => r.c).filter(Boolean))].sort((a, b) => a.localeCompare(b));
    opts($('#dirCountry'), c, T.allC);
    const f2 = $('#dirF2'), chk = $('#dirChk');
    let vals = [], lab = '', chkLab = '';
    if (key === 'jobs') { vals = [...new Set(rows.map(r => r.m).filter(Boolean))]; lab = T.mode; chkLab = T.entry; }
    else if (key === 'trainings') { vals = [...new Set(rows.map(r => r.fm).filter(Boolean))]; lab = T.fmt; }
    else if (key === 'ai') { vals = [...new Set(rows.map(r => r.st).filter(Boolean))]; lab = T.sub; }
    else if (key === 'events') { chkLab = T.online; }
    else if (key === 'software') { chkLab = T.oss; }
    else if (key === 'news' || key === 'providers') { vals = [...new Set(rows.map(r => r.k).filter(Boolean))].sort(); lab = EN ? 'Category' : 'Kategorie'; }
    f2.hidden = !vals.length; if (vals.length) opts(f2, vals.sort(), `${lab}: ${T.all}`);
    chk.closest('label').hidden = !chkLab; $('#dirChkL').textContent = chkLab;
  }
  function match(r, q) {
    if (!q) return true;
    const hay = (r.t + ' ' + r.p + ' ' + r.l + ' ' + r.c + ' ' + (r.g || []).join(' ') + ' ' + r.k + ' ' + (r.d || '')).toLowerCase();
    return q.split(/\s+/).every(w => hay.includes(w));
  }
  function card(r) {
    const meta = [r.p && r.p !== r.t ? r.p : '', r.l || r.c, key === 'events' ? fmtDate(r.dt) + (r.end && r.end !== r.dt ? ' – ' + fmtDate(r.end) : '') : fmtDate(r.dt)].filter(Boolean);
    const chips = [];
    if (key === 'jobs') { r.m && chips.push(r.m); r.e && chips.push(EN ? 'Entry level' : 'Einstieg'); r.a && chips.push(r.a); }
    if (key === 'trainings') { r.fm && chips.push(r.fm); r.pr && chips.push(r.pr); r.min && chips.push(`${Math.round(r.min)} ${T.min}`); }
    if (key === 'ai') { r.st && chips.push(r.st); r.lic && r.lic !== 'NOASSERTION' && chips.push(r.lic); r.s && chips.push('★ ' + r.s.toLocaleString(EN ? 'en-GB' : 'de-DE')); }
    if (key === 'software') { r.os && chips.push('Open Source'); r.lic && r.lic !== 'NOASSERTION' && chips.push(r.lic); r.s && chips.push('★ ' + r.s.toLocaleString(EN ? 'en-GB' : 'de-DE')); }
    if (key === 'events') { r.on && chips.push('Online'); r.tp && chips.push(r.tp); }
    (r.g || []).slice(0, 2).forEach(g => chips.length < 5 && !chips.includes(g) && chips.push(g));
    if (r.verified === false) chips.unshift(T.unverified);
    return `<li class="dir__card${r.f ? ' dir__card--feat' : ''}">
      ${r.f ? `<span class="dir__feat">${esc(T.feat)} · ${esc(T.ad)}</span>` : ''}
      <h3><a href="${esc(r.u)}" target="_blank" rel="noopener noreferrer">${esc(r.t)}</a></h3>
      <p class="dir__meta">${meta.map(esc).join(' · ')}</p>
      ${r.d ? `<p class="dir__desc">${esc(r.d)}</p>` : ''}
      ${chips.length ? `<p class="dir__chips">${chips.map(c => `<span class="tag">${esc(c)}</span>`).join('')}</p>` : ''}
      <a class="dir__go" href="${esc(r.u)}" target="_blank" rel="noopener noreferrer">${esc(T.open[key])} →</a>
    </li>`;
  }
  let rows = [];
  function render(reset) {
    if (reset) shown = PAGE;
    const q = $('#dirQ').value.trim().toLowerCase(), c = $('#dirCountry').value, f2 = $('#dirF2').hidden ? '' : $('#dirF2').value, chk = !$('#dirChk').closest('label').hidden && $('#dirChk').checked;
    const res = rows.filter(r => match(r, q) && (!c || r.c === c) && (!f2 || [r.m, r.fm, r.st, r.k].includes(f2)) &&
      (!chk || (key === 'jobs' ? r.e : key === 'events' ? r.on : key === 'software' ? r.os : true)));
    $('#dirCount').textContent = T.found(res.length);
    $('#dirList').innerHTML = res.length ? res.slice(0, shown).map(card).join('') : `<li class="muted">${esc(T.none)}</li>`;
    const more = $('#dirMore'); more.hidden = res.length <= shown; more.textContent = `${T.more} (${(res.length - shown).toLocaleString(EN ? 'en-GB' : 'de-DE')})`;
  }
  async function select(k, push) {
    key = k; tabs(); $('#dirList').innerHTML = `<li class="muted">${esc(T.loading)}</li>`; $('#dirMore').hidden = true;
    if (push) history.replaceState(null, '', '#' + k);
    $('#dirH').textContent = T[k];
    try { rows = await load(k); filtersFor(rows); render(true); }
    catch (e) { $('#dirList').innerHTML = `<li class="muted">${esc(T.err)}</li>`; }
  }
  document.addEventListener('click', e => { const b = e.target.closest('[data-k]'); if (b && $('#dirTabs').contains(b)) select(b.dataset.k, true); });
  $('#dirMore').addEventListener('click', () => { shown += PAGE; render(false); });
  let tm; $('#dirQ').addEventListener('input', () => { clearTimeout(tm); tm = setTimeout(() => render(true), 180); });
  ['#dirCountry', '#dirF2', '#dirChk'].forEach(s => $(s).addEventListener('change', () => render(true)));
  window.addEventListener('hashchange', () => { const k = location.hash.slice(1); if (KEYS.includes(k) && k !== key) select(k, false); });
  const indexReq = (window.ITAI && ITAI.hasApi) ? ITAI.api('/api/dir') : fetch('data/dir/index.json').then(r => r.json());
  indexReq.then(d => {
    counts = d.counts || {}; tabs();
    const total = Object.values(counts).reduce((a, b) => a + b, 0);
    $('#dirTotal').textContent = total.toLocaleString(EN ? 'en-GB' : 'de-DE'); $('#dirStand').textContent = fmtDate(d.stand);
  }).catch(() => {});
  select(key, false);
})();

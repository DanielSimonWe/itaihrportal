/* ITAIHR – HR Schulungen: Auswahl HR / IT & HR / AI & HR mit Filtern (Startseite kompakt, Unterseite vollständig) */
(() => {
  const root = document.getElementById('tb');
  const D = window.ITAI_TRAININGS_HR;
  if (!root || !D) return;
  const EN = (document.documentElement.lang || 'de').startsWith('en');
  const compact = root.dataset.mode === 'compact';
  const board = root.dataset.board || (EN ? 'ai-training-hr.html' : 'ki-schulungen-hr.html');
  const $ = s => root.querySelector(s);
  const esc = s => String(s == null ? '' : s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const T = EN ? {
    all: 'All', cat: 'Category', area: 'Topic area', allAreas: 'All topic areas', fmt: 'Format', q: 'Search', ph: 'Title, provider or keyword', free: 'Free courses only',
    fmts: { online: 'Online / live online', pres: 'Classroom', self: 'Self-paced / e-learning' },
    found: n => `${n} ${n === 1 ? 'course' : 'courses'} found`, more: n => `Show more (${n})`, none: 'No matching courses. Adjust the filters or', reset: 'reset them',
    dur: 'Duration', date: 'Dates', open: 'To the provider', newTab: ' (opens in new tab)', toBoard: n => `All ${n} HR training courses`
  } : {
    all: 'Alle', cat: 'Kategorie', area: 'Themenbereich', allAreas: 'Alle Themenbereiche', fmt: 'Format', q: 'Suche', ph: 'Titel, Anbieter oder Stichwort', free: 'Nur kostenlose Angebote',
    fmts: { online: 'Online / Live-Online', pres: 'Präsenz', self: 'Selbststudium / E-Learning' },
    found: n => `${n} ${n === 1 ? 'Schulung' : 'Schulungen'} gefunden`, more: n => `Weitere anzeigen (${n})`, none: 'Keine passenden Schulungen. Passen Sie die Filter an oder', reset: 'setzen Sie sie zurück',
    dur: 'Dauer', date: 'Termin', open: 'Zum Anbieter', newTab: ' (öffnet in neuem Tab)', toBoard: n => `Alle ${n} HR Schulungen ansehen`
  };
  const fmtOf = f => {
    const s = String(f || '').toLowerCase(), r = [];
    if (/online|virtual|virtuell|fernkurs|fernstudium|webinar|blended/.test(s)) r.push('online');
    if (/präsenz|presence|classroom|vor ort|inhouse|blended|wien|berlin|münchen|köln|dortmund|zwickau|stuttgart|frankfurt|magdeburg|münster/.test(s)) r.push('pres');
    if (/e-learning|selbststudium|self-paced|modul|lernpfad|module|learning path/.test(s)) r.push('self');
    return r.length ? r : ['pres'];
  };
  const CATS = ['HR', 'IT & HR', 'AI & HR'];
  const items = D.items.map(i => ({ ...i, fm: fmtOf(i.f), free: /kostenlos|free/i.test(i.p || '') })).sort((a, b) => CATS.indexOf(a.g) - CATS.indexOf(b.g));
  const st = { g: '', a: '', fm: '', free: false, q: '' };
  const P = new URLSearchParams(location.search);
  Object.keys(st).forEach(k => { if (P.has(k)) st[k] = k === 'free' ? P.get(k) === '1' : P.get(k); });
  if (st.g && !CATS.includes(st.g)) st.g = '';

  root.innerHTML = `
    <div class="jb-top">
      <div class="jb-seg" role="group" aria-label="${T.cat}">${[['', T.all], ...CATS.map(c => [c, c])].map(([v, l]) => `<button type="button" class="jb-seg__b" data-v="${esc(v)}" aria-pressed="false">${esc(l)} <span class="tb-n">${v ? items.filter(i => i.g === v).length : items.length}</span></button>`).join('')}</div>
    </div>
    ${compact ? '' : `<div class="filters" role="group" aria-label="Filter">
      <label class="field field--grow"><span>${T.q}</span><input type="search" id="tbQ" placeholder="${T.ph}"></label>
      <label class="field"><span>${T.area}</span><select data-s="a"><option value="">${T.allAreas}</option></select></label>
      <label class="field"><span>${T.fmt}</span><select data-s="fm"><option value="">${T.all}</option>${Object.entries(T.fmts).map(([k, l]) => `<option value="${k}">${l}</option>`).join('')}</select></label>
      <label class="check check--inline"><input type="checkbox" data-s="free"> <span>${T.free}</span></label>
    </div>`}
    <p class="count" aria-live="polite"></p>
    <ul class="cards" role="list"></ul>
    <div class="more">${compact ? `<a class="btn btn--primary" data-board href="${board}"></a>` : '<button class="btn btn--ghost" type="button" data-more hidden></button>'}</div>`;

  const qEl = $('#tbQ');
  function fillAreas() {
    const sel = $('[data-s="a"]'); if (!sel) return;
    const cnt = {}; items.filter(i => !st.g || i.g === st.g).forEach(i => cnt[i.a] = (cnt[i.a] || 0) + 1);
    const order = Object.keys(D.areas);
    sel.length = 1;
    order.filter(k => cnt[k]).forEach(k => sel.add(new Option(`${D.areas[k]} (${cnt[k]})`, k)));
    if (!cnt[st.a]) st.a = ''; sel.value = st.a;
  }
  const PAGE = compact ? 6 : 24; let shown = PAGE;
  const match = i => {
    const q = st.q.trim().toLowerCase();
    return (!st.g || i.g === st.g) && (!st.a || i.a === st.a) && (!st.fm || i.fm.includes(st.fm)) && (!st.free || i.free) &&
      (!q || [i.t, i.v, i.f, i.x, D.areas[i.a]].join(' ').toLowerCase().includes(q));
  };
  const card = i => `<li class="card">
      <div class="card__tags"><span class="tag tag--cat">${esc(i.g)}</span><span class="tag">${esc(D.areas[i.a] || '')}</span></div>
      <h3>${esc(i.t)}</h3>
      <p class="card__prov">${esc(i.v)}</p>
      <p class="card__desc">${esc(i.x)}</p>
      <dl class="card__meta"><dt>${T.fmt}</dt><dd>${esc(i.f)}</dd>${i.dur ? `<dt>${T.dur}</dt><dd>${esc(i.dur)}</dd>` : ''}${i.dt ? `<dt>${T.date}</dt><dd>${esc(i.dt)}</dd>` : ''}</dl>
      <div class="card__foot"><span class="price">${esc(i.p)}</span><a class="link-btn" href="${esc(i.u)}" target="_blank" rel="noopener noreferrer">${T.open}<span class="sr-only">${T.newTab}</span> ↗</a></div>
    </li>`;
  function syncUrl() {
    if (compact) return;
    const u = new URLSearchParams();
    Object.entries(st).forEach(([k, v]) => { if (v) u.set(k, v === true ? '1' : v); });
    history.replaceState(null, '', location.pathname + (u.toString() ? '?' + u : '') + location.hash);
  }
  function render() {
    root.querySelectorAll('.jb-seg__b').forEach(b => b.setAttribute('aria-pressed', String(b.dataset.v === st.g)));
    const L = items.filter(match);
    $('.count').textContent = T.found(L.length);
    $('.cards').innerHTML = L.length ? L.slice(0, shown).map(card).join('') :
      `<li class="card"><p>${T.none} <button type="button" class="ulink" data-reset>${T.reset}</button>.</p></li>`;
    const m = $('[data-more]'); if (m) { m.hidden = L.length <= shown; m.textContent = T.more(L.length - shown); }
    const b = $('[data-board]'); if (b) { b.textContent = T.toBoard(items.length); b.href = board + (st.g ? '?g=' + encodeURIComponent(st.g) : ''); }
    syncUrl();
  }
  root.addEventListener('click', e => {
    const s = e.target.closest('.jb-seg__b');
    if (s) { st.g = s.dataset.v; shown = PAGE; fillAreas(); render(); return; }
    if (e.target.closest('[data-more]')) { shown += PAGE; render(); return; }
    if (e.target.closest('[data-reset]')) {
      Object.assign(st, { g: '', a: '', fm: '', free: false, q: '' }); if (qEl) qEl.value = '';
      root.querySelectorAll('select').forEach(x => x.value = ''); const c = $('[data-s="free"]'); if (c) c.checked = false;
      fillAreas(); render();
    }
  });
  root.addEventListener('change', e => {
    const k = e.target.dataset.s; if (!k) return;
    st[k] = e.target.type === 'checkbox' ? e.target.checked : e.target.value; shown = PAGE; render();
  });
  if (qEl) { qEl.value = st.q; let t; qEl.addEventListener('input', () => { clearTimeout(t); t = setTimeout(() => { st.q = qEl.value; shown = PAGE; render(); }, 150); }); }
  const fmS = $('[data-s="fm"]'); if (fmS) fmS.value = st.fm;
  const frS = $('[data-s="free"]'); if (frS) frS.checked = st.free;
  fillAreas(); render();
})();

/* ITAIHR – EU HR Jobbörse: Stellen und Projektangebote mit Filtern (Startseite kompakt, Unterseite vollständig) */
(() => {
  const root = document.getElementById('jb');
  if (!root || !window.ITAI_JOBS) return;
  const EN = (document.documentElement.lang || 'de').startsWith('en');
  const compact = root.dataset.mode === 'compact';
  const board = root.dataset.board || 'hr-tech-jobs.html';
  const $ = s => root.querySelector(s);
  const esc = s => String(s == null ? '' : s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const T = EN ? {
    all: 'All', jobs: 'Jobs', projects: 'Project offers', cat: 'Category', area: 'Area', allAreas: 'All areas', mode: 'Work model', contract: 'Contract', land: 'Country', allLands: 'All countries', q: 'Search', ph: 'Title, company, location or keyword', entry: 'Entry level only (internship, student job, trainee, junior)',
    found: n => `${n} ${n === 1 ? 'result' : 'results'}`, more: n => `Show more (${n})`, none: 'No matching offers. Adjust the filters or', reset: 'reset them', posted: 'posted', view: 'View at employer', apply: 'Apply internally', applyNeed: 'Please sign in first.', applyOk: 'Application sent internally.', applyAsk: 'Short internal application for this TESTJOBS posting:', interest: 'Express interest', start: 'Start', dur: 'Duration', load: 'Workload', proj: 'Project', entryTag: 'Entry level', newTab: ' (opens in new tab)',
    toBoard: (j, p) => p ? `All ${j} jobs and ${p} project offers in the EU HR job board` : `All ${j} jobs in the EU HR job board`, noProj: 'No project offers are published at the moment. Companies can post projects via', noProjLink: 'Advertise', noProjUrl: 'advertise.html#bestellen', modes: ['Remote', 'Hybrid', 'On-site'], contracts: ['Permanent', 'Fixed-term', 'Part-time', 'Student job / internship', 'Freelance / project']
  } : {
    all: 'Alle', jobs: 'Stellen', projects: 'Projektangebote', cat: 'Kategorie', area: 'Bereich', allAreas: 'Alle Bereiche', mode: 'Arbeitsmodell', contract: 'Vertragsart', land: 'Land', allLands: 'Alle Länder', q: 'Suche', ph: 'Titel, Unternehmen, Ort oder Stichwort', entry: 'Nur Einstieg (Praktikum, Werkstudium, Trainee, Junior)',
    found: n => `${n} ${n === 1 ? 'Angebot' : 'Angebote'} gefunden`, more: n => `Weitere anzeigen (${n})`, none: 'Keine passenden Angebote. Passen Sie die Filter an oder', reset: 'setzen Sie sie zurück', posted: 'veröffentlicht', view: 'Beim Arbeitgeber ansehen', interest: 'Interesse melden', start: 'Start', dur: 'Dauer', load: 'Auslastung', proj: 'Projekt', entryTag: 'Einstieg', newTab: ' (öffnet in neuem Tab)',
    toBoard: (j, p) => p ? `Alle ${j} Stellen und ${p} Projektangebote in der EU HR Jobbörse` : `Alle ${j} Stellen in der EU HR Jobbörse`, noProj: 'Derzeit sind keine Projektangebote veröffentlicht. Unternehmen können Projekte über', noProjLink: 'Für Anbieter', noProjUrl: 'anbieter.html#bestellen', modes: ['Remote', 'Hybrid', 'Vor Ort'], contracts: ['Festanstellung', 'Befristet', 'Teilzeit', 'Werkstudium/Praktikum', 'Freelance/Projekt']
  };
  const CATS = ['HR', 'IT & HR', 'AI & HR'];
  const fmt = iso => { if (!iso) return ''; const [y, m, d] = iso.split('-'); return EN ? `${d}/${m}/${y}` : `${d}.${m}.${y}`; };
  const teaser = s => {
    const t = String(s == null ? '' : s).replace(/<[^>]+>/g, ' ').replace(/&nbsp;/gi, ' ').replace(/\s+/g, ' ').trim();
    if (t.length <= 180) return t;
    const cut = t.slice(0, 180);
    const sp = cut.lastIndexOf(' ');
    return (sp > 80 ? cut.slice(0, sp) : cut).replace(/[.,;:!?-]+$/, '') + ' …';
  };

  /* Felder für Live-Daten ohne Kategorie ergänzen */
  const guessG = j => j.g || (/workday|successfactors|sap|hris|hr-it|hr it|analytics|daten|data|it /i.test(j.a || '') ? 'IT & HR' : /ki|ai/i.test(j.a || '') ? 'AI & HR' : 'HR');
  const guessV = j => j.v || (/werkstudent|working student|intern|praktik/i.test(j.t) ? T.contracts[3] : /freelanc|contract|interim/i.test(j.t) ? T.contracts[4] : T.contracts[0]);
  let items = [];
  function load(jobs) {
    const J = jobs.map(j => ({ ...j, k: 'job', g: guessG(j), v: guessV(j) }));
    const P = (window.ITAI_PROJECTS || []).map(p => ({ ...p, k: 'projekt' }));
    items = [...J, ...P];
  }
  load(window.ITAI_JOBS.jobs || []);

  const nJobs = () => items.filter(i => i.k === 'job').length, nProj = () => items.filter(i => i.k === 'projekt').length;
  const st = { k: '', g: '', a: '', m: '', v: '', l: '', e: false, q: '' };
  const P = new URLSearchParams(location.search);
  Object.keys(st).forEach(k => { if (P.has(k)) st[k] = k === 'e' ? P.get(k) === '1' : P.get(k); });

  const seg = (name, opts) => `<div class="jb-seg" role="group" aria-label="${esc(name)}">${opts.map(([v, l]) => `<button type="button" class="jb-seg__b" data-f="${name === T.cat ? 'g' : 'k'}" data-v="${esc(v)}" aria-pressed="false">${esc(l)}</button>`).join('')}</div>`;
  root.innerHTML = `
    <div class="jb-top">
      ${seg('Art', [['', T.all], ['job', T.jobs], ['projekt', T.projects]])}
      ${seg(T.cat, [['', T.all], ...CATS.map(c => [c, c])])}
    </div>
    ${compact ? '' : `<div class="filters" role="group" aria-label="Filter">
      <label class="field field--grow"><span>${T.q}</span><input type="search" id="jobQ" placeholder="${T.ph}"></label>
      <label class="field"><span>${T.area}</span><select data-s="a"><option value="">${T.allAreas}</option></select></label>
      <label class="field"><span>${T.mode}</span><select data-s="m"><option value="">${T.all}</option>${T.modes.map(m => `<option>${m}</option>`).join('')}</select></label>
      <label class="field"><span>${T.contract}</span><select data-s="v"><option value="">${T.all}</option>${T.contracts.map(m => `<option>${m}</option>`).join('')}</select></label>
      <label class="field"><span>${T.land}</span><select data-s="l"><option value="">${T.allLands}</option></select></label>
      <label class="check check--inline"><input type="checkbox" data-s="e"> <span>${T.entry}</span></label>
    </div>`}
    <p class="count" aria-live="polite"></p>
    <ul class="jobs" role="list"></ul>
    <div class="more">${compact ? `<a class="btn btn--primary" data-board href="${board}"></a>` : `<button class="btn btn--ghost" type="button" data-more hidden></button>`}</div>`;

  const qEl = $('#jobQ');
  function fillSelects() {
    const base = items.filter(i => (!st.k || i.k === st.k) && (!st.g || i.g === st.g));
    const opt = (key, sel) => {
      if (!sel) return;
      const cnt = base.reduce((m, i) => (m[i[key]] = (m[i[key]] || 0) + 1, m), {});
      const keep = st[key]; sel.length = 1;
      Object.entries(cnt).sort((a, b) => b[1] - a[1]).forEach(([v, n]) => sel.add(new Option(`${v} (${n})`, v)));
      sel.value = cnt[keep] ? keep : ''; st[key] = sel.value;
    };
    opt('a', $('[data-s="a"]')); opt('l', $('[data-s="l"]'));
  }
  const PAGE = compact ? 6 : 20; let shown = PAGE;
  function match(i) {
    const q = st.q.trim().toLowerCase();
    return (!st.k || i.k === st.k) && (!st.g || i.g === st.g) && (!st.a || i.a === st.a) && (!st.m || i.m === st.m) &&
      (!st.v || i.v === st.v) && (!st.l || i.l === st.l) && (!st.e || i.e) &&
      (!q || [i.t, i.c, i.o, i.l, i.a, i.x].join(' ').toLowerCase().includes(q));
  }
  const ext = (u, label) => `<a class="link-btn" href="${esc(u)}" target="_blank" rel="noopener noreferrer">${label}<span class="sr-only">${T.newTab}</span> ↗</a>`;
  function card(i) {
    const tags = `${i.k === 'projekt' ? `<span class="tag tag--proj">${T.proj}</span>` : ''}${i.e ? `<span class="tag tag--new">${T.entryTag}</span>` : ''}${i.verified === false ? `<span class="tag">${EN ? 'Unverified' : 'Ungeprüft'}</span>` : ''}<span class="tag tag--cat">${esc(i.g)}</span><span class="tag">${esc(i.m)}</span><span class="tag">${esc(i.v)}</span>`;
    if (i.k === 'projekt') return `<li class="job job--proj">
        <div><div class="job__title">${esc(i.t)}</div>
          <div class="job__meta"><span><b>${esc(i.c)}</b></span><span>${esc(i.o)}</span><span>${esc(i.l)}</span><span>${T.start} ${esc(i.start)}</span><span>${T.dur} ${esc(i.dur)}</span><span>${T.load} ${esc(i.load)}</span></div>
          <p class="job__teaser">${esc(teaser(i.x))}</p></div>
        <div class="job__right">${tags}<button type="button" class="link-btn" data-open="dlgKontakt" data-topic="${esc(T.projects + ': ' + i.id + ' ' + i.t)}">${T.interest}</button></div></li>`;
    const internal = i.apply === 'internal' || i.c === 'TESTJOBS';
    const title = internal ? `<span>${esc(i.t)}</span>` : `<a href="${esc(i.u)}" target="_blank" rel="noopener noreferrer">${esc(i.t)}</a>`;
    const action = internal ? `<button type="button" class="link-btn" data-apply="${esc(i.id)}">${T.apply}</button>` : ext(i.u, T.view);
    return `<li class="job${i.ad ? ' job--ad' : ''}">
        <div><div class="job__title">${title}</div>
          <div class="job__meta"><span><b>${esc(i.c)}</b></span><span>${esc(i.o)}</span><span>${esc(i.l)}</span><span>${T.posted} ${fmt(i.d)}</span></div>
          ${i.x ? `<p class="job__teaser">${esc(teaser(i.x))}</p>` : ''}</div>
        <div class="job__right">${tags}<span class="tag">${esc(i.a)}</span>${internal ? '<span class="tag">TEST</span>' : ''}${action}</div></li>`;
  }
  function sync() {
    root.querySelectorAll('.jb-seg__b').forEach(b => b.setAttribute('aria-pressed', String(st[b.dataset.f] === b.dataset.v)));
    if (compact) return;
    const u = new URL(location.href);
    Object.entries(st).forEach(([k, v]) => { if (v && v !== false) u.searchParams.set(k, v === true ? '1' : v); else u.searchParams.delete(k); });
    try { history.replaceState(null, '', u); } catch (e) {}
  }
  function render(reset = true) {
    if (reset) shown = PAGE;
    const res = items.filter(match).sort((a, b) => (b.d || '').localeCompare(a.d || ''));
    $('.count').textContent = T.found(res.length);
    $('.jobs').innerHTML = res.length ? res.slice(0, shown).map(card).join('') : (st.k === 'projekt' && !nProj()) ? `<li class="empty">${T.noProj} <a class="ulink" href="${T.noProjUrl}">${T.noProjLink}</a>${EN ? '.' : ' ausschreiben.'}</li>` : `<li class="empty">${T.none} <button type="button" class="link-btn" data-reset>${T.reset}</button>.</li>`;
    const m = $('[data-more]'); if (m) { m.hidden = res.length <= shown; m.textContent = T.more(res.length - shown); }
    const b = $('[data-board]'); if (b) { const qs = new URLSearchParams(); if (st.k) qs.set('k', st.k); if (st.g) qs.set('g', st.g); b.href = board + (qs.toString() ? '?' + qs : ''); b.textContent = T.toBoard(nJobs(), nProj()); }
    sync();
  }
  root.addEventListener('click', e => {
    const s = e.target.closest('.jb-seg__b');
    if (s) { st[s.dataset.f] = s.dataset.v; fillSelects(); render(); return; }
    if (e.target.closest('[data-more]')) { shown += PAGE; render(false); return; }
    if (e.target.closest('[data-reset]')) { Object.keys(st).forEach(k => st[k] = k === 'e' ? false : ''); restore(); fillSelects(); render(); return; }
    const applyBtn = e.target.closest('[data-apply]');
    if (!applyBtn) return;
    const csrf = () => { const m = document.cookie.match(/(?:^|; )itaihr_csrf=([^;]+)/); return m ? decodeURIComponent(m[1]) : ''; };
    fetch('/api/auth/me', { credentials: 'same-origin' }).then(async me => {
      if (!me.ok) { alert(T.applyNeed || T.interest); location.href = 'account.html'; return; }
      const text = prompt(T.applyAsk || 'Short internal application for this TESTJOBS listing:');
      if (!text) return;
      const headers = { 'Content-Type': 'application/json' };
      if (csrf()) headers['X-CSRF-Token'] = csrf();
      const r = await fetch('/api/jobs/' + applyBtn.dataset.apply + '/apply', { method: 'POST', credentials: 'same-origin', headers, body: JSON.stringify({ body: text }) });
      const d = await r.json().catch(() => ({}));
      if (!r.ok) throw new Error(d.error || 'Error');
      alert(T.applyOk || 'Application sent internally.');
    }).catch(err => alert(err.message));
  });
  root.addEventListener('input', e => {
    const el = e.target;
    if (el === qEl) st.q = el.value; else if (el.dataset.s === 'e') st.e = el.checked; else if (el.dataset.s) st[el.dataset.s] = el.value; else return;
    render();
  });
  function restore() {
    if (qEl) qEl.value = st.q;
    root.querySelectorAll('[data-s]').forEach(el => { if (el.dataset.s === 'e') el.checked = st.e; else el.value = st[el.dataset.s]; });
  }
  fillSelects(); restore(); render();

  /* Live-Daten vom Backend (falls vorhanden) */
  if (window.ITAI && ITAI.hasApi) {
    ITAI.api('/api/jobs?lang=en').then(d => {
      if (!d || !Array.isArray(d.jobs) || !d.jobs.length) return;
      const ads = (d.ads || []).map(a => ({ ...a, ad: a.ad || a.id }));
      load([...ads, ...d.jobs]); fillSelects(); render();
    }).catch(() => {});
  }
  window.ITAI_JB = { set(q) { st.q = q; restore(); render(); } };
})();

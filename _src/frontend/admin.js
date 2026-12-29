/* Verwaltung – Kern: Anmeldung, API, Menü, Seitenwechsel, Reiter, Tabellen, Detailansicht.
   Die einzelnen Seiten stehen in admin-pages.js und melden sich über ADMIN.start(nav, pages) an. */
(() => {
  const $ = (s, r = document) => r.querySelector(s);
  const esc = s => String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const raw = String(window.__API_BASE__ || '__PORT_8002__');
  const API = raw.startsWith('__PORT_') ? '' : raw.replace(/\/$/, '');
  const LOCAL = ['localhost', '127.0.0.1', '[::1]'].includes(location.hostname);

  /* ---------- Sitzung und API ---------- */
  const AUDIT_KEY = 'itaihr_audit_token';
  let token = null;
  let auditToken = null;
  try { sessionStorage.removeItem('itaihr_admin_token'); auditToken = sessionStorage.getItem(AUDIT_KEY); } catch {}
  function setToken(t) { token = t ? 'session' : null; }
  function setAuditToken(t) { auditToken = t; try { t ? sessionStorage.setItem(AUDIT_KEY, t) : sessionStorage.removeItem(AUDIT_KEY); } catch {} }
  const csrf = () => { const m = document.cookie.match(/(?:^|; )itaihr_csrf=([^;]+)/); return m ? decodeURIComponent(m[1]) : ''; };

  async function call(path, body, method) {
    let r;
    try {
      const headers = { 'Content-Type': 'application/json', ...(auditToken ? { 'X-Audit-Token': auditToken } : {}) };
      if (csrf()) headers['X-CSRF-Token'] = csrf();
      r = await fetch(API + path, {
        method: method || (body ? 'POST' : 'GET'),
        credentials: 'same-origin',
        headers,
        body: body ? JSON.stringify(body) : undefined
      });
    } catch { throw new Error('Backend nicht erreichbar.'); }
    if (r.status === 401 && token) { setToken(null); showLogin(); throw new Error('Sitzung abgelaufen, bitte neu anmelden.'); }
    const data = (r.headers.get('content-type') || '').includes('json') ? await r.json() : await r.blob();
    if (!r.ok) throw new Error(data.error || `Fehler ${r.status}`);
    return data;
  }

  /* ---------- Darstellung ---------- */
  const date = (s, time = true) => {
    if (!s) return '–';
    const d = new Date(s); if (isNaN(d)) return esc(s);
    return d.toLocaleString('de-DE', time ? { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' } : { day: '2-digit', month: '2-digit', year: 'numeric' });
  };
  const num = n => Number(n || 0).toLocaleString('de-DE');
  const eur = (n, digits = 2) => Number(n || 0).toLocaleString('de-DE', { style: 'currency', currency: 'EUR', maximumFractionDigits: digits });
  const badge = (text, tone) => `<span class="badge${tone ? ` badge--${tone}` : ''}">${esc(text)}</span>`;
  const link = (url, text) => /^https?:\/\//i.test(url || '') ? `<a class="link" href="${esc(url)}" target="_blank" rel="noopener noreferrer">${esc(text || url)}</a>` : esc(url || '–');
  const mail = m => m ? `<a class="link" href="mailto:${esc(m)}">${esc(m)}</a>` : '–';
  const plain = html => (new DOMParser().parseFromString(String(html || '').replace(/<(br|\/p|\/li|\/div)[^>]*>/gi, '\n'), 'text/html').body.textContent || '').replace(/\n\s*\n+/g, '\n').trim();
  const json = (s, fallback) => { try { return JSON.parse(s) ?? fallback; } catch { return fallback; } };
  const kv = rows => `<dl class="kv">${rows.filter(r => r && r[1] !== '' && r[1] != null).map(([k, v]) => `<dt>${esc(k)}</dt><dd>${v}</dd>`).join('')}</dl>`;
  const select = (options, value, attrs) => `<select ${attrs}>${options.map(o => `<option${o === value ? ' selected' : ''}>${esc(o)}</option>`).join('')}</select>`;
  const empty = (title, text) => `<div class="empty"><b>${esc(title)}</b>${text ? esc(text) : ''}</div>`;

  let toastTimer;
  function toast(text, bad) {
    const el = $('#toast'); clearTimeout(toastTimer);
    el.className = 'toast' + (bad ? ' is-err' : ''); el.textContent = text;
    toastTimer = setTimeout(() => { el.textContent = ''; }, bad ? 8000 : 4500);
  }
  function download(blob, name) {
    const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = name; a.click();
    setTimeout(() => URL.revokeObjectURL(a.href), 2000);
  }

  /* cols: { h, cell(row), opt: in schmalen Fenstern ausblenden, num, act } */
  function table(cols, rows, openable) {
    const cls = c => [c.opt && 'opt', c.num && 'num', c.act && 'act'].filter(Boolean).join(' ');
    return `<div class="tablebox"><table><thead><tr>${cols.map(c => `<th class="${cls(c)}">${esc(c.h)}</th>`).join('')}</tr></thead><tbody>${rows.map((r, i) =>
      `<tr${openable ? ` data-open="${i}"` : ''}>${cols.map((c, n) => `<td class="${cls(c)}">${openable && n === 0 ? `<button class="rowbtn" type="button">${c.cell(r)}</button>${c.sub ? `<span class="sub">${c.sub(r)}</span>` : ''}` : c.cell(r) + (c.sub ? `<span class="sub">${c.sub(r)}</span>` : '')}</td>`).join('')}</tr>`).join('')}</tbody></table></div>`;
  }

  /* Liste mit Suche und Seitenzahlen. Die Suche bleibt beim Tippen im Feld. */
  const PER_PAGE = 25;
  /* Suche und Seite bleiben erhalten, wenn dieselbe Liste nach einer Aktion neu geladen wird. */
  let memory = { hash: '', q: '', page: 0 };
  const mem = () => memory.hash === location.hash ? memory : (memory = { hash: location.hash, q: '', page: 0 });
  function list(el, { rows, cols, detail, search, filters = '', note = '', emptyTitle = 'Keine Einträge', emptyText = '', onQuery, focus, total }) {
    const m = mem(); let page = m.page, q = m.q, shown = [];
    el.innerHTML = `${note}<div class="bar">${search || onQuery ? `<input type="search" placeholder="Suchen" aria-label="Suchen" value="${esc(q)}">` : ''}${filters}<span class="bar__info"></span></div><div class="list"></div>`;
    const box = $('.list', el), info = $('.bar__info', el), input = $('.bar input[type=search]', el);
    const draw = () => {
      const words = q.toLowerCase().trim();
      const hits = search && words ? rows.filter(r => search(r).toLowerCase().includes(words)) : rows;
      const pages = Math.max(1, Math.ceil(hits.length / PER_PAGE)); page = m.page = Math.min(page, pages - 1);
      shown = hits.slice(page * PER_PAGE, (page + 1) * PER_PAGE);
      info.textContent = total > hits.length && !words ? `neueste ${num(hits.length)} von ${num(total)}` : `${num(hits.length)} ${hits.length === 1 ? 'Eintrag' : 'Einträge'}`;
      box.innerHTML = !hits.length ? (words ? empty('Nichts gefunden', 'Bitte den Suchbegriff ändern.') : empty(emptyTitle, emptyText))
        : table(cols, shown, !!detail) + (pages > 1 ? `<div class="pager"><button class="btn btn--sm" type="button" data-page="-1" ${page ? '' : 'disabled'}>Zurück</button><span>Seite ${page + 1} von ${pages}</span><button class="btn btn--sm" type="button" data-page="1" ${page < pages - 1 ? '' : 'disabled'}>Weiter</button></div>` : '');
    };
    let timer;
    input?.addEventListener('input', () => {
      clearTimeout(timer);
      timer = setTimeout(() => { q = m.q = input.value; page = m.page = 0; if (onQuery) onQuery(q); else draw(); }, onQuery ? 350 : 120);
    });
    box.addEventListener('click', e => {
      const p = e.target.closest('[data-page]');
      if (p) { page += Number(p.dataset.page); draw(); el.scrollIntoView({ block: 'nearest' }); return; }
      const tr = e.target.closest('tr[data-open]');
      if (tr && detail && !e.target.closest('a,select,input,label,button:not(.rowbtn)')) openDrawer(detail(shown[Number(tr.dataset.open)]));
    });
    draw();
    if (focus) { input.focus(); input.setSelectionRange(q.length, q.length); }
  }

  /* ---------- Detailansicht ---------- */
  function openDrawer({ title, body, foot = '' }) {
    $('#drawerIn').innerHTML = `<header><h2 id="drawerTitle">${esc(title)}</h2><button class="x" type="button" data-do="closeDrawer" aria-label="Schließen">×</button></header><div class="drawer__body">${body}</div><footer>${foot}</footer>`;
    if (!$('#drawer').open) $('#drawer').showModal();
    $('#drawer').scrollTop = 0;
  }
  const closeDrawer = () => $('#drawer').open && $('#drawer').close();
  $('#drawer').addEventListener('click', e => { if (e.target === e.currentTarget) closeDrawer(); });

  /* ---------- Aktionen: data-do für Klicks, data-change für Auswahlfelder, data-form für Formulare ---------- */
  const actions = { closeDrawer };
  let dirty = false;
  async function act(name, el, event) {
    if (!actions[name]) return;
    const lock = el.matches('button'); if (lock) el.disabled = true;
    try { await actions[name](el, event); } catch (err) { toast(err.message, true); } finally { if (lock) el.disabled = false; }
  }
  document.addEventListener('click', e => {
    const a = e.target.closest('a[href^="#/"]');
    if (a && dirty && a.getAttribute('href') !== location.hash) {
      if (!confirm('Es gibt ungespeicherte Änderungen. Seite trotzdem verlassen?')) { e.preventDefault(); return; }
      dirty = false;
    }
    const b = e.target.closest('[data-do]'); if (b) act(b.dataset.do, b, e);
  });
  document.addEventListener('change', e => { if (e.target.dataset?.change) act(e.target.dataset.change, e.target, e); });
  document.addEventListener('input', e => { if (e.target.closest?.('form[data-guard]')) dirty = true; });
  document.addEventListener('submit', async e => {
    const f = e.target; if (!f.dataset.form) return;
    e.preventDefault();
    const b = $('[type=submit]', f); if (b) b.disabled = true;
    try { await actions[f.dataset.form](f, e); } catch (err) { toast(err.message, true); } finally { if (b) b.disabled = false; }
  });
  addEventListener('beforeunload', e => { if (dirty) e.preventDefault(); });

  /* ---------- Menü und Seitenwechsel: #/seite/reiter bzw. #/agenten/<agent>/<reiter> ---------- */
  let nav = [], pages = {}, run = 0;
  const icon = d => `<svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${d}"/></svg>`;
  let counts = {};
  function drawNav() {
    const current = route().page;
    $('#sideNav').innerHTML = nav.map(g => `<div class="side__group">${g.title ? `<h2>${esc(g.title)}</h2>` : ''}<ul>${g.items.map(id => {
      const p = pages[id], n = counts[id];
      return `<li><a class="nav" href="#/${id}"${id === current ? ' aria-current="page"' : ''}>${icon(p.icon)}<span>${esc(p.title)}</span>${n ? `<span class="count count--hot" title="${num(n)} zu erledigen">${num(n)}</span>` : ''}</a></li>`;
    }).join('')}</ul></div>`).join('');
    $('#sideFoot').innerHTML = `<a class="nav" href="#/konto"${current === 'konto' ? ' aria-current="page"' : ''}>${icon(pages.konto.icon)}<span>Mein Konto</span></a><button class="nav" type="button" data-do="logout">${icon('M15 4h4v16h-4M10 8l-4 4 4 4M6 12h9')}<span>Abmelden</span></button>`;
  }
  async function refreshCounts() { try { counts = await ADMIN.loadCounts(); drawNav(); } catch {} }

  function route() {
    const parts = location.hash.replace(/^#\/?/, '').split('/').filter(Boolean).map(decodeURIComponent);
    const page = pages[parts[0]] ? parts[0] : 'uebersicht';
    return { page, args: pages[parts[0]] ? parts.slice(1) : [] };
  }
  function header({ title, sub = '', actions: buttons = '', crumb = '', tabs = [], tab }) {
    $('#pageTitle').textContent = title; $('#pageSub').textContent = sub;
    $('#pageActions').innerHTML = buttons; $('#crumb').innerHTML = crumb;
    document.title = `${title} – ITAIHR Verwaltung`;
    const t = $('#tabs'); t.hidden = !tabs.length;
    t.innerHTML = tabs.map(x => `<a href="#/${x.href}"${x.key === tab ? ' aria-current="page"' : ''}>${esc(x.label)}${x.n != null ? `<span class="count">${num(x.n)}</span>` : ''}</a>`).join('');
    $('[aria-current]', t)?.scrollIntoView({ block: 'nearest', inline: 'nearest' });
  }
  async function render(focus) {
    if (!token) return;
    const mine = ++run, { page, args } = route(), p = pages[page];
    dirty = false; closeDrawer(); menu(false); drawNav();
    const el = document.createElement('div');
    const slow = setTimeout(() => { if (focus && mine === run) $('#content').innerHTML = '<p class="muted">Wird geladen …</p>'; }, 250);
    try {
      await p.render(el, args, h => { if (mine === run) header({ title: p.title, sub: p.sub, ...h }); });
      if (mine === run) { clearTimeout(slow); $('#content').replaceChildren(el); }
    } catch (err) {
      if (mine === run && token) { clearTimeout(slow); header({ title: p.title }); $('#content').innerHTML = `<p class="note note--bad">${esc(err.message)}</p><button class="btn" type="button" data-do="reload">Erneut versuchen</button>`; }
    } finally { clearTimeout(slow); }
    if (focus && mine === run) { scrollTo(0, 0); $('#pageTitle').focus({ preventScroll: true }); }
  }
  actions.reload = () => render();
  addEventListener('hashchange', () => render(true));

  function menu(open) {
    $('#side').classList.toggle('is-open', open); $('#shade').hidden = !open;
    $('#menuBtn').setAttribute('aria-expanded', open);
  }
  $('#menuBtn').addEventListener('click', () => menu(!$('#side').classList.contains('is-open')));
  $('#shade').addEventListener('click', () => menu(false));
  addEventListener('keydown', e => { if (e.key === 'Escape') menu(false); });

  /* ---------- Anmeldung ---------- */
  function showLogin() { dirty = false; closeDrawer(); run++; $('#shell').hidden = true; $('#login').hidden = false; document.title = 'Verwaltung – ITAIHR'; }
  function showShell() { $('#login').hidden = true; $('#shell').hidden = false; render(); refreshCounts(); }
  actions.logout = async () => { if (dirty && !confirm('Es gibt ungespeicherte Änderungen. Trotzdem abmelden?')) return; try { await call('/api/admin/logout', {}); } catch {} setToken(null); setAuditToken(null); showLogin(); };
  if (LOCAL) $('#mfaHint').hidden = false;

  $('#loginForm').addEventListener('submit', async e => {
    e.preventDefault(); const f = e.target, m = $('.form-msg', f);
    m.textContent = '';
    try {
      await call('/api/admin/login', { email: f.email.value, password: f.password.value, totp: f.totp.value });
      setToken('session'); f.reset(); showShell();
    } catch (err) {
      m.className = 'form-msg is-err'; m.textContent = err.message;
      if (!/MFA zuerst einrichten/i.test(err.message)) return;
      try {
        const setup = await call('/api/admin/mfa/begin', { email: f.email.value, password: f.password.value });
        $('#mfaSetup').hidden = false; $('#mfaSecret').textContent = setup.secret;
      } catch (setupErr) { m.textContent = setupErr.message; }
    }
  });
  $('#mfaSetup').addEventListener('submit', async e => {
    e.preventDefault(); const f = e.target, m = $('.form-msg', f), l = $('#loginForm');
    try {
      await call('/api/admin/mfa/confirm', { email: l.email.value, password: l.password.value, code: f.code.value });
      m.className = 'form-msg'; m.textContent = 'MFA aktiv. Bitte erneut anmelden.'; f.reset();
    } catch (err) { m.className = 'form-msg is-err'; m.textContent = err.message; }
  });

  window.ADMIN = {
    $, esc, call, date, num, eur, badge, link, mail, plain, json, kv, select, empty, toast, download, table, list,
    openDrawer, closeDrawer, actions, mem, isDirty: () => dirty, render, refreshCounts, setToken, setAuditToken, showLogin, clean: () => { dirty = false; }, loadCounts: async () => ({}),
    start(n, p) { nav = n; pages = p; call('/api/admin/summary').then(() => { setToken('session'); showShell(); }).catch(() => showLogin()); }
  };
})();

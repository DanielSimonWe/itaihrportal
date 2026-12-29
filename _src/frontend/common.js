/* ITAIHR – gemeinsame Funktionen für alle Seiten: Navigation, Backend-Anbindung, Formulare, Reichweite (cookielos) */
(() => {
  const $ = (s, r = document) => r.querySelector(s);
  const esc = s => String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const CONTACT = 'info@softwarenaut.de'; // Kontaktadresse laut Impressum
  const LANG = (document.documentElement.lang || 'de').slice(0, 2);
  try {
    const s = document.createElement('script');
    s.src = (LANG === 'en' ? '../' : '') + 'activity.js';
    s.defer = true;
    document.head.appendChild(s);
  } catch {}

  /* ---------- Backend-Adresse ---------- */
  const raw = window.__API_BASE__ || '__PORT_8002__';
  const unresolved = String(raw).startsWith('__PORT_');
  const API = unresolved ? '' : raw.replace(/\/$/, '');
  const csrf = () => { const m = document.cookie.match(/(?:^|; )itaihr_csrf=([^;]+)/); return m ? decodeURIComponent(m[1]) : ''; };

  async function api(path, body, method) {
    if (API === null) throw new Error('offline');
    const opt = { method: method || (body ? 'POST' : 'GET'), headers: { 'X-Lang': LANG }, credentials: 'same-origin' };
    if (window.ITAI && window.ITAI.providerToken) opt.headers['X-Provider-Token'] = window.ITAI.providerToken;
    if (window.ITAI && window.ITAI.userToken) opt.headers['X-User-Token'] = window.ITAI.userToken;
    if (csrf()) opt.headers['X-CSRF-Token'] = csrf();
    if (body) { opt.headers['Content-Type'] = 'application/json'; opt.body = JSON.stringify(body); }
    const ctrl = new AbortController(); const tm = setTimeout(() => ctrl.abort(), 15000); opt.signal = ctrl.signal;
    let res;
    try { res = await fetch(`${API}${path}`, opt); } finally { clearTimeout(tm); }
    if (res.status === 204) return {};
    const data = await res.json().catch(() => ({}));
    if (!res.ok) { const e = new Error(data.error || 'Fehler'); e.status = res.status; throw e; }
    return data;
  }
  const beacon = (path, body) => {
    if (API === null) return;
    const headers = { 'Content-Type': 'application/json' };
    if (csrf()) headers['X-CSRF-Token'] = csrf();
    fetch(`${API}${path}`, { method: 'POST', headers, body: JSON.stringify(body), keepalive: true, credentials: 'same-origin' }).catch(() => {});
  };

  /* ---------- Formulare ---------- */
  // <form data-api="/api/lead" data-kind="beratung"> ... <p class="form-msg" role="status"></p>
  function formData(f) {
    const o = {};
    new FormData(f).forEach((v, k) => {
      if (k.startsWith('listing.')) { (o.listing = o.listing || {})[k.slice(8)] = v; }
      else o[k] = v;
    });
    f.querySelectorAll('input[type=checkbox][name]').forEach(c => { if (c.name.startsWith('listing.')) return; if (c.name === 'areas') { return; } o[c.name] = c.checked; });
    const ar = [...f.querySelectorAll('input[type=checkbox][name=areas]:checked')].map(c => c.value); if (f.querySelector('input[name=areas]')) o.areas = ar;
    if (f.dataset.kind) o.kind = f.dataset.kind;
    return o;
  }
  function bindForm(f, onOk) {
    f.addEventListener('submit', async e => {
      e.preventDefault();
      const msg = f.querySelector('.form-msg'); const btn = f.querySelector('[type=submit]');
      msg.className = 'form-msg'; msg.textContent = 'Wird gesendet …'; btn && (btn.disabled = true);
      try {
        const res = await api(f.dataset.api, formData(f));
        msg.classList.add('is-ok');
        const t = onOk ? onOk(res, f) : undefined;
        if (t !== null) msg.textContent = t || f.dataset.ok || 'Vielen Dank, Ihre Angaben sind bei uns eingegangen.';
        if (!f.dataset.keep) f.reset();
      } catch (err) {
        msg.classList.add('is-err');
        msg.innerHTML = err.message === 'offline' || err.name === 'AbortError' || err instanceof TypeError
          ? `Das Formular ist gerade nicht erreichbar. Bitte schreiben Sie uns an <a class="ulink" href="mailto:${CONTACT}">${CONTACT}</a>.`
          : esc(err.message);
      } finally { btn && (btn.disabled = false); }
    });
  }

  /* ---------- Dialoge ---------- */
  function initDialogs() {
    document.addEventListener('click', e => {
      if (e.target.closest('[data-print]')) { e.preventDefault(); window.print(); return; }
      const o = e.target.closest('[data-open]');
      if (o) {
        const d = document.getElementById(o.dataset.open); if (!d) return;
        e.preventDefault();
        d.querySelectorAll('.form-msg').forEach(m => { m.textContent = ''; m.className = 'form-msg'; });
        if (o.dataset.kind) { const h = d.querySelector('[data-kind-label]'); if (h) h.textContent = o.dataset.kind; const i = d.querySelector('[name=category]'); if (i) i.value = o.dataset.kind; }
        if (o.dataset.topic) {
          const sel = d.querySelector('select[name=topic]');
          if (sel) {
            let opt = [...sel.options].find(x => x.value === o.dataset.topic || x.text === o.dataset.topic);
            if (!opt) { opt = new Option(o.dataset.topic, o.dataset.topic); sel.add(opt, 1); }
            sel.value = opt.value;
          }
        }
        d.showModal();
      }
      const c = e.target.closest('[data-close]'); if (c) c.closest('dialog').close();
    });
    document.querySelectorAll('dialog').forEach(d => d.addEventListener('click', e => { if (e.target === d) d.close(); }));
    initBookingDate();
  }

  /* ---------- Beratungstermin: frühestens morgen, nur Mo–Fr ---------- */
  function initBookingDate() {
    const iso = dt => `${dt.getFullYear()}-${String(dt.getMonth() + 1).padStart(2, '0')}-${String(dt.getDate()).padStart(2, '0')}`;
    document.querySelectorAll('[data-booking-date]').forEach(inp => {
      const t = new Date(); t.setDate(t.getDate() + 1);
      while (t.getDay() === 0 || t.getDay() === 6) t.setDate(t.getDate() + 1);
      inp.min = iso(t);
      const mx = new Date(); mx.setDate(mx.getDate() + 120); inp.max = iso(mx);
      const check = () => {
        inp.setCustomValidity('');
        if (!inp.value) return;
        const d = new Date(inp.value + 'T12:00:00'), wd = d.getDay();
        if (wd === 0 || wd === 6) inp.setCustomValidity('Bitte wählen Sie einen Werktag (Montag bis Freitag).');
        else if (inp.value < inp.min) inp.setCustomValidity('Bitte wählen Sie einen Termin ab morgen.');
      };
      inp.addEventListener('input', check); inp.addEventListener('change', check);
    });
  }

  /* ---------- Navigation ---------- */
  function initNav() {
    const btn = $('.menu-btn'), nav = $('#nav'); if (!btn || !nav) return;
    btn.addEventListener('click', () => { const o = nav.classList.toggle('is-open'); btn.setAttribute('aria-expanded', o); btn.setAttribute('aria-label', o ? 'Menü schließen' : 'Menü öffnen'); });
    nav.addEventListener('click', e => { if (e.target.closest('a')) { nav.classList.remove('is-open'); btn.setAttribute('aria-expanded', 'false'); closeDd(); } });
    const dds = [...document.querySelectorAll('.nav__dd')];
    function closeDd(except) { dds.forEach(d => { if (d !== except) { d.classList.remove('is-open'); const b = d.querySelector('.nav__ddbtn'); if (b) b.setAttribute('aria-expanded', 'false'); } }); }
    dds.forEach(dd => {
      const ddb = dd.querySelector('.nav__ddbtn'); if (!ddb) return;
      ddb.addEventListener('click', e => { e.stopPropagation(); closeDd(dd); const o = dd.classList.toggle('is-open'); ddb.setAttribute('aria-expanded', o); });
    });
    document.addEventListener('click', e => { if (!e.target.closest('.nav__dd')) closeDd(); });
    document.addEventListener('keydown', e => { if (e.key === 'Escape') { const o = dds.find(d => d.classList.contains('is-open')); if (o) { closeDd(); const b = o.querySelector('.nav__ddbtn'); if (b) b.focus(); } } });
    const h = $('.header'); if (h) addEventListener('scroll', () => h.classList.toggle('is-scrolled', scrollY > 8), { passive: true });
  }

  /* ---------- Reichweite: nur nach Einwilligung (Cookie-Abfrage), ohne IP, nur Tageszähler ---------- */
  function initTrack() {
    const page = (location.pathname.split('/').pop() || 'index.html').replace(/\.html$/, '') || 'index';
    beacon('/api/track', { p: page });
    const seen = new Set();
    const io = 'IntersectionObserver' in window && new IntersectionObserver(es => es.forEach(en => {
      if (en.isIntersecting && !seen.has(en.target.id)) { seen.add(en.target.id); beacon('/api/track', { s: en.target.id }); }
    }), { threshold: .25 });
    io && document.querySelectorAll('main section[id]').forEach(s => io.observe(s));
    document.addEventListener('click', e => {
      const a = e.target.closest('a[href^="http"]'); if (!a) return;
      let host = ''; try { host = new URL(a.href).hostname.replace(/^www\./, ''); } catch { return; }
      beacon('/api/click', { t: (a.dataset.ad ? 'anzeige:' : '') + host, ad: a.dataset.ad || null });
    });
  }

  /* ---------- EU-Anbieter nach Bereich filtern ---------- */
  function initEu() {
    const chips = $('#euChips'), list = $('#euList'); if (!chips || !list) return;
    chips.addEventListener('click', e => {
      const b = e.target.closest('[data-eu]'); if (!b) return;
      chips.querySelectorAll('[data-eu]').forEach(x => x.setAttribute('aria-selected', x === b));
      list.querySelectorAll('li.eu').forEach(li => { li.hidden = !!b.dataset.eu && li.dataset.k !== b.dataset.eu; });
    });
  }

  const apiUrl = p => API !== null ? new URL((API || '') + p, location.href).href : null;
  window.ITAI = { $, esc, api, apiUrl, beacon, bindForm, CONTACT, LANG, hasApi: API !== null };
  document.addEventListener('DOMContentLoaded', () => {
    initNav(); initDialogs(); initEu();
    if (!window.ITAIConsent || ITAIConsent.stats()) initTrack();
    else addEventListener('itaihr-consent', e => { if (e.detail.stats) initTrack(); }, { once: true });
    const nlOk = r => r.status === 'bestätigt' ? 'Sie sind bereits angemeldet – danke.'
      : r.mail ? 'Fast geschafft: Bitte bestätigen Sie die Anmeldung über den Link in der E-Mail, die wir Ihnen gerade geschickt haben.'
      : 'Danke. Ihre Anmeldung ist vorgemerkt. Sie erhalten eine Bestätigungs-E-Mail, sobald der Versand startet – erst danach sind Sie angemeldet.';
    document.querySelectorAll('form[data-api]').forEach(f => {
      if (f.dataset.api === '/api/newsletter') bindForm(f, nlOk);
      else if (!f.dataset.custom) bindForm(f);
    });
    const y = $('#year'); if (y) y.textContent = new Date().getFullYear();
  });
})();

/* Logo-Klick: auf der Startseite ganz nach oben springen */
document.addEventListener('click',function(e){
  var b=e.target.closest&&e.target.closest('a.brand');
  if(!b)return;
  var href=b.getAttribute('href')||'';
  var onHome=/(^|\/)(index\.html)?$/.test(location.pathname)||href==='#top';
  if(href==='#top'||(onHome&&/index\.html$/.test(href))){
    e.preventDefault();
    var nav=document.getElementById('nav');if(nav&&nav.classList.contains('is-open')){var mb=document.querySelector('.menu-btn');mb&&mb.click();}
    window.scrollTo({top:0,behavior:'smooth'});
    try{history.replaceState(null,'',location.pathname+location.search);}catch(_){}
  }
});

/* Schneller Seitenwechsel: Unterseiten bei Hover/Fokus vorab laden (Speculation Rules, Fallback: prefetch) */
(function(){
  try {
    if (HTMLScriptElement.supports && HTMLScriptElement.supports('speculationrules')) {
      var s = document.createElement('script'); s.type = 'speculationrules';
      s.src = (LANG === 'en' ? '../' : '') + 'speculation.json';
      document.head.appendChild(s);
    } else {
      var done = {};
      document.addEventListener('pointerover', function(e){
        var a = e.target.closest && e.target.closest('a[href]'); if (!a) return;
        var u = new URL(a.href, location.href);
        if (u.origin !== location.origin || u.pathname === location.pathname || done[u.pathname]) return;
        done[u.pathname] = 1; var l = document.createElement('link'); l.rel = 'prefetch'; l.href = u.pathname; document.head.appendChild(l);
      }, {passive:true});
    }
  } catch (e) {}
})();

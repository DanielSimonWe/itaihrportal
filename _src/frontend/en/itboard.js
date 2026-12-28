/* ITAIHR – IT für HR: Unterkategorien mit Anbietern (Kacheln, Filter, Suche, URL-Parameter ?k=) */
(() => {
  const root = document.getElementById('itb');
  const D = window.ITAI_IT_HR;
  if (!root || !D) return;
  const EN = (document.documentElement.lang || 'de').startsWith('en');
  const $ = s => root.querySelector(s);
  const esc = s => String(s == null ? '' : s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const T = EN ? { all: 'All categories', q: 'Search', ph: 'Vendor, category or keyword', found: n => `${n} ${n === 1 ? 'vendor' : 'vendors'}`, hq: 'HQ', seg: 'For', web: 'Website', newTab: ' (opens in new tab)', none: 'No matching vendors.', n: n => `${n} vendors`, back: 'Show all categories' }
                 : { all: 'Alle Unterkategorien', q: 'Suche', ph: 'Anbieter, Kategorie oder Stichwort', found: n => `${n} ${n === 1 ? 'Anbieter' : 'Anbieter'}`, hq: 'Sitz', seg: 'Für', web: 'Website', newTab: ' (öffnet in neuem Tab)', none: 'Keine passenden Anbieter.', n: n => `${n} Anbieter`, back: 'Alle Unterkategorien anzeigen' };
  const cnt = {}; D.items.forEach(i => cnt[i.k] = (cnt[i.k] || 0) + 1);
  const st = { k: '', q: '' };
  const P = new URLSearchParams(location.search);
  if (P.get('k') && cnt[P.get('k')]) st.k = P.get('k');
  if (location.hash.length > 1 && cnt[location.hash.slice(1)]) st.k = location.hash.slice(1);

  root.innerHTML = `
    <ul class="itcats" role="list">${D.cats.map(c => `<li><button type="button" class="itcat" data-k="${c.id}" aria-pressed="false"><span class="itcat__n">${esc(c.n)}</span><span class="itcat__d">${esc(c.d)}</span><span class="itcat__c">${T.n(cnt[c.id] || 0)}</span></button></li>`).join('')}</ul>
    <div class="filters" role="group" aria-label="Filter">
      <label class="field field--grow"><span>${T.q}</span><input type="search" id="itQ" placeholder="${T.ph}"></label>
      <label class="field"><span>&nbsp;</span><button type="button" class="btn btn--ghost" data-all>${T.back}</button></label>
    </div>
    <p class="count" aria-live="polite"></p>
    <div class="itlist"></div>`;

  const card = i => `<li class="card" data-eu="${i.eu ? 1 : 0}">
      <div class="card__tags"><span class="tag tag--cat">${esc(D.cats.find(c => c.id === i.k).n)}</span></div>
      <h3>${esc(i.n)}</h3>
      <p class="card__prov">${T.hq}: ${esc(i.sitz)} · ${T.seg}: ${esc(i.s)}</p>
      <p class="card__desc">${esc(i.d)}</p>
      <div class="card__foot"><span></span><a class="link-btn" href="${esc(i.u)}" target="_blank" rel="noopener noreferrer">${T.web}<span class="sr-only">${T.newTab}</span> ↗</a></div>
    </li>`;
  function render(scroll) {
    root.querySelectorAll('.itcat').forEach(b => b.setAttribute('aria-pressed', String(b.dataset.k === st.k)));
    $('[data-all]').hidden = !st.k;
    const q = st.q.trim().toLowerCase();
    const L = D.items.filter(i => (!st.k || i.k === st.k) && (!q || [i.n, i.d, i.s, i.sitz, D.cats.find(c => c.id === i.k).n].join(' ').toLowerCase().includes(q)));
    $('.count').textContent = T.found(L.length);
    const groups = D.cats.filter(c => L.some(i => i.k === c.id));
    $('.itlist').innerHTML = L.length ? groups.map(c => `<section class="itgroup" id="${c.id}" aria-labelledby="h-${c.id}">
        <h2 class="itgroup__h" id="h-${c.id}">${esc(c.n)}</h2><p class="muted small">${esc(c.d)}</p>
        <ul class="cards" role="list">${L.filter(i => i.k === c.id).map(card).join('')}</ul></section>`).join('') : `<p>${T.none}</p>`;
    const u = new URLSearchParams(); if (st.k) u.set('k', st.k);
    history.replaceState(null, '', location.pathname + (u.toString() ? '?' + u : ''));
    if (scroll) $('.count').scrollIntoView({ behavior: 'smooth', block: 'start' });
  }
  root.addEventListener('click', e => {
    const b = e.target.closest('.itcat');
    if (b) { st.k = st.k === b.dataset.k ? '' : b.dataset.k; render(true); return; }
    if (e.target.closest('[data-all]')) { st.k = ''; render(false); }
  });
  let t; $('#itQ').addEventListener('input', e => { clearTimeout(t); t = setTimeout(() => { st.q = e.target.value; render(false); }, 150); });
  /* Navigation aus dem Menü ohne Neuladen, wenn bereits auf der Seite */
  document.addEventListener('click', e => {
    const a = e.target.closest('a[href*="?k="]'); if (!a) return;
    const url = new URL(a.href, location.href); if (url.pathname !== location.pathname) return;
    const k = url.searchParams.get('k'); if (!cnt[k]) return;
    e.preventDefault(); st.k = k; render(true);
    const nav = document.getElementById('nav'); if (nav) nav.classList.remove('is-open');
  });
  render(!!st.k);
})();

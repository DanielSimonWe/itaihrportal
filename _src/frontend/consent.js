/* ITAIHR – Cookie-Abfrage (Einwilligung nach § 25 TDDDG / DSGVO). Speichert die Auswahl 12 Monate in einem notwendigen Cookie. */
(() => {
  const EN = (document.documentElement.lang || 'de').startsWith('en');
  const NAME = 'itaihr_consent', VERSION = 1;
  const T = EN ? {
    h: 'Cookies and privacy', p: 'We use a necessary cookie to save your choice and your language. With your consent we also measure reach anonymously (page views and clicks as daily counts, no IP addresses, no profiles). You can change your choice at any time via “Cookie settings” in the footer.',
    all: 'Accept all', nec: 'Necessary only', set: 'Settings', save: 'Save selection',
    c1: 'Necessary', c1d: 'Saves your cookie choice and language, protects forms against spam. Always active.', c2: 'Statistics', c2d: 'Anonymous reach measurement as daily counts so we can improve the portal. No IP address, no profile, no third parties.',
    pr: 'Privacy policy', im: 'Imprint', prU: 'privacy.html', imU: 'imprint.html', link: 'Cookie settings', on: 'always on'
  } : {
    h: 'Cookies und Datenschutz', p: 'Wir verwenden ein notwendiges Cookie, um Ihre Auswahl und Ihre Sprache zu speichern. Mit Ihrer Einwilligung messen wir außerdem anonym die Reichweite (Seitenaufrufe und Klicks als Tageszähler, keine IP-Adressen, keine Profile). Ihre Auswahl können Sie jederzeit über „Cookie-Einstellungen“ im Footer ändern.',
    all: 'Alle akzeptieren', nec: 'Nur notwendige', set: 'Einstellungen', save: 'Auswahl speichern',
    c1: 'Notwendig', c1d: 'Speichert Ihre Cookie-Auswahl und Sprache und schützt Formulare vor Spam. Immer aktiv.', c2: 'Statistik', c2d: 'Anonyme Reichweitenmessung als Tageszähler, damit wir das Portal verbessern können. Keine IP-Adresse, kein Profil, keine Drittanbieter.',
    pr: 'Datenschutz', im: 'Impressum', prU: 'datenschutz.html', imU: 'impressum.html', link: 'Cookie-Einstellungen', on: 'immer aktiv'
  };
  const read = () => {
    const m = document.cookie.match(new RegExp('(?:^|; )' + NAME + '=([^;]*)'));
    if (!m) return null;
    try { const v = JSON.parse(decodeURIComponent(m[1])); return v.v === VERSION ? v : null; } catch { return null; }
  };
  const write = stats => {
    const v = { v: VERSION, stats: !!stats, t: new Date().toISOString().slice(0, 10) };
    const secure = location.protocol === 'https:' ? '; Secure' : '';
    document.cookie = `${NAME}=${encodeURIComponent(JSON.stringify(v))}; Max-Age=${60 * 60 * 24 * 365}; Path=/; SameSite=Lax${secure}`;
    state = v;
    dispatchEvent(new CustomEvent('itaihr-consent', { detail: v }));
    return v;
  };
  let state = read();

  window.ITAIConsent = { given: () => !!state, stats: () => !!(state && state.stats), open: () => show(true) };

  let box;
  function show(withSettings) {
    if (box) box.remove();
    box = document.createElement('div');
    box.className = 'cc'; box.setAttribute('role', 'dialog'); box.setAttribute('aria-labelledby', 'ccH'); box.setAttribute('aria-describedby', 'ccP');
    const st = state ? state.stats : false;
    box.innerHTML = `<div class="cc__in">
      <h2 class="cc__h" id="ccH">${T.h}</h2>
      <p class="cc__p" id="ccP">${T.p}</p>
      <div class="cc__opts" ${withSettings ? '' : 'hidden'}>
        <label class="cc__opt"><input type="checkbox" checked disabled> <span><b>${T.c1}</b> <em>(${T.on})</em><br><small>${T.c1d}</small></span></label>
        <label class="cc__opt"><input type="checkbox" id="ccStats" ${st ? 'checked' : ''}> <span><b>${T.c2}</b><br><small>${T.c2d}</small></span></label>
      </div>
      <div class="cc__btns">
        <button type="button" class="btn btn--primary" data-cc="all">${T.all}</button>
        <button type="button" class="btn btn--primary" data-cc="nec">${T.nec}</button>
        <button type="button" class="btn btn--ghost" data-cc="${withSettings ? 'save' : 'set'}">${withSettings ? T.save : T.set}</button>
      </div>
      <p class="cc__links"><a href="${T.prU}">${T.pr}</a> · <a href="${T.imU}">${T.im}</a></p>
    </div>`;
    document.body.appendChild(box);
    box.addEventListener('click', e => {
      const b = e.target.closest('[data-cc]'); if (!b) return;
      const a = b.dataset.cc;
      if (a === 'set') { box.querySelector('.cc__opts').hidden = false; b.dataset.cc = 'save'; b.textContent = T.save; return; }
      write(a === 'all' ? true : a === 'nec' ? false : box.querySelector('#ccStats').checked);
      box.remove(); box = null;
    });
    setTimeout(() => { const f = box && box.querySelector('[data-cc="all"]'); if (f) f.focus({ preventScroll: true }); }, 50);
  }
  function footerLink() {
    const a = document.querySelector(`footer a[href$="${T.prU}"]:not([target])`); if (!a || document.querySelector('.cc-link')) return;
    const b = document.createElement('button'); b.type = 'button'; b.className = 'cc-link'; b.textContent = T.link;
    b.addEventListener('click', () => show(true));
    a.parentNode.appendChild(b);
  }
  const init = () => { footerLink(); if (!state) show(false); };
  document.readyState === 'loading' ? document.addEventListener('DOMContentLoaded', init) : init();
})();

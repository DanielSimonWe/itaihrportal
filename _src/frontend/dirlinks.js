/* Verlinkt jeden Bereich der Startseite mit dem vollständigen Verzeichnis (Anzahl aus data/dircounts.js) */
(() => {
  const EN = document.documentElement.lang === 'en';
  const page = EN ? 'directory.html' : 'verzeichnis.html', nf = n => n.toLocaleString(EN ? 'en-GB' : 'de-DE');
  const M = EN
    ? { jobs: ['jobs', 'jobs'], software: ['software', 'software providers'], 'ki-tools': ['ai', 'AI tools, agents & workflows'],
        'ki-agenten': ['ai', 'AI tools, agents & workflows'], 'ki-workflows': ['ai', 'AI tools, agents & workflows'], dienstleister: ['providers', 'service providers'], news: ['news', 'news'], events: ['events', 'events'] }
    : { jobs: ['jobs', 'Stellen'], software: ['software', 'Software-Anbieter'], 'ki-tools': ['ai', 'AI-Tools, -Agenten & -Workflows'],
        'ki-agenten': ['ai', 'AI-Tools, -Agenten & -Workflows'], 'ki-workflows': ['ai', 'AI-Tools, -Agenten & -Workflows'], dienstleister: ['providers', 'Dienstleister'], news: ['news', 'Nachrichten'], events: ['events', 'Events'] };
  function paint() {
    const C = (window.ITAI_DIRCOUNTS || {}).counts || {};
    Object.entries(M).forEach(([id, [k, label]]) => {
      const sec = document.getElementById(id), h = sec && sec.querySelector('h2'); if (!h || !C[k]) return;
      let a = h.nextElementSibling && h.nextElementSibling.classList.contains('dir-link') ? h.nextElementSibling : null;
      if (!a) { a = document.createElement('a'); a.className = 'dir-link'; h.insertAdjacentElement('afterend', a); }
      a.href = `${page}#${k}`;
      a.innerHTML = EN ? `Browse all ${nf(C[k])} ${label} in the directory <span aria-hidden="true">→</span>` : `Alle ${nf(C[k])} ${label} im Verzeichnis <span aria-hidden="true">→</span>`;
    });
    const total = Object.values(C).reduce((a, b) => a + b, 0), slot = document.getElementById('dirBanner');
    if (slot && total) slot.innerHTML = `<a class="dir-banner" href="${page}"><b>${nf(total)}</b> ${EN ? 'entries from all over Europe – jobs, training, software, AI, service providers, news and events' : 'Einträge aus ganz Europa – Jobs, Schulungen, Software, AI, Dienstleister, Nachrichten und Events'}<span class="dir-banner__go">${EN ? 'Open directory' : 'Zum Verzeichnis'} →</span></a>`;
  }
  window.ITAI_PAINT_DIRLINKS = paint;
  paint();
  document.addEventListener('itai:dircounts', paint);
})();

/* Führt redaktionell kuratierte Inhalte (content.js, ai.js) mit automatisch importierten, freigegebenen Inhalten (imported.js) zusammen. */
(() => {
  const I = window.ITAI_IMPORTED, C = window.ITAI_CONTENT, A = window.ITAI_AI;
  if (!I || !C) return;
  const add = (base, extra, key = 'u') => {
    if (!Array.isArray(base) || !Array.isArray(extra)) return;
    const seen = new Set(base.map(x => (x[key] || '').replace(/\/$/, '')));
    extra.forEach(x => { const k = (x[key] || '').replace(/\/$/, ''); if (k && !seen.has(k)) { seen.add(k); base.push({ ...x, imp: 1 }); } });
  };
  add(C.trainings, I.trainings); add(C.news, I.news); add(C.events, I.events); add(C.vendors, I.vendors);
  if (A) { add(A.tools, I.tools); add(A.agents, (I.agents || []).concat(I.workflows || [])); }
  if (Array.isArray(I.providers) && I.providers.length && Array.isArray(C.services)) {
    const known = new Set(C.services.flatMap(g => g.items.map(i => i[2])));
    const items = I.providers.filter(p => !known.has(p.u)).map(p => [p.n, p.d, p.u]);
    if (items.length) C.services.push({ g: document.documentElement.lang === 'en' ? 'More providers in Europe (imported)' : 'Weitere Dienstleister in Europa (importiert)', items });
  }
})();

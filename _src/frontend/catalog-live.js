/* Katalogzahlen und Startseiten-Kennzahlen aus der API, Fallback bleibt die statische Datei */
(() => {
  if (!window.ITAI || !ITAI.hasApi) return;
  const EN = (document.documentElement.lang || 'de').startsWith('en');
  ITAI.api('/api/dir').then(d => {
    if (!d || !d.counts) return;
    window.ITAI_DIRCOUNTS = { stand: d.stand, counts: d.counts };
    const fmt = n => Number(n || 0).toLocaleString(EN ? 'en-GB' : 'de-DE');
    const jobs = d.counts.jobs, ai = d.counts.ai, trainings = d.counts.trainings;
    document.querySelectorAll('[data-kpi="jobs"]').forEach(el => { if (jobs) el.textContent = fmt(jobs); });
    document.querySelectorAll('[data-kpi="ai"]').forEach(el => { if (ai) el.textContent = fmt(ai); });
    document.querySelectorAll('[data-kpi="trainings"]').forEach(el => { if (trainings) el.textContent = fmt(trainings); });
    if (d.stand) {
      const p = String(d.stand).split('-');
      const stand = p.length === 3 ? (EN ? `${p[2]}/${p[1]}/${p[0]}` : `${p[2]}.${p[1]}.${p[0]}`) : d.stand;
      document.querySelectorAll('[data-kpi="stand"]').forEach(el => { el.textContent = stand; });
    }
    document.dispatchEvent(new CustomEvent('itai:dircounts', { detail: d }));
    if (typeof window.ITAI_PAINT_DIRLINKS === 'function') window.ITAI_PAINT_DIRLINKS();
  }).catch(() => {});
})();

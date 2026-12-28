/* Verwaltung – Seiten. Jede Seite: title, sub, icon, render(el, args, head). */
(() => {
  const A = window.ADMIN;
  const { $, esc, call, date, num, eur, badge, link, mail, plain, json, kv, select, empty, toast, list, table, actions } = A;
  const pages = {};
  const short = id => String(id || '').slice(0, 8);
  const done = async text => { toast(text); A.closeDrawer(); await A.render(); A.refreshCounts(); };
  const btn = (name, label, data = {}, cls = '') => `<button class="btn ${cls}" type="button" data-do="${name}"${Object.entries(data).map(([k, v]) => ` data-${k}="${esc(v)}"`).join('')}>${esc(label)}</button>`;

  /* Zahlen im Menü: nur was wirklich auf eine Entscheidung wartet */
  A.loadCounts = async () => {
    const [s, i] = await Promise.all([call('/api/admin/summary'), call('/api/admin/ingest/summary')]);
    const other = Object.entries(i.items).filter(([k]) => k !== 'job').reduce((a, [, v]) => a + v.uncertain, 0);
    return { stellen: i.items.job.uncertain, katalog: other, rueckfragen: i.questions_open, anbieter: s.counts.providers_pruefung, anfragen: s.counts.leads_neu, meldungen: s.counts.reports_neu };
  };

  /* ---------- Übersicht ---------- */
  pages.uebersicht = {
    title: 'Übersicht', sub: 'Was gerade ansteht und wie der Stand ist.', icon: 'M4 11l8-7 8 7v9h-5v-6H9v6H4z',
    async render(el, args, head) {
      head({});
      const [s, i, a] = await Promise.all([call('/api/admin/summary'), call('/api/admin/ingest/summary'), call('/api/admin/agents')]);
      const c = s.counts, other = Object.entries(i.items).filter(([k]) => k !== 'job').reduce((n, [, v]) => n + v.uncertain, 0);
      const todo = [
        [i.items.job.uncertain, 'Unsichere Stellen prüfen', 'Der Prüfagent war sich nicht sicher.', 'stellen/unsicher'],
        [other, 'Unsichere Katalogeinträge prüfen', 'Schulungen, Software, Nachrichten und weitere.', 'katalog/unsicher'],
        [i.questions_open, 'Rückfragen des Prüfagenten', 'Antworten verbessern seine Vorgaben.', 'rueckfragen/offen'],
        [c.providers_pruefung, 'Anbieter freigeben', 'Registrierungen warten auf Prüfung.', 'anbieter/pruefen'],
        [c.leads_neu, 'Neue Anfragen', 'Noch nicht bearbeitet.', 'anfragen/neu'],
        [c.reports_neu, 'Neue Meldungen', 'Von Besuchern gemeldete Einträge.', 'meldungen/neu'],
        [i.failing, 'Quellen mit Fehlern', 'Der letzte Abruf ist fehlgeschlagen.', 'quellen/fehler']
      ].filter(t => t[0]);
      const views = s.daily.reduce((n, d) => n + d.n, 0), max = Math.max(1, ...s.daily.map(d => d.n));
      const cost = a.costs.reduce((n, x) => n + x.estimated_cost_eur, 0);
      const top = (rows, k) => rows.length ? `<ol class="top5" style="list-style:none;padding:0">${rows.slice(0, 6).map(r => `<li><span>${esc(r[k])}</span><b>${num(r.n)}</b></li>`).join('')}</ol>` : '<p class="muted small">Noch keine Daten.</p>';
      el.innerHTML = `<div class="stack">
        <section><h2>Zu erledigen</h2>${todo.length ? `<ul class="todo">${todo.map(([n, t, d, h]) => `<li><a href="#/${h}"><span class="n">${num(n)}</span><span><b>${esc(t)}</b><small>${esc(d)}</small></span><span class="go" aria-hidden="true">›</span></a></li>`).join('')}</ul>` : empty('Alles erledigt', 'Im Moment wartet nichts auf dich.')}</section>
        <section><h2>Stand</h2><dl class="facts">
          <div><dt>Aktuelle Stellen</dt><dd>${num(c.jobs - i.items.job.expired - i.items.job.rejected - i.items.job.archived)}</dd></div>
          <div><dt>Aktive Quellen</dt><dd>${num(i.sources)}</dd></div>
          <div><dt>Verifizierte Anbieter</dt><dd>${num(c.providers_verifiziert)}</dd></div>
          <div><dt>Aktive Anzeigen</dt><dd>${num(c.orders_aktiv)}</dd></div>
          <div><dt>Newsletter bestätigt</dt><dd>${num(c.subs_bestaetigt)}</dd></div>
          <div><dt>KI-Kosten bisher (geschätzt)</dt><dd>${eur(cost)}</dd></div>
          <div><dt>E-Mail-Versand</dt><dd>${s.mail ? 'aktiv' : 'nicht eingerichtet'}</dd></div></dl></section>
        <section><h2>Besuche der letzten 30 Tage</h2><div class="cols">
          <div class="card"><h3>${num(views)} Seitenaufrufe</h3>${s.daily.length ? `<div class="bars" role="img" aria-label="${num(views)} Seitenaufrufe in 30 Tagen">${s.daily.map(d => `<i style="--h:${(d.n / max * 100).toFixed(1)}%" title="${esc(d.day)}: ${d.n}"></i>`).join('')}</div>` : '<p class="muted small">Noch keine Daten.</p>'}</div>
          <div class="card"><h3>Beliebteste Bereiche</h3>${top(s.sections, 'section')}</div>
          <div class="card"><h3>Klicks auf externe Links</h3>${top(s.clicks, 'target')}</div></div></section></div>`;
    }
  };

  /* ---------- Stellen und Katalog ---------- */
  const TYPES = { training: 'Schulungen', software: 'Software', ai_tool: 'AI-Tools, -Agenten und -Workflows', service_provider: 'Dienstleister', news: 'Nachrichten', community_event: 'Community-Events' };
  const ITEM_TABS = [['unsicher', 'Unsicher', 'uncertain'], ['ungeprueft', 'Ungeprüft', 'unverified'], ['freigegeben', 'Freigegeben', 'published'], ['abgelehnt', 'Abgelehnt', 'rejected'], ['abgelaufen', 'Abgelaufen', 'expired'], ['archiviert', 'Archiviert', 'archived']];
  const ITEM_EMPTY = { unsicher: ['Keine unsicheren Einträge', 'Sobald der Prüfagent unsicher ist, erscheint der Eintrag hier.'], ungeprueft: ['Keine ungeprüften Einträge', ''], freigegeben: ['Noch nichts freigegeben', 'Freigegebene Einträge erscheinen hier.'], abgelehnt: ['Nichts abgelehnt', ''], abgelaufen: ['Nichts abgelaufen', ''], archiviert: ['Nichts archiviert', 'Abgelaufene Einträge und tote Links liegen hier. Gelöscht wird nichts.'] };
  let katalogType = 'training';
  const itemButtons = (r, tab, small) => {
    const cls = small ? 'btn--sm' : '';
    if (tab === 'abgelaufen' || tab === 'archiviert') return '';
    return (tab !== 'freigegeben' ? btn('itemApprove', 'Freigeben', { id: r.id }, `${cls} ${small ? '' : 'btn--primary'}`) : '') + ' ' + (tab !== 'abgelehnt' ? btn('itemReject', 'Ablehnen', { id: r.id }, cls) : '');
  };
  function itemPage(id, base) {
    return { ...base, async render(el, args, head) {
      const tab = ITEM_TABS.find(t => t[0] === args[0]) || ITEM_TABS[0], type = id === 'stellen' ? 'job' : katalogType;
      const s = await call('/api/admin/ingest/summary'), n = s.items[type];
      head({ tab: tab[0], tabs: ITEM_TABS.map(([k, label, st]) => ({ key: k, label, href: `${id}/${k}`, n: n[st] })) });
      const load = async (q, focus) => {
        const rows = await call(`/api/admin/ingest/items?status=${tab[2]}&type=${type}&q=${encodeURIComponent(q)}&limit=500`);
        list(el, {
          rows, focus, total: q ? undefined : n[tab[2]],
          filters: id === 'katalog' ? `<select data-change="katalogType" aria-label="Art">${Object.entries(TYPES).map(([k, v]) => `<option value="${k}"${k === type ? ' selected' : ''}>${esc(v)} (${num(s.items[k][tab[2]])})</option>`).join('')}</select>` : '',
          onQuery: x => load(x, true).catch(err => toast(err.message, true)),
          emptyTitle: q ? 'Nichts gefunden' : ITEM_EMPTY[tab[0]][0], emptyText: q ? 'Bitte den Suchbegriff ändern.' : ITEM_EMPTY[tab[0]][1],
          cols: [
            { h: 'Titel', cell: r => esc(r.title), sub: r => esc([r.publisher, r.location].filter(Boolean).join(' · ')) },
            ...(tab[0] === 'unsicher' ? [{ h: 'Grund', cell: r => r.review_reasons.map(x => badge(x, 'warn')).join(' ') || '–', opt: true }] : [{ h: 'Veröffentlicht', cell: r => `<span class="nowrap">${date(r.published_at, false)}</span>`, opt: true }]),
            { h: '', act: true, cell: r => itemButtons(r, tab[0], true) }],
          detail: r => ({
            title: r.title,
            body: (r.review_reasons.length && tab[0] === 'unsicher' ? `<div class="reasons"><b>Warum unsicher?</b>${r.review_reasons.map(x => `<span>${esc(x)}</span>`).join('')}</div>` : '')
              + kv([['Herausgeber', esc(r.publisher)], ['Ort', esc([r.location, r.country].filter(Boolean).join(', '))], ['Veröffentlicht', date(r.published_at, false)], ['Gültig bis', r.valid_until ? date(r.valid_until, false) : 'kein Datum hinterlegt'], ['Archivgrund', esc(r.archive_reason || '')], ['Zuletzt geprüft', date(r.last_checked_at)], ['Quelle', esc(r.source_name)], ['Original', link(r.source_url, 'Original öffnen')]])
              + (plain(r.description) ? `<section><h3>Beschreibung</h3><p class="text">${esc(plain(r.description))}</p></section>` : ''),
            foot: itemButtons(r, tab[0]) + (tab[0] !== 'abgelehnt' && tab[0] !== 'archiviert' ? btn('itemRemove', 'Archivieren', { id: r.id }, 'btn--danger') : '')
          })
        });
      };
      await load(A.mem().q);
    } };
  }
  pages.stellen = itemPage('stellen', { title: 'Stellen', sub: 'Gefundene Stellen prüfen, freigeben oder ablehnen.', icon: 'M4 8h16v11H4zM9 8V5h6v3M4 13h16' });
  pages.katalog = itemPage('katalog', { title: 'Weitere Inhalte', sub: 'Schulungen, Software, Dienstleister, Nachrichten und Events.', icon: 'M4 5h7v6H4zM13 5h7v6h-7zM4 13h7v6H4zM13 13h7v6h-7z' });
  actions.katalogType = el => { katalogType = el.value; Object.assign(A.mem(), { q: '', page: 0 }); return A.render(); };
  const itemAction = (id, action, note = '') => call('/api/admin/ingest/items/' + id, { action, note }, 'PATCH');
  actions.itemApprove = async b => { await itemAction(b.dataset.id, 'approve'); await done('Freigegeben.'); };
  actions.itemReject = async b => { await itemAction(b.dataset.id, 'reject'); await done('Abgelehnt.'); };
  actions.itemRemove = async b => {
    const note = prompt('Grund der Archivierung (z. B. Hinweis des Rechteinhabers):'); if (!note) return;
    await itemAction(b.dataset.id, 'remove', note); await done('Archiviert. Der Eintrag bleibt gespeichert.');
  };

  /* ---------- Quellen ---------- */
  const CONNECTOR = { greenhouse: 'Greenhouse', lever: 'Lever', ashby: 'Ashby', smartrecruiters: 'SmartRecruiters', personio: 'Personio', workday: 'Workday', career: 'Karriereseite', catalog: 'Bestandskatalog' };
  const SOURCE_TABS = [['aktiv', 'Aktiv', r => r.enabled], ['entdeckt', 'Neu entdeckt', r => r.connector === 'career'], ['aus', 'Ausgeschaltet', r => !r.enabled && r.connector !== 'career'], ['fehler', 'Mit Fehlern', r => r.fail_count > 0], ['alle', 'Alle', () => true]];
  const checkText = r => r.check_mode === 'sample' ? `Stichprobe ${r.sample_percent} %` : 'jede Stelle';
  pages.quellen = {
    title: 'Quellen', sub: 'Woher die Stellen kommen und wie zuverlässig jede Quelle ist.', icon: 'M4 7c0-4 16-4 16 0v10c0 4-16 4-16 0zM4 7c0 4 16 4 16 0M4 12c0 4 16 4 16 0',
    async render(el, args, head) {
      const all = await call('/api/admin/ingest/sources'), tab = SOURCE_TABS.find(t => t[0] === args[0]) || SOURCE_TABS[0];
      head({ tab: tab[0], tabs: SOURCE_TABS.map(([k, label, f]) => ({ key: k, label, href: `quellen/${k}`, n: all.filter(f).length })) });
      list(el, {
        rows: all.filter(tab[2]).sort((a, b) => b.reliability - a.reliability), search: r => `${r.name} ${r.url} ${r.connector}`,
        note: tab[0] === 'entdeckt' ? '<p class="note">Diese Arbeitgeber haben die Suchagenten gefunden. Ihre Karriereseiten können noch nicht automatisch abgerufen werden, deshalb kommen von hier noch keine Stellen.</p>' : '',
        emptyTitle: tab[0] === 'fehler' ? 'Keine Fehler' : 'Keine Quellen',
        cols: [
          { h: 'Quelle', cell: r => esc(r.name), sub: r => esc(CONNECTOR[r.connector] || r.connector) },
          { h: 'Zuverlässigkeit', num: true, cell: r => `${num(r.reliability)} / 100` },
          { h: 'Prüfung', opt: true, cell: r => esc(checkText(r)) },
          { h: 'Letzter Abruf', opt: true, cell: r => r.fail_count ? badge('Fehler', 'bad') : `<span class="nowrap">${date(r.last_run_at)}</span>` },
          { h: 'Aktiv', act: true, cell: r => r.connector === 'career' ? badge('kein Abruf') : `<label class="switch" style="display:inline-grid"><input type="checkbox" data-change="sourceToggle" data-id="${esc(r.id)}" ${r.enabled ? 'checked' : ''} aria-label="${esc(r.name)} aktiv"></label>` }],
        detail: r => {
          const f = json(r.reliability_detail, {}), factors = f.Factors || f.factors || [];
          return { title: r.name, body: kv([['Adresse', link(r.url)], ['Schnittstelle', esc(CONNECTOR[r.connector] || r.connector)], ['Nutzung', esc(r.legal_basis)], ['Letzter Abruf', date(r.last_run_at)], ['Fehler', r.last_error ? esc(r.last_error) : ''], ['Stellen gesehen', num(r.jobs_seen)], ['Stellen geprüft', num(r.jobs_checked)], ['Prüfumfang', esc(checkText(r))]])
            + `<section><h3>Zuverlässigkeit: ${num(r.reliability)} von 100</h3>${factors.length ? `<ul class="score" style="margin-top:10px">${factors.map(x => { const n = x.Name ?? x.name, p = x.Points ?? x.points, m = x.Max ?? x.max; return `<li><span>${esc(n)}</span><b>${p} / ${m}</b><progress value="${p}" max="${m}" aria-label="${esc(n)}"></progress><small>${esc(x.Detail ?? x.detail ?? '')}</small></li>`; }).join('')}</ul>` : '<p class="muted small">Noch nicht bewertet.</p>'}</section><p class="hint">Keine Quelle gibt Stellen automatisch frei, auch nicht bei hoher Zuverlässigkeit.</p>` };
        }
      });
    }
  };
  actions.sourceToggle = async el => {
    try { await call('/api/admin/ingest/sources/' + el.dataset.id, { enabled: el.checked ? 1 : 0 }, 'PATCH'); toast(el.checked ? 'Quelle aktiviert.' : 'Quelle deaktiviert.'); }
    catch (err) { el.checked = !el.checked; throw err; }
  };

  /* ---------- Katalogimport ---------- */
  const runState = s => s === 'ok' ? badge('fertig', 'ok') : s === 'running' ? badge('läuft', 'info') : s === 'skipped' ? badge('übersprungen') : badge(s, 'bad');
  pages.importe = {
    title: 'Katalogimport', sub: 'Liest den vorhandenen Bestand ein. Neue Stellen finden die Suchagenten.', icon: 'M12 4v11M7 10l5 5 5-5M4 20h16',
    async render(el, args, head) {
      head({ actions: btn('importRun', 'Katalog neu einlesen') });
      const s = await call('/api/admin/ingest/summary');
      list(el, { rows: s.runs, emptyTitle: 'Noch kein Import', cols: [
        { h: 'Start', cell: r => `<span class="nowrap">${date(r.started_at)}</span>` }, { h: 'Status', cell: r => runState(r.status) },
        { h: 'Gelesen', num: true, cell: r => num(r.fetched) }, { h: 'Neu', num: true, cell: r => num(r.created) },
        { h: 'Aktualisiert', num: true, opt: true, cell: r => num(r.updated) }, { h: 'Meldung', opt: true, cell: r => esc(r.message || '') }] });
    }
  };
  actions.importRun = async () => { toast('Katalog wird eingelesen. Das kann etwas dauern.'); const r = await call('/api/admin/ingest/run', {}); await done(`Katalog eingelesen: ${num(r.created)} neu, ${num(r.flagged)} unsicher.`); };

  /* ---------- KI-Agenten ---------- */
  const ABOUT = { 'search-dach': 'Sucht Arbeitgeber und Stellen in Deutschland, Österreich und der Schweiz.', 'search-europe': 'Sucht Arbeitgeber und Stellen im übrigen Europa, ohne DACH.', 'review-jobs': 'Prüft gefundene Stellen und bewertet, wie zuverlässig die Quellen sind.', cleanup: 'Archiviert abgelaufene Einträge und tote Links. Gelöscht wird nichts.' };
  const NAMES = { 'search-dach': 'Suche DACH', 'search-europe': 'Suche Europa', 'review-jobs': 'Prüfung', cleanup: 'Aufräumen' };
  const stale = r => r.status === 'running' && Date.now() - new Date(r.startedAt) > 15 * 60000;
  const agentState = r => stale(r) ? badge('abgebrochen', 'bad') : runState(r.status);
  const running = new Set();
  const runCols = withName => [
    { h: 'Start', cell: r => `<span class="nowrap">${date(r.startedAt)}</span>` }, ...(withName ? [{ h: 'Agent', cell: r => esc(NAMES[r.agent] || r.agent) }] : []),
    { h: 'Status', cell: agentState }, { h: 'Neu', num: true, cell: r => num(r.created) }, { h: 'Geprüft', num: true, opt: true, cell: r => num(r.reviewed) },
    { h: 'Unsicher', num: true, opt: true, cell: r => num(r.flagged) }, { h: 'Kosten', num: true, cell: r => eur(r.cost, 4) }];
  const runDetail = r => ({ title: `Lauf vom ${date(r.startedAt)}`, body: kv([['Agent', r.agent ? esc(NAMES[r.agent] || r.agent) : ''], ['Status', agentState(r)], ['Abgerufen', num(r.fetched)], ['Neu', num(r.created)], ['Geprüft', num(r.reviewed)], ['Unsicher', num(r.flagged)], ['Kosten (geschätzt)', eur(r.cost, 4)], ['Meldung', esc(r.message || '')]]) });
  const startBtn = key => running.has(key) ? '<button class="btn" type="button" disabled>Läuft …</button>' : btn('agentRun', 'Jetzt starten', { key });

  pages.agenten = {
    title: 'Agenten', sub: 'Einen Agenten anklicken, um ihn einzustellen.', icon: 'M6 9h12v9H6zM12 9V5M9 13h.01M15 13h.01M3 12v3M21 12v3',
    async render(el, args, head) {
      if (NAMES[args[0]]) return agentDetail(el, args[0], args[1], head);
      const tab = ['laeufe', 'kosten'].includes(args[0]) ? args[0] : 'alle';
      head({ tab, tabs: [{ key: 'alle', label: 'Agenten', href: 'agenten' }, { key: 'laeufe', label: 'Alle Läufe', href: 'agenten/laeufe' }, { key: 'kosten', label: 'Kosten', href: 'agenten/kosten' }] });
      const d = await call('/api/admin/agents');
      if (tab === 'laeufe') return list(el, { rows: d.runs, cols: runCols(true), detail: runDetail, emptyTitle: 'Noch keine Läufe' });
      if (tab === 'kosten') {
        const sum = k => d.costs.reduce((n, x) => n + x[k], 0);
        el.innerHTML = `<p class="note">Geschätzt aus den verbrauchten Tokens. Verbindlich ist die Abrechnung im OpenAI-Konto, dort liegt auch das Budget.</p>` + table([
          { h: 'Agent', cell: r => `<b>${esc(NAMES[r.agent] || r.agent)}</b>` }, { h: 'Aufrufe', num: true, cell: r => num(r.calls) },
          { h: 'Tokens Eingabe', num: true, opt: true, cell: r => num(r.input_tokens) }, { h: 'Tokens Ausgabe', num: true, opt: true, cell: r => num(r.output_tokens) },
          { h: 'Kosten', num: true, cell: r => `<b>${eur(r.estimated_cost_eur, 4)}</b>` }],
          [...d.costs, { agent: 'Gesamt', calls: sum('calls'), input_tokens: sum('input_tokens'), output_tokens: sum('output_tokens'), estimated_cost_eur: sum('estimated_cost_eur') }]);
        return;
      }
      el.innerHTML = (d.llm_enabled ? '' : '<p class="note note--bad">Es ist kein Sprachmodell eingerichtet. Die Agenten arbeiten nur mit festen Regeln.</p>')
        + `<div class="agents">${d.agents.map(a => {
          const last = d.runs.find(r => r.agent === a.key);
          return `<a class="agent" href="#/agenten/${esc(a.key)}"><header><h2>${esc(a.name)}</h2>${a.enabled ? badge('aktiv', 'ok') : badge('aus')}</header><p>${esc(ABOUT[a.key] || '')}</p>
            <dl><dt>Letzter Lauf</dt><dd>${last ? date(last.startedAt) : 'noch keiner'}</dd><dt>Kosten bisher</dt><dd>${eur(a.estimated_cost_eur, 4)}</dd></dl><span class="go">Einstellen ›</span></a>`;
        }).join('')}</div>`;
    }
  };
  async function agentDetail(el, key, sub, head) {
    const tab = ['anweisung', 'laeufe'].includes(sub) ? sub : 'einstellungen', base = `agenten/${key}`;
    head({ title: NAMES[key], sub: ABOUT[key], crumb: '<a href="#/agenten">Agenten</a> ›', actions: startBtn(key), tab,
      tabs: [{ key: 'einstellungen', label: 'Einstellungen', href: base }, { key: 'anweisung', label: 'Anweisung', href: `${base}/anweisung` }, { key: 'laeufe', label: 'Läufe', href: `${base}/laeufe` }] });
    const a = await call('/api/admin/agents/' + key), cfg = json(a.config, {});
    if (tab === 'laeufe') return list(el, { rows: a.runs, cols: runCols(false), detail: runDetail, emptyTitle: 'Noch keine Läufe' });
    const foot = `<div class="form__foot"><button class="btn btn--primary" type="submit">Speichern</button><span class="hint">Zuletzt geändert: ${date(a.updated_at)}</span></div>`;
    if (tab === 'anweisung') {
      el.innerHTML = `<form class="form card" data-form="agentSave" data-guard data-key="${esc(key)}"><label class="field"><span>Anweisung (Skill)</span><textarea name="instructions" rows="16" required>${esc(a.instructions)}</textarea><small>Diesen Text bekommt der Agent bei jedem Lauf. Das verlangte JSON-Format am besten nicht ändern, sonst kann das Ergebnis nicht gelesen werden.</small></label>${foot}</form>`;
      return;
    }
    el.innerHTML = `<form class="form card" data-form="agentSave" data-guard data-key="${esc(key)}">
      <label class="switch"><input type="checkbox" name="enabled" ${a.enabled ? 'checked' : ''}><b>Agent aktiv</b><small>Ausgeschaltet läuft er weder automatisch noch von Hand.</small></label>
      ${key === 'review-jobs'
        ? `<label class="field"><span>Ab welcher Zuverlässigkeit reicht eine Stichprobe?</span><input name="sampleThreshold" type="number" min="1" max="100" required value="${esc(cfg.sampleThreshold ?? 70)}"><small>Punkte von 1 bis 100. Darunter wird jede Stelle der Quelle geprüft.</small></label>
           <label class="field"><span>Mindestgröße der Stichprobe in Prozent</span><input name="sampleFloor" type="number" min="20" max="100" required value="${esc(cfg.sampleFloor ?? 20)}"><small>Nie unter 20 %. Keine Quelle wird pauschal freigegeben.</small></label>`
        : key === 'cleanup'
        ? `<label class="switch"><input type="checkbox" name="checkLinks" ${cfg.checkLinks === false ? '' : 'checked'}><b>Links prüfen</b><small>Ein Link gilt erst nach zwei Fehlschlägen mit 404 oder 410 als tot. Danach wird der Eintrag archiviert.</small></label>
           <label class="field"><span>Links pro Lauf</span><input name="linkBatch" type="number" min="1" max="200" required value="${esc(cfg.linkBatch ?? 80)}"><small>Der ganze Katalog wird über mehrere Tage geprüft, damit fremde Seiten nicht überlastet werden.</small></label>
           <label class="field"><span>Stellen ohne Frist gelten so viele Tage</span><input name="jobMaxAgeDays" type="number" min="7" max="365" required value="${esc(cfg.jobMaxAgeDays ?? 45)}"><small>Nur wenn kein Bewerbungsschluss gefunden wurde.</small></label>`
        : `<label class="switch"><input type="checkbox" name="discover" ${cfg.discover === false ? '' : 'checked'}><b>Neue Arbeitgeber entdecken</b><small>Durchsucht Jobportale und Nachrichten nach neuen Arbeitgebern. Ausgeschaltet werden nur bekannte Quellen abgerufen.</small></label>`}
      ${key === 'cleanup' ? '<p class="hint">Dieser Agent braucht kein Sprachmodell und verursacht keine KI-Kosten.</p>' : kv([['Sprachmodell', esc(a.llm_enabled ? a.model : 'nicht eingerichtet')], ['Aufrufe bisher', num(a.calls)], ['Kosten bisher', eur(a.estimated_cost_eur, 4)]])}${foot}</form>`;
  }
  actions.agentSave = async f => {
    const key = f.dataset.key;
    const body = f.instructions ? { instructions: f.instructions.value }
      : { enabled: f.enabled.checked, config: key === 'review-jobs' ? { sampleFloor: Number(f.sampleFloor.value), sampleThreshold: Number(f.sampleThreshold.value) } : key === 'cleanup' ? { checkLinks: f.checkLinks.checked, linkBatch: Number(f.linkBatch.value), failuresBeforeArchive: 2, jobMaxAgeDays: Number(f.jobMaxAgeDays.value) } : { discover: f.discover.checked } };
    await call('/api/admin/agents/' + key, body); A.clean(); toast('Gespeichert.'); await A.render();
  };
  actions.agentRun = async b => {
    const key = b.dataset.key; running.add(key); b.textContent = 'Läuft …';
    toast(key === 'cleanup' ? 'Aufräumen gestartet. Die Linkprüfung kann einige Minuten dauern.' : `${NAMES[key]} gestartet. Das dauert meist 1 bis 3 Minuten, du kannst weiterarbeiten.`);
    try {
      const r = await call('/api/admin/ingest/run', { agent: key });
      toast(r.status === 'skipped' ? r.message : key === 'cleanup' ? r.message : key === 'review-jobs' ? `Prüfung fertig: ${num(r.reviewed)} geprüft, ${num(r.flagged)} unsicher.` : `${NAMES[key]} fertig: ${num(r.created)} neue Stellen.`);
    } finally {
      running.delete(key); b.textContent = 'Jetzt starten'; A.refreshCounts();
      if (location.hash.startsWith('#/agenten') && !A.isDirty()) A.render();
    }
  };

  pages.rueckfragen = {
    title: 'Rückfragen', sub: 'Hier fragt der Prüfagent nach, wenn seine Vorgabe nicht eindeutig ist.', icon: 'M4 5h16v11H9l-5 4zM12 8v3M12 13h.01',
    async render(el, args, head) {
      const all = (await call('/api/admin/agents')).questions, tab = args[0] === 'beantwortet' ? 'beantwortet' : 'offen';
      const open = all.filter(q => q.status === 'offen'), closed = all.filter(q => q.status !== 'offen');
      head({ tab, tabs: [{ key: 'offen', label: 'Offen', href: 'rueckfragen', n: open.length }, { key: 'beantwortet', label: 'Beantwortet', href: 'rueckfragen/beantwortet', n: closed.length }] });
      const rows = tab === 'offen' ? open : closed;
      el.innerHTML = rows.length ? `<div class="stack" style="gap:14px">${rows.map(q => { const c = json(q.contextJson, {}); return `<article class="card"><h2>${esc(q.question)}</h2><p class="small muted">${date(q.createdAt)}${c.Title ? ` · ${esc(c.Title)}` : ''}${c.SourceUrl ? ` · ${link(c.SourceUrl, 'Original öffnen')}` : ''}</p>${q.answer ? `<p class="text" style="margin-top:10px">${esc(q.answer)}</p>`
        : `<form class="form" style="margin-top:14px;gap:14px" data-form="answer" data-guard data-id="${esc(q.id)}"><label class="field"><span>Deine Antwort</span><textarea name="answer" rows="3" required></textarea></label><label class="switch"><input type="checkbox" name="update" checked><b>In die Anweisung übernehmen</b><small>Der Prüfagent berücksichtigt die Antwort dann bei jedem Lauf.</small></label><div><button class="btn btn--primary" type="submit">Antworten</button></div></form>`}</article>`; }).join('')}</div>`
        : empty(tab === 'offen' ? 'Keine offenen Rückfragen' : 'Noch nichts beantwortet', tab === 'offen' ? 'Der Prüfagent kommt im Moment allein zurecht.' : '');
    }
  };
  actions.answer = async f => { await call('/api/admin/agents/questions/' + f.dataset.id, { answer: f.answer.value, update_skill: f.update.checked ? '1' : '0' }); A.clean(); await done('Antwort gespeichert.'); };

  /* ---------- Listen aus /api/admin/list ---------- */
  function listPage(id, o) {
    return { ...o, async render(el, args, head) {
      const all = (await call('/api/admin/list/' + (o.api || id))).map(o.map || (r => r)), tabs = o.tabs || [];
      const tab = tabs.find(t => t[0] === args[0]) || tabs[0];
      head({ tab: tab?.[0], tabs: tabs.map(([k, label, f]) => ({ key: k, label, href: `${id}/${k}`, n: all.filter(f).length })), actions: o.csv === false || !all.length ? '' : btn('csv', 'CSV exportieren', { list: o.api || id }) });
      list(el, { rows: tab ? all.filter(tab[2]) : all, cols: o.cols, detail: o.detail, search: o.search, note: o.note, emptyTitle: o.emptyTitle, emptyText: o.emptyText });
    } };
  }
  actions.csv = async b => A.download(await call('/api/admin/export/' + b.dataset.list), `itaihr-${b.dataset.list}.csv`);
  const all = ['alle', 'Alle', () => true];

  const PROV = { email_offen: ['E-Mail offen', ''], in_pruefung: ['In Prüfung', 'warn'], rueckfrage: ['Rückfrage', 'info'], verifiziert: ['Verifiziert', 'ok'], abgelehnt: ['Abgelehnt', 'bad'], gesperrt: ['Gesperrt', 'bad'] };
  const prov = s => badge(PROV[s]?.[0] || s, PROV[s]?.[1]);
  const risk = n => badge(n >= 5 ? `hoch (${n})` : n >= 2 ? `mittel (${n})` : `gering (${n || 0})`, n >= 5 ? 'bad' : n >= 2 ? 'warn' : 'ok');
  pages.anbieter = listPage('anbieter', {
    api: 'providers', title: 'Anbieter', sub: 'Registrierte Unternehmen prüfen und freigeben.', icon: 'M5 20V5h9v15M14 10h5v10M3 20h18M8 9h3M8 13h3',
    tabs: [['pruefen', 'Zu prüfen', r => r.status === 'in_pruefung'], ['rueckfrage', 'Rückfrage', r => r.status === 'rueckfrage'], ['verifiziert', 'Verifiziert', r => r.status === 'verifiziert'], ['gesperrt', 'Abgelehnt/gesperrt', r => ['abgelehnt', 'gesperrt'].includes(r.status)], all],
    search: r => `${r.company} ${r.contact} ${r.email}`, emptyTitle: 'Keine Anbieter in diesem Reiter',
    cols: [{ h: 'Unternehmen', cell: r => esc(r.company), sub: r => esc([r.contact, r.email].filter(Boolean).join(' · ')) }, { h: 'Registriert', opt: true, cell: r => `<span class="nowrap">${date(r.created, false)}</span>` }, { h: 'Risiko', opt: true, cell: r => risk(r.risk) }, { h: 'Status', cell: r => prov(r.status) }],
    detail: r => {
      const flags = json(r.flags, []);
      return { title: r.company, body: (flags.length ? `<div class="reasons"><b>Auffälligkeiten</b>${flags.map(f => `<span>${esc(f)}</span>`).join('')}</div>` : '')
        + kv([['Kontakt', esc(r.contact)], ['E-Mail', `${mail(r.email)} ${r.email_ok ? badge('bestätigt', 'ok') : badge('nicht bestätigt', 'warn')}`], ['Website', link(r.website)], ['Impressum', link(r.imprint)], ['Land', esc(r.country)], ['USt-IdNr.', r.vat ? `${esc(r.vat)} · ${link('https://ec.europa.eu/taxation_customs/vies/', 'in VIES prüfen')}` : ''], ['Kategorie', esc(r.category)], ['Risiko', risk(r.risk)], ['Registriert', date(r.created)], ['Verifiziert', r.verified ? date(r.verified) : '']])
        + `<form class="form" data-form="provider" data-id="${esc(r.id)}" data-old="${esc(r.status)}" id="provForm"><label class="field"><span>Status</span><select name="status">${Object.entries(PROV).map(([k, v]) => `<option value="${k}"${k === r.status ? ' selected' : ''}>${esc(v[0])}</option>`).join('')}</select></label><label class="field"><span>Notiz an den Anbieter</span><textarea name="note" rows="3">${esc(r.note || '')}</textarea><small>Vor allem bei Rückfrage oder Ablehnung.</small></label></form>`,
        foot: '<button class="btn btn--primary" type="submit" form="provForm">Speichern</button>' };
    }
  });
  actions.provider = async f => {
    const s = f.status.value;
    if (s !== f.dataset.old && ['abgelehnt', 'gesperrt'].includes(s) && !confirm(`Anbieter wirklich auf „${PROV[s][0]}“ setzen? Offene und aktive Anzeigen werden storniert.`)) return;
    await call('/api/admin/providers/' + f.dataset.id, { status: s, note: f.note.value }, 'PATCH'); await done('Anbieter gespeichert.');
  };

  /* Status direkt in der Tabelle ändern */
  const inline = (kind, options) => r => select(options, r.status, `class="cell-select" data-change="status" data-kind="${kind}" data-id="${esc(r.id)}" aria-label="Status"`);
  actions.status = async el => { await call(`/api/admin/${el.dataset.kind}/${el.dataset.id}`, { status: el.value }, 'PATCH'); await done(`Status geändert: ${el.value}`); };

  const LEAD = ['neu', 'in Bearbeitung', 'erledigt', 'abgelehnt'];
  pages.anfragen = listPage('anfragen', {
    api: 'leads', title: 'Anfragen', sub: 'Kontakt- und Beratungsanfragen von der Website.', icon: 'M4 6h16v12H4zM4 7l8 6 8-6',
    tabs: [['neu', 'Neu', r => r.status === 'neu'], ['bearbeitung', 'In Bearbeitung', r => r.status === 'in Bearbeitung'], ['erledigt', 'Erledigt', r => ['erledigt', 'abgelehnt'].includes(r.status)], all],
    search: r => `${r.name} ${r.company} ${r.email} ${r.kind}`, emptyTitle: 'Keine Anfragen in diesem Reiter',
    cols: [{ h: 'Name', cell: r => esc(r.name || r.email), sub: r => esc(r.company || '') }, { h: 'Art', opt: true, cell: r => esc(r.kind) }, { h: 'Eingang', opt: true, cell: r => `<span class="nowrap">${date(r.created)}</span>` }, { h: 'Status', cell: inline('leads', LEAD) }],
    detail: r => { const p = json(r.payload, {}); delete p.kind; return { title: r.name || r.email, body: kv([['Art', esc(r.kind)], ['Unternehmen', esc(r.company)], ['E-Mail', mail(r.email)], ['Eingang', date(r.created)], ['Status', esc(r.status)]]) + `<section><h3 style="margin-bottom:8px">Angaben</h3>${kv(Object.entries(p).filter(([, v]) => v !== '' && v !== false && v != null).map(([k, v]) => [k, esc(v === true ? 'ja' : typeof v === 'object' ? JSON.stringify(v) : v)]))}</section>` }; }
  });

  const REP = ['neu', 'geprüft', 'entfernt', 'unbegründet'];
  pages.meldungen = listPage('meldungen', {
    api: 'reports', title: 'Meldungen', sub: 'Einträge, die Besucher gemeldet haben.', icon: 'M6 21V4h12l-3 4 3 4H6',
    tabs: [['neu', 'Neu', r => r.status === 'neu'], ['erledigt', 'Bearbeitet', r => r.status !== 'neu'], all], search: r => `${r.target} ${r.reason}`, emptyTitle: 'Keine Meldungen in diesem Reiter',
    cols: [{ h: 'Eintrag', cell: r => esc(r.target) }, { h: 'Eingang', opt: true, cell: r => `<span class="nowrap">${date(r.created)}</span>` }, { h: 'Status', cell: inline('reports', REP) }],
    detail: r => ({ title: 'Meldung', body: kv([['Eintrag', esc(r.target)], ['Eingang', date(r.created)], ['Status', esc(r.status)]]) + `<section><h3>Grund</h3><p class="text">${esc(r.reason)}</p></section>` })
  });

  pages.newsletter = listPage('newsletter', {
    api: 'subscribers', title: 'Newsletter', sub: 'Angemeldete E-Mail-Adressen.', icon: 'M4 5h13v14H6a2 2 0 0 1-2-2zM17 9h3v8a2 2 0 0 1-2 2M7 9h7M7 13h7',
    tabs: [['bestaetigt', 'Bestätigt', r => r.status === 'bestätigt'], ['offen', 'Bestätigung offen', r => r.status !== 'bestätigt'], all], search: r => r.email, emptyTitle: 'Keine Adressen in diesem Reiter',
    cols: [{ h: 'E-Mail', cell: r => `<b>${esc(r.email)}</b>` }, { h: 'Status', opt: true, cell: r => badge(r.status, r.status === 'bestätigt' ? 'ok' : 'warn') }, { h: 'Angemeldet', opt: true, cell: r => date(r.created) }, { h: '', act: true, cell: r => btn('subDelete', 'Löschen', { id: r.id }, 'btn--sm btn--danger') }]
  });
  actions.subDelete = async b => { if (!confirm('Adresse endgültig löschen?')) return; await call('/api/admin/subscribers/' + b.dataset.id, null, 'DELETE'); await done('Adresse gelöscht.'); };

  pages.assistent = listPage('assistent', {
    api: 'assistant', title: 'Suchfragen', sub: 'Anonymisierte Fragen an den Website-Assistenten.', icon: 'M11 18a7 7 0 1 0 0-14 7 7 0 0 0 0 14zM16 16l5 5',
    tabs: [['ohne', 'Ohne Treffer', r => !r.hits], all], search: r => r.q, emptyTitle: 'Keine Fragen in diesem Reiter',
    cols: [{ h: 'Frage', cell: r => esc(r.q) }, { h: 'Tag', opt: true, cell: r => date(r.day, false) }, { h: 'Treffer', num: true, cell: r => num(r.hits) }]
  });

  /* ---------- Verkauf ---------- */
  const ORDER = { new: 'neu', request: 'neu', confirmed: 'bestätigt', paid: 'bezahlt', active: 'aktiv', cancelled: 'storniert' };
  pages.bestellungen = listPage('bestellungen', {
    api: 'orders', title: 'Bestellungen', sub: 'Gebuchte Anzeigen und ihre Laufzeit.', icon: 'M5 7h14l-1 13H6zM9 10V6a3 3 0 0 1 6 0v4', map: r => ({ ...r, status: ORDER[r.status] || r.status }),
    tabs: [['offen', 'Offen', r => ['neu', 'bestätigt', 'bezahlt'].includes(r.status)], ['aktiv', 'Aktiv', r => r.status === 'aktiv'], ['storniert', 'Storniert', r => r.status === 'storniert'], all],
    search: r => `${r.company} ${r.email} ${r.package} ${r.id}`, emptyTitle: 'Keine Bestellungen in diesem Reiter',
    cols: [{ h: 'Kunde', cell: r => esc(r.company || r.email), sub: r => esc(`${r.package} · ${r.months} ${r.months === 1 ? 'Monat' : 'Monate'}`) }, { h: 'Datum', opt: true, cell: r => `<span class="nowrap">${date(r.created, false)}</span>` }, { h: 'Betrag', num: true, cell: r => eur(r.price) }, { h: 'Status', cell: inline('orders', ['neu', 'bestätigt', 'bezahlt', 'aktiv', 'storniert']) }],
    detail: r => { const l = json(r.listing, {}); return { title: `Bestellung ${short(r.id)}`, body: kv([['Kunde', esc(r.company)], ['Kontakt', esc(r.contact)], ['E-Mail', mail(r.email)], ['USt-IdNr.', esc(r.vat)], ['Paket', esc(r.package)], ['Dauer', `${r.months} Monat(e)`], ['Betrag brutto', eur(r.price)], ['Status', esc(r.status)], ['Laufzeit', r.active_from ? `${date(r.active_from, false)} – ${date(r.active_until, false)}` : 'noch nicht aktiv'], ['Bestellt', date(r.created)], ['Nummer', `<span class="mono">${esc(r.id)}</span>`]]) + `<section><h3 style="margin-bottom:8px">Anzeige</h3>${kv([['Titel', esc(l.title)], ['Text', esc(l.text)], ['Link', l.url ? link(l.url) : '']])}</section>` }; }
  });
  const PAY = { bezahlt: 'ok', offen: 'warn', ausstehend: 'warn', erstattet: 'info', abgebrochen: '', fehlgeschlagen: 'bad' };
  pages.zahlungen = listPage('zahlungen', {
    api: 'payments', title: 'Zahlungen', sub: 'Zahlungseingänge und Rechnungen.', icon: 'M3 6h18v12H3zM3 10h18M7 15h3',
    note: '<p class="note">Der Status kommt vom Zahlungsanbieter. Erstattungen, SEPA-Export und Kontoauszug-Import sind noch nicht freigeschaltet.</p>',
    tabs: [['bezahlt', 'Bezahlt', r => r.status === 'bezahlt'], ['offen', 'Offen', r => ['offen', 'ausstehend'].includes(r.status)], ['weitere', 'Abgebrochen/erstattet', r => ['abgebrochen', 'fehlgeschlagen', 'erstattet'].includes(r.status)], all],
    search: r => `${r.company} ${r.email} ${r.invoice_no} ${r.reference}`, emptyTitle: 'Keine Zahlungen in diesem Reiter',
    cols: [{ h: 'Kunde', cell: r => esc(r.company || r.email || '–'), sub: r => esc(r.invoice_no || 'noch keine Rechnung') }, { h: 'Datum', opt: true, cell: r => `<span class="nowrap">${date(r.paid_at || r.created, false)}</span>` }, { h: 'Zahlungsart', opt: true, cell: r => `${esc(r.method_name)} ${r.mode && r.mode !== 'live' ? badge('Test', 'info') : ''}` }, { h: 'Betrag', num: true, cell: r => eur(r.amount) }, { h: 'Status', cell: r => badge(r.status, PAY[r.status]) }],
    detail: r => ({ title: `Zahlung ${short(r.id)}`, body: kv([['Kunde', esc(r.company)], ['E-Mail', mail(r.email)], ['Betrag', eur(r.amount)], ['Status', badge(r.status, PAY[r.status])], ['Zahlungsart', esc(r.method_name)], ['Anbieter', esc(r.provider)], ['Modus', esc(r.mode)], ['Angelegt', date(r.created)], ['Bezahlt', r.paid_at ? date(r.paid_at) : ''], ['Verwendungszweck', esc(r.reference)], ['Rechnung', esc(r.invoice_no)], ['Fällig', r.due ? date(r.due, false) : ''], ['Bestellung', `<span class="mono">${esc(r.order_id)}</span>`]]), foot: r.invoice_no ? btn('invoice', 'Rechnung als PDF', { id: r.id, no: r.invoice_no }, 'btn--primary') : '' })
  });
  actions.invoice = async b => A.download(await call(`/api/admin/invoices/${b.dataset.id}.pdf`), `${b.dataset.no}.pdf`);

  /* ---------- System ---------- */
  const USER = { EmailOpen: ['E-Mail offen', 'warn'], InReview: ['In Prüfung', 'info'], Verified: ['Verifiziert', 'ok'], Question: ['Rückfrage', 'info'], Rejected: ['Abgelehnt', 'bad'], Locked: ['Gesperrt', 'bad'], Deleted: ['Gelöscht', ''] };
  const userState = r => badge(USER[r.status]?.[0] || r.status, USER[r.status]?.[1]);
  pages.benutzer = listPage('benutzer', {
    api: 'users', title: 'Benutzer', sub: 'Alle Konten und ihre Rollen.', icon: 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM4 21c0-8 16-8 16 0',
    tabs: [['aktiv', 'Aktiv', r => !['Locked', 'Deleted'].includes(r.status)], ['gesperrt', 'Gesperrt', r => r.status === 'Locked'], ['admins', 'Administratoren', r => r.roles.includes('Administrator')], all],
    search: r => `${r.email} ${r.name} ${r.roles}`, emptyTitle: 'Keine Benutzer in diesem Reiter',
    cols: [{ h: 'Benutzer', cell: r => esc(r.email), sub: r => esc(r.name || '') }, { h: 'Rollen', opt: true, cell: r => esc(r.roles) }, { h: 'Letzte Anmeldung', opt: true, cell: r => `<span class="nowrap">${date(r.last_login)}</span>` }, { h: 'Status', cell: userState }],
    detail: r => ({ title: r.email, body: kv([['Name', esc(r.name)], ['Rollen', esc(r.roles)], ['Status', userState(r)], ['E-Mail bestätigt', r.email_ok ? 'ja' : 'nein'], ['MFA', r.mfa ? 'eingerichtet' : 'nicht eingerichtet'], ['Angelegt', date(r.created)], ['Letzte Anmeldung', date(r.last_login)]]), foot: r.status === 'Deleted' ? '' : r.status === 'Locked' ? btn('userLock', 'Entsperren', { id: r.id, to: 'entsperrt' }) : btn('userLock', 'Sperren', { id: r.id, to: 'gesperrt' }, 'btn--danger') })
  });
  actions.userLock = async b => { const lock = b.dataset.to === 'gesperrt'; if (lock && !confirm('Benutzer wirklich sperren? Laufende Sitzungen werden beendet.')) return; await call('/api/admin/users/' + b.dataset.id, { status: b.dataset.to }, 'PATCH'); await done(lock ? 'Benutzer gesperrt.' : 'Benutzer entsperrt.'); };

  pages.protokoll = listPage('protokoll', {
    api: 'audit', title: 'Protokoll', sub: 'Wer in der Verwaltung was geändert hat.', icon: 'M6 3h9l4 4v14H6zM9 11h7M9 15h7', search: r => `${r.action} ${r.target} ${r.detail}`, emptyTitle: 'Noch keine Einträge',
    cols: [{ h: 'Aktion', cell: r => esc(r.action), sub: r => esc(r.detail || '') }, { h: 'Zeit', cell: r => `<span class="nowrap">${date(r.created)}</span>` }, { h: 'Ziel', opt: true, cell: r => `<span class="mono">${esc(r.target)}</span>` }]
  });
  const ACT = {
    page_view: 'Seitenaufruf', click: 'Klick', nav: 'Navigation', submit: 'Formular', hide: 'Tab verlassen', show: 'Tab aktiv',
    error: 'Fehler', login: 'Login', login_failed: 'Login fehlgeschlagen', logout: 'Logout', register: 'Registrierung',
    message_sent: 'Nachricht gesendet', admin_login: 'Admin-Login', admin_login_failed: 'Admin-Login fehlgeschlagen',
    admin_logout: 'Admin-Logout', admin_action: 'Admin-Aktion', audit_unlock: 'Audit entsperrt', audit_lock: 'Audit gesperrt'
  };
  pages.aktivitaet = {
    title: 'Aktivität', sub: 'Was Benutzer und die Verwaltung tun. Details erst nach Schlüssel-Freigabe.', icon: 'M4 19V5M4 19h16M8 15l3-4 3 2 4-6',
    async render(el, args, head) {
      const status = await call('/api/admin/audit/status');
      head({ actions: status.auditUnlocked ? btn('auditLock', 'Schlüssel sperren') : btn('auditUnlock', 'Schlüssel aktivieren', {}, 'btn--primary') });
      const kind = args[0] || '';
      const source = args[1] || '';
      const qs = new URLSearchParams({ take: '150' });
      if (kind) qs.set('kind', kind);
      if (source) qs.set('source', source);
      if (status.auditUnlocked) qs.set('open', 'true');
      const data = await call('/api/admin/activity?' + qs);
      const kinds = ['', 'page_view', 'click', 'login', 'login_failed', 'register', 'message_sent', 'admin_login', 'admin_action', 'audit_unlock'];
      el.innerHTML = `${status.auditUnlocked ? '' : '<p class="note">Index ist filterbar. Siegeldetails und E-Mails erst nach „Schlüssel aktivieren“.</p>'}
        <div class="bar">
          <select data-change="activityKind" aria-label="Art">${kinds.map(k => `<option value="${esc(k)}"${k === kind ? ' selected' : ''}>${esc(k ? (ACT[k] || k) : 'Alle Arten')}</option>`).join('')}</select>
          <select data-change="activitySource" aria-label="Quelle">${[['', 'Alle Quellen'], ['fe', 'Frontend'], ['api', 'API'], ['admin', 'Admin']].map(([k, l]) => `<option value="${k}"${k === source ? ' selected' : ''}>${esc(l)}</option>`).join('')}</select>
        </div>
        ${data.events.length ? table([
          { h: 'Zeit', cell: r => `<span class="nowrap">${date(r.createdAt)}</span>` },
          { h: 'Quelle', opt: true, cell: r => esc(r.source) },
          { h: 'Art', cell: r => esc(ACT[r.kind] || r.kind) },
          { h: 'Route', opt: true, cell: r => `<span class="mono">${esc(r.route || '–')}</span>` },
          { h: 'Benutzer', cell: r => esc(r.email || (r.userId ? String(r.userId).slice(0, 8) : '–')) }
        ], data.events, true) : empty('Noch keine Ereignisse', 'Sobald jemand die Seite nutzt oder sich anmeldet, erscheint es hier.')}`;
      el.querySelectorAll('tr[data-open]').forEach((tr, i) => {
        tr.addEventListener('click', () => {
          const r = data.events[i];
          A.openDrawer({
            title: ACT[r.kind] || r.kind,
            body: kv([
              ['Zeit', date(r.createdAt)], ['Quelle', esc(r.source)], ['Art', esc(r.kind)], ['Route', esc(r.route || '–')],
              ['Benutzer', esc(r.email || r.userId || '–')],
              ['Details', r.details ? `<pre class="mono">${esc(JSON.stringify(r.details, null, 2))}</pre>` : (r.sealedDetails ? 'Versiegelt' : '–')]
            ])
          });
        });
      });
    }
  };
  actions.auditUnlock = async () => {
    const r = await call('/api/admin/audit/unlock', {});
    A.setAuditToken(r.token);
    toast(`Schlüssel aktiviert (${r.minutes} Min).`);
    await A.render();
  };
  actions.auditLock = async () => {
    await call('/api/admin/audit/lock', {});
    A.setAuditToken(null);
    toast('Schlüssel gesperrt.');
    await A.render();
  };
  actions.activityKind = el => { location.hash = `#/aktivitaet/${el.value}/${(location.hash.split('/')[3] || '')}`; };
  actions.activitySource = el => { location.hash = `#/aktivitaet/${(location.hash.split('/')[2] || '')}/${el.value}`; };
  const KIND = { 'import-review': 'Importe und Stellen prüfen', 'search-dach': 'Suche DACH', 'search-europe': 'Suche Europa', 'review-jobs': 'Prüfung', 'expire-jobs': 'Alte Stellen ablaufen lassen', cleanup: 'Katalog aufräumen' };
  const QUEUE = { queued: ['wartet', 'info'], running: ['läuft', 'warn'], done: ['fertig', 'ok'], failed: ['fehlgeschlagen', 'bad'] };
  pages.aufgaben = listPage('aufgaben', {
    api: 'queue', title: 'Hintergrundaufgaben', sub: 'Was der Worker automatisch erledigt.', icon: 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM12 7v5l3 2',
    tabs: [['offen', 'Wartet/läuft', r => ['queued', 'running'].includes(r.status)], ['fehler', 'Fehlgeschlagen', r => r.status === 'failed'], ['fertig', 'Fertig', r => r.status === 'done'], all], search: r => `${KIND[r.kind] || r.kind} ${r.error || ''}`, emptyTitle: 'Keine Aufgaben in diesem Reiter',
    cols: [{ h: 'Aufgabe', cell: r => `<b>${esc(KIND[r.kind] || r.kind)}</b>`, sub: r => esc(r.error || '') }, { h: 'Angelegt', cell: r => `<span class="nowrap">${date(r.created)}</span>` }, { h: 'Versuche', num: true, opt: true, cell: r => num(r.attempts) }, { h: 'Status', cell: r => badge(QUEUE[r.status]?.[0] || r.status, QUEUE[r.status]?.[1]) }]
  });

  pages.konto = {
    title: 'Mein Konto', sub: 'Passwort für die Verwaltung ändern.', icon: 'M7 11V8a5 5 0 0 1 10 0v3M5 11h14v9H5z',
    async render(el, args, head) {
      head({});
      el.innerHTML = `<form class="form card" style="max-width:440px" data-form="password"><label class="field"><span>Aktuelles Passwort</span><input type="password" name="old" required autocomplete="current-password"></label><label class="field"><span>Neues Passwort</span><input type="password" name="new" minlength="12" required autocomplete="new-password"><small>Mindestens 12 Zeichen. Danach meldest du dich neu an.</small></label><div><button class="btn btn--primary" type="submit">Passwort ändern</button></div></form>`;
    }
  };
  actions.password = async f => { await call('/api/admin/password', { old: f.old.value, new: f.new.value }); A.setToken(null); A.showLogin(); toast('Passwort geändert. Bitte neu anmelden.'); };

  A.start([
    { items: ['uebersicht'] },
    { title: 'Inhalte', items: ['stellen', 'katalog', 'quellen', 'importe'] },
    { title: 'KI-Agenten', items: ['agenten', 'rueckfragen'] },
    { title: 'Kunden', items: ['anbieter', 'anfragen', 'meldungen', 'newsletter', 'assistent'] },
    { title: 'Verkauf', items: ['bestellungen', 'zahlungen'] },
    { title: 'System', items: ['benutzer', 'aktivitaet', 'protokoll', 'aufgaben'] }
  ], pages);
})();

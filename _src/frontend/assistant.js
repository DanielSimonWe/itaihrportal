/* ITAIHR-Assistent: durchsucht alle Inhalte des Portals direkt im Browser – ohne externe AI, ohne Cookies. */
(() => {
  const esc = s => String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const onHome = !!document.getElementById('jobs');
  const home = id => (onHome ? '' : 'index.html') + '#' + id;
  const DATA = ['data/jobs.js', 'data/content.js', 'data/ai.js', 'data/pricing.js'];
  const need = { 'data/jobs.js': 'ITAI_JOBS', 'data/content.js': 'ITAI_CONTENT', 'data/ai.js': 'ITAI_AI', 'data/pricing.js': 'ITAI_PRICING' };
  const loadScript = src => new Promise(res => { if (window[need[src]]) return res(); const s = document.createElement('script'); s.src = src; s.onload = s.onerror = res; document.head.appendChild(s); });

  /* ---------- Sprache ---------- */
  const norm = s => String(s || '').toLowerCase().replace(/ä/g, 'ae').replace(/ö/g, 'oe').replace(/ü/g, 'ue').replace(/ß/g, 'ss').replace(/[^a-z0-9+#]+/g, ' ').trim();
  const STOP = new Set('der die das den dem des ein eine einen einem einer und oder fuer mit im in am an auf zu zum zur von vom bei ist sind gibt es was wie wo wer welche welcher welches ich wir sie mir mich uns ihr kann koennen moechte suche suchen brauche finde finden zeig zeige zeigen mal bitte gerne ueber hat haben nach auch noch sehr gut beste besten neue neuen aktuelle aktuellen alle etwas dazu hier'.split(' '));
  const SYN = [
    ['job', 'jobs', 'stelle', 'stellen', 'stellenangebot', 'karriere', 'vakanz', 'position', 'arbeit'],
    ['ki', 'ai', 'kuenstliche', 'genai', 'llm', 'gpt'],
    ['schulung', 'schulungen', 'kurs', 'kurse', 'weiterbildung', 'seminar', 'training', 'zertifikat', 'lehrgang', 'fortbildung', 'lernen'],
    ['recruiting', 'bewerber', 'bewerbung', 'bewerbende', 'einstellung', 'talent', 'rekrutierung', 'sourcing', 'personalauswahl'],
    ['payroll', 'gehaltsabrechnung', 'lohn', 'entgelt', 'abrechnung'],
    ['betriebsrat', 'mitbestimmung', 'betrvg', 'betriebsvereinbarung'],
    ['datenschutz', 'dsgvo', 'gdpr', 'dsfa', 'privacy'],
    ['aiact', 'ki verordnung', 'hochrisiko', 'regulierung', 'compliance', 'gesetz', 'recht', 'rechtlich'],
    ['successfactors', 'sap'],
    ['chatbot', 'assistent', 'copilot', 'chat'],
    ['agent', 'agenten', 'agentic', 'autonom'],
    ['workflow', 'workflows', 'automatisierung', 'automation', 'automatisieren', 'prozess', 'rpa', 'n8n', 'zapier', 'make'],
    ['beratung', 'berater', 'beraten', 'dienstleister', 'agentur', 'consulting', 'implementierung', 'einfuehrung', 'partner'],
    ['event', 'events', 'termin', 'termine', 'messe', 'konferenz', 'webinar', 'veranstaltung', 'meetup'],
    ['community', 'netzwerk', 'austausch', 'verband'],
    ['news', 'nachrichten', 'neuigkeiten', 'aktuell', 'meldung'],
    ['software', 'tool', 'tools', 'plattform', 'anbieter', 'hris', 'hcm', 'suite', 'system'],
    ['analytics', 'people analytics', 'daten', 'reporting', 'dashboard', 'kennzahlen'],
    ['remote', 'homeoffice', 'home office'],
    ['eu', 'europa', 'europaeisch', 'europaeische', 'dsgvo konform', 'souveraen', 'datensouveraenitaet', 'eu anbieter'],
    ['onboarding', 'einarbeitung'], ['lernen', 'lms', 'learning', 'personalentwicklung'],
    ['einstieg', 'junior', 'werkstudent', 'praktikum', 'trainee', 'berufseinstieg', 'absolvent'],
    ['stellenanzeige', 'stellenanzeigen', 'ausschreibung', 'jobanzeige', 'texte', 'schreiben']
  ].map(g => g.map(norm));
  const SYNMAP = new Map(); SYN.forEach(g => g.forEach(w => SYNMAP.set(w, g)));
  const tokens = s => norm(s).split(' ').filter(w => w.length > 1 && !STOP.has(w));
  const expand = toks => {
    const out = new Map();
    toks.forEach(t => { out.set(t, 1); (SYNMAP.get(t) || []).forEach(s => s.split(' ').forEach(x => { if (!out.has(x)) out.set(x, .7); })); });
    return out;
  };

  /* ---------- Index aller Inhalte ---------- */
  const TYPES = {
    job: ['Stelle', 'jobs'], kurs: ['Schulung', 'schulungen'], sw: ['Software', 'software'], tool: ['AI-Tool', 'ki-tools'], agent: ['AI-Agent', 'ki-agenten'],
    flow: ['AI-Workflow', 'ki-workflows'], plat: ['Plattform', 'ki-workflows'], rule: ['Regel & Recht', 'ki-workflows'], svc: ['Dienstleister', 'dienstleister'],
    news: ['Nachricht', 'news'], guide: ['Leitfaden', 'news'], event: ['Termin', 'events'], net: ['Netzwerk', 'events'], page: ['Seite', null]
  };
  let DOCS = null;
  function build() {
    const J = (window.ITAI_JOBS || {}).jobs || [], C = window.ITAI_CONTENT || {}, A = window.ITAI_AI || {}, EU = window.ITAI_EU || {};
    const d = [];
    const add = (type, title, text, url, meta = '', extra = {}) => d.push({ type, title, text, url, meta, ...extra, tt: tokens(title), bt: tokens(text) });
    J.forEach(j => add('job', j.t, [j.c, j.o, j.l, j.a, j.m, j.e ? 'einstieg junior' : '', j.x].join(' '), j.u, `${j.c} · ${j.o || j.l} · ${j.m}`, { land: norm(j.l), ort: norm(j.o), mode: norm(j.m), entry: j.e }));
    (C.trainings || []).forEach(t => add('kurs', t.t, [t.v, t.k, t.f, t.x, t.dur].join(' '), t.u, `${t.v} · ${t.f} · ${t.p}`));
    (C.vendors || []).forEach(v => add('sw', v.n, [v.k, v.d, v.s].join(' '), v.u, `${v.k} · ${v.s}`));
    (A.tools || []).forEach(t => add('tool', t.n, [t.k, t.d, t.use, t.o].join(' '), t.u, `${t.k} · ${t.o}`));
    (A.agents || []).forEach(a => add('agent', a.n, [a.k, a.d, a.q, 'agent'].join(' '), a.u, `${a.k} · ${a.q}`));
    (A.builders || []).forEach(b => add('agent', b.n, b.d + ' agent bauen baukasten', b.u, 'Agenten-Baukasten'));
    (A.workflows || []).forEach(w => add('flow', w.t, [w.area, w.steps.join(' '), w.tools, w.note, 'workflow'].join(' '), w.u || home('ki-workflows'), `${w.area} · Risiko ${w.r}`));
    (A.platforms || []).forEach(p => add('plat', p.n, [p.d, p.o, 'automatisierung workflow'].join(' '), p.u, p.o));
    (A.rules || []).forEach(r => add('rule', r.t, r.q + ' recht regel compliance', r.u, r.q));
    (C.services || []).forEach(g => g.items.forEach(([n, x, u]) => add('svc', n, [g.g, x, 'beratung'].join(' '), u, g.g)));
    (C.news || []).forEach(n => add('news', n.t, [n.k, n.p, n.q].join(' '), n.u, `${n.dt} · ${n.q}`));
    (C.guides || []).forEach(g => add('guide', g.t, g.q, g.u, g.q));
    (C.events || []).forEach(e => add('event', e.t, e.i + ' event termin', e.u, `${e.d}. ${e.m} · ${e.i}`));
    (C.networks || []).forEach(n => add('net', n.t, n.i + ' community netzwerk', n.u, n.i));
    [['Für Anbieter: Mediadaten & Preise', 'werben anzeige preise kosten paket premium sponsoring mediadaten buchen stellenanzeige schalten', 'anbieter.html'],
     ['Beratung: IT-Dienstleistungen für HR', 'beratung it strategie hr software einfuehrung integration schnittstellen migration portal reporting sicherheit betrieb managed services', 'beratung-it.html'],
     ['Beratung: AI-Dienstleistungen für HR', 'beratung ki strategie recruiting assistent chatbot administration learning people analytics generative governance ai act schulung', 'beratung-ki.html'],
     ['Über uns: Team und Hintergrund von ITAIHR', 'ueber uns team wer seid ihr management hintergrund softwarenaut shah edlmann wolf', 'ueber-uns.html'],
     ['Checkliste: AI im HR rechtssicher einführen', 'checkliste ai act dsgvo betriebsrat einfuehrung schritte compliance ki richtlinie', 'checkliste-ki-im-hr.html'],
     ['Kontakt & Beratung durch ITAIHR', 'kontakt telefon email anrufen beratung termin buchen erreichen ansprechpartner', 'impressum.html'],
     ['Newsletter abonnieren', 'newsletter abonnieren email updates', 'newsletter.html'],
     ['Impressum', 'impressum kontakt anbieter betreiber', 'impressum.html'],
     ['Datenschutzerklärung', 'datenschutz cookies daten dsgvo privacy', 'datenschutz.html'],
     ['AGB für Werbekunden', 'agb bedingungen vertrag werbekunden', 'agb.html']].forEach(([t, x, u]) => add('page', t, x, u, 'ITAIHR'));
    DOCS = d;
  }

  const LANDS = ['deutschland', 'oesterreich', 'schweiz', 'niederlande', 'grossbritannien', 'irland', 'spanien', 'portugal', 'polen', 'frankreich', 'rumaenien', 'ungarn', 'schweden', 'daenemark', 'litauen', 'lettland', 'italien', 'belgien'];
  const LAND_DE = { deutschland: 'Deutschland', oesterreich: 'Österreich', schweiz: 'der Schweiz', niederlande: 'den Niederlanden', grossbritannien: 'Großbritannien', irland: 'Irland', spanien: 'Spanien', portugal: 'Portugal', polen: 'Polen', frankreich: 'Frankreich', rumaenien: 'Rumänien', ungarn: 'Ungarn', schweden: 'Schweden', daenemark: 'Dänemark', litauen: 'Litauen', lettland: 'Lettland', italien: 'Italien', belgien: 'Belgien' };
  const LAND_ALIAS = { germany: 'deutschland', austria: 'oesterreich', uk: 'grossbritannien', england: 'grossbritannien', london: 'grossbritannien', dublin: 'irland', wien: 'oesterreich', amsterdam: 'niederlande', zuerich: 'schweiz', dach: 'dach' };
  const TYPE_HINT = [
    [/\b(job|jobs|stelle|stellen|karriere|vakanz|position|werkstudent|praktikum|trainee)\b/, 'job'],
    [/\b(schulung|kurs|kurse|weiterbildung|seminar|training|zertifikat|lehrgang|fortbildung)/, 'kurs'],
    [/\b(agent|agenten|agentic)/, 'agent'], [/\b(workflow|automatisier|automation|vorlage|n8n|zapier)/, 'flow'],
    [/\b(tool|tools|chatgpt|copilot|assistent)\b/, 'tool'], [/\b(software|hris|suite|anbieter|plattform)\b/, 'sw'],
    [/\b(berat|dienstleist|agentur|consult|partner)/, 'svc'], [/\b(eu|europa|europaeisch|souveraen)\b/, 'eu'], [/\b(news|nachricht|neuigkeit|aktuell)/, 'news'],
    [/\b(event|termin|messe|konferenz|webinar|veranstaltung)/, 'event'], [/\b(community|netzwerk|austausch)/, 'net'],
    [/\b(gesetz|recht|ai act|aiact|dsgvo|betriebsrat|betrvg|hochrisiko|compliance)/, 'rule']
  ];

  function search(q) {
    const nq = norm(q).replace(/\bai act\b|\beu ai act\b/g, 'aiact');
    const hints = new Set(TYPE_HINT.filter(([r]) => r.test(nq)).map(([, t]) => t));
    let toks = tokens(nq);
    let land = null; let remote = /\b(remote|homeoffice|home office)\b/.test(nq); const entry = /\b(einstieg|junior|werkstudent|praktikum|trainee|absolvent)/.test(nq);
    toks.forEach(t => { if (LANDS.includes(t)) land = t; if (LAND_ALIAS[t]) land = LAND_ALIAS[t]; });
    const ex = expand(toks.filter(t => !['job', 'jobs', 'stelle', 'stellen'].includes(t) || toks.length === 1));
    const res = [];
    for (const d of DOCS) {
      if (d.type === 'job') {
        if (land === 'dach' ? !['deutschland', 'oesterreich', 'schweiz'].includes(d.land) : land && d.land !== land && !d.ort.includes(land)) continue;
        if (remote && d.mode !== 'remote') continue;
        if (entry && !d.entry) continue;
      }
      let s = 0, hit = 0;
      for (const [t, w] of ex) {
        if ((land && t === land) || t === 'remote') continue;
        const pre = t.length >= 4;
        let m = 0;
        if (d.tt.some(x => x === t || (pre && x.startsWith(t)))) m = 3;
        else if (d.bt.some(x => x === t || (pre && x.startsWith(t)))) m = 1;
        if (m) { s += m * w; if (w === 1) hit++; }
      }
      const onlyFilter = (land || remote || entry) && d.type === 'job' && hints.has('job');
      if (!s && !onlyFilter) continue;
      if (hints.has(d.type)) s = s * 1.8 + 2;
      else if (hints.size) s *= .6;
      if (d.type === 'page') s *= .8;
      res.push({ d, s: s + hit * .5 });
    }
    res.sort((a, b) => b.s - a.s);
    return { list: res.map(r => r.d), hints, land, remote, entry };
  }

  /* ---------- Antworten mit festen Absichten ---------- */
  const P = () => (window.ITAI_PRICING || { packages: [] }).packages;
  const eur = n => n === 0 ? 'kostenlos' : `${n} € netto`;
  const INTENTS = [
    { r: /^(hallo|hi|hey|guten (tag|morgen|abend)|servus|moin|gruess)/, a: () => ({ html: 'Hallo. Ich durchsuche alle Inhalte von ITAIHR: Stellen, Schulungen, Software, AI-Tools, AI-Agenten, Workflows, Dienstleister, News und Termine. Was suchen Sie?', quick: true }) },
    { r: /(was kannst du|hilfe$|^hilfe|wie funktioniert|wer bist du)/, a: () => ({ html: 'Stellen Sie mir eine Frage wie „Workday-Jobs in Deutschland“, „AI-Schulung für Recruiting“ oder „Was regelt der EU AI Act für HR?“. Ich zeige passende Einträge mit Link zur Quelle. Ich nutze keine externe AI – alles läuft in Ihrem Browser.', quick: true }) },
    { r: /^(danke|vielen dank|super|top|perfekt)/, a: () => ({ html: 'Gern. Wenn Sie regelmäßig informiert bleiben möchten: <a class="ulink" href="newsletter.html">Newsletter abonnieren</a>.' }) },
    { r: /(preis|kosten|kostet|werb|anzeige (schalten|buchen)|mediadaten|sponsor|premium|inserieren|stellenanzeige (schalten|buchen|aufgeben)|paket)/, a: () => ({
      html: 'Diese Pakete gibt es für Anbieter und Arbeitgeber (Einführungspreise):<ul class="as-list">' + P().map(p => `<li><b>${esc(p.name)}</b>: ${eur(p.price)}${p.price ? ' ' + esc(p.unit.replace('€ ', '')) : ''}</li>`).join('') + '</ul><a class="btn btn--primary btn--sm" href="anbieter.html#bestellen">Zu Mediadaten &amp; Buchung</a>' }) },
    { r: /(eintragen|eintrag|vorschlagen|aufgenommen|listen lassen|gelistet)/, a: () => ({ html: 'Ein Basis-Eintrag ist kostenlos und wird redaktionell geprüft. Arbeitgeber können ihre Karriereseite vorschlagen.', actions: [['dlgListing', 'Eintrag anfragen'], ['dlgJob', 'Arbeitgeber vorschlagen']] }) },
    { r: /(kontakt|telefon|anrufen|erreichen|ansprechpartner|e ?mail an|telefonnummer)/, a: () => ({ html: `Sie erreichen das ITAIHR-Team der softwarenaut GmbH telefonisch unter <a class="ulink" href="tel:+4989309089309">+49 (0)89 / 309 089 309</a> oder per E-Mail an <a class="ulink" href="mailto:info@softwarenaut.de">info@softwarenaut.de</a> (Mo–Fr).`, actions: [['dlgKontakt', 'Nachricht schreiben'], ['dlgBeratung', 'Beratung buchen']] }) },
    { r: /(berat|termin buchen|termin vereinbaren|erstgespraech|dienstleister finden|partner finden|hilfe bei (der )?einfuehrung|unterstuetzung bei|implementierungspartner|wer hilft)/, a: () => ({ html: 'Das ITAIHR-Team berät Sie persönlich zu allen Bereichen – von HR-Software und AI-Tools über Agenten und Workflows bis zu EU AI Act und Datenschutz. Buchen Sie ein unverbindliches Erstgespräch (30 Minuten, per Video, Telefon oder vor Ort in Dornach).', actions: [['dlgBeratung', 'Beratung buchen'], ['dlgKontakt', 'Kontakt']], search: true }) },
    { r: /(newsletter|abonnier|auf dem laufenden)/, a: () => ({ html: 'Der ITAIHR-Newsletter erscheint alle zwei Wochen mit neuen Jobs, AI-Regulierung, Tools und Terminen. <a class="btn btn--primary btn--sm" href="newsletter.html">Jetzt abonnieren</a>' }) },
    { r: /(kontakt|impressum|ansprechpartner|e ?mail adresse|telefon|wer betreibt)/, a: () => ({ html: `Sie erreichen uns per E-Mail an <a class="ulink" href="mailto:${esc((window.ITAI || {}).CONTACT || '')}">${esc((window.ITAI || {}).CONTACT || '')}</a>. Alle Angaben im <a class="ulink" href="impressum.html">Impressum</a>.` }) },
    { r: /(cookie|tracking|meine daten|speichert ihr|datenschutz (der|dieser|auf) seite)/, a: () => ({ html: 'ITAIHR setzt nur ein notwendiges Cookie für Ihre Cookie-Auswahl und nutzt keine Tracking-Dienste Dritter. Seitenaufrufe zählen wir nur mit Ihrer Einwilligung, anonym als Tageszähler. Ihre Auswahl ändern Sie über „Cookie-Einstellungen“ im Footer. Fragen an mich werden ohne Personenbezug gespeichert. Details: <a class="ulink" href="datenschutz.html">Datenschutzerklärung</a>.' }) },
    { r: /(aiact|ai act|ki verordnung|hochrisiko|frist|ab wann gilt)/, a: () => ({ html: 'Kurz zum EU AI Act im HR: AI für Ausschreibung, Vorauswahl und Bewertung von Bewerbenden sowie für Beförderung, Kündigung oder Leistungsüberwachung gilt als Hochrisiko (Anhang III Nr. 4). Emotionserkennung am Arbeitsplatz ist seit Februar 2025 verboten. Die Hochrisiko-Pflichten gelten nach dem Digital Omnibus ab 2. Dezember 2027. <a class="ulink" href="checkliste-ki-im-hr.html">Zur Checkliste in 8 Schritten</a>', search: true }) },
    { r: /(betriebsrat|mitbestimm|betrvg|betriebsvereinbarung)/, a: () => ({ html: 'AI-Systeme, die Verhalten oder Leistung von Beschäftigten überwachen können, sind nach § 87 Abs. 1 Nr. 6 BetrVG mitbestimmungspflichtig. Bewährt hat sich eine Rahmen-Betriebsvereinbarung AI. <a class="ulink" href="checkliste-ki-im-hr.html">Checkliste ansehen</a>', search: true }) },
    { r: /(community beitreten|mitglied|community plus|mitmachen)/, a: () => ({ html: 'Die ITAIHR Community ist im Aufbau. Merken Sie sich vor, dann informieren wir Sie zum Start.', actions: [['dlgJoin', 'Interesse vormerken']] }) }
  ];

  /* ---------- Oberfläche ---------- */
  const QUICK = ['AI-Jobs in Deutschland', 'Workday-Stellen', 'AI-Schulung für Recruiting', 'AI-Agenten im HR', 'Workflow Onboarding', 'EU AI Act im HR', 'Beratung buchen', 'Was kostet eine Stellenanzeige?'];
  const root = document.createElement('div');
  root.className = 'asst';
  root.innerHTML = `
    <button class="asst__fab" type="button" aria-expanded="false" aria-controls="asstPanel"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M12 3l1.9 4.6L18.5 9.5 13.9 11.4 12 16l-1.9-4.6L5.5 9.5l4.6-1.9z"/><path d="M19 15l.9 2.1L22 18l-2.1.9L19 21l-.9-2.1L16 18l2.1-.9z"/></svg><span>Assistent</span></button>
    <section class="asst__panel" id="asstPanel" role="dialog" aria-label="ITAIHR-Assistent" hidden>
      <header class="asst__head"><div><b>ITAIHR-Assistent</b><span>Durchsucht alle Inhalte des Portals</span></div><button class="asst__x" type="button" aria-label="Assistent schließen">×</button></header>
      <div class="asst__log" aria-live="polite"></div>
      <form class="asst__form"><label class="sr-only" for="asstQ">Ihre Frage</label><input id="asstQ" autocomplete="off" maxlength="200" placeholder="z. B. SAP SuccessFactors Jobs"><button class="btn btn--primary btn--sm" type="submit">Fragen</button></form>
      <p class="asst__note">Keine externe AI – die Suche läuft in Ihrem Browser. Bitte keine personenbezogenen Daten eingeben.</p>
    </section>`;
  document.body.appendChild(root);
  const fab = root.querySelector('.asst__fab'), panel = root.querySelector('.asst__panel'), log = root.querySelector('.asst__log'), input = root.querySelector('#asstQ');
  let ready = null, greeted = false;

  const ensure = () => ready || (ready = Promise.all(DATA.map(loadScript)).then(build));
  const scroll = () => { log.scrollTop = log.scrollHeight; };
  const bubble = (who, html) => { const d = document.createElement('div'); d.className = 'asst__msg asst__msg--' + who; d.innerHTML = html; log.appendChild(d); scroll(); return d; };
  const quick = (list = QUICK) => `<div class="asst__quick">${list.map(q => `<button type="button" data-q="${esc(q)}">${esc(q)}</button>`).join('')}</div>`;

  function itemHtml(d) {
    const ext = /^https?:/.test(d.url);
    return `<li><span class="asst__type">${esc(TYPES[d.type][0])}</span><a href="${esc(d.url)}"${ext ? ' target="_blank" rel="noopener noreferrer"' : ''}>${esc(d.title)}${ext ? ' ↗' : ''}</a><span class="asst__meta">${esc(d.meta)}</span></li>`;
  }

  function answer(q) {
    const nq = norm(q);
    const intent = INTENTS.find(i => i.r.test(nq));
    let html = '', n = 0;
    if (intent) {
      const a = intent.a();
      html += a.html;
      if (a.actions) html += `<div class="asst__acts">${a.actions.map(([id, l]) => document.getElementById(id) ? `<button type="button" class="btn btn--ghost btn--sm" data-dlg="${id}">${esc(l)}</button>` : `<a class="btn btn--ghost btn--sm" href="index.html#dienstleister">${esc(l)}</a>`).join('')}</div>`;
      if (a.quick) html += quick();
      n = 1;
      if (!a.search) return { html, n };
    }
    const r = search(q);
    const list = r.list;
    if (!list.length) {
      if (intent) return { html, n };
      return { html: 'Dazu habe ich auf ITAIHR noch nichts gefunden. Versuchen Sie einen anderen Begriff – oder lassen Sie sich beraten.' + `<div class="asst__acts">${document.getElementById('dlgBeratung') ? '<button type="button" class="btn btn--ghost btn--sm" data-dlg="dlgBeratung">Beratung buchen</button>' : ''}<a class="btn btn--ghost btn--sm" href="mailto:${esc((window.ITAI || {}).CONTACT || '')}">E-Mail an ITAIHR</a></div>` + quick(QUICK.slice(0, 4)), n: 0 };
    }
    const main = r.hints.size === 1 ? [...r.hints][0] : list[0].type;
    const same = list.filter(d => d.type === main);
    const top = (same.length >= 3 ? same : list).slice(0, 5);
    const filt = [r.land === 'dach' ? 'im DACH-Raum' : r.land ? 'in ' + (LAND_DE[r.land] || r.land) : '', r.remote ? 'remote' : '', r.entry ? 'für den Einstieg' : ''].filter(Boolean).join(', ');
    const label = TYPES[main][0];
    const total = same.length >= 3 ? same.length : list.length;
    html += (html ? '<hr>' : '') + `<p>${total > 1 ? `${total} Treffer` : '1 Treffer'}${main !== 'page' && same.length >= 3 ? ` · ${esc(label)}${filt ? ' ' + esc(filt) : ''}` : ''}${total > top.length ? '. Die besten:' : ':'}</p><ul class="as-list as-list--res">${top.map(itemHtml).join('')}</ul>`;
    const sec = TYPES[main][1];
    if (sec && total > top.length) html += `<a class="asst__more" href="${home(sec)}" data-sec="${sec}">Alle im Bereich ${esc(label === 'Stelle' ? 'Jobbörse' : label)} ansehen →</a>`;
    const others = [...new Set(list.slice(0, 20).map(d => d.type))].filter(t => t !== main && t !== 'page').slice(0, 3);
    if (others.length) html += `<p class="asst__also">Auch passend: ${others.map(t => `<button type="button" data-q="${esc(q + ' ' + TYPES[t][0])}">${esc(TYPES[t][0])}</button>`).join(' ')}</p>`;
    n = list.length;
    return { html, n };
  }

  function beacon(q, n) {
    if (window.ITAI && ITAI.beacon) ITAI.beacon('/api/assistant/log', { q, n });
  }

  async function ask(q) {
    q = q.trim(); if (!q) return;
    bubble('me', esc(q));
    const t = bubble('bot', '<span class="asst__dots" aria-label="Suche läuft"><i></i><i></i><i></i></span>');
    await ensure();
    const { html, n } = answer(q);
    t.innerHTML = html; scroll();
    beacon(q, n);
  }

  function open(q) {
    panel.hidden = false; fab.setAttribute('aria-expanded', 'true'); root.classList.add('is-open');
    if (!greeted) { greeted = true; bubble('bot', 'Hallo, ich bin der ITAIHR-Assistent. Fragen Sie mich nach Jobs, Schulungen, Software, AI-Tools, AI-Agenten, Workflows, Beratung, News oder Terminen.' + quick()); ensure(); }
    if (q) ask(q);
    setTimeout(() => input.focus(), 30);
  }
  function close() { panel.hidden = true; fab.setAttribute('aria-expanded', 'false'); root.classList.remove('is-open'); fab.focus(); }

  fab.addEventListener('click', () => panel.hidden ? open() : close());
  root.querySelector('.asst__x').addEventListener('click', close);
  root.querySelector('.asst__form').addEventListener('submit', e => { e.preventDefault(); const q = input.value; input.value = ''; ask(q); });
  panel.addEventListener('keydown', e => { if (e.key === 'Escape') close(); });
  log.addEventListener('click', e => {
    const b = e.target.closest('[data-q]'); if (b) return ask(b.dataset.q);
    const d = e.target.closest('[data-dlg]'); if (d) { const dlg = document.getElementById(d.dataset.dlg); if (dlg) { dlg.querySelectorAll('.form-msg').forEach(m => { m.textContent = ''; m.className = 'form-msg'; }); dlg.showModal(); } return; }
    const a = e.target.closest('a[href^="#"]'); if (a && innerWidth < 700) close();
  });
  document.addEventListener('click', e => { const t = e.target.closest('[data-assistant]'); if (t) { e.preventDefault(); open(t.dataset.assistant || ''); } });
  if (/[?&]assistent/.test(location.search)) open(new URLSearchParams(location.search).get('assistent') || '');
  window.ITAI_ASSIST = { open, ask, search: q => ensure().then(() => search(q).list.slice(0, 10)) };
})();

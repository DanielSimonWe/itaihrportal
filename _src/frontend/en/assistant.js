/* ITAIHR assistant: searches all portal content directly in the browser – no external AI, no cookies of its own. */
(() => {
  const esc = s => String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const onHome = !!document.getElementById('jobs');
  const home = id => (onHome ? '' : 'index.html') + '#' + id;
  const DATA = ['data/jobs.js', 'data/content.js', 'data/ai.js', 'data/pricing.js'];
  const need = { 'data/jobs.js': 'ITAI_JOBS', 'data/content.js': 'ITAI_CONTENT', 'data/ai.js': 'ITAI_AI', 'data/pricing.js': 'ITAI_PRICING' };
  const loadScript = src => new Promise(res => { if (window[need[src]]) return res(); const s = document.createElement('script'); s.src = src; s.onload = s.onerror = res; document.head.appendChild(s); });


  /* ---------- Language ---------- */
  const norm = s => String(s || '').toLowerCase().replace(/ä/g, 'ae').replace(/ö/g, 'oe').replace(/ü/g, 'ue').replace(/ß/g, 'ss').replace(/[^a-z0-9+#]+/g, ' ').trim();
  const STOP = new Set(('der die das den dem des ein eine einen einem einer und oder fuer mit im in am an auf zu zum zur von vom bei ist sind gibt es was wie wo wer welche welcher welches ich wir sie mir mich uns ihr kann koennen moechte suche suchen brauche finde finden zeig zeige zeigen mal bitte gerne ueber hat haben nach auch noch sehr gut beste besten neue neuen aktuelle aktuellen alle etwas dazu hier ' +
    'the an of on at by from with and or for is are was were be been there it its this that these those what which who whom whose where when why how i me my we us our you your can could would should will do does did want need looking look search searching find show list tell give get please about any some has have had also still very good best new latest current all more most other into than so if like know info to').split(' '));
  const SYN = [
    ['job', 'jobs', 'stelle', 'stellen', 'stellenangebot', 'karriere', 'vakanz', 'position', 'arbeit', 'vacancy', 'vacancies', 'career', 'careers', 'opening', 'openings', 'role', 'roles', 'positions', 'work'],
    ['ki', 'ai', 'kuenstliche', 'genai', 'llm', 'gpt', 'artificial', 'intelligence', 'generative', 'ml'],
    ['schulung', 'schulungen', 'kurs', 'kurse', 'weiterbildung', 'seminar', 'training', 'zertifikat', 'lehrgang', 'fortbildung', 'lernen', 'trainings', 'course', 'courses', 'certification', 'certifications', 'certificate', 'certificates', 'workshop', 'workshops', 'education', 'upskilling'],
    ['recruiting', 'bewerber', 'bewerbung', 'bewerbende', 'einstellung', 'talent', 'rekrutierung', 'sourcing', 'personalauswahl', 'recruitment', 'recruiter', 'recruiters', 'applicant', 'applicants', 'application', 'applications', 'candidate', 'candidates', 'hiring', 'hire', 'selection', 'ats'],
    ['payroll', 'gehaltsabrechnung', 'lohn', 'entgelt', 'abrechnung', 'salary', 'salaries', 'wage', 'wages', 'pay', 'payslip', 'payslips'],
    ['betriebsrat', 'mitbestimmung', 'betrvg', 'betriebsvereinbarung', 'council', 'works council', 'codetermination', 'determination', 'agreement'],
    ['datenschutz', 'dsgvo', 'gdpr', 'dsfa', 'privacy', 'dpia', 'protection', 'data protection'],
    ['aiact', 'ki verordnung', 'hochrisiko', 'regulierung', 'compliance', 'gesetz', 'recht', 'rechtlich', 'ai act', 'act', 'regulation', 'regulatory', 'legal', 'law', 'risk', 'highrisk'],
    ['successfactors', 'sap'],
    ['chatbot', 'assistent', 'copilot', 'chat', 'chatbots', 'assistant', 'assistants'],
    ['agent', 'agenten', 'agentic', 'autonom', 'agents', 'autonomous'],
    ['workflow', 'workflows', 'automatisierung', 'automation', 'automatisieren', 'prozess', 'rpa', 'n8n', 'zapier', 'make', 'automations', 'automate', 'automated', 'process', 'processes'],
    ['beratung', 'berater', 'beraten', 'dienstleister', 'agentur', 'consulting', 'implementierung', 'einfuehrung', 'partner', 'consultation', 'consultant', 'consultants', 'consultancy', 'advice', 'advisor', 'adviser', 'advisory', 'agency', 'implementation', 'service', 'services', 'service provider', 'partners'],
    ['event', 'events', 'termin', 'termine', 'messe', 'konferenz', 'webinar', 'veranstaltung', 'meetup', 'date', 'dates', 'fair', 'conference', 'conferences', 'webinars', 'meetups', 'upcoming', 'calendar'],
    ['community', 'netzwerk', 'austausch', 'verband', 'network', 'networking', 'exchange', 'association', 'forum'],
    ['news', 'nachrichten', 'neuigkeiten', 'aktuell', 'meldung', 'articles', 'update', 'updates', 'headlines', 'announcement', 'announcements'],
    ['software', 'tool', 'tools', 'plattform', 'anbieter', 'hris', 'hcm', 'suite', 'system', 'platform', 'platforms', 'vendor', 'vendors', 'provider', 'providers', 'systems', 'product', 'products'],
    ['analytics', 'people analytics', 'daten', 'reporting', 'dashboard', 'kennzahlen', 'data', 'report', 'reports', 'kpi', 'kpis', 'metrics', 'dashboards'],
    ['remote', 'homeoffice', 'home office', 'wfh', 'telework', 'home'],
    ['eu', 'europa', 'europaeisch', 'europaeische', 'dsgvo konform', 'souveraen', 'datensouveraenitaet', 'eu anbieter', 'europe', 'european', 'sovereign', 'sovereignty', 'data sovereignty', 'eu provider', 'eu vendor', 'gdpr compliant'],
    ['onboarding', 'einarbeitung', 'induction', 'onboard'], ['lernen', 'lms', 'learning', 'personalentwicklung', 'learn', 'elearning', 'development'],
    ['einstieg', 'junior', 'werkstudent', 'praktikum', 'trainee', 'berufseinstieg', 'absolvent', 'entry', 'intern', 'internship', 'internships', 'graduate', 'graduates', 'student', 'apprenticeship', 'working student'],
    ['stellenanzeige', 'stellenanzeigen', 'ausschreibung', 'jobanzeige', 'texte', 'schreiben', 'ad', 'ads', 'posting', 'postings', 'description', 'advert', 'advertisement', 'text', 'texts', 'writing', 'write']
  ].map(g => g.map(norm));
  const SYNMAP = new Map(); SYN.forEach(g => g.forEach(w => SYNMAP.set(w, g)));
  const tokens = s => norm(s).split(' ').filter(w => w.length > 1 && !STOP.has(w));
  const expand = toks => {
    const out = new Map();
    toks.forEach(t => { out.set(t, 1); (SYNMAP.get(t) || []).forEach(s => s.split(' ').forEach(x => { if (!out.has(x)) out.set(x, .7); })); });
    return out;
  };

  /* ---------- Index of all content ---------- */
  const TYPES = {
    job: ['Job', 'jobs'], kurs: ['Training', 'training'], sw: ['Software', 'software'], tool: ['AI tool', 'ai-tools'], agent: ['AI agent', 'ai-agents'],
    flow: ['AI workflow', 'ai-workflows'], plat: ['Platform', 'ai-workflows'], rule: ['Rules & law', 'ai-workflows'], svc: ['Service provider', 'service-providers'],
    news: ['News', 'news'], guide: ['Guide', 'news'], event: ['Event', 'events'], net: ['Network', 'events'], page: ['Page', null]
  };
  let DOCS = null;
  function build() {
    const J = (window.ITAI_JOBS || {}).jobs || [], C = window.ITAI_CONTENT || {}, A = window.ITAI_AI || {}, EU = window.ITAI_EU || {};
    const d = [];
    const add = (type, title, text, url, meta = '', extra = {}) => d.push({ type, title, text, url, meta, ...extra, tt: tokens(title), bt: tokens(text) });
    J.forEach(j => add('job', j.t, [j.c, j.o, j.l, j.a, j.m, j.e ? 'entry level einstieg junior graduate intern' : '', j.x].join(' '), j.u, `${j.c} · ${j.o || j.l} · ${j.m}`, { land: norm(j.l), ort: norm(j.o), mode: norm(j.m), entry: j.e }));
    (C.trainings || []).forEach(t => add('kurs', t.t, [t.v, t.k, t.f, t.x, t.dur].join(' '), t.u, `${t.v} · ${t.f} · ${t.p}`));
    (C.vendors || []).forEach(v => add('sw', v.n, [v.k, v.d, v.s].join(' '), v.u, `${v.k} · ${v.s}`));
    (A.tools || []).forEach(t => add('tool', t.n, [t.k, t.d, t.use, t.o].join(' '), t.u, `${t.k} · ${t.o}`));
    (A.agents || []).forEach(a => add('agent', a.n, [a.k, a.d, a.q, 'agent'].join(' '), a.u, `${a.k} · ${a.q}`));
    (A.builders || []).forEach(b => add('agent', b.n, b.d + ' agent build builder bauen baukasten', b.u, 'Agent builder'));
    (A.workflows || []).forEach(w => add('flow', w.t, [w.area, w.steps.join(' '), w.tools, w.note, 'workflow'].join(' '), w.u || home('ai-workflows'), `${w.area} · Risk ${w.r}`));
    (A.platforms || []).forEach(p => add('plat', p.n, [p.d, p.o, 'automation automatisierung workflow'].join(' '), p.u, p.o));
    (A.rules || []).forEach(r => add('rule', r.t, r.q + ' law legal rule regulation compliance recht regel', r.u, r.q));
    (C.services || []).forEach(g => g.items.forEach(([n, x, u]) => add('svc', n, [g.g, x, 'consulting beratung'].join(' '), u, g.g)));
    (C.news || []).forEach(n => add('news', n.t, [n.k, n.p, n.q].join(' '), n.u, `${n.dt} · ${n.q}`));
    (C.guides || []).forEach(g => add('guide', g.t, g.q, g.u, g.q));
    (C.events || []).forEach(e => add('event', e.t, e.i + ' event termin', e.u, `${e.d} ${e.m} · ${e.i}`));
    (C.networks || []).forEach(n => add('net', n.t, n.i + ' community network netzwerk', n.u, n.i));
    [['For vendors: media kit & prices', 'advertise advertising ad ads prices pricing cost costs package premium sponsoring media kit book booking post job ad werben anzeige preise kosten paket mediadaten buchen stellenanzeige schalten anbieter vendors', 'advertise.html'],
     ['Consulting: IT services for HR', 'consulting it strategy hr software implementation integration interfaces migration portal reporting security managed services', 'consulting-it.html'],
     ['Consulting: AI services for HR', 'consulting ai strategy recruiting assistant chatbot administration learning people analytics generative governance eu ai act training', 'consulting-ai.html'],
     ['About us: team and background of ITAIHR', 'about us team who are you management background softwarenaut shah edlmann wolf', 'about-us.html'],
     ['Checklist: introducing AI in HR in a legally compliant way', 'checklist ai act gdpr works council introduction rollout steps compliance ai policy checkliste dsgvo betriebsrat einfuehrung schritte ki richtlinie', 'checklist-ai-in-hr.html'],
     ['Contact & consulting from ITAIHR', 'contact phone email call consulting consultation book appointment reach contact person kontakt telefon anrufen beratung termin buchen erreichen ansprechpartner', 'legal-notice.html'],
     ['Subscribe to the newsletter', 'newsletter subscribe subscription email updates abonnieren', 'newsletter.html'],
     ['Legal notice', 'legal notice imprint contact provider operator impressum kontakt anbieter betreiber', 'legal-notice.html'],
     ['Privacy policy', 'privacy policy data protection cookies data gdpr datenschutz daten dsgvo', 'privacy-policy.html'],
     ['Terms and conditions for advertisers', 'terms and conditions terms contract advertisers advertising customers agb bedingungen vertrag werbekunden', 'terms-and-conditions.html']].forEach(([t, x, u]) => add('page', t, x, u, 'ITAIHR'));
    DOCS = d;
  }

  const LANDS = ['germany', 'austria', 'switzerland', 'netherlands', 'united kingdom', 'ireland', 'spain', 'portugal', 'poland', 'france', 'romania', 'hungary', 'sweden', 'denmark', 'lithuania', 'latvia', 'italy', 'belgium'];
  const LAND_DE = { germany: 'Germany', austria: 'Austria', switzerland: 'Switzerland', netherlands: 'the Netherlands', 'united kingdom': 'the United Kingdom', ireland: 'Ireland', spain: 'Spain', portugal: 'Portugal', poland: 'Poland', france: 'France', romania: 'Romania', hungary: 'Hungary', sweden: 'Sweden', denmark: 'Denmark', lithuania: 'Lithuania', latvia: 'Latvia', italy: 'Italy', belgium: 'Belgium' };
  // German country names and city aliases -> normalised English country names
  const LAND_ALIAS = {
    deutschland: 'germany', oesterreich: 'austria', schweiz: 'switzerland', niederlande: 'netherlands', holland: 'netherlands', grossbritannien: 'united kingdom',
    irland: 'ireland', spanien: 'spain', polen: 'poland', frankreich: 'france', rumaenien: 'romania', ungarn: 'hungary', schweden: 'sweden',
    daenemark: 'denmark', litauen: 'lithuania', lettland: 'latvia', italien: 'italy', belgien: 'belgium',
    uk: 'united kingdom', england: 'united kingdom', london: 'united kingdom', dublin: 'ireland', wien: 'austria', vienna: 'austria',
    amsterdam: 'netherlands', zuerich: 'switzerland', zurich: 'switzerland', dach: 'dach'
  };
  const TYPE_HINT = [
    [/\b(job|jobs|stelle|stellen|karriere|vakanz|position|werkstudent|praktikum|trainee|career|careers|vacancy|vacancies|opening|openings|internship|internships|intern|interns|apprenticeship)\b/, 'job'],
    [/\b(schulung|kurs|kurse|weiterbildung|seminar|training|zertifikat|lehrgang|fortbildung|course|courses|certificate|certification|workshop|upskill)/, 'kurs'],
    [/\b(agent|agenten|agentic)/, 'agent'], [/\b(workflow|automatisier|automat|vorlage|template|n8n|zapier)/, 'flow'],
    [/\b(tool|tools|chatgpt|copilot|assistent|assistant|assistants|chatbot)\b/, 'tool'], [/\b(software|hris|hcm|suite|anbieter|plattform|platform|platforms|vendor|vendors)\b/, 'sw'],
    [/\b(berat|dienstleist|agentur|consult|partner|agenc|advis|service providers?)/, 'svc'], [/\b(eu|europa|europaeisch|souveraen|europe|european|sovereign)\b/, 'eu'], [/\b(news|nachricht|neuigkeit|aktuell|latest|headlines?|recent)/, 'news'],
    [/\b(event|termin|messe|konferenz|webinar|veranstaltung|conference|meetup|summit|expo|trade fair|exhibition)/, 'event'], [/\b(communit|netzwerk|austausch|network)/, 'net'],
    [/\b(gesetz|recht|ai act|aiact|dsgvo|gdpr|dsfa|dpia|betriebsrat|betrvg|mitbestimmung|hochrisiko|compliance|law|laws|legal|legislation|regulat|works council|works agreement|co determination|codetermination|high risk)/, 'rule']
  ];

  function search(q) {
    const nq = norm(q).replace(/\beu ai act\b|\bai act\b/g, 'aiact').replace(/\bunited kingdom\b|\bgreat britain\b|\bbritain\b|\bbritish\b/g, 'uk');
    const hints = new Set(TYPE_HINT.filter(([r]) => r.test(nq)).map(([, t]) => t));
    let toks = tokens(nq);
    let land = null; let remote = /\b(remote|homeoffice|home office|work from home|wfh)\b/.test(nq); const entry = /\b(einstieg|junior|werkstudent|praktikum|trainee|absolvent|entry|graduate|interns?\b|internships?\b|apprentice)/.test(nq);
    toks.forEach(t => { if (LANDS.includes(t)) land = t; if (LAND_ALIAS[t]) land = LAND_ALIAS[t]; });
    const ex = expand(toks.filter(t => !['job', 'jobs', 'stelle', 'stellen', 'vacancy', 'vacancies', 'position', 'positions'].includes(t) || toks.length === 1));
    const res = [];
    for (const d of DOCS) {
      if (d.type === 'job') {
        if (land === 'dach' ? !['germany', 'austria', 'switzerland'].includes(d.land) : land && d.land !== land && !d.ort.includes(land)) continue;
        if (remote && d.mode !== 'remote') continue;
        if (entry && !d.entry) continue;
      }
      let s = 0, hit = 0;
      for (const [t, w] of ex) {
        if ((land && (t === land || LAND_ALIAS[t] === land)) || t === 'remote') continue;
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

  /* ---------- Answers with fixed intents ---------- */
  const P = () => (window.ITAI_PRICING || { packages: [] }).packages;
  const eur = n => n === 0 ? 'free' : `€${n} net`;
  const INTENTS = [
    { r: /^(hallo|hello|hi|hey|howdy)\b|^(good (morning|afternoon|evening)|guten (tag|morgen|abend)|servus|moin|gruess)/, a: () => ({ html: 'Hello. I search all ITAIHR content: jobs, training, software, AI tools, AI agents, workflows, service providers, news and events. What are you looking for?', quick: true }) },
    { r: /(was kannst du|hilfe$|^hilfe|wie funktioniert|wer bist du|what can you do|^help|help$|how does (this|it) work|who are you)/, a: () => ({ html: 'Ask me a question such as “Workday jobs in Germany”, “AI training for recruiting” or “What does the EU AI Act regulate for HR?”. I show matching entries with a link to the source. I don’t use any external AI – everything runs in your browser.', quick: true }) },
    { r: /^(danke|vielen dank|super|top|perfekt|thanks|thank you|cheers|great|perfect|brilliant)/, a: () => ({ html: 'You’re welcome. If you’d like to stay informed regularly: <a class="ulink" href="newsletter.html">Subscribe to the newsletter</a>.' }) },
    { r: /(preis|kosten|kostet|werb|anzeige (schalten|buchen)|mediadaten|sponsor|premium|inserieren|stellenanzeige (schalten|buchen|aufgeben)|paket|price|pricing|cost|how much|advertis|media ?kit|package|(place|book|post|buy) an? (ad|job ad|job advert|job posting)|post a job)/, a: () => ({
      html: 'These packages are available for vendors and employers (introductory prices):<ul class="as-list">' + P().map(p => `<li><b>${esc(p.name)}</b>: ${eur(p.price)}${p.price ? ' ' + esc(p.unit.replace('€ ', '')) : ''}</li>`).join('') + '</ul><a class="btn btn--primary btn--sm" href="advertise.html#bestellen">Media kit &amp; booking</a>' }) },
    { r: /(eintragen|eintrag|vorschlagen|aufgenommen|listen lassen|gelistet|get listed|be listed|listed|listing|suggest|submit|add (my|our) (company|tool|product|software)|list (my|our))/, a: () => ({ html: 'A basic listing is free and is reviewed by our editors. Employers can suggest their careers page.', actions: [['dlgListing', 'Request a listing'], ['dlgJob', 'Suggest an employer']] }) },
    { r: /(kontakt|telefon|anrufen|erreichen|ansprechpartner|e ?mail an|telefonnummer|contact|phone|call you|call us|reach you|reach us|email you|get in touch)/, a: () => ({ html: `You can reach the ITAIHR team at softwarenaut GmbH by phone on <a class="ulink" href="tel:+4989309089309">+49 (0)89 / 309 089 309</a> or by e-mail at <a class="ulink" href="mailto:info@softwarenaut.de">info@softwarenaut.de</a> (Mon–Fri).`, actions: [['dlgKontakt', 'Write a message'], ['dlgBeratung', 'Book a consultation']] }) },
    { r: /(berat|termin buchen|termin vereinbaren|erstgespraech|dienstleister finden|partner finden|hilfe bei (der )?einfuehrung|unterstuetzung bei|implementierungspartner|wer hilft|consult|advice|advise|book (a |an )?(call|meeting|appointment)|appointment|initial call|find (a |an )?(service provider|partner)|help with (the )?(implementation|introduction|rollout)|support with|implementation partner|who can help)/, a: () => ({ html: 'The ITAIHR team advises you personally on all areas – from HR software and AI tools through agents and workflows to the EU AI Act and data protection. Book a no-obligation initial call (30 minutes, by video, phone or on site in Dornach).', actions: [['dlgBeratung', 'Book a consultation'], ['dlgKontakt', 'Contact']], search: true }) },
    { r: /(newsletter|abonnier|auf dem laufenden|subscribe|subscription|keep me updated|stay informed|stay up to date)/, a: () => ({ html: 'The ITAIHR newsletter is published every two weeks with new jobs, AI regulation, tools and events. <a class="btn btn--primary btn--sm" href="newsletter.html">Subscribe now</a>' }) },
    { r: /(kontakt|impressum|ansprechpartner|e ?mail adresse|e ?mail address|telefon|wer betreibt|legal notice|imprint|who runs|who operates)/, a: () => ({ html: `You can reach us by e-mail at <a class="ulink" href="mailto:${esc((window.ITAI || {}).CONTACT || '')}">${esc((window.ITAI || {}).CONTACT || '')}</a>. Full details in the <a class="ulink" href="imprint.html">legal notice</a>.` }) },
    { r: /(cookie|tracking (dienst|tool|auf)|do you track|are you tracking|track me|meine daten|speichert ihr|datenschutz (der|dieser|auf) seite|my data|privacy policy|privacy notice|your privacy|(do|does) (you|this site) (store|save))/, a: () => ({ html: 'ITAIHR sets only one necessary cookie for your cookie choice and uses no third-party tracking services. We count page views only with your consent, anonymously as daily totals. Change your choice via “Cookie settings” in the footer. Questions you ask me are stored without any personal reference. Details: <a class="ulink" href="privacy.html">Privacy policy</a>.' }) },
    { r: /(aiact|ai act|ki verordnung|hochrisiko|hoch ?risiko|high ?risk|frist|deadline|ab wann gilt|when does it (apply|take effect|come into force)|ai regulation)/, a: () => ({ html: 'In brief on the EU AI Act in HR: AI used for job advertising, screening and evaluating candidates, as well as for promotion, dismissal or performance monitoring, is classed as high-risk (Annex III No. 4). Emotion recognition in the workplace has been prohibited since February 2025. Under the Digital Omnibus, the high-risk obligations apply from 2 December 2027. <a class="ulink" href="ai-in-hr-checklist.html">View the 8-step checklist</a>', search: true }) },
    { r: /(betriebsrat|mitbestimm|betrvg|betriebsvereinbarung|works council|co ?determination|works agreement|staff council|works constitution)/, a: () => ({ html: 'AI systems that can monitor the behaviour or performance of employees are subject to co-determination under § 87(1) No. 6 BetrVG (Works Constitution Act). A framework works agreement on AI has proven effective. <a class="ulink" href="ai-in-hr-checklist.html">View the checklist</a>', search: true }) },
    { r: /(community beitreten|mitglied|community plus|mitmachen|join (the )?(itaihr )?community|community (membership|plus)|become a member|membership|get involved)/, a: () => ({ html: 'The ITAIHR Community is currently being set up. Register your interest and we will let you know when it launches.', actions: [['dlgJoin', 'Register interest']] }) }
  ];

  /* ---------- UI ---------- */
  const QUICK = ['AI jobs in Germany', 'Workday jobs', 'AI training for recruiting', 'AI agents in HR', 'Onboarding workflow', 'EU AI Act in HR', 'Book a consultation', 'How much does a job ad cost?'];
  const root = document.createElement('div');
  root.className = 'asst';
  root.innerHTML = `
    <button class="asst__fab" type="button" aria-expanded="false" aria-controls="asstPanel"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M12 3l1.9 4.6L18.5 9.5 13.9 11.4 12 16l-1.9-4.6L5.5 9.5l4.6-1.9z"/><path d="M19 15l.9 2.1L22 18l-2.1.9L19 21l-.9-2.1L16 18l2.1-.9z"/></svg><span>Assistant</span></button>
    <section class="asst__panel" id="asstPanel" role="dialog" aria-label="ITAIHR Assistant" hidden>
      <header class="asst__head"><div><b>ITAIHR Assistant</b><span>Searches all content on the portal</span></div><button class="asst__x" type="button" aria-label="Close assistant">×</button></header>
      <div class="asst__log" aria-live="polite"></div>
      <form class="asst__form"><label class="sr-only" for="asstQ">Your question</label><input id="asstQ" autocomplete="off" maxlength="200" placeholder="e.g. SAP SuccessFactors jobs"><button class="btn btn--primary btn--sm" type="submit">Ask</button></form>
      <p class="asst__note">No external AI – the search runs in your browser. Please do not enter any personal data.</p>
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
      return { html: 'I haven\'t found anything on ITAIHR for that yet. Try a different term – or get some advice.' + `<div class="asst__acts">${document.getElementById('dlgBeratung') ? '<button type="button" class="btn btn--ghost btn--sm" data-dlg="dlgBeratung">Book a consultation</button>' : ''}<a class="btn btn--ghost btn--sm" href="mailto:${esc((window.ITAI || {}).CONTACT || '')}">E-mail ITAIHR</a></div>` + quick(QUICK.slice(0, 4)), n: 0 };
    }
    const main = r.hints.size === 1 ? [...r.hints][0] : list[0].type;
    const same = list.filter(d => d.type === main);
    const top = (same.length >= 3 ? same : list).slice(0, 5);
    const filt = [r.land === 'dach' ? 'in the DACH region' : r.land ? 'in ' + (LAND_DE[r.land] || r.land) : '', r.remote ? 'remote' : '', r.entry ? 'for entry level' : ''].filter(Boolean).join(', ');
    const label = TYPES[main][0];
    const total = same.length >= 3 ? same.length : list.length;
    html += (html ? '<hr>' : '') + `<p>${total > 1 ? `${total} results` : '1 result'}${main !== 'page' && same.length >= 3 ? ` · ${esc(label)}${filt ? ' ' + esc(filt) : ''}` : ''}${total > top.length ? '. Top results:' : ':'}</p><ul class="as-list as-list--res">${top.map(itemHtml).join('')}</ul>`;
    const sec = TYPES[main][1];
    if (sec && total > top.length) html += `<a class="asst__more" href="${home(sec)}" data-sec="${sec}">View all in ${esc(label === 'Job' ? 'Job board' : label)} →</a>`;
    const others = [...new Set(list.slice(0, 20).map(d => d.type))].filter(t => t !== main && t !== 'page').slice(0, 3);
    if (others.length) html += `<p class="asst__also">Also relevant: ${others.map(t => `<button type="button" data-q="${esc(q + ' ' + TYPES[t][0])}">${esc(TYPES[t][0])}</button>`).join(' ')}</p>`;
    n = list.length;
    return { html, n };
  }

  function beacon(q, n) {
    if (window.ITAI && ITAI.beacon) ITAI.beacon('/api/assistant/log', { q, n });
  }

  async function ask(q) {
    q = q.trim(); if (!q) return;
    bubble('me', esc(q));
    const t = bubble('bot', '<span class="asst__dots" aria-label="Searching"><i></i><i></i><i></i></span>');
    await ensure();
    const { html, n } = answer(q);
    t.innerHTML = html; scroll();
    beacon(q, n);
  }

  function open(q) {
    panel.hidden = false; fab.setAttribute('aria-expanded', 'true'); root.classList.add('is-open');
    if (!greeted) { greeted = true; bubble('bot', 'Hello, I\'m the ITAIHR Assistant. Ask me about jobs, training, software, AI tools, AI agents, workflows, consulting, news or events.' + quick()); ensure(); }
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

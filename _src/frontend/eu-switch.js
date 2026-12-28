/* ITAIHR – Schalter „Nur EU-Anbieter“ für alle Anbieter-Bereiche (DE/EN) */
(function () {
  'use strict';
  var EN = (document.documentElement.lang || '').toLowerCase().indexOf('en') === 0;
  var L = EN
    ? { label: 'EU providers only', of: 'of', shown: 'shown', empty: 'No EU providers in this selection. Switch off the filter to see all entries.', hint: 'Provider headquartered in the EU' }
    : { label: 'Nur EU-Anbieter', of: 'von', shown: 'angezeigt', empty: 'In dieser Auswahl gibt es keine EU-Anbieter. Schalten Sie den Filter aus, um alle Einträge zu sehen.', hint: 'Anbieter mit Sitz in der EU' };

  /* Nicht-EU-Länder (UK und Schweiz gehören nicht zur EU) */
  var NON_EU = /\b(USA|US|U\.S\.|United States|Vereinigte Staaten|Großbritannien|Grossbritannien|United Kingdom|Vereinigtes Königreich|UK|England|London|Israel|Schweiz|Switzerland|Zürich|Zurich|Kanada|Canada|Indien|India|China|Singapur|Singapore|Australien|Australia|Norwegen|Norway|Japan|Kalifornien|California|New York|San Francisco|Connecticut|Florida|New Jersey|Texas)\b/;
  var EU_WORD = /\b(EU|Europa|Europe|Deutschland|Germany|Österreich|Austria|Frankreich|France|Niederlande|Netherlands|Belgien|Belgium|Luxemburg|Luxembourg|Spanien|Spain|Portugal|Italien|Italy|Irland|Ireland|Dänemark|Denmark|Schweden|Sweden|Finnland|Finland|Polen|Poland|Tschechien|Czechia|Czech Republic|Slowakei|Slovakia|Ungarn|Hungary|Rumänien|Romania|Bulgarien|Bulgaria|Kroatien|Croatia|Slowenien|Slovenia|Griechenland|Greece|Zypern|Cyprus|Malta|Estland|Estonia|Lettland|Latvia|Litauen|Lithuania|Berlin|München|Munich|Hamburg|Köln|Cologne|Frankfurt|Stuttgart|Düsseldorf|Leipzig|Dresden|Hannover|Nürnberg|Mannheim|Karlsruhe|Bonn|Essen|Dortmund|Bremen|Wien|Vienna|Graz|Linz|Paris|Amsterdam|Rotterdam|Brüssel|Brussels|Madrid|Barcelona|Lissabon|Lisbon|Mailand|Milan|Rom|Rome|Dublin|Kopenhagen|Copenhagen|Stockholm|Helsinki|Warschau|Warsaw|Prag|Prague|Tallinn|DEU|Bayern|Bavaria|Salzburg|Riga|Vilnius|Budapest|Bukarest|Bucharest|Timișoara|Lyon|Porto|Krakau|Kraków|Gerlingen|Unterföhring|DACH)\b/;
  var ALLOW = ['personio', 'factorial', 'hr works', 'rexx', 'sap', 'datev', 'softgarden', 'd.vinci', 'lepaya', 'staffbase', 'joule', 'n8n', 'make', 'mistral', 'langdock', 'deepl', 'neuroflash', 'tl;dv', 'ihk', 'haufe', 'tu wien', 'fraunhofer', 'openhpi', 'pwc', 'deloitte', 'kienbaum', 'hrpepper', 'binder', 'bradler', 'fis ', 'fis gmbh', 'mercer', 'gvw', 'graf von westphalen', 'aleph alpha', 'kenjo', 'zvoove', 'perbility', 'umantis', 'haufe', 'loga', 'p&i', 'veda', 'sage', 'workwise', 'join', 'stepstone', 'xing', 'kununu', 'moin.ai', 'neuroflash', 'cognigy', 'parloa', 'onlyfy', 'campai', 'bitkom', 'tüv', 'tuv', 'dekra', 'ihk'];
  var DENY = ['hibob', 'workday', 'eightfold', 'oracle', 'servicenow', 'microsoft', 'paradox', 'zapier', 'power automate', 'uipath', 'openai', 'chatgpt', 'anthropic', 'claude', 'google', 'gemini', 'textio', 'heygen', 'synthesia', 'shrm', 'linkedin', 'coursera', 'udemy', 'ibm', 'salesforce', 'adp', 'ukg', 'cornerstone', 'greenhouse', 'lever', 'hirevue', 'beamery', 'phenom'];
  var EU_TLD = /\.(de|at|fr|nl|be|lu|es|pt|it|ie|dk|se|fi|pl|cz|sk|hu|ro|bg|hr|si|gr|cy|mt|ee|lv|lt|eu)(\/|$|:)/i;
  if (window.ITAI_EU && ITAI_EU.items) ITAI_EU.items.forEach(function (i) { if (i.n) ALLOW.push(String(i.n).toLowerCase()); });

  function txt(el, sel) { var n = el.querySelector(sel); return n ? n.textContent : ''; }
  function nameOf(li) { return (txt(li, 'h3') || txt(li, '.job__meta b') || txt(li, 'strong') || txt(li, 'a')).toLowerCase(); }
  function metaOf(li) { return txt(li, '.card__prov') + ' ' + txt(li, '.meta') + ' ' + txt(li, '.job__meta') + ' ' + txt(li, '.card__tags') + ' ' + txt(li, 'em'); }
  function hasWord(name, list) { for (var i = 0; i < list.length; i++) { var w = list[i]; if (w.length <= 4 ? new RegExp('(^|[^a-z])' + w.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + '([^a-z]|$)').test(name) : name.indexOf(w) !== -1) return true; } return false; }

  function isEU(li, kind) {
    if (li.dataset.eu) return li.dataset.eu === '1';
    var name = nameOf(li), meta = metaOf(li), all = li.textContent;
    var r;
    if (kind === 'job') {
      var loc = '';
      var sp = li.querySelectorAll('.job__meta span');
      if (sp.length) loc = (sp[1] ? sp[1].textContent : '') + ' · ' + (sp[2] ? sp[2].textContent : '');
      else loc = txt(li, '.card__prov').split(' · ').slice(1).join(' · ');
      r = EU_WORD.test(loc);
    } else if (hasWord(name, ALLOW)) r = true;
    else if (kind === 'train') r = !NON_EU.test(metaOf(li));
    else if (NON_EU.test(meta)) r = false;
    else if (hasWord(name, DENY)) r = false;
    else if (EU_WORD.test(meta)) r = true;
    else if (kind === 'train') r = !NON_EU.test(all);
    else {
      r = false;
      var links = li.querySelectorAll('a[href^="http"]');
      for (var i = 0; i < links.length; i++) { try { if (EU_TLD.test(new URL(links[i].href).hostname + '/')) { r = true; break; } } catch (e) {} }
    }
    li.dataset.eu = r ? '1' : '0';
    return r;
  }

  function items(list) {
    var sel = list.matches('#svcList') ? 'li.svc' : ':scope > li';
    return Array.prototype.filter.call(list.querySelectorAll(sel), function (li) { return !li.classList.contains('empty') && !li.classList.contains('eu-empty'); });
  }

  var uid = 0;
  function attach(list, kind) {
    if (!list || list.dataset.euSwitch) return;
    list.dataset.euSwitch = '1';
    var id = 'euSw' + (++uid);
    var box = document.createElement('div');
    box.className = 'eu-switch';
    box.innerHTML = '<label for="' + id + '"><input type="checkbox" id="' + id + '" role="switch" aria-checked="false"><span class="eu-switch__track" aria-hidden="true"></span><span class="eu-switch__flag" aria-hidden="true">★★</span><span>' + L.label + '</span></label><span class="eu-switch__count" aria-live="polite"></span>';
    list.parentNode.insertBefore(box, list);
    var input = box.querySelector('input'), count = box.querySelector('.eu-switch__count');
    var empty = document.createElement('p'); empty.className = 'eu-empty'; empty.textContent = L.empty; empty.hidden = true;
    list.parentNode.insertBefore(empty, list.nextSibling);
    var busy = false;
    function apply() {
      if (busy) return; busy = true;
      var on = input.checked, its = items(list), vis = 0;
      its.forEach(function (li) { var ok = !on || isEU(li, kind); li.classList.toggle('eu-hide', !ok); if (ok) vis++; if (isEU(li, kind)) li.setAttribute('data-eu-prov', '1'); });
      if (list.matches('#svcList')) list.querySelectorAll('.svc-group').forEach(function (g) { g.classList.toggle('eu-hide', on && !g.querySelector('li.svc:not(.eu-hide)')); });
      count.textContent = on ? vis + ' ' + L.of + ' ' + its.length + ' ' + L.shown : '';
      empty.hidden = !(on && its.length && !vis);
      input.setAttribute('aria-checked', on ? 'true' : 'false');
      setTimeout(function () { busy = false; }, 0);
    }
    input.addEventListener('change', apply);
    new MutationObserver(function () { if (!busy) apply(); }).observe(list, { childList: true, subtree: false });
    apply();
  }

  function init() {
    var path = location.pathname;
    if (/eu-anbieter|eu-providers/.test(path)) return;
    var home = { jobList: 'job', trainList: 'train', swList: 'vendor', toolList: 'vendor', agentList: 'vendor', platList: 'vendor', svcList: 'vendor' };
    Object.keys(home).forEach(function (id) { attach(document.getElementById(id), home[id]); });
    var page = (path.split('/').pop() || '').replace('.html', '');
    var subs = { 'hr-tech-jobs': 'job', 'ki-schulungen-hr': 'train', 'hr-software-ki': 'vendor', 'ki-tools-hr': 'vendor', 'ki-agenten-hr': 'vendor', 'hr-it-beratung': 'vendor',
      'ai-training-hr': 'train', 'hr-software-ai': 'vendor', 'ai-tools-hr': 'vendor', 'ai-agents-hr': 'vendor', 'hr-it-consulting': 'vendor' };
    Object.keys(subs).forEach(function (k) { if (page === k) { document.querySelectorAll('main ul.cards').forEach(function (ul) { attach(ul, subs[k]); }); } });
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init); else init();
})();

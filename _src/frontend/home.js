/* Startseite: Kennzahlen aus den Portaldaten, interaktive Hero-Grafik */
(function(){
  var en = document.documentElement.lang === 'en';
  var J = window.ITAI_JOBS || {}, C = window.ITAI_CONTENT || {}, A = window.ITAI_AI || {}, E = window.ITAI_EU || {};
  var jobs = (J.jobs || []);
  var countries = new Set(jobs.map(function(j){return j.l})).size;
  var fmt = function(d){ if(!d) return ''; var p=d.split('-'); return en ? (p[2]+'/'+p[1]+'/'+p[0]) : (p[2]+'.'+p[1]+'.'+p[0]); };
  var kpi = {
    jobs: jobs.length,
    countries: countries,
    ai: (A.tools||[]).length + (A.agents||[]).length,
    trainings: (C.trainings||[]).length,
    eu: (E.items||[]).length,
    stand: fmt(J.stand)
  };
  document.querySelectorAll('[data-kpi]').forEach(function(el){
    var live = window.ITAI_DIRCOUNTS && window.ITAI_DIRCOUNTS.counts;
    var v = kpi[el.dataset.kpi];
    if (live && el.dataset.kpi === 'jobs' && live.jobs) v = live.jobs;
    if (live && el.dataset.kpi === 'ai' && live.ai) v = live.ai;
    if (live && el.dataset.kpi === 'trainings' && live.trainings) v = live.trainings;
    if (v) el.textContent = typeof v === 'number' ? v.toLocaleString(en ? 'en-GB' : 'de-DE') : v;
  });

  var fig = document.getElementById('triad'); if (!fig) return;
  var msg = document.getElementById('triadMsg'), base = msg ? msg.innerHTML : '';
  var info = en ? {
    it:'<b>IT</b> · HR software, integrations &amp; cloud platforms',
    ki:'<b>AI</b> · '+kpi.ai+' AI tools &amp; agents, EU AI Act–ready',
    hr:'<b>HR</b> · '+kpi.jobs+' jobs &amp; '+kpi.trainings+' training offers'
  } : {
    it:'<b>IT</b> · HR-Software, Schnittstellen &amp; Cloud',
    ki:'<b>AI</b> · '+kpi.ai+' AI-Tools &amp; Agenten, EU-AI-Act-konform',
    hr:'<b>HR</b> · '+kpi.jobs+' Stellen &amp; '+kpi.trainings+' Schulungen'
  };
  function set(k){ fig.dataset.active = k || ''; if (msg) msg.innerHTML = k ? info[k] : base; }
  fig.querySelectorAll('.node').forEach(function(n){
    var k = n.dataset.node;
    n.addEventListener('mouseenter', function(){ set(k) });
    n.addEventListener('mouseleave', function(){ set('') });
    n.addEventListener('focus', function(){ set(k) });
    n.addEventListener('blur', function(){ set('') });
  });

  if (window.matchMedia('(prefers-reduced-motion: reduce)').matches || !window.matchMedia('(pointer:fine)').matches) return;
  var tags = fig.querySelectorAll('.tg'), hero = fig.closest('.hero'), raf = 0;
  hero.addEventListener('mousemove', function(e){
    if (raf) return;
    raf = requestAnimationFrame(function(){
      raf = 0;
      var r = hero.getBoundingClientRect();
      var x = (e.clientX - r.left) / r.width - .5, y = (e.clientY - r.top) / r.height - .5;
      tags.forEach(function(t){ var d = +t.dataset.depth || 10; t.style.transform = 'translate(' + (-x*d).toFixed(1) + 'px,' + (-y*d).toFixed(1) + 'px)'; });
    });
  });
  hero.addEventListener('mouseleave', function(){ tags.forEach(function(t){ t.style.transform = '' }) });
})();

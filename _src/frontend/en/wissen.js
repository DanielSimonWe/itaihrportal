/* Wissensbereich: Suche, Inhaltsverzeichnis, Deep-Links */
(function(){
  var q=document.getElementById('wq'), n=document.getElementById('wqn'), none=document.getElementById('wnohit');
  var topics=[].slice.call(document.querySelectorAll('.wt')), areas=[].slice.call(document.querySelectorAll('.wa:not(.wsources)'));
  function norm(s){return s.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g,'');}
  topics.forEach(function(t){t._txt=norm(t.textContent);});
  var timer;
  function run(){
    var v=norm(q.value.trim()), hits=0;
    topics.forEach(function(t){
      var ok=!v||t._txt.indexOf(v)>-1; t.hidden=!ok; if(ok&&v){t.open=true;hits++;} if(!v){t.open=false;}
    });
    areas.forEach(function(a){var vis=a.querySelectorAll('.wt:not([hidden])').length; a.hidden=!!v&&vis===0;});
    if(none) none.hidden=!(v&&hits===0);
    var en=(document.documentElement.lang||'de').startsWith('en');
    n.textContent=v?(hits+(en?(hits===1?' hit':' hits'):' Treffer')):'';
    var u=new URL(location.href); if(v) u.searchParams.set('q',q.value.trim()); else u.searchParams.delete('q'); history.replaceState(null,'',u);
  }
  if(q){q.addEventListener('input',function(){clearTimeout(timer);timer=setTimeout(run,120);});
    var p=new URLSearchParams(location.search).get('q'); if(p){q.value=p;run();}}
  function openHash(){var h=location.hash.slice(1); if(!h) return; var el=document.getElementById(h); if(el&&el.tagName==='DETAILS'){el.open=true; el.scrollIntoView({block:'start'});}}
  window.addEventListener('hashchange',openHash); openHash();
  var links=[].slice.call(document.querySelectorAll('.wtoc a[data-toc]'));
  if('IntersectionObserver' in window){
    var io=new IntersectionObserver(function(es){es.forEach(function(e){if(e.isIntersecting){links.forEach(function(l){l.classList.toggle('is-active',l.getAttribute('data-toc')===e.target.id);});}});},{rootMargin:'-20% 0px -70% 0px'});
    areas.forEach(function(a){io.observe(a);});
  }
})();

/* Logo-Laufleiste: Klick öffnet die EU HR Jobbörse gefiltert nach dem Arbeitgeber; Zahlen aus den aktuellen Daten */
(function(){
  var en=(document.documentElement.lang||'de').slice(0,2)==='en';
  var jobs=(window.ITAI_JOBS&&window.ITAI_JOBS.jobs)||[];
  document.querySelectorAll('.logobar__item[data-company]').forEach(function(a){
    var c=a.getAttribute('data-company'), re=new RegExp('(^|[^a-z0-9])'+c.toLowerCase().replace(/[^a-z0-9 ]/g,function(ch){return '['+ch+']';})+'($|[^a-z0-9])');
    a.setAttribute('href','hr-tech-jobs.html?q='+encodeURIComponent(c));
    var n=jobs.filter(function(j){return re.test((j.c||'').toLowerCase());}).length;
    var li=a.closest('li');
    if(!n){ if(li) li.remove(); return; }
    var s=a.querySelector('.logobar__n'); if(s) s.textContent=n+(en?(n===1?' job':' jobs'):(n===1?' Stelle':' Stellen'));
  });
  document.querySelectorAll('.logobar__all').forEach(function(a){a.setAttribute('href','hr-tech-jobs.html');});
})();

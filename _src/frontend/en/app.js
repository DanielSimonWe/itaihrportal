(() => {
  const $ = (s, r = document) => r.querySelector(s);
  const esc = s => String(s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));

  /* ---------- Data (real, linked content) ---------- */
  let { jobs, stand } = window.ITAI_JOBS;
  const C = window.ITAI_CONTENT;
  const { trainings, vendors, services, news, guides, events, networks } = C;
  const fmtDate = iso => {
    const [y, m, d] = iso.split('-');
    return new Date(Date.UTC(+y, +m - 1, +d)).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' });
  };
  const ext = (u, label, cls = 'link-btn') => `<a class="${cls}" href="${esc(u)}" target="_blank" rel="noopener noreferrer">${label}<span class="sr-only"> (opens in new tab)</span> ↗</a>`;
  if ($('#jobStand')) $('#jobStand').textContent = fmtDate(stand);
  const adLink = (u, label, id, cls = 'link-btn') => `<a class="${cls}" href="${esc(u)}" target="_blank" rel="sponsored noopener" data-ad="${esc(id)}">${label}<span class="sr-only"> (opens in new tab)</span> ↗</a>`;
  const AD = '<span class="tag tag--ad" title="Paid placement">Ad</span>';

  if (window.ITAI && ITAI.hasApi) {
    ITAI.api('/api/sponsored').then(renderSponsored).catch(() => {});
  }

  function adCard(a) {
    return `<li class="ad">
      <div class="ad__head">${AD}<span class="badge-verified" title="Provider verified by ITAIHR">✓ verified provider</span><span class="meta">${esc(a.category || '')}</span></div>
      <h3>${esc(a.title)}</h3>${a.company && a.company !== a.title ? `<p class="card__prov">${esc(a.company)}</p>` : ''}
      <p class="card__desc">${esc(a.text || '')}</p>
      ${a.date ? `<p class="meta">Date: ${esc(fmtDate(a.date))}</p>` : ''}
      <div class="card__foot">${adLink(a.url, 'Learn more', a.id)}</div>
    </li>`;
  }
  function fill(id, list) { const el = $(id); if (!el || !list.length) return; el.innerHTML = list.map(adCard).join(''); el.hidden = false; }
  function renderSponsored(d) {
    const L = d.listing || [];
    fill('#swAds', L.filter(a => /software|ki-tool|ki-agent/i.test(a.category || '')));
    fill('#svcAds', L.filter(a => /dienstleist|beratung/i.test(a.category || '')));
    fill('#trainAds', [...L.filter(a => /schulung/i.test(a.category || '')), ...(d.event || [])]);
    const wp = d.whitepaper || [];
    if (wp.length) {
      const gl = $('#guideList');
      gl.insertAdjacentHTML('afterbegin', wp.map(w => `<li class="guide--ad">${AD} <button class="link-btn" data-wp="${esc(w.id)}">${esc(w.title)}</button><span class="meta">${esc(w.company || '')} · free download</span></li>`).join(''));
      gl.addEventListener('click', e => { const b = e.target.closest('[data-wp]'); if (b) openWp(wp.find(w => String(w.id) === b.dataset.wp)); });
    }
  }
  function openWp(w) {
    let d = $('#dlgWp');
    if (!d) {
      document.body.insertAdjacentHTML('beforeend', `<dialog id="dlgWp" class="dlg" aria-labelledby="dlgWpH"><form class="dlg__form" data-api="/api/lead" data-kind="whitepaper">
        <h3 id="dlgWpH"></h3><p class="muted small" id="dlgWpP"></p><input type="hidden" name="order">
        <div class="row2"><label class="field"><span>Name</span><input name="name" required autocomplete="name"></label><label class="field"><span>Company</span><input name="company" required autocomplete="organization"></label></div>
        <label class="field"><span>Business email</span><input name="email" type="email" required autocomplete="email"></label>
        <input class="hp" name="website" tabindex="-1" autocomplete="off" aria-hidden="true">
        <label class="check"><input type="checkbox" name="privacy" required> <span>I have read the <a class="ulink" href="privacy.html" target="_blank">Privacy policy</a>.</span></label>
        <label class="check"><input type="checkbox" name="share" required> <span id="dlgWpS"></span></label>
        <div class="dlg__actions"><button type="button" class="btn btn--ghost" data-close>Close</button><button class="btn btn--primary" type="submit">Download for free</button></div>
        <p class="form-msg" role="status"></p></form></dialog>`);
      d = $('#dlgWp');
      d.addEventListener('click', e => { if (e.target === d) d.close(); });
      ITAI.bindForm(d.querySelector('form'), r => { d.querySelector('.form-msg').innerHTML = r.download ? `Thank you. <a class="ulink" href="${esc(r.download)}" target="_blank" rel="sponsored noopener">Open whitepaper now ↗</a>` : 'Thank you. The publisher will send you the whitepaper by email.'; return null; });
    }
    $('#dlgWpH').textContent = w.title; $('#dlgWpP').textContent = w.text || '';
    $('#dlgWpS').textContent = `I consent to my details being shared with ${w.company || 'the publisher'}, who may contact me on this topic. I can withdraw my consent at any time.`;
    d.querySelector('[name=order]').value = w.id; d.querySelector('.form-msg').textContent = '';
    d.showModal();
  }

  $('#heroSearch').addEventListener('submit', e => {
    e.preventDefault();
    location.href = 'hr-tech-jobs.html?q=' + encodeURIComponent($('#heroQ').value.trim());
  });

  /* ---------- Chips helper ---------- */
  function chips(container, cats, onPick) {
    const all = ['All', ...cats];
    container.innerHTML = all.map((c, i) => `<button class="chip" role="tab" aria-selected="${i === 0}" data-cat="${esc(c)}">${esc(c)}</button>`).join('');
    container.addEventListener('click', e => {
      const b = e.target.closest('.chip'); if (!b) return;
      container.querySelectorAll('.chip').forEach(x => x.setAttribute('aria-selected', x === b));
      onPick(b.dataset.cat === 'All' ? '' : b.dataset.cat);
    });
  }

  /* ---------- Training ---------- */
  function renderTrain(cat) {
    $('#trainList').innerHTML = trainings.filter(t => !cat || t.k === cat).map(t => `
      <li class="card">
        <span class="tag" style="align-self:flex-start">${esc(t.k)}</span>
        <h3>${esc(t.t)}</h3>
        <p class="card__prov">${esc(t.v)}</p>
        <p class="card__desc">${esc(t.x)}</p>
        <dl class="card__meta"><dt>Format</dt><dd>${esc(t.f)}</dd><dt>Duration</dt><dd>${esc(t.dur)}</dd><dt>Date</dt><dd>${esc(t.dt)}</dd></dl>
        <div class="card__foot"><span class="price">${esc(t.p)}</span>${ext(t.u, 'Go to provider')}</div>
      </li>`).join('');
  }
  if ($('#trainList')) { chips($('#trainChips'), [...new Set(trainings.map(t => t.k))], renderTrain); renderTrain(''); }

  /* ---------- Software ---------- */
  function renderSw(cat) {
    $('#swList').innerHTML = vendors.filter(v => !cat || v.k === cat).map(v => `
      <li class="vendor">
        <div class="vendor__logo" aria-hidden="true">${esc(v.n.replace(/[^A-Za-z]/g, '').slice(0, 2).toUpperCase())}</div>
        <div>
          <h3>${esc(v.n)}</h3>
          <p>${esc(v.d)}</p>
          <div class="vendor__foot"><span class="tag">${esc(v.k)}</span><span class="meta">${esc(v.s)}</span></div>
          <div class="vendor__link">${ext(v.u, 'Website')}</div>
        </div>
      </li>`).join('');
  }
  chips($('#swChips'), [...new Set(vendors.map(v => v.k))], renderSw);
  renderSw('');

  /* ---------- AI tools, AI agents, AI workflows ---------- */
  const A = window.ITAI_AI;
  const initials = n => esc(n.replace(/[^A-Za-z]/g, '').slice(0, 2).toUpperCase());
  function renderTools(cat) {
    $('#toolList').innerHTML = A.tools.filter(v => !cat || v.k === cat).map(v => `
      <li class="vendor">
        <div class="vendor__logo" aria-hidden="true">${initials(v.n)}</div>
        <div>
          <h3>${esc(v.n)}</h3>
          <p>${esc(v.d)}</p>
          <p class="use"><strong>In HR:</strong> ${esc(v.use)}</p>
          <div class="vendor__foot"><span class="tag">${esc(v.k)}</span><span class="meta">${esc(v.o)}</span></div>
          <div class="vendor__link">${ext(v.u, 'Website')}</div>
        </div>
      </li>`).join('');
  }
  chips($('#toolChips'), [...new Set(A.tools.map(t => t.k))], renderTools);
  renderTools('');

  function renderAgents(cat) {
    $('#agentList').innerHTML = A.agents.filter(a => !cat || a.k === cat).map(a => `
      <li class="card">
        <span class="tag" style="align-self:flex-start">${esc(a.k)}</span>
        <h3>${esc(a.n)}</h3>
        <p class="card__desc">${esc(a.d)}</p>
        <div class="card__foot"><span class="meta">Source: ${esc(a.q)}</span>${ext(a.u, 'Learn more')}</div>
      </li>`).join('');
  }
  chips($('#agentChips'), [...new Set(A.agents.map(a => a.k))], renderAgents);
  renderAgents('');
  $('#builderList').innerHTML = A.builders.map(b => `<li><a href="${esc(b.u)}" target="_blank" rel="noopener noreferrer">${esc(b.n)} ↗</a><span class="meta">${esc(b.d)}</span></li>`).join('');

  const riskLabel = { gering: 'Low risk', mittel: 'Medium risk', hoch: 'High risk' };
  function renderFlows(cat) {
    $('#flowList').innerHTML = A.workflows.filter(w => !cat || w.area === cat).map(w => `
      <li class="flow">
        <div class="flow__top"><span class="tag">${esc(w.area)}</span><span class="risk risk--${w.r}">${riskLabel[w.r]}</span></div>
        <h3>${esc(w.t)}</h3>
        <ol class="flow__steps">${w.steps.map(st => `<li>${esc(st)}</li>`).join('')}</ol>
        <p class="flow__tools"><strong>Tools:</strong> ${esc(w.tools)}</p>
        <p class="flow__note">${esc(w.note)}${w.u ? ' ' + ext(w.u, 'Legal basis', 'ulink') : ''}</p>
      </li>`).join('');
  }
  chips($('#flowChips'), [...new Set(A.workflows.map(w => w.area))], renderFlows);
  renderFlows('');
  $('#platList').innerHTML = A.platforms.map(p => `<li class="svc"><div><strong>${esc(p.n)} <em class="meta">· ${esc(p.o)}</em></strong><span>${esc(p.d)}</span></div>${ext(p.u, 'Website')}</li>`).join('');
  $('#ruleList').innerHTML = A.rules.map(r => `<li class="svc"><div><strong>${esc(r.t)}</strong><span>${esc(r.q)}</span></div>${ext(r.u, 'Open')}</li>`).join('');

  /* ---------- Service providers ---------- */
  $('#svcList').innerHTML = services.map(g => `
    <div class="svc-group"><h3>${esc(g.g)}</h3>
      <ul role="list">${g.items.map(([n, d, u]) => `<li class="svc"><div><strong>${esc(n)}</strong><span>${esc(d)}</span></div>${ext(u, 'Website')}</li>`).join('')}</ul>
    </div>`).join('');

  /* ---------- News ---------- */
  const [lead, ...rest] = news;
  $('#newsList').innerHTML = `
    <article class="news__lead">
      <img class="news__lead-img" src="../assets/ai-news.webp" alt="" aria-hidden="true">
      <p class="kicker">In focus · ${esc(lead.k)}</p>
      <h3><a href="${esc(lead.u)}" target="_blank" rel="noopener noreferrer">${esc(lead.t)}</a></h3>
      <p>${esc(lead.p)}</p>
      <p class="meta" style="margin-top:var(--space-4)">${lead.dt} · Sources: ${ext(lead.u, esc(lead.q), 'ulink')} · ${ext(lead.u2, esc(lead.q2), 'ulink')}</p>
    </article>
    <div class="news__list">${rest.map(n => `
      <article class="news__item">
        <p class="meta"><b>${esc(n.k)}</b> · ${n.dt} · ${esc(n.q)}</p>
        <h3><a href="${esc(n.u)}" target="_blank" rel="noopener noreferrer">${esc(n.t)}</a></h3>
      </article>`).join('')}</div>`;
  $('#guideList').innerHTML = guides.map(g => `<li><a href="${esc(g.u)}" target="_blank" rel="noopener noreferrer">${esc(g.t)}</a><span class="meta">${esc(g.q)}</span></li>`).join('');

  /* ---------- Community ---------- */
  $('#threadList').innerHTML = networks.map(t => `<li><a href="${esc(t.u)}" target="_blank" rel="noopener noreferrer">${esc(t.t)} ↗</a><p class="meta">${esc(t.i)}</p></li>`).join('');
  $('#eventList').innerHTML = events.map(e => `<li><div class="date"><b>${e.d}</b><span>${e.m}</span></div><div><a href="${esc(e.u)}" target="_blank" rel="noopener noreferrer"><strong>${esc(e.t)}</strong></a><p class="meta">${esc(e.i)}</p></div></li>`).join('');

  const nav = $('#nav');
  const links = [...nav.querySelectorAll('a[href^="#"]')];
  const io = new IntersectionObserver(es => es.forEach(en => {
    if (en.isIntersecting) links.forEach(l => l.classList.toggle('is-active', l.getAttribute('href') === '#' + en.target.id));
  }), { rootMargin: '-45% 0px -50% 0px' });
  ['jobs', 'schulungen', 'software', 'ki-tools', 'ki-agenten', 'ki-workflows', 'dienstleister', 'news', 'events'].forEach(id => { const el = document.getElementById(id); el && io.observe(el); });
})();

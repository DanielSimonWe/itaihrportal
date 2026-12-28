/* Aktivitätsprotokoll: sammelt UI-Ereignisse, Server versiegelt die Details. */
(function () {
  const MAX_BATCH = 20;
  const FLUSH_MS = 4000;
  const queue = [];
  let timer = null;
  let seq = 0;
  const sessionId = (crypto.randomUUID && crypto.randomUUID()) || String(Date.now());
  const raw = String(window.__API_BASE__ || '__PORT_8002__');
  const API = raw.startsWith('__PORT_') ? '' : raw.replace(/\/$/, '');

  function routeNow() {
    try { return (location.pathname || '/') + (location.hash || ''); } catch { return '/'; }
  }

  function tokens() {
    const headers = { 'Content-Type': 'application/json' };
    try {
      const itai = window.ITAI || {};
      const user = itai.userToken || sessionStorage.getItem('itaihr_user_token');
      const provider = itai.providerToken;
      const admin = sessionStorage.getItem('itaihr_admin_token');
      if (user) headers['X-User-Token'] = user;
      else if (provider) headers['X-Provider-Token'] = provider;
      if (admin) headers['X-Admin-Token'] = admin;
    } catch {}
    return headers;
  }

  function push(kind, extra) {
    if (!kind) return;
    seq += 1;
    queue.push({
      kind: String(kind).slice(0, 40),
      route: routeNow().slice(0, 200),
      sessionId,
      seq,
      ts: Date.now(),
      ...(extra || {}),
    });
    if (queue.length >= MAX_BATCH) flush();
    else schedule();
  }

  function schedule() {
    if (timer) return;
    timer = setTimeout(() => { timer = null; flush(); }, FLUSH_MS);
  }

  async function flush() {
    if (!queue.length) return;
    const batch = queue.splice(0, MAX_BATCH);
    try {
      await fetch(API + '/api/activity', {
        method: 'POST',
        credentials: 'same-origin',
        headers: tokens(),
        body: JSON.stringify({ events: batch }),
        keepalive: true,
      });
    } catch {
      // Protokoll darf die Seite nicht stören.
    }
    if (queue.length) schedule();
  }

  function safeTarget(el) {
    if (!el || !el.closest) return null;
    const node = el.closest('button, a, input, select, textarea, [data-act], [data-scroll], [role="tab"], [role="button"]');
    if (!node) return null;
    const type = (node.getAttribute('type') || '').toLowerCase();
    if (type === 'password' || type === 'hidden') {
      return { tag: (node.tagName || '').toLowerCase(), id: node.id || null, name: node.getAttribute('name') || null, type };
    }
    const tag = (node.tagName || '').toLowerCase();
    const text = tag === 'input' || tag === 'textarea' || tag === 'select'
      ? null
      : ((node.innerText || '').trim().slice(0, 80) || null);
    return {
      tag,
      id: node.id || null,
      name: node.getAttribute('name') || null,
      role: node.getAttribute('role') || null,
      act: node.getAttribute('data-act') || node.getAttribute('data-do') || node.getAttribute('data-scroll') || null,
      type: type || null,
      text,
    };
  }

  document.addEventListener('click', (e) => {
    const t = safeTarget(e.target);
    if (!t) return;
    push('click', { target: t });
  }, true);

  document.addEventListener('submit', (e) => {
    const form = e.target;
    if (!form || form.tagName !== 'FORM') return;
    push('submit', {
      formId: form.id || null,
      formName: form.getAttribute('name') || null,
      action: (form.getAttribute('action') || '').slice(0, 120) || null,
    });
  }, true);

  window.addEventListener('hashchange', () => push('nav', { via: 'hash' }));
  window.addEventListener('popstate', () => push('nav', { via: 'popstate' }));
  document.addEventListener('visibilitychange', () => {
    push(document.visibilityState === 'hidden' ? 'hide' : 'show', {});
  });
  window.addEventListener('error', (e) => {
    push('error', { message: String(e.message || 'error').slice(0, 200), source: String(e.filename || '').slice(0, 120) });
  });
  window.addEventListener('unhandledrejection', (e) => {
    const msg = e && e.reason ? String(e.reason.message || e.reason).slice(0, 200) : 'rejection';
    push('error', { message: msg, type: 'unhandledrejection' });
  });
  window.addEventListener('pagehide', () => { flush(); }, { capture: true });

  push('page_view', { referrer: (document.referrer || '').slice(0, 200) || null });
  window.__itaiActivity = { push, flush };
})();

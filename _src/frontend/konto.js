(() => {
  const I = window.ITAI; if (!I) return;
  const EN = I.LANG === 'en';
  const $ = I.$, esc = I.esc;
  const T = EN ? {
    saved: 'Saved.', loginNeed: 'Please sign in.', sent: 'If an account exists, a reset e-mail has been prepared.',
    resetOk: 'Password updated. Please sign in.', inboxEmpty: 'No messages yet.', send: 'Send',
    verified: 'E-mail confirmed. You can sign in.', verifyFail: 'The confirmation link is invalid or has expired.',
    pwOk: 'Password updated. Please sign in again.', needVerify: 'Please confirm your e-mail before sending messages.',
    yourId: 'Your account ID', open: 'Open conversation', exported: 'Export downloaded.', deleted: 'Account deleted.',
    you: 'You', them: 'Other participant'
  } : {
    saved: 'Gespeichert.', loginNeed: 'Bitte anmelden.', sent: 'Falls ein Konto existiert, wurde eine Reset-Mail vorbereitet.',
    resetOk: 'Passwort aktualisiert. Bitte anmelden.', inboxEmpty: 'Noch keine Nachrichten.', send: 'Senden',
    verified: 'E-Mail bestätigt. Sie können sich anmelden.', verifyFail: 'Der Bestätigungslink ist ungültig oder abgelaufen.',
    pwOk: 'Passwort aktualisiert. Bitte neu anmelden.', needVerify: 'Bitte bestätigen Sie Ihre E-Mail, bevor Sie Nachrichten senden.',
    yourId: 'Ihre Konto-ID', open: 'Gespräch öffnen', exported: 'Export heruntergeladen.', deleted: 'Konto gelöscht.',
    you: 'Sie', them: 'Andere Person'
  };
  const tokenKey = 'itaihr_user_token';
  const save = t => { I.userToken = t; try { t ? sessionStorage.setItem(tokenKey, t) : sessionStorage.removeItem(tokenKey); } catch {} };
  try { I.userToken = sessionStorage.getItem(tokenKey); } catch { I.userToken = null; }

  async function userApi(path, body, method) {
    const headers = { 'X-Lang': I.LANG, 'Content-Type': 'application/json' };
    if (I.userToken) headers['X-User-Token'] = I.userToken;
    const res = await fetch(path, { method: method || (body ? 'POST' : 'GET'), headers, body: body ? JSON.stringify(body) : undefined, credentials: 'same-origin' });
    const data = await res.json().catch(() => ({}));
    if (!res.ok) throw new Error(data.error || (EN ? 'Error' : 'Fehler'));
    return data;
  }

  const loginBox = $('#kontoLogin'), dash = $('#kontoDash'), resetBox = $('#kontoReset'), notice = $('#kontoNotice');
  const params = new URLSearchParams(location.search);
  let inboxRows = [];
  if (params.get('reset') && resetBox) {
    resetBox.hidden = false;
    if (loginBox) loginBox.hidden = true;
  }
  if (notice && params.has('verified')) {
    notice.hidden = false;
    notice.className = params.get('verified') === '1' ? 'form-msg is-ok' : 'form-msg is-err';
    notice.textContent = params.get('verified') === '1' ? T.verified : T.verifyFail;
    history.replaceState(null, '', location.pathname);
  }

  function showDash(user) {
    if (loginBox) loginBox.hidden = true;
    if (resetBox) resetBox.hidden = true;
    if (!dash) return;
    dash.hidden = false;
    $('#kontoWho').textContent = `${user.name || user.email} · ${(user.roles || []).join(', ')}`;
    const idEl = $('#kontoId');
    if (idEl) idEl.textContent = `${T.yourId}: ${user.id}`;
    const verifyHint = $('#kontoVerifyHint');
    if (verifyHint) verifyHint.hidden = !!user.emailVerified;
    loadInbox();
  }

  function renderThread(row) {
    const thread = $('#kontoThread'), title = $('#kontoThreadTitle'), list = $('#kontoThreadList'), form = $('#replyForm');
    if (!thread || !row) return;
    thread.hidden = false;
    if (title) title.textContent = `${row.subject || (EN ? 'Conversation' : 'Gespräch')} · ${row.otherEmail || ''}`;
    if (list) list.innerHTML = (row.messages || []).map(m => `<li><p><b>${esc(m.mine ? T.you : T.them)}</b></p><p>${esc(m.body)}</p><p class="small muted">${esc(String(m.createdAt || '').slice(0, 16).replace('T', ' '))}</p></li>`).join('');
    if (form) form.conversationId.value = row.id;
  }

  async function loadInbox() {
    const box = $('#kontoInbox'); if (!box) return;
    try {
      inboxRows = await userApi('/api/messages/inbox');
      box.innerHTML = inboxRows.length ? inboxRows.map(m => `<li><p><b>${esc(m.subject || (EN ? 'Conversation' : 'Gespräch'))}</b> · ${esc(m.otherEmail || '')}</p><p class="small muted">${esc(String(m.lastAt || '').slice(0, 16).replace('T', ' '))}</p><button class="link-btn" type="button" data-conv="${esc(m.id)}">${esc(T.open)}</button></li>`).join('') : `<li class="muted">${T.inboxEmpty}</li>`;
    } catch { box.innerHTML = `<li class="muted">${T.loginNeed}</li>`; }
  }

  $('#kontoInbox')?.addEventListener('click', e => {
    const b = e.target.closest('[data-conv]'); if (!b) return;
    renderThread(inboxRows.find(x => String(x.id) === b.dataset.conv));
  });

  $('#loginForm')?.addEventListener('submit', async e => {
    e.preventDefault();
    const msg = e.target.querySelector('.form-msg');
    try {
      const d = await userApi('/api/auth/login', { email: e.target.email.value, password: e.target.password.value });
      save(d.token); showDash(d.user); msg.className = 'form-msg is-ok'; msg.textContent = '';
    } catch (err) { msg.className = 'form-msg is-err'; msg.textContent = err.message; }
  });

  $('#regForm')?.addEventListener('submit', async e => {
    e.preventDefault();
    const msg = e.target.querySelector('.form-msg');
    try {
      await userApi('/api/auth/register', { email: e.target.email.value, password: e.target.password.value, name: e.target.name.value, role: e.target.role.value });
      msg.className = 'form-msg is-ok';
      msg.textContent = EN ? 'Account created. Please confirm the e-mail if a message was prepared, then sign in.' : 'Konto angelegt. Bitte die E-Mail bestätigen, falls eine Nachricht vorbereitet wurde, danach anmelden.';
      e.target.reset();
    } catch (err) { msg.className = 'form-msg is-err'; msg.textContent = err.message; }
  });

  $('#forgotForm')?.addEventListener('submit', async e => {
    e.preventDefault();
    const msg = e.target.querySelector('.form-msg');
    try { await userApi('/api/auth/forgot', { email: e.target.email.value }); msg.className = 'form-msg is-ok'; msg.textContent = T.sent; }
    catch (err) { msg.className = 'form-msg is-err'; msg.textContent = err.message; }
  });

  $('#resetForm')?.addEventListener('submit', async e => {
    e.preventDefault();
    const msg = e.target.querySelector('.form-msg');
    try {
      await userApi('/api/auth/reset', { token: params.get('reset'), password: e.target.password.value });
      msg.className = 'form-msg is-ok'; msg.textContent = T.resetOk;
      history.replaceState(null, '', location.pathname);
      if (resetBox) resetBox.hidden = true;
      if (loginBox) loginBox.hidden = false;
    } catch (err) { msg.className = 'form-msg is-err'; msg.textContent = err.message; }
  });

  $('#pwForm')?.addEventListener('submit', async e => {
    e.preventDefault();
    const msg = e.target.querySelector('.form-msg');
    try {
      await userApi('/api/auth/password', { old: e.target.old.value, new: e.target.new.value });
      msg.className = 'form-msg is-ok'; msg.textContent = T.pwOk;
      save(null); if (dash) dash.hidden = true; if (loginBox) loginBox.hidden = false;
    } catch (err) { msg.className = 'form-msg is-err'; msg.textContent = err.message; }
  });

  $('#msgForm')?.addEventListener('submit', async e => {
    e.preventDefault();
    const msg = e.target.querySelector('.form-msg');
    try {
      await userApi('/api/messages', { recipientEmail: e.target.recipientEmail.value, subject: e.target.subject.value, body: e.target.body.value });
      msg.className = 'form-msg is-ok'; msg.textContent = T.saved; e.target.reset(); loadInbox();
    } catch (err) { msg.className = 'form-msg is-err'; msg.textContent = err.message; }
  });

  $('#replyForm')?.addEventListener('submit', async e => {
    e.preventDefault();
    const msg = e.target.querySelector('.form-msg');
    try {
      await userApi('/api/messages', { conversationId: e.target.conversationId.value, body: e.target.body.value });
      msg.className = 'form-msg is-ok'; msg.textContent = T.saved; e.target.body.value = '';
      await loadInbox();
      renderThread(inboxRows.find(x => String(x.id) === e.target.conversationId.value));
    } catch (err) { msg.className = 'form-msg is-err'; msg.textContent = err.message; }
  });

  $('#exportForm')?.addEventListener('submit', async e => {
    e.preventDefault();
    const msg = e.target.querySelector('.form-msg');
    try {
      const data = await userApi('/api/auth/export');
      const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
      const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = 'itaihr-konto.json'; a.click();
      setTimeout(() => URL.revokeObjectURL(a.href), 2000);
      msg.className = 'form-msg is-ok'; msg.textContent = T.exported;
    } catch (err) { msg.className = 'form-msg is-err'; msg.textContent = err.message; }
  });

  $('#deleteForm')?.addEventListener('submit', async e => {
    e.preventDefault();
    const msg = e.target.querySelector('.form-msg');
    if (!confirm(EN ? 'Delete this account permanently?' : 'Dieses Konto wirklich löschen?')) return;
    try {
      await userApi('/api/auth/delete', { password: e.target.password.value });
      save(null); msg.className = 'form-msg is-ok'; msg.textContent = T.deleted;
      if (dash) dash.hidden = true; if (loginBox) loginBox.hidden = false;
    } catch (err) { msg.className = 'form-msg is-err'; msg.textContent = err.message; }
  });

  $('#kontoLogout')?.addEventListener('click', async () => {
    try { await userApi('/api/auth/logout', {}); } catch {}
    save(null); if (dash) dash.hidden = true; if (loginBox) loginBox.hidden = false;
  });

  if (I.userToken) userApi('/api/auth/me').then(showDash).catch(() => save(null));
})();

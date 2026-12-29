/* ITAIHR – Anbieter-Konto: Registrierung, Anmeldung, Prüfstatus, Freischaltung des Bestellformulars (DE/EN) */
(function () {
  'use strict';
  var I = window.ITAI; if (!I) return;
  var EN = I.LANG === 'en' || document.documentElement.lang === 'en';
  var T = EN ? {
    send: 'Sending …', offline: 'The account service is currently unavailable. Please write to ', fill: 'Please fill in all required fields and confirm the checkboxes.',
    regOk: 'Thank you. Your account has been created and is now being reviewed. You can sign in now to check the status – bookings become available once your account is verified.',
    regMail: 'Thank you. We have sent a confirmation code to your e-mail address. Please sign in and enter the code.',
    locked: 'Bookings are only possible with a verified provider account.', lockedBtn: 'Create account or sign in',
    hello: 'Signed in as', logout: 'Sign out', refresh: 'Refresh status', code: 'Confirmation code from the e-mail', codeBtn: 'Confirm',
    st: { email_offen: ['Please confirm your e-mail', 'Enter the 6-digit code we sent you. The review starts afterwards.'],
      in_pruefung: ['Account under review', 'Our team is checking your details – usually within 1–2 business days. You can book entries as soon as your account is verified.'],
      verifiziert: ['Verified provider', 'Your account has been verified. You can now book entries and ads below. Each entry is checked again before it is published.'],
      rueckfrage: ['Further information needed', 'We have a question about your details. Please contact us at info@softwarenaut.de.'],
      abgelehnt: ['Account rejected', 'We could not verify your details. If you think this is a mistake, please contact us.'],
      gesperrt: ['Account blocked', 'This account has been blocked. Please contact us.'] }
  } : {
    send: 'Wird gesendet …', offline: 'Der Konto-Service ist gerade nicht erreichbar. Bitte schreiben Sie an ', fill: 'Bitte füllen Sie alle Pflichtfelder aus und bestätigen Sie die Häkchen.',
    regOk: 'Danke. Ihr Konto ist angelegt und befindet sich jetzt in der Prüfung. Sie können sich schon anmelden und den Status sehen – Buchungen sind möglich, sobald Ihr Konto verifiziert ist.',
    regMail: 'Danke. Wir haben Ihnen einen Bestätigungscode per E-Mail geschickt. Bitte melden Sie sich an und geben Sie den Code ein.',
    locked: 'Buchungen sind nur mit einem verifizierten Anbieter-Konto möglich.', lockedBtn: 'Konto erstellen oder anmelden',
    hello: 'Angemeldet als', logout: 'Abmelden', refresh: 'Status aktualisieren', code: 'Bestätigungscode aus der E-Mail', codeBtn: 'Bestätigen',
    st: { email_offen: ['Bitte E-Mail bestätigen', 'Geben Sie den 6-stelligen Code ein, den wir Ihnen geschickt haben. Danach beginnt die Prüfung.'],
      in_pruefung: ['Konto in Prüfung', 'Unser Team prüft Ihre Angaben – in der Regel innerhalb von 1–2 Werktagen. Sobald Ihr Konto verifiziert ist, können Sie Einträge buchen.'],
      verifiziert: ['Verifizierter Anbieter', 'Ihr Konto ist verifiziert. Sie können jetzt unten Einträge und Anzeigen buchen. Jeder Eintrag wird vor der Veröffentlichung erneut geprüft.'],
      rueckfrage: ['Rückfrage zu Ihren Angaben', 'Wir haben eine Rückfrage. Bitte melden Sie sich unter info@softwarenaut.de.'],
      abgelehnt: ['Konto abgelehnt', 'Wir konnten Ihre Angaben nicht verifizieren. Wenn Sie das für einen Irrtum halten, sprechen Sie uns an.'],
      gesperrt: ['Konto gesperrt', 'Dieses Konto wurde gesperrt. Bitte kontaktieren Sie uns.'] }
  };
  var $ = function (s, r) { return (r || document).querySelector(s); };
  var esc = I.esc;
  var reg = $('#regForm'), login = $('#loginForm'), box = $('#acctStatus'), forms = $('#acctForms');
  var order = $('#orderForm'), orderWrap = order && order.closest('.order');
  var me = null;

  function data(f) {
    var o = {};
    Array.prototype.forEach.call(f.elements, function (el) { if (!el.name) return; o[el.name] = el.type === 'checkbox' ? el.checked : el.value.trim(); });
    return o;
  }
  function msg(f, cls, html) { var m = $('.form-msg', f); m.className = 'form-msg' + (cls ? ' ' + cls : ''); m.innerHTML = html; }
  function errText(e) { return e.message === 'offline' || e.name === 'AbortError' || e instanceof TypeError ? T.offline + '<a class="ulink" href="mailto:' + I.CONTACT + '">' + I.CONTACT + '</a>.' : esc(e.message); }

  /* Bestellformular sperren, bis das Konto verifiziert ist */
  var note;
  function lock(on) {
    if (!orderWrap) return;
    orderWrap.classList.toggle('order-locked', on);
    if (!note) {
      note = document.createElement('div'); note.className = 'lock-note';
      note.innerHTML = '<svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><rect x="4" y="11" width="16" height="10" rx="2"/><path d="M8 11V7a4 4 0 0 1 8 0v4"/></svg><span>' + T.locked + '</span> <a class="btn btn--ghost" href="#konto">' + T.lockedBtn + '</a>';
      order.parentNode.insertBefore(note, order);
    }
    note.hidden = !on;
    Array.prototype.forEach.call(order.elements, function (el) { if (el.id !== 'payFs') el.disabled = on; });
    order.setAttribute('aria-disabled', on ? 'true' : 'false');
  }
  lock(true);

  function render() {
    if (!me) { box.hidden = true; forms.hidden = false; lock(true); return; }
    var p = me.provider, s = T.st[p.status] || [p.status, ''];
    forms.hidden = true; box.hidden = false; box.dataset.s = p.status;
    var PL = EN ? { pay: 'Payment', inv: 'Invoice (PDF)' } : { pay: 'Zahlung', inv: 'Rechnung (PDF)' };
    var orders = (me.orders || []).map(function (o) {
      var py = o.payment, x = '';
      if (py) {
        x = ' <span class="acc-pay">· ' + PL.pay + ': ' + esc(py.method_name || py.method) + ' – ' + esc(py.status) + (o.gross ? ' (' + Number(o.gross).toLocaleString(EN ? 'en-GB' : 'de-DE', { style: 'currency', currency: 'EUR' }) + ')' : '') + '</span>';
        if (py.invoice && py.invoice.url && I.apiUrl) x += ' · <a class="ulink" href="' + esc(I.apiUrl(py.invoice.url)) + '" target="_blank" rel="noopener">' + PL.inv + ' ' + esc(py.invoice.number) + '</a>';
      }
      return '<li>' + esc(o.created ? o.created.slice(0, 10) : '') + ' · ' + esc((o.listing && o.listing.title) || o.package) + ' · <b>' + esc(o.status || '') + '</b>' + x + '</li>';
    }).join('');
    box.innerHTML = '<p class="kicker">' + T.hello + ' ' + esc(p.email) + '</p>' +
      '<h3 style="font-family:var(--font-display);font-weight:800;font-size:var(--text-lg)">' + (p.status === 'verifiziert' ? '<span class="badge-verified">✓ ' + (EN ? 'verified' : 'verifiziert') + '</span> ' : '') + esc(s[0]) + ' &ndash; ' + esc(p.company) + '</h3>' +
      '<p>' + esc(s[1]) + (p.note ? '<br><b>' + esc(p.note) + '</b>' : '') + '</p>' +
      (p.status === 'email_offen' ? '<form id="codeForm" class="row2" style="margin-top:var(--space-4);align-items:end"><label class="field"><span>' + T.code + '</span><input name="code" inputmode="numeric" maxlength="6" required></label><button class="btn btn--primary" type="submit">' + T.codeBtn + '</button><p class="form-msg" role="status"></p></form>' : '') +
      (orders ? '<ul class="small" style="margin-top:var(--space-4)">' + orders + '</ul>' : '') +
      '<p style="margin-top:var(--space-5);display:flex;gap:var(--space-3);flex-wrap:wrap"><button type="button" class="btn btn--ghost" data-acct="refresh">' + T.refresh + '</button><button type="button" class="btn btn--ghost" data-acct="logout">' + T.logout + '</button>' + (p.status === 'verifiziert' ? '<a class="btn btn--primary" href="#bestellen">' + (EN ? 'Book an entry' : 'Eintrag buchen') + '</a>' : '') + '</p>';
    var ok = p.status === 'verifiziert';
    lock(!ok);
    if (ok) {
      [['company', p.company], ['contact', p.contact], ['email', p.email]].forEach(function (x) { var el = order.querySelector('[name=' + x[0] + ']'); if (el) { el.value = x[1] || ''; el.readOnly = x[0] !== 'contact'; } });
      var lc = $('#listCompany'); if (lc) lc.value = p.company;
    }
    var cf = $('#codeForm');
    if (cf) cf.addEventListener('submit', function (e) {
      e.preventDefault();
      I.api('/api/provider/verify-email', { code: cf.code.value.trim() }).then(refresh).catch(function (er) { msg(cf, 'is-err', errText(er)); });
    });
  }
  function refresh() { return I.api('/api/provider/me').then(function (d) { me = d; render(); }).catch(function () { me = null; I.providerToken = null; render(); }); }

  document.addEventListener('click', function (e) {
    var b = e.target.closest('[data-acct]'); if (!b) return;
    if (b.dataset.acct === 'refresh') refresh();
    if (b.dataset.acct === 'logout') { I.api('/api/provider/logout', {}).catch(function () {}); I.providerToken = null; me = null; render(); }
  });

  reg && reg.addEventListener('submit', function (e) {
    e.preventDefault();
    if (!reg.checkValidity()) { msg(reg, 'is-err', T.fill); reg.reportValidity && reg.reportValidity(); return; }
    var d = data(reg), btn = $('[type=submit]', reg); btn.disabled = true; msg(reg, '', T.send);
    I.api('/api/provider/register', d).then(function (r) {
      msg(reg, 'is-ok', r.mail ? T.regMail : T.regOk);
      login.email.value = d.email; reg.reset();
    }).catch(function (er) { msg(reg, 'is-err', errText(er)); }).then(function () { btn.disabled = false; });
  });

  login && login.addEventListener('submit', function (e) {
    e.preventDefault();
    var d = data(login), btn = $('[type=submit]', login); btn.disabled = true; msg(login, '', T.send);
    I.api('/api/provider/login', { email: d.email, password: d.password }).then(function () {
      I.providerToken = null; msg(login, '', ''); login.reset();
      return refresh().then(function () { box.scrollIntoView({ behavior: 'smooth', block: 'start' }); });
    }).catch(function (er) { msg(login, 'is-err', errText(er)); }).then(function () { btn.disabled = false; });
  });

  /* Nach erfolgreicher Bestellung Daten neu laden und Felder wieder vorbelegen */
  order && order.addEventListener('submit', function () { setTimeout(function () { if (me) refresh(); }, 1500); });
  if (box) refresh();
})();

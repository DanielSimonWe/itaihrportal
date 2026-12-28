/* Für Anbieter: Basis kostenlos, Premium nach Anzahl der Bereiche, Newsletter-Sponsoring auf Anfrage */
(() => {
  const { $, esc, api, apiUrl, bindForm } = window.ITAI;
  const EN = (document.documentElement.lang || '').startsWith('en');
  const T = EN ? {
    loc: 'en-GB', free: 'Total: <b>free</b>', req: 'Price: <b>on request</b> – we will send you an offer.',
    sum: (t, n, p) => `Total: <b>${t}</b> net plus VAT (${n} months × ${p})`, btnFree: 'List for free', btnReq: 'Send enquiry', btnBuy: 'Order with obligation to pay',
    hintBasis: 'Choose any number of sections – the basic listing is free in all of them.',
    hintTier: (n, c) => n === 6 ? 'All 6 sections are included.' : `Choose exactly ${n} section${n > 1 ? 's' : ''} (${c} selected). The package adjusts automatically when you tick more or fewer sections.`,
    needArea: 'Please choose at least one section.', title: { job: 'Job title', event: 'Title of the training / event', newsletter: 'Headline in the newsletter', def: 'Product or company name' },
    okFree: 'Thank you. We will review your free listing and get back to you by e-mail.',
    okReq: 'Thank you for your enquiry. We will send you an offer for newsletter sponsoring by e-mail.',
    ok: (id, pr) => `Thank you, your order no. ${id} has been received (${pr} net per month). We will review the listing and send you confirmation and invoice by e-mail.`, pay: 'Pay online now',
    P: { invoice: 'Invoice', bank_transfer: 'Prepayment by bank transfer', sepa_debit: 'SEPA direct debit', card: 'Credit card', paypal: 'PayPal', stripe: 'Card and other online methods', apple_pay: 'Apple Pay', google_pay: 'Google Pay', klarna: 'Klarna',
      st: { offen: 'open', ausstehend: 'pending', bezahlt: 'paid', abgebrochen: 'cancelled', fehlgeschlagen: 'failed', storniert: 'voided', erstattet: 'refunded' },
      head: (id, g) => `Order no. ${id} received – amount due ${g} incl. VAT`, status: 'Payment status', invNo: 'Invoice no.', due: 'Due', pdf: 'Invoice (PDF)',
      bankIntro: 'Please transfer the amount to the following account:', holder: 'Account holder', ref: 'Payment reference', qr: 'Scan the EPC QR code with your banking app.',
      invText: d => `Your listing will be activated after review. Please pay the invoice by ${d}.`, preText: 'Your listing will be activated as soon as the payment has been received.',
      sepaText: (d, m) => `The amount will be debited from your account on ${d} at the earliest (mandate reference ${m}). Creditor ID: `,
      go: m => `Continue to ${m}`, goNote: 'The secure payment page opens in a new tab. This page updates automatically.',
      retry: 'Try again', paidOk: 'Thank you, your payment has been received. Your listing will be activated.',
      sample: 'Sample bank details in the prototype – please do not transfer.', test: 'Online payments are currently running in test mode.',
      unavailable: 'Payments are currently not enabled. Premium orders cannot be placed yet.' }
  } : {
    loc: 'de-DE', free: 'Summe: <b>kostenlos</b>', req: 'Preis: <b>auf Anfrage</b> – wir senden Ihnen ein Angebot.',
    sum: (t, n, p) => `Summe: <b>${t}</b> netto zzgl. USt. (${n} Monate × ${p})`, btnFree: 'Kostenlos eintragen', btnReq: 'Anfrage senden', btnBuy: 'Zahlungspflichtig bestellen',
    hintBasis: 'Wählen Sie beliebig viele Bereiche – der Basis-Eintrag ist überall kostenlos.',
    hintTier: (n, c) => n === 6 ? 'Alle 6 Bereiche sind enthalten.' : `Wählen Sie genau ${n} Bereich${n > 1 ? 'e' : ''} (${c} gewählt). Das Paket passt sich automatisch an, wenn Sie mehr oder weniger Bereiche ankreuzen.`,
    needArea: 'Bitte wählen Sie mindestens einen Bereich.', title: { job: 'Stellentitel (m/w/d)', event: 'Titel der Schulung / des Events', newsletter: 'Überschrift im Newsletter', def: 'Produkt- oder Firmenname' },
    okFree: 'Danke. Wir prüfen Ihren kostenlosen Eintrag und melden uns per E-Mail.',
    okReq: 'Danke für Ihre Anfrage. Wir senden Ihnen ein Angebot für das Newsletter-Sponsoring per E-Mail.',
    ok: (id, pr) => `Danke, Ihre Bestellung Nr. ${id} ist eingegangen (${pr} netto pro Monat). Wir prüfen den Eintrag und senden Ihnen Bestätigung und Rechnung per E-Mail.`, pay: 'Jetzt online bezahlen',
    P: { invoice: 'Kauf auf Rechnung', bank_transfer: 'Vorkasse per Überweisung', sepa_debit: 'SEPA-Lastschrift', card: 'Kreditkarte', paypal: 'PayPal', stripe: 'Karte und weitere Online-Zahlarten', apple_pay: 'Apple Pay', google_pay: 'Google Pay', klarna: 'Klarna',
      st: { offen: 'offen', ausstehend: 'ausstehend', bezahlt: 'bezahlt', abgebrochen: 'abgebrochen', fehlgeschlagen: 'fehlgeschlagen', storniert: 'storniert', erstattet: 'erstattet' },
      head: (id, g) => `Bestellung Nr. ${id} eingegangen – Zahlbetrag ${g} inkl. USt.`, status: 'Zahlungsstatus', invNo: 'Rechnungsnr.', due: 'Fällig', pdf: 'Rechnung (PDF)',
      bankIntro: 'Bitte überweisen Sie den Betrag auf folgendes Konto:', holder: 'Kontoinhaber', ref: 'Verwendungszweck', qr: 'GiroCode mit Ihrer Banking-App scannen.',
      invText: d => `Ihr Eintrag wird nach Prüfung freigeschaltet. Bitte begleichen Sie die Rechnung bis ${d}.`, preText: 'Ihr Eintrag wird freigeschaltet, sobald die Zahlung eingegangen ist.',
      sepaText: (d, m) => `Der Betrag wird frühestens am ${d} von Ihrem Konto eingezogen (Mandatsreferenz ${m}). Gläubiger-ID: `,
      go: m => `Weiter zu ${m}`, goNote: 'Die sichere Zahlungsseite öffnet sich in einem neuen Tab. Diese Seite aktualisiert sich automatisch.',
      retry: 'Erneut versuchen', paidOk: 'Danke, Ihre Zahlung ist eingegangen. Ihr Eintrag wird freigeschaltet.',
      sample: 'Muster-Bankverbindung im Prototyp – bitte nicht überweisen.', test: 'Online-Zahlungen laufen derzeit im Testmodus.',
      unavailable: 'Zahlungen sind derzeit nicht freigeschaltet. Premium-Bestellungen sind noch nicht möglich.' }
  };
  const PR = window.ITAI_PRICING;
  // Optional: Stripe Payment Links je Paket eintragen, z. B. { premium_1: 'https://buy.stripe.com/...' }
  const PAY_LINKS = {};
  const sel = $('#pkgSel'), months = $('#monthsField'), form = $('#orderForm'), areaFs = $('#areaFs');
  const boxes = [...form.querySelectorAll('input[name=areas]')];
  const pk = () => PR.packages.find(p => p.id === sel.value) || PR.packages[0];
  const tiers = PR.packages.filter(p => p.section === 'premium').sort((a, b) => a.areas - b.areas);
  const tierFor = c => tiers.find(t => t.areas >= c) || tiers[tiers.length - 1];
  const eur = n => n.toLocaleString(T.loc, { style: 'currency', currency: 'EUR', maximumFractionDigits: 0 });
  const checked = () => boxes.filter(b => b.checked).map(b => b.value);

  const pm = () => (form.querySelector('input[name=payment_method]:checked') || {}).value || '';
  function updPay() {
    const sp = pm() === 'sepa_debit', sf = $('#sepaFields'); if (!sf) return;
    sf.hidden = !sp; sf.querySelectorAll('input').forEach(i => { i.required = sp && !$('#payFs').disabled; });
  }
  function paintMethods(methods) {
    const grid = form.querySelector('.paym-grid'), n = $('#payModeNote');
    form.dataset.payReady = methods.length ? '1' : '0';
    if (grid) {
      grid.innerHTML = methods.map((m, i) => `<label class="paym"><input type="radio" name="payment_method" value="${esc(m.id)}"${i === 0 ? ' checked' : ''}><span class="paym__b"><b>${esc(m.name)}</b><small>${esc(m.desc || '')}</small></span></label>`).join('');
      grid.querySelectorAll('input[name=payment_method]').forEach(r => r.addEventListener('change', updPay));
    }
    if (n) {
      if (!methods.length) { n.textContent = T.P.unavailable; n.hidden = false; }
      else if (methods.some(x => x.mode !== 'live')) { n.textContent = T.P.test; n.hidden = false; }
      else n.hidden = true;
    }
    updPay();
  }
  let ru = form.querySelector('[name=return_url]');
  if (!ru) { ru = document.createElement('input'); ru.type = 'hidden'; ru.name = 'return_url'; form.appendChild(ru); }
  ru.value = location.href.split('#')[0].split('?')[0];
  paintMethods([]);
  if (ITAI.hasApi) api('/api/payments/methods').then(r => paintMethods(r.methods || [])).catch(() => paintMethods([]));

  function update() {
    const p = pk(), prem = p.section === 'premium', nl = p.section === 'newsletter', a = checked();
    months.hidden = !prem;
    const mi = months.querySelector('input'); mi.min = 3; if (+mi.value < 3) mi.value = 3;
    areaFs.hidden = nl;
    if (p.areas === 6) boxes.forEach(b => { b.checked = true; });
    $('#areaHint').textContent = prem ? T.hintTier(p.areas, a.length) : T.hintBasis;
    const sec = nl ? 'newsletter' : a.includes('jobs') ? 'job' : (a.includes('events') || a.includes('schulungen')) ? 'event' : '';
    form.querySelectorAll('[data-for]').forEach(el => { el.hidden = !(el.dataset.for === 'job' ? a.includes('jobs') && !nl : el.dataset.for === 'event' ? (a.includes('events') || a.includes('schulungen')) && !nl : false); });
    const pf = $('#payFs'); if (pf) { pf.hidden = !prem; pf.disabled = !prem; updPay(); }
    $('#urlInput').required = p.id !== 'basis';
    $('#titleLabel').textContent = T.title[sec] || T.title.def;
    $('#pkgInfo').textContent = p.short + (p.min ? ' ' + p.min + '.' : '');
    const n = Math.max(+mi.value || 3, 3);
    $('#orderSum').innerHTML = nl ? T.req : p.price === 0 ? T.free : T.sum(eur(p.price * n), n, eur(p.price));
    const submit = form.querySelector('[type=submit]');
    submit.textContent = nl ? T.btnReq : p.price === 0 ? T.btnFree : T.btnBuy;
    submit.disabled = prem && form.dataset.payReady === '0';
    document.querySelectorAll('.pkg').forEach(c => c.classList.toggle('is-picked', c.dataset.pkg === p.id));
  }
  sel.addEventListener('change', update); months.addEventListener('input', update);
  boxes.forEach(b => b.addEventListener('change', () => {
    const p = pk();
    if (p.section === 'premium') { const c = checked().length; if (c) sel.value = tierFor(c).id; else if (p.areas === 6) { sel.value = tiers[0].id; } }
    update();
  }));
  document.addEventListener('click', e => {
    const b = e.target.closest('[data-pick]'); if (!b) return;
    sel.value = b.dataset.pick; const p = pk();
    if (p.section === 'premium' && p.areas < 6 && checked().length > p.areas) boxes.forEach(x => { x.checked = false; });
    update();
  });
  const q = new URLSearchParams(location.search).get('paket'); if (q && PR.packages.some(p => p.id === q)) sel.value = q;
  form.querySelector('[name=company]').addEventListener('input', e => { $('#listCompany').value = e.target.value; });
  form.addEventListener('submit', e => {
    const p = pk(), c = checked().length;
    if (p.section !== 'newsletter' && !c) { e.preventDefault(); e.stopImmediatePropagation(); $('#areaHint').textContent = T.needArea; areaFs.scrollIntoView({ block: 'center' }); return; }
    if (p.section === 'premium' && p.areas < 6 && c !== p.areas) sel.value = tierFor(c).id;
    if (p.section === 'premium' && form.dataset.payReady === '0') {
      e.preventDefault(); e.stopImmediatePropagation();
      const n = $('#payModeNote'); if (n) { n.textContent = T.P.unavailable; n.hidden = false; }
    }
  }, true);
  update();

  const box = $('#payBox'); let poll = null;
  const eur2 = n => (+n).toLocaleString(T.loc, { style: 'currency', currency: 'EUR' });
  const dt = d => d ? new Date(d + 'T12:00:00').toLocaleDateString(T.loc) : '';
  function renderPay(r, pay) {
    const P = T.P, nm = P[pay.method] || pay.method, inv = pay.invoice;
    const stc = pay.status === 'bezahlt' ? 'is-paid' : (['abgebrochen', 'fehlgeschlagen', 'storniert'].includes(pay.status) ? 'is-bad' : '');
    let h = `<h3>${esc(P.head(r.id, eur2(r.gross)))}</h3><p class="paybox__meta"><span>${esc(nm)}</span><span class="pstat ${stc}">${esc(P.status)}: ${esc(P.st[pay.status] || pay.status)}</span>`
      + (inv && inv.number ? `<span>${esc(P.invNo)} ${esc(inv.number)}</span>` : '') + `</p>`;
    if (pay.status === 'bezahlt') h += `<p class="paybox__ok">${esc(P.paidOk)}</p>`;
    else if (pay.method === 'invoice' || pay.method === 'bank_transfer') {
      const b = pay.bank || {};
      h += `<p>${esc(pay.method === 'invoice' ? P.invText(dt(inv && inv.due)) : P.preText)}</p><div class="paybank"><dl>
        <dt>${esc(P.holder)}</dt><dd>${esc(b.holder || '')}</dd><dt>IBAN</dt><dd>${esc(b.iban || '')}</dd><dt>BIC</dt><dd>${esc(b.bic || '')}</dd>
        <dt>${esc(P.ref)}</dt><dd><b>${esc(pay.reference || '')}</b></dd></dl>`
        + (pay.qr ? `<figure><img src="${esc(pay.qr)}" width="150" height="150" alt="GiroCode"><figcaption>${esc(P.qr)}</figcaption></figure>` : '') + `</div>`
        + (b.sample ? `<p class="paybox__warn">${esc(P.sample)}</p>` : '');
    } else if (pay.method === 'sepa_debit') {
      const sp = pay.sepa || {};
      h += `<p>${esc(P.sepaText(dt(sp.collection_date), sp.mandate_ref || ''))}${esc(sp.creditor_id || '')}</p>`;
    } else if (pay.checkout_url && pay.status !== 'bezahlt') {
      h += `<p><a class="btn btn--primary" href="${esc(pay.checkout_url)}" target="_blank" rel="noopener">${esc(P.go(nm))}</a></p><p class="small muted">${esc(P.goNote)}</p>`;
    }
    if (['abgebrochen', 'fehlgeschlagen'].includes(pay.status)) h += `<p><button class="btn btn--ghost" type="button" data-retry>${esc(P.retry)}</button></p>`;
    if (inv && inv.url) h += `<p><button class="link-btn" type="button" data-pdf="${esc(inv.url)}">${esc(P.pdf)}</button>${inv.due && pay.status !== 'bezahlt' ? ' · ' + esc(P.due) + ' ' + esc(dt(inv.due)) : ''}</p>`;
    box.innerHTML = h; box.hidden = false; box._r = r; box._pay = pay;
    clearInterval(poll);
    if (pay.checkout_url && pay.status === 'ausstehend') poll = setInterval(refresh, 3000);
  }
  async function refresh() {
    const pay = box._pay; if (!pay) return;
    try { const n = await api(`/api/payments/${pay.id}?t=${encodeURIComponent(pay.token)}`); renderPay(box._r, Object.assign({}, pay, n)); } catch (e) { /* weiter versuchen */ }
  }
  box && box.addEventListener('click', async e => {
    const pdf = e.target.closest('[data-pdf]'), rt = e.target.closest('[data-retry]'), pay = box._pay;
    if (pdf) {
      try {
        const res = await fetch(apiUrl(pdf.dataset.pdf));
        if (!res.ok) throw new Error(EN ? 'Invoice not available' : 'Rechnung nicht verfügbar');
        const blob = await res.blob();
        const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = 'rechnung.pdf'; a.click();
        setTimeout(() => URL.revokeObjectURL(a.href), 2000);
      } catch (err) { alert(err.message); }
      return;
    }
    if (!pay || !rt) return;
    e.target.disabled = true;
    try {
      const n = await api(`/api/payments/${pay.id}/retry`, { t: pay.token });
      renderPay(box._r, Object.assign({}, pay, n));
    } catch (err) { e.target.disabled = false; alert(err.message); }
  });

  bindForm(form, r => {
    const p = pk(), pay = PAY_LINKS[p.id];
    const m = form.querySelector('.form-msg');
    if (box) { box.hidden = true; clearInterval(poll); }
    if (r && r.payment && box) {
      m.textContent = '';
      renderPay(r, r.payment);
      box.scrollIntoView({ behavior: 'smooth', block: 'start' });
      setTimeout(update, 0);
      return null;
    }
    m.innerHTML = p.section === 'newsletter' ? T.okReq : p.price === 0 ? T.okFree
      : T.ok(esc(r.id), eur(p.price)) + (pay ? ` <a class="btn btn--primary" href="${esc(pay)}" target="_blank" rel="noopener">${T.pay}</a>` : '');
    setTimeout(update, 0);
    return null;
  });

  // Rückkehr von Stripe/PayPal (?zahlung=ID&t=TOKEN)
  const qs = new URLSearchParams(location.search);
  if (box && ITAI.hasApi && qs.get('zahlung') && qs.get('t')) {
    api(`/api/payments/${qs.get('zahlung')}?t=${encodeURIComponent(qs.get('t'))}`).then(n => {
      renderPay({ id: n.order_id, gross: n.amount }, Object.assign({ id: qs.get('zahlung'), token: qs.get('t') }, n));
      box.scrollIntoView({ block: 'start' });
    }).catch(() => {});
  }

  if (ITAI.hasApi) {
    api('/api/stats/public').then(s => {
      if (s && s.pageviews_30d > 500 && $('#liveStats')) $('#liveStats').textContent = EN
        ? `${s.pageviews_30d.toLocaleString('en-GB')} page views in the last 30 days · ${s.subscribers.toLocaleString('en-GB')} confirmed newsletter subscribers.`
        : `${s.pageviews_30d.toLocaleString('de-DE')} Seitenaufrufe in den letzten 30 Tagen · ${s.subscribers.toLocaleString('de-DE')} bestätigte Newsletter-Abonnenten.`;
    }).catch(() => {});
  }
})();

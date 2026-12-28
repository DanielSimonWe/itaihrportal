/* Newsletter: Bestätigung (Double-Opt-in) und Abmeldung über Link-Parameter */
(() => {
  const { api, esc } = window.ITAI;
  const p = new URLSearchParams(location.search), box = document.getElementById('nlConfirm');
  const tok = p.get('bestaetigen'), un = p.get('abmelden');
  if (!tok && !un) return;
  box.hidden = false; box.textContent = 'Einen Moment …';
  api(`/api/newsletter/${tok ? 'confirm' : 'unsubscribe'}?token=${encodeURIComponent(tok || un)}`)
    .then(() => { box.className = 'confirm is-ok'; box.textContent = tok ? 'Danke, Ihre Anmeldung ist bestätigt. Die nächste Ausgabe kommt in Ihr Postfach.' : 'Sie wurden vom Newsletter abgemeldet.'; })
    .catch(e => { box.className = 'confirm is-err'; box.textContent = e.message === 'offline' ? 'Die Bestätigung ist gerade nicht möglich. Bitte versuchen Sie es später erneut.' : e.message; });
})();

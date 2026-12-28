/* Newsletter: confirmation (double opt-in) and unsubscribe via link parameters */
(() => {
  const { api, esc } = window.ITAI;
  const p = new URLSearchParams(location.search), box = document.getElementById('nlConfirm');
  const tok = p.get('bestaetigen'), un = p.get('abmelden');
  if (!tok && !un) return;
  box.hidden = false; box.textContent = 'One moment …';
  api(`/api/newsletter/${tok ? 'confirm' : 'unsubscribe'}?token=${encodeURIComponent(tok || un)}`)
    .then(() => { box.className = 'confirm is-ok'; box.textContent = tok ? 'Thank you, your subscription is confirmed. The next issue will arrive in your inbox.' : 'You have been unsubscribed from the newsletter.'; })
    .catch(e => { box.className = 'confirm is-err'; box.textContent = e.message === 'offline' ? 'Confirmation is currently not possible. Please try again later.' : e.message; });
})();

/* Teilen-Buttons für LinkedIn, XING, E-Mail und Link kopieren */
(() => {
  document.querySelectorAll('[data-share]').forEach(box => {
    const url = location.href.split('#')[0], t = box.dataset.title, u = encodeURIComponent(url), tt = encodeURIComponent(t);
    const map = { linkedin: `https://www.linkedin.com/sharing/share-offsite/?url=${u}`, xing: `https://www.xing.com/spi/shares/new?url=${u}`, mail: `mailto:?subject=${tt}&body=${tt}%0A${u}` };
    box.querySelectorAll('[data-net]').forEach(a => {
      if (map[a.dataset.net]) a.href = map[a.dataset.net];
      if (a.dataset.net === 'copy') a.addEventListener('click', async () => {
        try { await navigator.clipboard.writeText(url); a.textContent = 'Kopiert'; } catch { a.textContent = url; }
        setTimeout(() => a.textContent = 'Link kopieren', 2500);
      });
    });
  });
})();

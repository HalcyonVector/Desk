// Runs before the page: talks to Desk.exe, and sends the page's outside requests through it.
(() => {
  const host = window.chrome?.webview;
  const waiting = new Map();
  host?.addEventListener('message', ({ data }) => {
    for (const done of waiting.get(data.type) || []) done(data.value);
    waiting.delete(data.type);
    if (data.type === 'opencalendar') window.desk.openCalendar?.();
  });
  window.desk = {
    send: (type, value) => host?.postMessage({ type, value }),
    ask: (type, reply, value) => new Promise((resolve, reject) => {
      if (!host) return reject(new Error('Desk.exe is not running'));
      waiting.set(reply, [...(waiting.get(reply) || []), resolve]);
      host.postMessage({ type, value });
    }),
  };
  const real = window.fetch.bind(window);
  window.fetch = async (input, init = {}) => {
    const url = new URL(typeof input === 'string' || input instanceof URL ? input : input.url, location.href);
    if (url.origin === location.origin || !/^https?:$/.test(url.protocol)) return real(input, init);
    const r = await real('/__fetch?u=' + encodeURIComponent(url.href), { headers: { 'X-Desk': '1' }, signal: init.signal });
    Object.defineProperty(r, 'url', { value: r.headers.get('X-Final-Url') || url.href });
    return r;
  };
})();
// Desk fills the whole screen only when the taskbar hides itself, so then leave room for it to slide in.
{
  const room = () => document.documentElement.classList.toggle('taskbar-over', innerHeight >= screen.height - 4);
  room();
  addEventListener('resize', room);
}

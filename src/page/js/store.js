// Saved data lives in IndexedDB: app icons would overflow localStorage's 5 MB.
const open = new Promise((resolve, reject) => {
  const q = indexedDB.open('desk', 1);
  q.onupgradeneeded = () => q.result.createObjectStore('kv');
  q.onsuccess = () => resolve(q.result);
  q.onerror = () => reject(q.error);
});
async function run(mode, work) {
  const db = await open;
  return new Promise((resolve, reject) => {
    const t = db.transaction('kv', mode);
    const out = work(t.objectStore('kv'));
    t.oncomplete = () => resolve(out);
    t.onerror = t.onabort = () => reject(t.error);
  });
}
export const get = (keys) =>
  run('readonly', (s) => {
    const out = {};
    for (const k of [].concat(keys)) {
      const q = s.get(k);
      q.onsuccess = () => {
        if (q.result !== undefined) out[k] = q.result;
      };
    }
    return out;
  });
export const set = (obj) =>
  run('readwrite', (s) => {
    for (const [k, v] of Object.entries(obj)) s.put(JSON.parse(JSON.stringify(v)), k);
  });
export const remove = (keys) =>
  run('readwrite', (s) => {
    for (const k of [].concat(keys)) s.delete(k);
  });
export const clear = () =>
  run('readwrite', (s) => {
    s.clear();
  });
export const getAll = () =>
  run('readonly', (s) => {
    const out = {};
    s.openCursor().onsuccess = (e) => {
      const c = e.target.result;
      if (c) {
        out[c.key] = c.value;
        c.continue();
      }
    };
    return out;
  });
export function onChange() {
  /* one page, so nothing else can change the data */
}

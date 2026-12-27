// A folder and a link for each class, kept once per subject: { "ds": { folder: "D:\\Notes\\DS", link: "https://..." } }
import { openOutside } from './laptop.js';

const idOf = (name) => name.trim().toLowerCase();
export const spotOf = (name) => {
  const s = window.desk.shortcuts()[idOf(name)];
  return s && (s.folder || s.link) ? s : null;
};
export function setSpot(name, kind, value) {
  const all = window.desk.shortcuts(),
    s = { ...all[idOf(name)], [kind]: value };
  if (!value) delete s[kind];
  if (s.folder || s.link) all[idOf(name)] = s;
  else delete all[idOf(name)];
}
export const folderName = (path) =>
  path
    .replace(/[\\/]+$/, '')
    .split(/[\\/]/)
    .pop();
export const hostOf = (link) => {
  try {
    return new URL(link).hostname.replace(/^www\./, '');
  } catch {
    return link;
  }
};
export const saySpot = (s, kind) =>
  [kind !== 'link' && s.folder && folderName(s.folder), kind !== 'folder' && s.link && hostOf(s.link)]
    .filter(Boolean)
    .join(' and ');

// "teams.microsoft.com/l/..." becomes a full web address. Anything that is not one gives null.
export function readLink(text) {
  const t = text.trim();
  if (!t || /\s/.test(t)) return null;
  try {
    const u = new URL(/^[a-z][a-z\d+.-]*:/i.test(t) && !/^[^/:]+\.[^/:]+:\d/.test(t) ? t : `https://${t}`);
    return /^https?:$/.test(u.protocol) && /\.[a-z\d-]{2,}$/i.test(u.hostname) ? u.href : null;
  } catch {
    return null;
  }
}

// Opens what a class has, or only its 'folder' or 'link'. Gives '' or what went wrong.
export async function openClass(name, kind) {
  const s = spotOf(name);
  if (!s) return `${name} has no folder or link yet`;
  if (s.link && kind !== 'folder') openOutside(s.link);
  if (!s.folder || kind === 'link') return '';
  const ok = await window.desk.ask('openfolder', 'openfolder', s.folder).catch(() => false);
  return ok ? '' : `The folder “${folderName(s.folder)}” was moved or deleted`;
}

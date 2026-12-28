// What a search in Start finds: apps, Windows' settings pages and recent files, then places to look further.
const SETTINGS = [
  ['Wi-Fi', 'network-wifi', 'internet network wireless'],
  ['Bluetooth and devices', 'bluetooth', 'headphones mouse pair'],
  ['Display', 'display', 'screen resolution brightness scale monitor'],
  ['Night light', 'nightlight', 'blue light warm screen'],
  ['Sound', 'sound', 'volume speaker microphone audio output'],
  ['Notifications', 'notifications', 'do not disturb alerts'],
  ['Power and battery', 'powersleep', 'sleep energy saver'],
  ['Storage', 'storagesense', 'disk space clean'],
  ['Installed apps', 'appsfeatures', 'uninstall remove programs'],
  ['Default apps', 'defaultapps', 'browser open with'],
  ['Startup apps', 'startupapps', 'boot sign in'],
  ['Windows Update', 'windowsupdate', 'updates'],
  ['Background', 'personalization-background', 'wallpaper'],
  ['Colours', 'colors', 'colors dark mode accent theme'],
  ['Lock screen', 'lockscreen', ''],
  ['Taskbar', 'taskbar', ''],
  ['Date and time', 'dateandtime', 'clock time zone'],
  ['Language and region', 'regionlanguage', 'keyboard'],
  ['Typing', 'typing', 'keyboard autocorrect'],
  ['Mouse', 'mousetouchpad', 'pointer cursor'],
  ['Touchpad', 'devices-touchpad', 'gestures'],
  ['Printers and scanners', 'printers', 'print scan'],
  ['Mobile hotspot', 'network-mobilehotspot', 'share internet tethering'],
  ['VPN', 'network-vpn', ''],
  ['Aeroplane mode', 'network-airplanemode', 'airplane flight'],
  ['Sign-in options', 'signinoptions', 'password pin fingerprint face'],
  ['Location', 'privacy-location', 'privacy'],
  ['Camera privacy', 'privacy-webcam', 'webcam permission'],
  ['Microphone privacy', 'privacy-microphone', 'permission'],
  ['Accessibility', 'easeofaccess', 'text size magnifier'],
  ['About this laptop', 'about', 'specs name processor ram version'],
];

const plain = (text) => text.toLowerCase().normalize('NFD').replace(/\p{M}/gu, '');

// 3 for a name that starts with it, 2 for a word in it that does or its first letters, 1 for anywhere inside, 0 for no.
export function fits(name, text) {
  const all = plain(name);
  const wanted = plain(text);
  if (all.startsWith(wanted)) return 3;
  const words = all.split(/[^\p{L}\p{N}+]+/u).filter(Boolean);
  if (
    words.some((word) => word.startsWith(wanted)) ||
    words
      .map((word) => word[0])
      .join('')
      .startsWith(wanted)
  )
    return 2;
  return wanted.length > 1 && all.includes(wanted) ? 1 : 0;
}

function best(list, most, score) {
  return list
    .map((item) => ({ item, score: score(item) }))
    .filter((one) => one.score)
    .sort((a, b) => b.score - a.score || a.item.name.length - b.item.name.length)
    .slice(0, most)
    .map((one) => one.item);
}

const settings = SETTINGS.map(([name, page, words]) => ({
  kind: 'setting',
  name,
  note: 'Windows settings',
  address: 'ms-settings:' + page,
  words: words.split(' '),
}));

export function find(text, { apps, recent }) {
  return [
    ...best(apps, 6, (app) => fits(app.name, text)).map((app) => ({ ...app, kind: 'app', note: 'App' })),
    ...best(
      settings,
      3,
      (page) =>
        fits(page.name, text) || Number(text.length > 2 && page.words.some((word) => word.startsWith(plain(text)))),
    ),
    ...best(recent, 3, (file) => fits(file.name, text)).map((file) => ({
      ...file,
      kind: 'file',
      note: file.place || 'Recent file',
    })),
    { kind: 'files', name: `Search files for "${text}"`, note: 'File Explorer', text },
    { kind: 'web', name: `Search the web for "${text}"`, note: 'Your browser', text },
  ];
}

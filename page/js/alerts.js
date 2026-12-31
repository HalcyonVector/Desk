// Settings, Alerts: a switch for each thing about the laptop that Desk tells you about. Desk.exe does the looking.
const icon =
  '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 8h13.500v8H4zM20 11v2M8 11v2"/></svg>';

const KINDS = [
  [
    'battery',
    'Low battery',
    'At 20, 10 and 5 percent. The last two come with a sound, and show over films and games too',
  ],
  ['full', 'Battery is full', 'When it reaches 100 percent while plugged in'],
  [
    'devices',
    'Bluetooth devices running low',
    'Connected headphones, mice and others that report their battery, from 20 percent',
  ],
  ['internet', 'Internet lost, and back', 'After half a minute without it. Not when you switch Wi-Fi off yourself'],
  ['storage', 'Storage almost full', 'When a drive has less than 10 GB left, once a week at most'],
  ['restart', 'Windows wants to restart', 'When an update is waiting for it, every three days at most'],
];

let off = [];

export function alertSettings(refresh) {
  const ask = async (change) => {
    ({ off } = await window.desk.ask('alerts', 'alerts', change).catch(() => ({ off })));
    if (change) refresh();
  };
  ask(null); // the settings are still being put together here, so there is nothing to refresh yet

  return {
    id: 'alerts',
    title: 'Alerts',
    icon,
    summary: () => {
      const on = KINDS.filter(([kind]) => !off.includes(kind)).length;
      if (on === KINDS.length) return 'Battery, internet, storage and more';
      return on ? `${on} of ${KINDS.length} on` : 'Alerts are off';
    },
    items: [
      ...KINDS.map(([kind, label, hint]) => ({
        type: 'toggle',
        label,
        hint,
        get: () => !off.includes(kind),
        set: (on) => ask({ kind, on: !!on }),
      })),
      {
        type: 'buttons',
        label: 'See what one looks like',
        buttons: [{ label: 'Show an example', onClick: () => window.desk.send('tryalert') }],
      },
    ],
  };
}

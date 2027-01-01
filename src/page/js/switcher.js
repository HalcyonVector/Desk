// Desk's own Alt+Tab and Windows+Tab. Desk.exe draws them; the page only has their setting.
export function startSwitcher({ available, changed }) {
  let on = true;

  window.chrome?.webview?.addEventListener('message', ({ data }) => {
    if (data.type !== 'switcherstate') return;
    on = data.value;
    changed();
  });
  window.desk.send('switcher?');

  return {
    setting: {
      type: 'toggle',
      label: 'Alt+Tab and Windows+Tab in the style of Desk',
      hint: 'Live pictures of your open windows. Turned off, the Windows ones come back',
      when: available,
      get: () => on,
      set: (value) => window.desk.send('switcheron', !!value),
    },
  };
}

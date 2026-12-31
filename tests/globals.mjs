// The few browser things that the page's modules touch while they load.
globalThis.matchMedia = () => ({ matches: false });
globalThis.MutationObserver = class {
  observe() {}
};
globalThis.document = { body: {} };

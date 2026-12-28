// The dock is a window of its own that lies over the bottom of the page, so nothing may open down there.
const root = document.documentElement;

export const bottomEdge = () => innerHeight - parseFloat(getComputedStyle(root).getPropertyValue('--dock-room'));

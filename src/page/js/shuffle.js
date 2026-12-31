// Changing mode deals the widgets like cards: the old ones gather in a pile, which waits there until the next picture
// has loaded, and the new ones are dealt from it.
const still = matchMedia('(prefers-reduced-motion: reduce)');
const GATHER = 240;
const DEAL = 380;

const cardsIn = (layer) =>
  [...layer.querySelectorAll('.widget')].filter(
    (card) => card.offsetWidth && !layer.classList.contains('hidden-widgets'),
  );

// How far a card is from the pile, which lies under the clock, and how it is turned there.
function piled(card, index) {
  const place = card.getBoundingClientRect();
  const x = innerWidth / 2 - place.left - place.width / 2;
  const y = innerHeight * 0.6 - place.top - place.height / 2;
  return `translate(${x}px, ${y}px) rotate(${((index % 5) - 2) * 5}deg) scale(0.6)`;
}

export async function gather(layer) {
  if (still.matches) return;
  const moves = cardsIn(layer).map((card, index) =>
    card.animate([{ transform: 'none' }, { transform: piled(card, index) }], {
      duration: GATHER,
      delay: index * 14,
      easing: 'cubic-bezier(.5, 0, .75, .4)',
      fill: 'both',
    }),
  );
  await Promise.all(moves.map((move) => move.finished.catch(() => {})));
}

export function deal(layer) {
  if (still.matches) return;
  cardsIn(layer).forEach((card, index) =>
    card.animate([{ transform: piled(card, index) }, { transform: 'none' }], {
      duration: DEAL,
      delay: index * 36,
      easing: 'cubic-bezier(.2, .9, .25, 1.1)',
      fill: 'backwards',
    }),
  );
}

// Reads the next picture while the cards gather, so the pile waits less.
export function warm(...pictures) {
  for (const picture of pictures.filter(Boolean)) {
    const image = new Image();
    image.src = picture;
    image.decode().catch(() => {}); // only a head start: the wallpaper loads the usual way after this
  }
}

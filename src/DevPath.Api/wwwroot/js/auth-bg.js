// Theme-reactive magnetic particle-dash field for DAYRO Academy Auth Screen
// Restrained architectural palette · Lightweight Canvas 2D · Auto-pauses when signed in

const THEME_PALETTES = {
  midnight: {
    baseDot: [140, 144, 152],
    baseAlpha: 0.2,
    colors: [
      [91, 156, 246],   // Steel Cobalt
      [148, 163, 184],  // Slate Silver
      [116, 169, 216]   // Cool Blue
    ],
    maxAlpha: 0.62
  },
  daylight: {
    baseDot: [98, 96, 91],
    baseAlpha: 0.18,
    colors: [
      [29, 78, 216],    // Editorial Cobalt
      [20, 20, 19],     // Deep Ink
      [71, 85, 105]     // Slate
    ],
    maxAlpha: 0.54
  },
  emerald: {
    baseDot: [132, 159, 147],
    baseAlpha: 0.2,
    colors: [
      [52, 211, 153],   // Emerald
      [45, 212, 191],   // Teal
      [148, 197, 177]   // Sage
    ],
    maxAlpha: 0.6
  },
  nord: {
    baseDot: [147, 160, 180],
    baseAlpha: 0.2,
    colors: [
      [116, 169, 216],  // Frost Blue
      [136, 192, 208],  // Ice Cyan
      [165, 180, 202]   // Steel Mist
    ],
    maxAlpha: 0.6
  },
  sunset: {
    baseDot: [163, 150, 138],
    baseAlpha: 0.2,
    colors: [
      [217, 151, 62],   // Warm Ochre
      [196, 130, 43],   // Amber Bronze
      [214, 186, 154]   // Sandstone
    ],
    maxAlpha: 0.6
  }
};

let rafId = null;
let activeTheme = 'midnight';
let cleanupListeners = null;
let currentParticles = [];
let width = 0;
let height = 0;
let dpr = 1;

const pointer = {
  targetX: 0,
  targetY: 0,
  x: 0,
  y: 0,
  hasInteracted: false,
  inside: false
};

function lerp(a, b, t) {
  return a + (b - a) * t;
}

function samplePalette(palette, normAngle) {
  const c = palette.colors;
  const scaled = (((normAngle % 1) + 1) % 1) * c.length;
  const idx = Math.floor(scaled);
  const next = (idx + 1) % c.length;
  const frac = scaled - idx;
  return [
    Math.round(lerp(c[idx][0], c[next][0], frac)),
    Math.round(lerp(c[idx][1], c[next][1], frac)),
    Math.round(lerp(c[idx][2], c[next][2], frac))
  ];
}

function buildParticles(w, h) {
  const spacing = w < 640 ? 34 : 38;
  const cols = Math.ceil(w / spacing) + 1;
  const rows = Math.ceil(h / spacing) + 1;
  const list = [];

  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) {
      const seed = Math.sin((r * 127.1 + c * 311.7)) * 43758.5453;
      const frac1 = seed - Math.floor(seed);
      const seed2 = Math.sin((r * 269.5 + c * 183.3)) * 28461.2317;
      const frac2 = seed2 - Math.floor(seed2);

      const ox = c * spacing + (frac1 - 0.5) * spacing * 0.6;
      const oy = r * spacing + (frac2 - 0.5) * spacing * 0.6;
      list.push({
        ox,
        oy,
        phase: frac1 * Math.PI * 2,
        sizeBias: 0.85 + frac2 * 0.35
      });
    }
  }
  return list;
}

export function setAuthCanvasTheme(themeId) {
  activeTheme = THEME_PALETTES[themeId] ? themeId : 'midnight';
}

export function stopAuthCanvas() {
  if (rafId !== null) {
    cancelAnimationFrame(rafId);
    rafId = null;
  }
  if (cleanupListeners) {
    cleanupListeners();
    cleanupListeners = null;
  }
}

export function startAuthCanvas(themeId = 'midnight') {
  stopAuthCanvas();
  setAuthCanvasTheme(themeId);

  const canvas = document.getElementById('auth-particle-canvas');
  const host = document.getElementById('auth-screen');
  if (!canvas || !host) return;
  const ctx = canvas.getContext('2d');
  if (!ctx) return;

  const reducedMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;

  const resize = () => {
    const rect = host.getBoundingClientRect();
    width = Math.max(rect.width, window.innerWidth);
    height = Math.max(rect.height, window.innerHeight);
    dpr = Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = Math.floor(width * dpr);
    canvas.height = Math.floor(height * dpr);
    canvas.style.width = `${width}px`;
    canvas.style.height = `${height}px`;
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    currentParticles = buildParticles(width, height);

    if (!pointer.hasInteracted) {
      pointer.x = pointer.targetX = width * 0.72;
      pointer.y = pointer.targetY = height * 0.45;
    }
  };

  resize();

  const onPointerMove = (e) => {
    const rect = host.getBoundingClientRect();
    pointer.targetX = e.clientX - rect.left;
    pointer.targetY = e.clientY - rect.top;
    pointer.hasInteracted = true;
    pointer.inside = true;
  };

  const onPointerLeave = () => {
    pointer.inside = false;
  };

  const onTouchMove = (e) => {
    if (!e.touches || e.touches.length === 0) return;
    const rect = host.getBoundingClientRect();
    pointer.targetX = e.touches[0].clientX - rect.left;
    pointer.targetY = e.touches[0].clientY - rect.top;
    pointer.hasInteracted = true;
    pointer.inside = true;
  };

  window.addEventListener('resize', resize);
  host.addEventListener('pointermove', onPointerMove, { passive: true });
  host.addEventListener('pointerleave', onPointerLeave, { passive: true });
  host.addEventListener('touchmove', onTouchMove, { passive: true });

  cleanupListeners = () => {
    window.removeEventListener('resize', resize);
    host.removeEventListener('pointermove', onPointerMove);
    host.removeEventListener('pointerleave', onPointerLeave);
    host.removeEventListener('touchmove', onTouchMove);
  };

  const renderFrame = (timeMs) => {
    const t = timeMs * 0.001;
    const palette = THEME_PALETTES[activeTheme] || THEME_PALETTES.midnight;

    if (!pointer.inside && !reducedMotion) {
      const idleX = width * 0.5 + Math.cos(t * 0.3) * Math.min(width * 0.24, 240);
      const idleY = height * 0.5 + Math.sin(t * 0.22) * Math.min(height * 0.2, 150);
      pointer.targetX = lerp(pointer.targetX, idleX, 0.025);
      pointer.targetY = lerp(pointer.targetY, idleY, 0.025);
    }

    pointer.x = lerp(pointer.x, pointer.targetX, 0.09);
    pointer.y = lerp(pointer.y, pointer.targetY, 0.09);

    ctx.clearRect(0, 0, width, height);

    const maxRadius = Math.min(Math.max(width, height) * 0.34, 330);
    const innerCalmRadius = 46;
    const [br, bg, bb] = palette.baseDot;

    for (let i = 0; i < currentParticles.length; i++) {
      const p = currentParticles[i];
      const dx = p.ox - pointer.x;
      const dy = p.oy - pointer.y;
      const dist = Math.hypot(dx, dy);

      if (dist >= maxRadius || reducedMotion) {
        ctx.fillStyle = `rgba(${br}, ${bg}, ${bb}, ${palette.baseAlpha})`;
        ctx.beginPath();
        ctx.arc(p.ox, p.oy, 1.0 * p.sizeBias, 0, Math.PI * 2);
        ctx.fill();
        continue;
      }

      const norm = dist / maxRadius;
      const outerFade = Math.pow(1 - norm, 1.55);
      const centerCalm = dist < innerCalmRadius ? (dist / innerCalmRadius) : 1;
      const wave = 0.88 + 0.12 * Math.sin(dist * 0.032 - t * 2.0 + p.phase);
      const intensity = Math.max(0, Math.min(1, outerFade * (0.35 + 0.65 * centerCalm) * wave));

      const angle = Math.atan2(dy, dx);
      const push = intensity * 11;
      const px = p.ox + Math.cos(angle) * push;
      const py = p.oy + Math.sin(angle) * push;

      const colorShift = (angle / (Math.PI * 2)) + 0.5 + t * 0.035;
      const [tr, tg, tb] = samplePalette(palette, colorShift);
      const r = Math.round(lerp(br, tr, intensity));
      const g = Math.round(lerp(bg, tg, intensity));
      const b = Math.round(lerp(bb, tb, intensity));
      const alpha = lerp(palette.baseAlpha, palette.maxAlpha, intensity);

      const dashLen = (1.7 + intensity * 6.4) * p.sizeBias;
      const half = dashLen * 0.5;
      const cos = Math.cos(angle);
      const sin = Math.sin(angle);

      ctx.strokeStyle = `rgba(${r}, ${g}, ${b}, ${alpha.toFixed(3)})`;
      ctx.lineWidth = (1.3 + intensity * 0.8) * p.sizeBias;
      ctx.lineCap = 'round';
      ctx.beginPath();
      ctx.moveTo(px - cos * half, py - sin * half);
      ctx.lineTo(px + cos * half, py + sin * half);
      ctx.stroke();
    }

    if (!reducedMotion) {
      rafId = requestAnimationFrame(renderFrame);
    }
  };

  rafId = requestAnimationFrame(renderFrame);
}

import { api } from './api.js?v=9';
import { THEMES, normalizeThemeId, esc, toast, openModal, closeModal, formatMinutes, renderSkeletons, bindCopyButtons } from './utils.js?v=9';
import { renderHome, renderProgressHub } from './views/dashboard.js?v=9';
import { renderCatalogHub, renderLearnClassroom } from './views/curriculum.js?v=9';
import { renderPracticeHub } from './views/assessments.js?v=9';
import { renderSettings } from './views/productivity.js?v=9';
import { startAuthCanvas, stopAuthCanvas, setAuthCanvasTheme } from './auth-bg.js?v=9';

const state = {
  user: null,
  currentRoute: 'home',
  routeParams: {},
  activeSession: null,
  timerInterval: null,
  theme: 'midnight'
};

// Map both clean 5-hub routes AND legacy route hashes seamlessly
const ROUTE_ALIASES = {
  home: { hub: 'home', title: 'Home' },
  dashboard: { hub: 'home', title: 'Home' },
  learn: { hub: 'learn', title: 'Learn' },
  curriculum: { hub: 'learn', title: 'Learn' },
  catalog: { hub: 'catalog', title: 'Catalog' },
  'learning-paths': { hub: 'catalog', title: 'Catalog', defaultTab: 'paths' },
  courses: { hub: 'catalog', title: 'Catalog', defaultTab: 'courses' },
  practice: { hub: 'practice', title: 'Practice' },
  assessments: { hub: 'practice', title: 'Practice', defaultTab: 'quizzes' },
  'coding-lab': { hub: 'practice', title: 'Practice', defaultTab: 'lab' },
  revisions: { hub: 'practice', title: 'Practice', defaultTab: 'revisions' },
  debugging: { hub: 'practice', title: 'Practice', defaultTab: 'debug' },
  progress: { hub: 'progress', title: 'Progress' },
  analytics: { hub: 'progress', title: 'Progress', defaultTab: 'analytics' },
  projects: { hub: 'progress', title: 'Progress', defaultTab: 'projects' },
  settings: { hub: 'settings', title: 'Settings' }
};

function renderThemeSwatches() {
  document.querySelectorAll('[data-theme-switcher]').forEach(container => {
    container.innerHTML = THEMES.map(t => `
      <button type="button"
        class="theme-swatch ${state.theme === t.id ? 'active' : ''}"
        data-theme-pick="${t.id}"
        title="${esc(t.label)} theme"
        aria-label="${esc(t.label)} theme"></button>
    `).join('');

    container.querySelectorAll('[data-theme-pick]').forEach(btn => {
      btn.addEventListener('click', () => selectTheme(btn.dataset.themePick, true));
    });
  });
}

function applyTheme(themeId) {
  const normalized = normalizeThemeId(themeId);
  state.theme = normalized;
  document.documentElement.setAttribute('data-theme', normalized);
  localStorage.setItem('devpath_theme', normalized);
  const meta = document.querySelector('meta[name="theme-color"]');
  const info = THEMES.find(t => t.id === normalized);
  if (meta && info) meta.setAttribute('content', info.metaColor);
  setAuthCanvasTheme(normalized);
  renderThemeSwatches();
}

async function selectTheme(themeId, persistToServer = false) {
  applyTheme(themeId);
  const label = THEMES.find(t => t.id === state.theme)?.label || state.theme;
  if (persistToServer && state.user) {
    try {
      state.user = await api.put('/auth/settings', {
        displayName: state.user.displayName,
        focusDurationMinutes: state.user.focusDurationMinutes,
        breakDurationMinutes: state.user.breakDurationMinutes,
        revisionIntervalsDays: state.user.revisionIntervalsDays,
        themePreference: state.theme
      });
      toast(`Theme switched to ${label}`, 'info');
    } catch { /* keep local theme */ }
  }
}

function showAuth() {
  document.getElementById('app-shell').classList.add('hidden');
  document.getElementById('auth-screen').classList.remove('hidden');
  if (state.timerInterval) clearInterval(state.timerInterval);
  renderThemeSwatches();
  startAuthCanvas(state.theme);
}

function showApp() {
  stopAuthCanvas();
  document.getElementById('auth-screen').classList.add('hidden');
  document.getElementById('app-shell').classList.remove('hidden');
  const displayName = state.user.displayName || state.user.username;
  document.getElementById('sidebar-username').textContent = displayName;
  document.getElementById('sidebar-email').textContent = state.user.email;
  const avatar = document.getElementById('sidebar-avatar');
  if (avatar) avatar.textContent = (displayName || 'L').trim().charAt(0).toUpperCase();
  applyTheme(state.user.themePreference || localStorage.getItem('devpath_theme') || 'midnight');
}

async function navigate(route, params = {}) {
  const resolved = ROUTE_ALIASES[route] || ROUTE_ALIASES.home;
  const hub = resolved.hub;
  const mergedParams = { ...(resolved.defaultTab ? { tab: resolved.defaultTab } : {}), ...params };

  state.currentRoute = hub;
  state.routeParams = mergedParams;

  if (window.location.hash !== `#${hub}`) {
    window.history.replaceState(null, '', `#${hub}`);
  }

  document.getElementById('page-title').textContent = resolved.title;
  document.querySelectorAll('.nav-item, .bottom-nav-btn[data-route]').forEach(el => {
    el.classList.toggle('active', el.dataset.route === hub);
  });

  // Close mobile sidebar if open
  document.getElementById('sidebar').classList.remove('open');
  document.getElementById('sidebar-backdrop').classList.add('hidden');

  const main = document.getElementById('main-content');
  main.classList.toggle('wide-mode', hub === 'learn');
  main.innerHTML = renderSkeletons(2);

  try {
    switch (hub) {
      case 'home':
        await renderHome(main, navigate, state.user);
        break;
      case 'learn':
        await renderLearnClassroom(main, navigate, mergedParams);
        break;
      case 'catalog':
        await renderCatalogHub(main, navigate, mergedParams);
        break;
      case 'practice':
        await renderPracticeHub(main, navigate, mergedParams);
        break;
      case 'progress':
        await renderProgressHub(main, navigate, mergedParams);
        break;
      case 'settings':
        await renderSettings(main, (updated) => { state.user = updated; showApp(); syncTimerDisplay(); });
        break;
    }
    bindCopyButtons(main);
    window.scrollTo({ top: 0, behavior: 'instant' });
  } catch (err) {
    main.innerHTML = `<div class="card"><div class="alert alert-danger">${esc(err.message)}</div></div>`;
  }
}

// ================== QUICK SEARCH (Ctrl+K) ==================
async function openCommandPalette() {
  if (!state.user) return;
  let courses = [];
  let topics = [];
  try {
    [courses, topics] = await Promise.all([api.get('/courses'), api.get('/topics')]);
  } catch { /* fallback */ }

  const baseItems = [
    { kind: 'Page', label: 'Home', sub: 'Continue learning & daily overview', action: () => navigate('home') },
    { kind: 'Page', label: 'Learn — Classroom', sub: 'Interactive lessons & knowledge checks', action: () => navigate('learn') },
    { kind: 'Page', label: 'Catalog — Paths & Courses', sub: 'Explore curated learning paths and stages', action: () => navigate('catalog') },
    { kind: 'Page', label: 'Practice — Quizzes & Placement', sub: 'Take placement diagnostic or topic quizzes', action: () => navigate('practice', { tab: 'quizzes' }) },
    { kind: 'Page', label: 'Practice — Coding Lab', sub: 'Hands-on exercises & GitHub submissions', action: () => navigate('practice', { tab: 'lab' }) },
    { kind: 'Page', label: 'Practice — Revision Centre', sub: 'Spaced-repetition recall queue', action: () => navigate('practice', { tab: 'revisions' }) },
    { kind: 'Page', label: 'Practice — Debugging Journal', sub: 'Log bugs, root causes & lessons learned', action: () => navigate('practice', { tab: 'debug' }) },
    { kind: 'Page', label: 'Progress — Analytics & Projects', sub: 'Mastery charts & engineering portfolio', action: () => navigate('progress') },
    { kind: 'Tool', label: 'Study Focus Timer', sub: 'Start or stop a Pomodoro focus block', action: () => openFocusTimerModal() },
    ...courses.map(c => ({ kind: 'Course', label: c.title, sub: `${c.technology || 'Course'} · ${c.progressPercent}%`, action: () => navigate('learn', { courseId: c.id }) })),
    ...topics.map(t => ({ kind: 'Lesson', label: t.title, sub: `${t.courseTitle} → ${t.moduleTitle}`, action: () => navigate('learn', { courseId: t.courseId, topicId: t.id }) }))
  ];

  openModal('Search Lessons & Tools', `
    <input type="text" id="cmd-input" placeholder="Search a lesson, course, or tool..." autocomplete="off" />
    <div id="cmd-results" class="cmd-list"></div>
  `, (body) => {
    const input = body.querySelector('#cmd-input');
    const results = body.querySelector('#cmd-results');

    const drawList = (q) => {
      const term = q.trim().toLowerCase();
      const filtered = term
        ? baseItems.filter(i => i.label.toLowerCase().includes(term) || i.sub.toLowerCase().includes(term)).slice(0, 12)
        : baseItems.slice(0, 9);

      results.innerHTML = filtered.length === 0
        ? '<p class="small muted" style="padding:0.75rem">No matches found.</p>'
        : filtered.map((item, idx) => `
            <button type="button" class="cmd-item" data-cmd-idx="${idx}">
              <div style="min-width:0">
                <div class="truncate" style="font-weight:600">${esc(item.label)}</div>
                <div class="small muted truncate">${esc(item.sub)}</div>
              </div>
              <span class="badge">${esc(item.kind)}</span>
            </button>`).join('');

      results.querySelectorAll('[data-cmd-idx]').forEach(btn => {
        btn.addEventListener('click', () => {
          const item = filtered[Number(btn.dataset.cmdIdx)];
          closeModal();
          item.action();
        });
      });
    };

    drawList('');
    input.addEventListener('input', () => drawList(input.value));
    setTimeout(() => input.focus(), 40);
  });
}

// ================== FOCUS TIMER ==================
async function loadActiveSession() {
  try {
    state.activeSession = await api.get('/study-sessions/active');
    syncTimerDisplay();
  } catch { /* ignore */ }
}

function syncTimerDisplay() {
  if (state.timerInterval) { clearInterval(state.timerInterval); state.timerInterval = null; }
  const dot = document.getElementById('timer-dot');
  const display = document.getElementById('timer-display');
  const defaultMins = state.user?.focusDurationMinutes || 25;

  if (!state.activeSession) {
    dot.classList.remove('running');
    display.textContent = `${String(defaultMins).padStart(2, '0')}:00`;
    return;
  }

  dot.classList.add('running');
  const tick = () => {
    const startMs = new Date(state.activeSession.startedAtUtc).getTime();
    const targetSec = (state.activeSession.focusTargetMinutes || defaultMins) * 60;
    const elapsedSec = Math.max(0, Math.floor((Date.now() - startMs) / 1000));
    const rem = Math.max(0, targetSec - elapsedSec);
    const m = Math.floor(rem / 60);
    const s = rem % 60;
    display.textContent = rem > 0 ? `${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}` : `+${Math.floor((elapsedSec - targetSec) / 60)}m`;
  };
  tick();
  state.timerInterval = setInterval(tick, 1000);
}

async function openFocusTimerModal() {
  const [courses, topics, summary] = await Promise.all([
    api.get('/courses'),
    api.get('/topics'),
    api.get('/study-sessions/summary')
  ]);

  const active = state.activeSession;
  openModal('Study Focus Timer', `
    <div class="metric-strip" style="margin-bottom:1.1rem">
      <div class="metric-tile"><div><div class="metric-label">Today</div><div class="metric-value" style="font-size:1.2rem">${formatMinutes(summary.todayMinutes)}</div></div></div>
      <div class="metric-tile"><div><div class="metric-label">This Week</div><div class="metric-value" style="font-size:1.2rem">${formatMinutes(summary.weekMinutes)}</div></div></div>
      <div class="metric-tile"><div><div class="metric-label">Streak</div><div class="metric-value" style="font-size:1.2rem">${summary.currentStreakDays}d</div></div></div>
    </div>

    ${active ? `
      <div class="alert alert-success" style="margin-bottom:1rem">
        <strong>Focus Session Running</strong> (${esc(active.category)}) &middot; Target: ${active.focusTargetMinutes}m
      </div>
      <form id="stop-session-form" class="form-stack">
        <label><span>What did you accomplish?</span><textarea name="sessionNotes">${esc(active.sessionNotes)}</textarea></label>
        <label class="inline-check"><input type="checkbox" name="wasInterrupted" /> Session was interrupted</label>
        <label><span>Interruption notes (optional)</span><input type="text" name="interruptionNotes" /></label>
        <div class="modal-actions">
          <button type="button" class="btn btn-secondary" id="m-cancel">Keep Running</button>
          <button type="submit" class="btn btn-danger">Stop &amp; Save</button>
        </div>
      </form>
    ` : `
      <form id="start-session-form" class="form-stack">
        <div class="form-row">
          <label><span>Course</span>
            <select name="courseId"><option value="">General Study</option>${courses.map(c => `<option value="${c.id}">${esc(c.title)}</option>`).join('')}</select>
          </label>
          <label><span>Lesson / Topic (optional)</span>
            <select name="topicId"><option value="">Any Topic</option>${topics.map(t => `<option value="${t.id}">${esc(t.title)}</option>`).join('')}</select>
          </label>
        </div>
        <div class="form-row">
          <label><span>Activity</span>
            <select name="category">
              ${['Learning', 'Coding', 'Revision', 'Assessment', 'Project'].map(c => `<option value="${c}">${c}</option>`).join('')}
            </select>
          </label>
          <label><span>Target Minutes</span>
            <input type="number" name="focusTargetMinutes" min="5" max="180" value="${state.user.focusDurationMinutes || 25}" />
          </label>
        </div>
        <label><span>Goal for this session</span><input type="text" name="sessionNotes" placeholder="e.g., Complete Stage 1 Loops lesson & exercise" /></label>
        <div class="modal-actions">
          <button type="button" class="btn btn-ghost" id="log-manual-btn">Log Manually</button>
          <button type="submit" class="btn btn-primary">Start Focus Timer</button>
        </div>
      </form>
    `}
  `, (body) => {
    body.querySelector('#m-cancel')?.addEventListener('click', closeModal);

    body.querySelector('#start-session-form')?.addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      state.activeSession = await api.post('/study-sessions/start', {
        courseId: fd.get('courseId') || null,
        topicId: fd.get('topicId') || null,
        category: fd.get('category'),
        focusTargetMinutes: Number(fd.get('focusTargetMinutes')) || 25,
        sessionNotes: fd.get('sessionNotes')
      });
      syncTimerDisplay();
      closeModal();
      toast('Focus timer started', 'success');
    });

    body.querySelector('#log-manual-btn')?.addEventListener('click', async () => {
      const form = body.querySelector('#start-session-form');
      const fd = new FormData(form);
      await api.post('/study-sessions', {
        courseId: fd.get('courseId') || null,
        topicId: fd.get('topicId') || null,
        category: fd.get('category'),
        durationMinutes: Number(fd.get('focusTargetMinutes')) || 25,
        wasInterrupted: false,
        sessionNotes: fd.get('sessionNotes')
      });
      closeModal();
      toast('Study session logged', 'success');
      if (state.currentRoute === 'home') navigate('home');
    });

    body.querySelector('#stop-session-form')?.addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      await api.post(`/study-sessions/${active.id}/stop`, {
        wasInterrupted: fd.get('wasInterrupted') === 'on',
        interruptionNotes: fd.get('interruptionNotes'),
        sessionNotes: fd.get('sessionNotes')
      });
      state.activeSession = null;
      syncTimerDisplay();
      closeModal();
      toast('Study session saved!', 'success');
      if (state.currentRoute === 'home') navigate('home');
    });
  });
}

// ================== BOOTSTRAP ==================
function wireShellEvents() {
  document.querySelectorAll('[data-auth-tab]').forEach(btn => {
    btn.addEventListener('click', () => {
      const mode = btn.dataset.authTab;
      document.querySelectorAll('[data-auth-tab]').forEach(b => b.classList.toggle('active', b === btn));
      document.getElementById('login-form').classList.toggle('hidden', mode !== 'login');
      document.getElementById('register-form').classList.toggle('hidden', mode !== 'register');
    });
  });

  document.getElementById('login-form').addEventListener('submit', async (e) => {
    e.preventDefault();
    const errEl = document.getElementById('login-error');
    errEl.classList.add('hidden');
    const fd = new FormData(e.target);
    try {
      const res = await api.post('/auth/login', {
        emailOrUsername: fd.get('emailOrUsername'),
        password: fd.get('password')
      });
      api.setToken(res.token);
      state.user = res.user;
      showApp();
      await loadActiveSession();
      await navigate(window.location.hash.replace('#', '') || 'home');
    } catch (err) {
      errEl.textContent = err.message;
      errEl.classList.remove('hidden');
    }
  });

  document.getElementById('register-form').addEventListener('submit', async (e) => {
    e.preventDefault();
    const errEl = document.getElementById('register-error');
    errEl.classList.add('hidden');
    const fd = new FormData(e.target);
    try {
      const res = await api.post('/auth/register', {
        displayName: fd.get('displayName'),
        username: fd.get('username'),
        email: fd.get('email'),
        password: fd.get('password')
      });
      api.setToken(res.token);
      state.user = res.user;
      showApp();
      toast('Welcome to DAYRO Academy! Your learning roadmap is ready.', 'success');
      await loadActiveSession();
      await navigate('home');
    } catch (err) {
      errEl.textContent = err.message;
      errEl.classList.remove('hidden');
    }
  });

  document.querySelectorAll('.nav-item, .bottom-nav-btn[data-route]').forEach(el => {
    el.addEventListener('click', (e) => {
      e.preventDefault();
      navigate(el.dataset.route);
    });
  });

  const sidebar = document.getElementById('sidebar');
  const backdrop = document.getElementById('sidebar-backdrop');
  const openNav = () => { sidebar.classList.add('open'); backdrop.classList.remove('hidden'); };
  const closeNav = () => { sidebar.classList.remove('open'); backdrop.classList.add('hidden'); };
  document.getElementById('mobile-menu-btn').addEventListener('click', openNav);
  document.getElementById('mobile-close-btn').addEventListener('click', closeNav);
  backdrop.addEventListener('click', closeNav);

  document.getElementById('quick-search-btn').addEventListener('click', openCommandPalette);
  window.addEventListener('keydown', (e) => {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
      e.preventDefault();
      openCommandPalette();
    } else if (e.key === 'Escape') {
      closeModal();
      closeNav();
    }
  });

  document.getElementById('logout-btn').addEventListener('click', () => {
    api.setToken(null);
    state.user = null;
    state.activeSession = null;
    showAuth();
  });

  document.getElementById('timer-open-btn').addEventListener('click', openFocusTimerModal);
  document.getElementById('modal-close').addEventListener('click', closeModal);
  document.getElementById('modal-overlay').addEventListener('click', (e) => {
    if (e.target.id === 'modal-overlay') closeModal();
  });

  window.addEventListener('devpath:unauthorized', showAuth);
  window.addEventListener('hashchange', () => {
    if (state.user) navigate(window.location.hash.replace('#', '') || 'home');
  });
}

async function init() {
  applyTheme(localStorage.getItem('devpath_theme') || 'midnight');
  wireShellEvents();

  if (!api.getToken()) {
    showAuth();
    return;
  }

  try {
    state.user = await api.get('/auth/me');
    showApp();
    await loadActiveSession();
    await navigate(window.location.hash.replace('#', '') || 'home');
  } catch {
    api.setToken(null);
    showAuth();
  }
}

init();

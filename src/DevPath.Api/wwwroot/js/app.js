import { api } from './api.js?v=14';
import { THEMES, normalizeThemeId, esc, toast, openModal, closeModal, formatMinutes, renderSkeletons, bindCopyButtons } from './utils.js?v=14';
import { renderHome, renderProgressHub } from './views/dashboard.js?v=14';
import { renderCatalogHub, renderLearnClassroom } from './views/curriculum.js?v=14';
import { renderPracticeHub } from './views/assessments.js?v=14';
import { renderSettings } from './views/productivity.js?v=14';
import { startAuthCanvas, stopAuthCanvas, setAuthCanvasTheme } from './auth-bg.js?v=14';

const state = {
  user: null,
  currentRoute: 'home',
  routeParams: {},
  activeSession: null,
  timerInterval: null,
  resendInterval: null,
  lastRequestedEmail: '',
  theme: 'midnight'
};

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

function renderThemeSwitchers() {
  document.querySelectorAll('[data-theme-switcher]').forEach(container => {
    container.innerHTML = `
      <select class="theme-select" aria-label="Surface theme">
        ${THEMES.map(t => `<option value="${t.id}" ${state.theme === t.id ? 'selected' : ''}>${esc(t.label)}</option>`).join('')}
      </select>`;

    container.querySelector('select')?.addEventListener('change', (e) => {
      selectTheme(e.target.value, true);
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
  renderThemeSwitchers();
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
      toast(`Surface switched to ${label}`, 'info');
    } catch { /* keep local theme */ }
  }
}

function setAuthPanel(panel) {
  document.getElementById('password-auth-panel')?.classList.toggle('hidden', panel !== 'password');
  document.getElementById('magic-request-panel')?.classList.toggle('hidden', panel !== 'request');
  document.getElementById('magic-sent-panel')?.classList.toggle('hidden', panel !== 'sent');
  document.getElementById('magic-verify-panel')?.classList.toggle('hidden', panel !== 'verify');
}

function startResendCooldown(seconds) {
  if (state.resendInterval) { clearInterval(state.resendInterval); state.resendInterval = null; }
  const btn = document.getElementById('magic-resend-btn');
  if (!btn) return;
  let rem = Math.max(0, Number(seconds) || 0);
  if (rem === 0) {
    btn.disabled = false;
    btn.textContent = 'Resend Link';
    return;
  }
  btn.disabled = true;
  btn.textContent = `Resend in ${rem}s`;
  state.resendInterval = setInterval(() => {
    rem--;
    if (rem <= 0) {
      clearInterval(state.resendInterval);
      state.resendInterval = null;
      btn.disabled = false;
      btn.textContent = 'Resend Link';
    } else {
      btn.textContent = `Resend in ${rem}s`;
    }
  }, 1000);
}

function showAuth(initialPanel = 'password') {
  document.getElementById('app-shell').classList.add('hidden');
  document.getElementById('auth-screen').classList.remove('hidden');
  if (state.timerInterval) clearInterval(state.timerInterval);
  setAuthPanel(initialPanel);
  renderThemeSwitchers();
  startAuthCanvas(state.theme);
}

function showApp() {
  stopAuthCanvas();
  if (state.resendInterval) { clearInterval(state.resendInterval); state.resendInterval = null; }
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
    { kind: 'Page', label: 'Practice — Revision Queue', sub: 'Spaced-repetition recall schedule', action: () => navigate('practice', { tab: 'revisions' }) },
    { kind: 'Page', label: 'Practice — Debugging Journal', sub: 'Log bugs, root causes & lessons learned', action: () => navigate('practice', { tab: 'debug' }) },
    { kind: 'Page', label: 'Progress — Analytics & Projects', sub: 'Mastery records & engineering portfolio', action: () => navigate('progress') },
    { kind: 'Tool', label: 'Study Focus Timer', sub: 'Start or stop a Pomodoro focus block', action: () => openFocusTimerModal() },
    ...courses.map(c => ({ kind: 'Stage', label: c.title, sub: `${c.technology || 'Course'} · ${c.progressPercent}%`, action: () => navigate('learn', { courseId: c.id }) })),
    ...topics.map(t => ({ kind: 'Lesson', label: t.title, sub: `${t.courseTitle} → ${t.moduleTitle}`, action: () => navigate('learn', { courseId: t.courseId, topicId: t.id }) }))
  ];

  openModal('Quick Jump', `
    <input type="text" id="cmd-input" placeholder="Search a lesson, stage, or tool..." autocomplete="off" />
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
                <div class="truncate" style="font-weight:550">${esc(item.label)}</div>
                <div class="xs muted truncate">${esc(item.sub)}</div>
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
    <div class="metric-strip">
      <div class="metric-tile"><div class="metric-label">Today</div><div class="metric-value">${formatMinutes(summary.todayMinutes)}</div></div>
      <div class="metric-tile"><div class="metric-label">This Week</div><div class="metric-value">${formatMinutes(summary.weekMinutes)}</div></div>
      <div class="metric-tile"><div class="metric-label">Streak</div><div class="metric-value">${summary.currentStreakDays}d</div></div>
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
      toast('Study session saved', 'success');
      if (state.currentRoute === 'home') navigate('home');
    });
  });
}

async function sendMagicLink(email, errorElementId, buttonEl) {
  const errEl = document.getElementById(errorElementId);
  if (errEl) errEl.classList.add('hidden');
  const prevHtml = buttonEl ? buttonEl.innerHTML : '';
  if (buttonEl) {
    buttonEl.textContent = 'Sending link...';
  }
  try {
    const res = await api.post('/auth/magic-link/request', { email });
    state.lastRequestedEmail = email;
    document.getElementById('magic-sent-email').textContent = email;
    document.getElementById('magic-expiry-mins').textContent = String(res.expiresInMinutes || 15);

    const devBox = document.getElementById('magic-dev-preview');
    const devLink = document.getElementById('magic-dev-link');
    if (res.devVerificationUrl && devBox && devLink) {
      devLink.href = res.devVerificationUrl;
      devBox.classList.remove('hidden');
    } else if (devBox) {
      devBox.classList.add('hidden');
    }

    setAuthPanel('sent');
    startResendCooldown(res.resendCooldownSeconds ?? 30);
    return true;
  } catch (err) {
    if (errEl) {
      errEl.textContent = err.message;
      errEl.classList.remove('hidden');
    }
    if (buttonEl) {
      buttonEl.innerHTML = prevHtml;
    }
    return false;
  }
}

async function verifyMagicTokenFromUrl(rawToken) {
  showAuth('verify');
  const errEl = document.getElementById('magic-error');
  if (errEl) errEl.classList.add('hidden');

  try {
    const res = await api.post('/auth/magic-link/verify', { token: rawToken });
    api.setToken(res.token);
    state.user = res.user;
    showApp();
    toast(
      res.isNewAccount
        ? 'Email confirmed! Your 6-Stage C# & .NET learning roadmap is ready.'
        : 'Email confirmed. Welcome back.',
      'success'
    );
    await loadActiveSession();
    await navigate(window.location.hash.replace('#', '') || 'home');
  } catch (err) {
    setAuthPanel('request');
    if (errEl) {
      errEl.textContent = err.message || 'This sign-in link is invalid or has expired. Please request a fresh one.';
      errEl.classList.remove('hidden');
    }
  }
}

// ================== BOOTSTRAP ==================
function wireShellEvents() {
  document.querySelectorAll('[data-auth-tab]').forEach(btn => {
    btn.addEventListener('click', () => {
      const mode = btn.dataset.authTab;
      document.querySelectorAll('[data-auth-tab]').forEach(b => b.classList.toggle('active', b === btn));
      document.getElementById('login-form')?.classList.toggle('hidden', mode !== 'login');
      document.getElementById('register-form')?.classList.toggle('hidden', mode !== 'register');
    });
  });

  document.getElementById('login-form')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const errEl = document.getElementById('login-error');
    const submitBtn = e.target.querySelector('button[type="submit"]');
    const prevText = submitBtn?.textContent || 'Sign In';
    errEl.classList.add('hidden');
    if (submitBtn) submitBtn.textContent = 'Signing in...';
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
    } finally {
      if (submitBtn) submitBtn.textContent = prevText;
    }
  });

  document.getElementById('register-form')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const errEl = document.getElementById('register-error');
    const submitBtn = e.target.querySelector('button[type="submit"]');
    const prevText = submitBtn?.textContent || 'Create Account';
    errEl.classList.add('hidden');
    if (submitBtn) submitBtn.textContent = 'Creating account...';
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
      toast('Account created! Your 6-Stage C# & .NET learning roadmap is ready.', 'success');
      await loadActiveSession();
      await navigate('home');
    } catch (err) {
      errEl.textContent = err.message;
      errEl.classList.remove('hidden');
    } finally {
      if (submitBtn) submitBtn.textContent = prevText;
    }
  });

  document.getElementById('show-magic-panel-btn')?.addEventListener('click', () => {
    document.getElementById('magic-error')?.classList.add('hidden');
    setAuthPanel('request');
    document.getElementById('magic-email-input')?.focus();
  });

  document.getElementById('back-to-password-btn')?.addEventListener('click', () => {
    document.getElementById('login-error')?.classList.add('hidden');
    setAuthPanel('password');
  });

  document.getElementById('magic-link-form')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const emailInput = document.getElementById('magic-email-input');
    const submitBtn = document.getElementById('magic-submit-btn');
    const email = (emailInput?.value || '').trim();
    if (!email) return;
    await sendMagicLink(email, 'magic-error', submitBtn);
    if (submitBtn) {
      submitBtn.disabled = false;
      submitBtn.innerHTML = 'Send Sign-In Link &rarr;';
    }
  });

  document.getElementById('magic-resend-btn')?.addEventListener('click', async () => {
    if (!state.lastRequestedEmail) return;
    const btn = document.getElementById('magic-resend-btn');
    const ok = await sendMagicLink(state.lastRequestedEmail, 'magic-resend-error', btn);
    if (ok) toast('Fresh sign-in link sent to your mailbox.', 'info');
  });

  document.getElementById('magic-change-email-btn')?.addEventListener('click', () => {
    if (state.resendInterval) { clearInterval(state.resendInterval); state.resendInterval = null; }
    document.getElementById('magic-error')?.classList.add('hidden');
    document.getElementById('magic-resend-error')?.classList.add('hidden');
    setAuthPanel('request');
    document.getElementById('magic-email-input')?.focus();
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

  window.addEventListener('devpath:unauthorized', () => showAuth('password'));
  window.addEventListener('hashchange', () => {
    if (state.user) navigate(window.location.hash.replace('#', '') || 'home');
  });
}

async function init() {
  applyTheme(localStorage.getItem('devpath_theme') || 'midnight');
  wireShellEvents();

  // Handle passwordless email verification callback (?magic_token=...)
  const params = new URLSearchParams(window.location.search);
  const magicToken = params.get('magic_token');
  if (magicToken) {
    // Strip token from browser URL immediately so it does not remain in history or Referer headers
    window.history.replaceState({}, '', `${window.location.pathname}${window.location.hash}`);
    await verifyMagicTokenFromUrl(magicToken);
    return;
  }

  if (!api.getToken()) {
    showAuth('password');
    return;
  }

  try {
    state.user = await api.get('/auth/me');
    showApp();
    await loadActiveSession();
    await navigate(window.location.hash.replace('#', '') || 'home');
  } catch {
    api.setToken(null);
    showAuth('password');
  }
}

init();

const TOKEN_KEY = 'devpath_jwt_token';

// Global network activity bar & automatic double-tap button protection
let activeRequests = 0;
let lastTriggerBtn = null;
let lastTriggerAt = 0;
let loaderHideTimer = null;

function setGlobalLoader(visible) {
  const el = document.getElementById('global-loader');
  if (!el) return;
  if (loaderHideTimer) { clearTimeout(loaderHideTimer); loaderHideTimer = null; }
  if (visible) {
    el.classList.add('active');
    el.setAttribute('aria-hidden', 'false');
  } else {
    loaderHideTimer = setTimeout(() => {
      if (activeRequests === 0) {
        el.classList.remove('active');
        el.setAttribute('aria-hidden', 'true');
      }
    }, 120);
  }
}

function lockButton(btn) {
  if (!btn || !(btn instanceof HTMLElement)) return null;
  const count = Number(btn.dataset.loadingCount || 0);
  if (count === 0) {
    btn.dataset.wasDisabled = btn.disabled ? '1' : '0';
    btn.disabled = true;
    btn.classList.add('is-loading');
    btn.setAttribute('aria-busy', 'true');
  }
  btn.dataset.loadingCount = String(count + 1);
  return btn;
}

function unlockButton(btn) {
  if (!btn || !(btn instanceof HTMLElement)) return;
  const next = Math.max(0, Number(btn.dataset.loadingCount || 1) - 1);
  btn.dataset.loadingCount = String(next);
  if (next === 0) {
    btn.classList.remove('is-loading');
    btn.removeAttribute('aria-busy');
    if (btn.dataset.wasDisabled !== '1') {
      btn.disabled = false;
    }
    delete btn.dataset.wasDisabled;
    delete btn.dataset.loadingCount;
  }
}

// Capture the .btn element that triggered any click or form submit (including pressing Enter)
if (typeof document !== 'undefined') {
  document.addEventListener('click', (e) => {
    const btn = e.target?.closest?.('button.btn, a.btn');
    if (btn && !btn.disabled) {
      lastTriggerBtn = btn;
      lastTriggerAt = Date.now();
    }
  }, true);

  document.addEventListener('submit', (e) => {
    const submitter = e.submitter || e.target?.querySelector?.('button.btn[type="submit"], button.btn:not([type])');
    if (submitter && !submitter.disabled) {
      lastTriggerBtn = submitter;
      lastTriggerAt = Date.now();
    }
  }, true);
}

export const api = {
  getToken() {
    return localStorage.getItem(TOKEN_KEY);
  },

  setToken(token) {
    if (token) localStorage.setItem(TOKEN_KEY, token);
    else localStorage.removeItem(TOKEN_KEY);
  },

  async request(path, options = {}) {
    // Automatically lock & spin the clicked/submitted .btn for any in-flight API call
    let busyBtn = null;
    if (lastTriggerBtn && (Date.now() - lastTriggerAt) < 350) {
      busyBtn = lockButton(lastTriggerBtn);
    }

    activeRequests++;
    setGlobalLoader(true);

    try {
      const headers = { ...(options.headers || {}) };
      const token = this.getToken();
      if (token) headers['Authorization'] = `Bearer ${token}`;
      if (options.body !== undefined && !(options.body instanceof FormData)) {
        headers['Content-Type'] = 'application/json';
      }

      const res = await fetch(`/api/v1${path}`, {
        ...options,
        headers,
        body: options.body !== undefined && typeof options.body !== 'string'
          ? JSON.stringify(options.body)
          : options.body
      });

      if (res.status === 401 && !path.startsWith('/auth/login') && !path.startsWith('/auth/magic-link/')) {
        this.setToken(null);
        window.dispatchEvent(new CustomEvent('devpath:unauthorized'));
        throw new Error('Your session expired. Please sign in again.');
      }

      if (res.status === 204) return null;

      const text = await res.text();
      let data = null;
      try { data = text ? JSON.parse(text) : null; } catch { data = text; }

      if (!res.ok) {
        const msg = (data && (data.detail || data.title || data.message))
          || (data && data.errors && Object.values(data.errors).flat().join(' '))
          || `Request failed (${res.status})`;
        throw new Error(msg);
      }
      return data;
    } finally {
      activeRequests = Math.max(0, activeRequests - 1);
      if (activeRequests === 0) setGlobalLoader(false);
      if (busyBtn) unlockButton(busyBtn);
    }
  },

  get(path) { return this.request(path, { method: 'GET' }); },
  post(path, body) { return this.request(path, { method: 'POST', body }); },
  put(path, body) { return this.request(path, { method: 'PUT', body }); },
  patch(path, body) { return this.request(path, { method: 'PATCH', body }); },
  del(path) { return this.request(path, { method: 'DELETE' }); }
};

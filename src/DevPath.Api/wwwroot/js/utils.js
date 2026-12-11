export const THEMES = [
  { id: 'midnight', label: 'Midnight', metaColor: '#0b1017' },
  { id: 'daylight', label: 'Daylight', metaColor: '#f6f8fb' },
  { id: 'emerald', label: 'Emerald', metaColor: '#071210' },
  { id: 'nord', label: 'Arctic Nord', metaColor: '#1c212b' },
  { id: 'sunset', label: 'Espresso', metaColor: '#141110' }
];

export function normalizeThemeId(id) {
  if (id === 'dark') return 'midnight';
  if (id === 'light') return 'daylight';
  return THEMES.some(t => t.id === id) ? id : 'midnight';
}

export function esc(str) {
  if (str === null || str === undefined) return '';
  return String(str)
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

export function safeUrl(url) {
  if (!url) return '';
  try {
    const parsed = new URL(url);
    if (parsed.protocol === 'http:' || parsed.protocol === 'https:') return parsed.href;
  } catch { /* ignore invalid */ }
  return '';
}

export function renderMarkdown(md) {
  if (!md) return '';
  const escaped = esc(md);
  const lines = escaped.split(/\r?\n/);
  let html = '';
  let inList = false;

  const formatInline = (s) => s
    .replace(/`([^`]+)`/g, '<code>$1</code>')
    .replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>')
    .replace(/\*([^*]+)\*/g, '<em>$1</em>');

  for (const rawLine of lines) {
    const line = rawLine.trim();
    if (!line) {
      if (inList) { html += '</ul>'; inList = false; }
      continue;
    }
    if (line.startsWith('### ')) {
      if (inList) { html += '</ul>'; inList = false; }
      html += `<h4>${formatInline(line.slice(4))}</h4>`;
    } else if (line.startsWith('## ')) {
      if (inList) { html += '</ul>'; inList = false; }
      html += `<h3>${formatInline(line.slice(3))}</h3>`;
    } else if (line.startsWith('- ') || line.startsWith('* ') || /^\d+\.\s/.test(line)) {
      if (!inList) { html += '<ul>'; inList = true; }
      const itemText = line.replace(/^([-*]|\d+\.)\s+/, '');
      html += `<li>${formatInline(itemText)}</li>`;
    } else {
      if (inList) { html += '</ul>'; inList = false; }
      html += `<p>${formatInline(line)}</p>`;
    }
  }
  if (inList) html += '</ul>';
  return `<div class="md-content">${html}</div>`;
}

export function renderCodeBlock(code) {
  if (!code) return '';
  return `
    <div class="code-wrapper">
      <button type="button" class="code-copy-btn" data-copy-code>Copy</button>
      <pre class="code-block"><code>${esc(code)}</code></pre>
    </div>`;
}

export function bindCopyButtons(root) {
  root.querySelectorAll('[data-copy-code]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const code = btn.parentElement?.querySelector('code')?.textContent || '';
      try {
        await navigator.clipboard.writeText(code);
        btn.textContent = 'Copied';
        setTimeout(() => { btn.textContent = 'Copy'; }, 1600);
      } catch {
        toast('Could not copy automatically — select text manually.', 'error');
      }
    });
  });
}

export function renderSegmentedTabs(tabs, activeId, attr = 'data-hub-tab') {
  return `
    <div class="pill-tabs" role="tablist">
      ${tabs.map(t => `
        <button type="button" class="pill-tab ${t.id === activeId ? 'active' : ''}" ${attr}="${esc(t.id)}" role="tab" aria-selected="${t.id === activeId}">
          <span>${esc(t.label)}</span>
          ${t.count !== undefined && t.count !== null ? `<span class="pill-count">${esc(t.count)}</span>` : ''}
        </button>`).join('')}
    </div>`;
}

export function renderProgressRing(percent, variant = '') {
  const clamped = Math.max(0, Math.min(100, Number(percent) || 0));
  const r = 23;
  const circ = 2 * Math.PI * r;
  const offset = circ * (1 - clamped / 100);
  return `
    <div class="ring-wrap" aria-label="${clamped}%">
      <svg viewBox="0 0 56 56">
        <circle class="ring-bg" cx="28" cy="28" r="${r}"></circle>
        <circle class="ring-fg ${esc(variant)}" cx="28" cy="28" r="${r}" stroke-dasharray="${circ.toFixed(1)}" stroke-dashoffset="${offset.toFixed(1)}"></circle>
      </svg>
      <span class="ring-text">${Math.round(clamped)}%</span>
    </div>`;
}

export function stageBadge(stage) {
  const map = {
    NotStarted: ['Not Started', 'badge'],
    Learning: ['Learning', 'badge badge-info'],
    Practising: ['Practising', 'badge badge-primary'],
    AssessmentPending: ['Needs Quiz', 'badge badge-warning'],
    NeedsRevision: ['Needs Review', 'badge badge-danger'],
    Proficient: ['Proficient', 'badge badge-primary'],
    Mastered: ['Mastered', 'badge badge-success']
  };
  const [label, cls] = map[stage] || [stage || 'Not Started', 'badge'];
  return `<span class="${cls}">${esc(label)}</span>`;
}

export function tierBadge(tier) {
  const map = {
    Essential: ['Core', 'badge badge-primary', 'Essential foundation required to progress'],
    Applied: ['Applied', 'badge badge-info', 'Practised by building real backend features'],
    Advanced: ['Optional', 'badge badge-warning', 'Optional advanced specialization — not required to start building']
  };
  const [label, cls, tip] = map[tier] || [tier || 'Core', 'badge', ''];
  return `<span class="${cls}" title="${esc(tip)}">${esc(label)}</span>`;
}

export function formatMinutes(mins) {
  if (!mins || mins <= 0) return '0m';
  const h = Math.floor(mins / 60);
  const m = mins % 60;
  return h > 0 ? `${h}h ${m}m` : `${m}m`;
}

export function formatDate(iso) {
  if (!iso) return '—';
  const d = new Date(iso);
  return isNaN(d.getTime()) ? '—' : d.toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: 'numeric' });
}

export function formatDateTime(iso) {
  if (!iso) return '—';
  const d = new Date(iso);
  return isNaN(d.getTime()) ? '—' : d.toLocaleString(undefined, { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' });
}

export function renderBarChart(items, maxOverride = null, unit = '') {
  if (!items || items.length === 0) return '<p class="muted small">No recorded data yet.</p>';
  const maxVal = maxOverride ?? Math.max(1, ...items.map(i => Number(i.value) || 0));
  return `<div class="bar-chart">${items.map(i => {
    const val = Number(i.value) || 0;
    const pct = Math.min(100, Math.round((val / maxVal) * 100));
    return `
      <div class="bar-row">
        <span class="bar-label" title="${esc(i.label)}">${esc(i.label)}</span>
        <div class="progress-track"><div class="progress-fill" style="width:${pct}%"></div></div>
        <span class="small muted" style="text-align:right">${esc(val)}${esc(unit)}</span>
      </div>`;
  }).join('')}</div>`;
}

export function renderDailySparkBars(days) {
  if (!days || days.length === 0) return '<p class="muted small">No study sessions logged yet.</p>';
  const maxM = Math.max(15, ...days.map(d => d.minutes));
  return `
    <div class="spark-bars">
      ${days.map(d => {
        const h = d.minutes > 0 ? Math.max(6, Math.round((d.minutes / maxM) * 95)) : 3;
        return `<div class="spark-col" title="${esc(d.date)}: ${d.minutes} min (${d.sessionCount} sessions)">
          <div class="spark-bar ${d.minutes === 0 ? 'zero' : ''}" style="height:${h}px"></div>
        </div>`;
      }).join('')}
    </div>
    <div style="display:flex;justify-content:space-between;margin-top:6px" class="xs muted">
      <span>${esc(days[0]?.date || '')}</span>
      <span>${esc(days[days.length - 1]?.date || '')}</span>
    </div>`;
}

export function renderSkeletons(count = 2) {
  return `<div class="skeleton-grid">${Array.from({ length: count }, () => '<div class="skeleton-card"></div>').join('')}</div>`;
}

export function toast(message, type = 'info') {
  const container = document.getElementById('toast-container');
  const el = document.createElement('div');
  el.className = `toast ${type}`;
  el.textContent = message;
  container.appendChild(el);
  setTimeout(() => el.remove(), 3600);
}

export function openModal(title, bodyHtml, onMount = null) {
  document.getElementById('modal-title').textContent = title;
  const body = document.getElementById('modal-body');
  body.innerHTML = bodyHtml;
  document.getElementById('modal-overlay').classList.remove('hidden');
  if (onMount) onMount(body);
}

export function closeModal() {
  document.getElementById('modal-overlay').classList.add('hidden');
  document.getElementById('modal-body').innerHTML = '';
}

export function confirmDialog(title, message, onConfirm) {
  openModal(title, `
    <p>${esc(message)}</p>
    <div class="modal-actions">
      <button type="button" class="btn btn-secondary" id="confirm-cancel">Cancel</button>
      <button type="button" class="btn btn-danger" id="confirm-ok">Confirm Delete</button>
    </div>
  `, (body) => {
    body.querySelector('#confirm-cancel').addEventListener('click', closeModal);
    body.querySelector('#confirm-ok').addEventListener('click', async () => {
      closeModal();
      await onConfirm();
    });
  });
}

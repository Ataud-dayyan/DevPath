import { renderVisualWidget } from './visuals.js?v=15';

export const THEMES = [
  { id: 'midnight', label: 'Carbon Ink', metaColor: '#0d0e10', chipBg: '#0d0e10', chipAccent: '#5b9cf6' },
  { id: 'daylight', label: 'Paper', metaColor: '#f7f6f2', chipBg: '#f7f6f2', chipAccent: '#141413' },
  { id: 'emerald', label: 'Forest', metaColor: '#0b1210', chipBg: '#0b1210', chipAccent: '#34d399' },
  { id: 'nord', label: 'Arctic', metaColor: '#171b21', chipBg: '#171b21', chipAccent: '#74a9d8' },
  { id: 'sunset', label: 'Espresso', metaColor: '#151210', chipBg: '#151210', chipAccent: '#d9973e' }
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

export function humanizeLabel(str) {
  if (!str) return '';
  return String(str).replace(/([a-z0-9])([A-Z])/g, '$1 $2').trim();
}

export function renderDiagram(source) {
  if (!source) return '';
  const raw = String(source).trim();
  if (raw.startsWith('visual:')) {
    const widget = renderVisualWidget(raw.slice(7).trim());
    if (widget) return widget;
  }
  const lines = raw.split(/\r?\n/).map(l => l.trim()).filter(Boolean);
  if (lines.length >= 2 && /^(?:flowchart|graph)\s+(?:LR|TD|TB|RL)/i.test(lines[0])) {
    const labels = new Map();
    const order = [];
    const registerNode = (token) => {
      const m =
        token.match(/^([A-Za-z0-9_]+)\s*\["([^"]+)"\]$/) ||
        token.match(/^([A-Za-z0-9_]+)\s*\[([^\]]+)\]$/) ||
        token.match(/^([A-Za-z0-9_]+)\s*\("([^"]+)"\)$/) ||
        token.match(/^([A-Za-z0-9_]+)\s*\(([^)]+)\)$/) ||
        token.match(/^([A-Za-z0-9_]+)\s*\{"([^"]+)"\}$/) ||
        token.match(/^([A-Za-z0-9_]+)\s*\{([^}]+)\}$/) ||
        token.match(/^([A-Za-z0-9_]+)$/);
      if (!m) return null;
      const id = m[1];
      if (m[2]) labels.set(id, m[2].trim());
      if (!order.includes(id)) order.push(id);
      return id;
    };

    const edgeLabels = new Map();
    let parsedEdges = 0;
    for (const line of lines.slice(1)) {
      if (!line.includes('-->')) continue;
      const parts = line.split(/\s*-->\s*/);
      let prevId = null;
      for (const part of parts) {
        const edgeMatch = part.match(/^\|([^|]+)\|\s*(.+)$/);
        const eLabel = edgeMatch ? edgeMatch[1].trim() : '';
        const nodeRaw = edgeMatch ? edgeMatch[2].trim() : part.trim();
        const id = registerNode(nodeRaw);
        if (!id) { prevId = null; break; }
        if (prevId) {
          parsedEdges++;
          if (eLabel) edgeLabels.set(`${prevId}->${id}`, eLabel);
        }
        prevId = id;
      }
    }

    if (parsedEdges > 0 && order.length >= 2) {
      return `<div class="flow-diagram">${order.map((id, i) => {
        const prev = i > 0 ? order[i - 1] : null;
        const eLabel = prev ? edgeLabels.get(`${prev}->${id}`) : '';
        const text = labels.get(id) || id;
        return `
          ${i > 0 ? `<span class="flow-arrow">${eLabel ? `<span class="flow-edge-label">${esc(eLabel)}</span>` : ''}&rarr;</span>` : ''}
          <span class="flow-node">${esc(text)}</span>`;
      }).join('')}</div>`;
    }
  }
  return `<div class="diagram-box">${esc(raw)}</div>`;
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

export function renderCodeBlock(code, lang = 'csharp') {
  if (!code) return '';
  const langLabel = (lang || 'code').toUpperCase();
  return `
    <div class="code-wrapper">
      <div class="code-header">
        <span>${esc(langLabel)}</span>
        <button type="button" class="code-copy-btn" data-copy-code>Copy</button>
      </div>
      <pre class="code-block"><code>${esc(code)}</code></pre>
    </div>`;
}

export function bindCopyButtons(root) {
  root.querySelectorAll('[data-copy-code]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const wrapper = btn.closest('.code-wrapper');
      const code = wrapper?.querySelector('code')?.textContent || '';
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

export function statusDot(label, tone = '') {
  return `<span class="status-dot ${esc(tone)}">${esc(label)}</span>`;
}

export function stageBadge(stage) {
  const map = {
    NotStarted: ['Not Started', ''],
    Learning: ['Learning', 'accent'],
    Practising: ['Practising', 'accent'],
    AssessmentPending: ['Needs Quiz', 'warning'],
    NeedsRevision: ['Needs Review', 'danger'],
    Proficient: ['Proficient', 'success'],
    Mastered: ['Mastered', 'success']
  };
  const [label, tone] = map[stage] || [stage || 'Not Started', ''];
  return statusDot(label, tone);
}

export function tierBadge(tier) {
  const map = {
    Essential: ['Core', 'badge', 'Essential foundation required to progress'],
    Applied: ['Applied', 'badge', 'Practised by building real backend features'],
    Advanced: ['Optional', 'badge', 'Optional advanced specialization']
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
        <span class="small muted tabular" style="text-align:right">${esc(val)}${esc(unit)}</span>
      </div>`;
  }).join('')}</div>`;
}

export function renderDailySparkBars(days) {
  if (!days || days.length === 0) return '<p class="muted small">No study sessions logged yet.</p>';
  const maxM = Math.max(15, ...days.map(d => d.minutes));
  return `
    <div class="spark-bars">
      ${days.map(d => {
        const h = d.minutes > 0 ? Math.max(6, Math.round((d.minutes / maxM) * 90)) : 2;
        return `<div class="spark-col" title="${esc(d.date)}: ${d.minutes} min (${d.sessionCount} sessions)">
          <div class="spark-bar ${d.minutes === 0 ? 'zero' : ''}" style="height:${h}px"></div>
        </div>`;
      }).join('')}
    </div>
    <div style="display:flex;justify-content:space-between;margin-top:6px" class="xs muted mono">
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

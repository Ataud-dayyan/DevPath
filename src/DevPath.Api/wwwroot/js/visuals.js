// Interactive Visual Cartoons & Safe Client-Side Learning Sandboxes
// Zero external dependencies · Theme-aware · Accessible & reduced-motion friendly

export function renderVisualWidget(key) {
  switch (key) {
    case 'dom-tree': return renderDomTreeWidget();
    case 'flexbox-sandbox': return renderFlexboxSandbox();
    case 'client-server-kitchen': return renderClientServerCartoon();
    case 'react-state': return renderReactStateWidget();
    case 'http-simulator': return renderHttpSimulator();
    case 'auth-keycard': return renderAuthKeycardCartoon();
    case 'sql-relations': return renderSqlRelationsCartoon();
    case 'cache-hit-miss': return renderCacheSimulator();
    case 'git-branch-play': return renderGitPlayground();
    case 'docker-shipping': return renderDockerCartoon();
    case 'cicd-pipeline': return renderCicdCartoon();
    case 'js-array-lab': return renderJsArrayLab();
    case 'css-grid-lab': return renderCssGridLab();
    case 'ts-bug-catcher': return renderTsShieldCartoon();
    case 'sql-index-race': return renderSqlIndexRace();
    case 'acid-transaction': return renderAcidTransactionSim();
    case 'dns-https-journey': return renderDnsHttpsCartoon();
    default: return '';
  }
}

export function bindVisualWidgets(root) {
  if (!root) return;

  // 1. DOM Tree Explorer
  root.querySelectorAll('[data-visual="dom-tree"]').forEach(box => {
    const info = box.querySelector('[data-dom-info]');
    const notes = {
      header: '<header> holds top-of-page branding and navigation links.',
      main: '<main> wraps the unique primary content of the page for browsers & screen readers.',
      h2: '<h2> creates a clear section heading inside <main>.',
      button: '<button> gives built-in keyboard focus, Enter/Space click, and accessibility.'
    };
    const select = (tag) => {
      box.querySelectorAll('[data-dom-tag]').forEach(el => {
        el.classList.toggle('is-active', el.dataset.domTag === tag);
      });
      if (info) info.textContent = notes[tag] || '';
    };
    box.querySelectorAll('[data-dom-tag]').forEach(el => {
      el.addEventListener('click', (e) => {
        e.stopPropagation();
        select(el.dataset.domTag);
      });
    });
    select('button');
  });

  // 2. Flexbox Sandbox
  root.querySelectorAll('[data-visual="flexbox-sandbox"]').forEach(box => {
    const stage = box.querySelector('[data-flex-stage]');
    const code = box.querySelector('[data-flex-code]');
    const cfg = { direction: 'row', justify: 'space-between', align: 'center', gap: '12px' };

    const apply = () => {
      stage.style.flexDirection = cfg.direction;
      stage.style.justifyContent = cfg.justify;
      stage.style.alignItems = cfg.align;
      stage.style.gap = cfg.gap;
      code.textContent = `display: flex; flex-direction: ${cfg.direction}; justify-content: ${cfg.justify}; align-items: ${cfg.align}; gap: ${cfg.gap};`;
      box.querySelectorAll('[data-flex-prop]').forEach(btn => {
        btn.classList.toggle('active', cfg[btn.dataset.flexProp] === btn.dataset.flexVal);
      });
    };

    box.querySelectorAll('[data-flex-prop]').forEach(btn => {
      btn.addEventListener('click', () => {
        cfg[btn.dataset.flexProp] = btn.dataset.flexVal;
        apply();
      });
    });
    apply();
  });

  // 3. React State Visualizer
  root.querySelectorAll('[data-visual="react-state"]').forEach(box => {
    let votes = 1;
    let saved = false;
    let renders = 1;
    const stateJson = box.querySelector('[data-rs-state]');
    const cardVotes = box.querySelector('[data-rs-votes]');
    const cardSaved = box.querySelector('[data-rs-saved]');
    const renderBadge = box.querySelector('[data-rs-renders]');
    const preview = box.querySelector('[data-rs-preview]');

    const paint = (flash) => {
      stateJson.textContent = `{ votes: ${votes}, saved: ${saved} }`;
      cardVotes.textContent = `${votes} upvote${votes === 1 ? '' : 's'}`;
      cardSaved.textContent = saved ? 'Bookmarked' : 'Not saved';
      renderBadge.textContent = `Render #${renders}`;
      if (flash && preview) {
        preview.classList.remove('viz-flash');
        void preview.offsetWidth;
        preview.classList.add('viz-flash');
      }
    };

    box.querySelector('[data-rs-act="vote"]')?.addEventListener('click', () => { votes++; renders++; paint(true); });
    box.querySelector('[data-rs-act="save"]')?.addEventListener('click', () => { saved = !saved; renders++; paint(true); });
    box.querySelector('[data-rs-act="reset"]')?.addEventListener('click', () => { votes = 1; saved = false; renders++; paint(true); });
    paint(false);
  });

  // 4. HTTP Request Simulator
  root.querySelectorAll('[data-visual="http-simulator"]').forEach(box => {
    const scenarios = {
      get_ok: { method: 'GET', path: '/api/tasks', status: '200 OK', tone: 'success', body: '[{ "id": 1, "title": "Learn REST", "done": true }]' },
      post_created: { method: 'POST', path: '/api/tasks', status: '201 Created', tone: 'success', body: '{ "id": 2, "title": "Build API", "done": false }' },
      get_404: { method: 'GET', path: '/api/tasks/999', status: '404 Not Found', tone: 'warning', body: '{ "error": "Task #999 does not exist" }' },
      get_401: { method: 'GET', path: '/api/admin', status: '401 Unauthorized', tone: 'danger', body: '{ "error": "Missing Bearer token. Please sign in." }' }
    };
    let activeKey = 'get_ok';
    const packet = box.querySelector('[data-http-packet]');
    const statusEl = box.querySelector('[data-http-status]');
    const bodyEl = box.querySelector('[data-http-body]');
    const reqLine = box.querySelector('[data-http-reqline]');

    const selectScenario = (key) => {
      activeKey = key;
      const sc = scenarios[key];
      reqLine.textContent = `${sc.method} ${sc.path}`;
      box.querySelectorAll('[data-http-key]').forEach(b => b.classList.toggle('active', b.dataset.httpKey === key));
    };

    const fire = () => {
      const sc = scenarios[activeKey];
      statusEl.className = 'status-dot accent';
      statusEl.textContent = 'Sending...';
      if (packet) {
        packet.classList.remove('viz-fly');
        void packet.offsetWidth;
        packet.classList.add('viz-fly');
      }
      setTimeout(() => {
        statusEl.className = `status-dot ${sc.tone}`;
        statusEl.textContent = sc.status;
        bodyEl.textContent = sc.body;
      }, 420);
    };

    box.querySelectorAll('[data-http-key]').forEach(b => b.addEventListener('click', () => { selectScenario(b.dataset.httpKey); fire(); }));
    box.querySelector('[data-http-send]')?.addEventListener('click', fire);
    selectScenario('get_ok');
    bodyEl.textContent = scenarios.get_ok.body;
  });

  // 5. Redis Cache Hit vs Miss Simulator
  root.querySelectorAll('[data-visual="cache-hit-miss"]').forEach(box => {
    let cached = false;
    const note = box.querySelector('[data-cache-note]');
    const log = box.querySelector('[data-cache-log]');
    const dbBox = box.querySelector('[data-cache-db]');
    const redisBox = box.querySelector('[data-cache-redis]');

    const renderState = () => {
      if (note) note.textContent = cached ? 'user:42 -> "Lina" (TTL 60s)' : '(empty)';
      redisBox?.classList.toggle('is-active', cached);
    };

    box.querySelector('[data-cache-fetch]')?.addEventListener('click', () => {
      if (!cached) {
        cached = true;
        renderState();
        dbBox?.classList.remove('viz-flash');
        void dbBox?.offsetWidth;
        dbBox?.classList.add('viz-flash');
        log.innerHTML = `<span class="status-dot warning">CACHE MISS (165ms)</span> &nbsp;Fetched from PostgreSQL filing cabinet and saved a sticky-note copy in Redis.`;
      } else {
        redisBox?.classList.remove('viz-flash');
        void redisBox?.offsetWidth;
        redisBox?.classList.add('viz-flash');
        log.innerHTML = `<span class="status-dot success">CACHE HIT (3ms!)</span> &nbsp;Returned instantly from Redis RAM — zero database load!`;
      }
    });

    box.querySelector('[data-cache-clear]')?.addEventListener('click', () => {
      cached = false;
      renderState();
      log.innerHTML = `<span class="status-dot">Cache cleared</span> &nbsp;Next fetch will read fresh data from PostgreSQL.`;
    });
    renderState();
  });

  // 6. Interactive Git Commit & Branch Playground
  root.querySelectorAll('[data-visual="git-branch-play"]').forEach(box => {
    const svg = box.querySelector('[data-git-svg]');
    const msg = box.querySelector('[data-git-msg]');
    let state = { mainCount: 2, hasBranch: false, branchCount: 0, merged: false };

    const draw = () => {
      const nodes = [];
      const edges = [];
      const xStep = 66;
      const startX = 48;
      const mainY = 44;
      const featY = 104;

      for (let i = 0; i < state.mainCount; i++) {
        const cx = startX + i * xStep;
        if (i > 0) edges.push(`<line x1="${cx - xStep}" y1="${mainY}" x2="${cx}" y2="${mainY}" class="viz-stroke-accent" stroke-width="2.5"/>`);
        nodes.push(`<circle cx="${cx}" cy="${mainY}" r="9" class="viz-node-main"/><text x="${cx}" y="${mainY - 16}" text-anchor="middle" class="viz-label-sm">c${i + 1}</text>`);
      }

      if (state.hasBranch) {
        const forkX = startX + (state.mainCount - 1) * xStep;
        for (let j = 0; j < state.branchCount; j++) {
          const cx = forkX + (j + 1) * xStep;
          if (j === 0) {
            edges.push(`<path d="M ${forkX} ${mainY} C ${forkX + 26} ${mainY}, ${cx - 26} ${featY}, ${cx} ${featY}" fill="none" class="viz-stroke-success" stroke-width="2.5"/>`);
          } else {
            edges.push(`<line x1="${cx - xStep}" y1="${featY}" x2="${cx}" y2="${featY}" class="viz-stroke-success" stroke-width="2.5"/>`);
          }
          nodes.push(`<circle cx="${cx}" cy="${featY}" r="9" class="viz-node-feat"/><text x="${cx}" y="${featY + 23}" text-anchor="middle" class="viz-label-sm">f${j + 1}</text>`);
        }

        if (state.merged && state.branchCount > 0) {
          const lastFeatX = forkX + state.branchCount * xStep;
          const mergeX = lastFeatX + xStep;
          edges.push(`<line x1="${forkX}" y1="${mainY}" x2="${mergeX}" y2="${mainY}" class="viz-stroke-accent" stroke-width="2.5"/>`);
          edges.push(`<path d="M ${lastFeatX} ${featY} C ${lastFeatX + 26} ${featY}, ${mergeX - 26} ${mainY}, ${mergeX} ${mainY}" fill="none" class="viz-stroke-success" stroke-width="2.5"/>`);
          nodes.push(`<circle cx="${mergeX}" cy="${mainY}" r="10" class="viz-node-main"/><text x="${mergeX}" y="${mainY - 16}" text-anchor="middle" class="viz-label-sm">merge</text>`);
        }
      }

      svg.innerHTML = `
        <text x="14" y="${mainY + 4}" class="viz-label-mono">main</text>
        ${state.hasBranch ? `<text x="10" y="${featY + 4}" class="viz-label-mono" style="fill:var(--success)">feat</text>` : ''}
        ${edges.join('')}
        ${nodes.join('')}
      `;
    };

    box.querySelector('[data-git-act="commit"]')?.addEventListener('click', () => {
      if (state.hasBranch && !state.merged) {
        if (state.branchCount < 3) { state.branchCount++; msg.textContent = `git commit -> Saved snapshot f${state.branchCount} safely on feature branch.`; }
      } else if (!state.merged && state.mainCount < 4) {
        state.mainCount++; msg.textContent = `git commit -> Saved snapshot c${state.mainCount} on main.`;
      }
      draw();
    });
    box.querySelector('[data-git-act="branch"]')?.addEventListener('click', () => {
      if (!state.hasBranch) {
        state.hasBranch = true; state.branchCount = 1;
        msg.textContent = 'git checkout -b feature -> Branched safely off main with commit f1!';
        draw();
      }
    });
    box.querySelector('[data-git-act="merge"]')?.addEventListener('click', () => {
      if (state.hasBranch && state.branchCount > 0 && !state.merged) {
        state.merged = true;
        msg.textContent = 'git merge feature -> Combined feature work cleanly back into main!';
        draw();
      }
    });
    box.querySelector('[data-git-act="reset"]')?.addEventListener('click', () => {
      state = { mainCount: 2, hasBranch: false, branchCount: 0, merged: false };
      msg.textContent = 'Ready — click Branch, Commit, and Merge to watch Git history grow.';
      draw();
    });
    draw();
  });

  // 7. Interactive JS Array .filter() & .map() Lab
  root.querySelectorAll('[data-visual="js-array-lab"]').forEach(box => {
    const items = [
      { name: 'Coffee', price: 4, inStock: true },
      { name: 'Keyboard', price: 45, inStock: true },
      { name: 'Notebook', price: 8, inStock: false },
      { name: 'USB Cable', price: 12, inStock: true }
    ];
    let filterMode = 'all';
    let uppercase = false;
    const out = box.querySelector('[data-arr-out]');
    const code = box.querySelector('[data-arr-code]');

    const paint = () => {
      let list = items;
      let chain = 'items';
      if (filterMode === 'cheap') { list = list.filter(i => i.price <= 15); chain += '.filter(i => i.price <= 15)'; }
      if (filterMode === 'stock') { list = list.filter(i => i.inStock); chain += '.filter(i => i.inStock)'; }
      const mapped = list.map(i => uppercase ? `${i.name.toUpperCase()} ($${i.price})` : `${i.name} ($${i.price})`);
      chain += uppercase ? '.map(i => `${i.name.toUpperCase()} ($${i.price})`)' : '.map(i => `${i.name} ($${i.price})`)';

      out.innerHTML = mapped.length === 0
        ? '<span class="xs muted">[] (empty array)</span>'
        : mapped.map(label => `<span class="viz-flex-item accent">${label}</span>`).join('');
      code.textContent = chain;
      box.querySelectorAll('[data-arr-filter]').forEach(b => b.classList.toggle('active', b.dataset.arrFilter === filterMode));
      box.querySelector('[data-arr-map]')?.classList.toggle('active', uppercase);
    };

    box.querySelectorAll('[data-arr-filter]').forEach(b => b.addEventListener('click', () => { filterMode = b.dataset.arrFilter; paint(); }));
    box.querySelector('[data-arr-map]')?.addEventListener('click', () => { uppercase = !uppercase; paint(); });
    paint();
  });

  // 8. Interactive CSS Grid Lab
  root.querySelectorAll('[data-visual="css-grid-lab"]').forEach(box => {
    const stage = box.querySelector('[data-grid-stage]');
    const code = box.querySelector('[data-grid-code]');
    let cols = 'repeat(3, 1fr)';
    let gap = '10px';

    const apply = () => {
      stage.style.gridTemplateColumns = cols;
      stage.style.gap = gap;
      code.textContent = `display: grid; grid-template-columns: ${cols}; gap: ${gap};`;
      box.querySelectorAll('[data-grid-cols]').forEach(b => b.classList.toggle('active', b.dataset.gridCols === cols));
      box.querySelectorAll('[data-grid-gap]').forEach(b => b.classList.toggle('active', b.dataset.gridGap === gap));
    };

    box.querySelectorAll('[data-grid-cols]').forEach(b => b.addEventListener('click', () => { cols = b.dataset.gridCols; apply(); }));
    box.querySelectorAll('[data-grid-gap]').forEach(b => b.addEventListener('click', () => { gap = b.dataset.gridGap; apply(); }));
    apply();
  });

  // 9. Interactive SQL Index Speed Race
  root.querySelectorAll('[data-visual="sql-index-race"]').forEach(box => {
    const scanFill = box.querySelector('[data-race-scan]');
    const idxFill = box.querySelector('[data-race-idx]');
    const msg = box.querySelector('[data-race-msg]');
    box.querySelector('[data-race-run]')?.addEventListener('click', () => {
      scanFill.style.transition = 'none';
      idxFill.style.transition = 'none';
      scanFill.style.width = '0%';
      idxFill.style.width = '0%';
      void scanFill.offsetWidth;
      idxFill.style.transition = 'width 0.14s ease-out';
      scanFill.style.transition = 'width 1.45s linear';
      idxFill.style.width = '100%';
      scanFill.style.width = '100%';
      msg.innerHTML = '<span class="status-dot success">Index Lookup: 2ms (4 hops)</span> &nbsp;vs&nbsp; <span class="status-dot warning">Full Table Scan: 420ms (checked all 100,000 rows!)</span>';
    });
  });

  // 10. Interactive ACID Transaction Simulator
  root.querySelectorAll('[data-visual="acid-transaction"]').forEach(box => {
    const aEl = box.querySelector('[data-tx-a]');
    const bEl = box.querySelector('[data-tx-b]');
    const log = box.querySelector('[data-tx-log]');

    const setBal = (a, b) => {
      aEl.textContent = `$${a}`;
      bEl.textContent = `$${b}`;
    };

    box.querySelector('[data-tx-act="unsafe"]')?.addEventListener('click', () => {
      setBal(50, 100);
      log.innerHTML = '<span class="status-dot danger">CRASH WITHOUT TRANSACTION!</span> &nbsp;Deducted $50 from Alice, then server crashed before crediting Bob. $50 vanished into thin air!';
    });
    box.querySelector('[data-tx-act="safe"]')?.addEventListener('click', () => {
      setBal(100, 100);
      log.innerHTML = '<span class="status-dot success">CRASH INSIDE TRANSACTION -> ROLLBACK!</span> &nbsp;PostgreSQL undid the partial deduction automatically. Both balances stayed accurate ($100 / $100).';
    });
    box.querySelector('[data-tx-act="commit"]')?.addEventListener('click', () => {
      setBal(50, 150);
      log.innerHTML = '<span class="status-dot success">COMMITTED CLEANLY!</span> &nbsp;Both accounts updated atomically: Alice $50, Bob $150 (total $200 preserved).';
    });
    setBal(100, 100);
  });
}

function renderDomTreeWidget() {
  return `
    <div class="viz-card" data-visual="dom-tree">
      <div class="viz-head">
        <span class="mono muted">INTERACTIVE · CLICK ANY BLOCK OR TREE NODE</span>
      </div>
      <div class="viz-dom-grid">
        <div class="viz-browser-mock">
          <div class="viz-browser-bar"><span></span><span></span><span></span><small class="mono muted">index.html</small></div>
          <div class="viz-dom-block" data-dom-tag="header">&lt;header&gt; My App &middot; Nav &lt;/header&gt;</div>
          <div class="viz-dom-block" data-dom-tag="main">
            <div class="xs mono muted" style="margin-bottom:6px">&lt;main&gt;</div>
            <div class="viz-dom-block" data-dom-tag="h2">&lt;h2&gt; Featured Project &lt;/h2&gt;</div>
            <div class="viz-dom-block" data-dom-tag="button">&lt;button&gt; View Demo &lt;/button&gt;</div>
          </div>
        </div>
        <div class="viz-tree-col">
          <div class="viz-tree-node muted">document → &lt;body&gt;</div>
          <button type="button" class="viz-tree-btn" data-dom-tag="header">├─ &lt;header&gt;</button>
          <button type="button" class="viz-tree-btn" data-dom-tag="main">└─ &lt;main&gt;</button>
          <button type="button" class="viz-tree-btn indent" data-dom-tag="h2">├─ &lt;h2&gt;</button>
          <button type="button" class="viz-tree-btn indent" data-dom-tag="button">└─ &lt;button&gt;</button>
        </div>
      </div>
      <div class="viz-caption small" data-dom-info></div>
    </div>`;
}

function renderFlexboxSandbox() {
  return `
    <div class="viz-card" data-visual="flexbox-sandbox">
      <div class="viz-head">
        <span class="mono muted">INTERACTIVE SANDBOX · LIVE FLEXBOX</span>
      </div>
      <div class="viz-controls">
        <div class="viz-ctrl-group">
          <span class="xs mono muted">direction</span>
          <button type="button" class="viz-chip-btn" data-flex-prop="direction" data-flex-val="row">row</button>
          <button type="button" class="viz-chip-btn" data-flex-prop="direction" data-flex-val="column">column</button>
        </div>
        <div class="viz-ctrl-group">
          <span class="xs mono muted">justify</span>
          <button type="button" class="viz-chip-btn" data-flex-prop="justify" data-flex-val="flex-start">start</button>
          <button type="button" class="viz-chip-btn" data-flex-prop="justify" data-flex-val="center">center</button>
          <button type="button" class="viz-chip-btn" data-flex-prop="justify" data-flex-val="space-between">between</button>
        </div>
        <div class="viz-ctrl-group">
          <span class="xs mono muted">align</span>
          <button type="button" class="viz-chip-btn" data-flex-prop="align" data-flex-val="flex-start">top</button>
          <button type="button" class="viz-chip-btn" data-flex-prop="align" data-flex-val="center">center</button>
          <button type="button" class="viz-chip-btn" data-flex-prop="align" data-flex-val="flex-end">bottom</button>
        </div>
      </div>
      <div class="viz-flex-stage" data-flex-stage>
        <div class="viz-flex-item">Box A</div>
        <div class="viz-flex-item accent">Box B</div>
        <div class="viz-flex-item success">Box C</div>
      </div>
      <div class="viz-caption mono xs" data-flex-code></div>
    </div>`;
}

function renderClientServerCartoon() {
  return `
    <div class="viz-card">
      <div class="viz-head"><span class="mono muted">ANIMATED ILLUSTRATION · BROWSER ↔ API ↔ DATABASE</span></div>
      <svg class="viz-svg" viewBox="0 0 640 165" role="img" aria-label="Animated cartoon showing browser sending an HTTP request to backend kitchen and database pantry">
        <!-- Browser Dining Room -->
        <rect x="16" y="26" width="136" height="96" rx="10" class="viz-box"/>
        <circle cx="34" cy="42" r="3.5" class="viz-dot-danger"/><circle cx="46" cy="42" r="3.5" class="viz-dot-warn"/><circle cx="58" cy="42" r="3.5" class="viz-dot-ok"/>
        <text x="84" y="72" text-anchor="middle" class="viz-title">Browser</text>
        <text x="84" y="90" text-anchor="middle" class="viz-sub">Frontend UI</text>
        <text x="84" y="108" text-anchor="middle" class="viz-label-mono">(Dining Room)</text>

        <!-- Backend Kitchen -->
        <rect x="252" y="26" width="136" height="96" rx="10" class="viz-box viz-box-accent"/>
        <text x="320" y="64" text-anchor="middle" class="viz-title">Backend API</text>
        <text x="320" y="84" text-anchor="middle" class="viz-sub">Auth · Rules · JSON</text>
        <text x="320" y="106" text-anchor="middle" class="viz-label-mono">(The Kitchen)</text>

        <!-- Database Pantry -->
        <ellipse cx="556" cy="46" rx="54" ry="14" class="viz-box"/>
        <path d="M502 46 v60 c0 8 24 14 54 14 s54 -6 54 -14 v-60" class="viz-box"/>
        <ellipse cx="556" cy="46" rx="54" ry="14" class="viz-box"/>
        <text x="556" y="80" text-anchor="middle" class="viz-title">Database</text>
        <text x="556" y="100" text-anchor="middle" class="viz-label-mono">(Pantry)</text>

        <!-- Tracks -->
        <line x1="156" y1="62" x2="248" y2="62" class="viz-track"/>
        <line x1="248" y1="90" x2="156" y2="90" class="viz-track"/>
        <line x1="392" y1="62" x2="498" y2="62" class="viz-track"/>
        <line x1="498" y1="90" x2="392" y2="90" class="viz-track"/>

        <!-- Animated Request / Response Packets -->
        <circle r="5.5" cy="62" class="viz-packet-req">
          <animate attributeName="cx" values="160;246;160" dur="3s" repeatCount="indefinite"/>
        </circle>
        <circle r="5.5" cy="90" class="viz-packet-res">
          <animate attributeName="cx" values="246;160;246" dur="3s" repeatCount="indefinite"/>
        </circle>
        <circle r="5" cy="62" class="viz-packet-req">
          <animate attributeName="cx" values="396;494;396" dur="3s" begin="0.5s" repeatCount="indefinite"/>
        </circle>
        <circle r="5" cy="90" class="viz-packet-res">
          <animate attributeName="cx" values="494;396;494" dur="3s" begin="0.5s" repeatCount="indefinite"/>
        </circle>

        <text x="202" y="52" text-anchor="middle" class="viz-label-sm">HTTP Req →</text>
        <text x="202" y="109" text-anchor="middle" class="viz-label-sm">← JSON 200</text>
        <text x="445" y="52" text-anchor="middle" class="viz-label-sm">SQL Query →</text>
        <text x="445" y="109" text-anchor="middle" class="viz-label-sm">← Rows</text>
        <text x="320" y="150" text-anchor="middle" class="viz-sub">The browser asks politely over HTTP; the server validates rules &amp; reads/writes the database.</text>
      </svg>
    </div>`;
}

function renderReactStateWidget() {
  return `
    <div class="viz-card" data-visual="react-state">
      <div class="viz-head">
        <span class="mono muted">INTERACTIVE · COMPONENT STATE → AUTO RE-RENDER</span>
        <span class="badge mono" data-rs-renders>Render #1</span>
      </div>
      <div class="viz-dom-grid">
        <div class="viz-state-box">
          <div class="xs mono muted" style="margin-bottom:6px">COMPONENT STATE</div>
          <div class="mono" style="margin-bottom:10px" data-rs-state></div>
          <div style="display:flex;gap:6px;flex-wrap:wrap">
            <button type="button" class="viz-chip-btn active" data-rs-act="vote">+1 Upvote</button>
            <button type="button" class="viz-chip-btn" data-rs-act="save">Toggle Save</button>
            <button type="button" class="viz-chip-btn" data-rs-act="reset">Reset</button>
          </div>
        </div>
        <div class="viz-state-box" data-rs-preview>
          <div class="xs mono muted" style="margin-bottom:6px">LIVE &lt;LessonCard /&gt; UI</div>
          <div style="font-weight:600;margin-bottom:4px">React Components 101</div>
          <div class="small muted"><span data-rs-votes></span> &middot; <strong data-rs-saved style="color:var(--accent)"></strong></div>
        </div>
      </div>
    </div>`;
}

function renderHttpSimulator() {
  return `
    <div class="viz-card" data-visual="http-simulator">
      <div class="viz-head">
        <span class="mono muted">INTERACTIVE LAB · HTTP REQUEST &amp; STATUS CODES</span>
        <button type="button" class="viz-chip-btn active" data-http-send>Send Request →</button>
      </div>
      <div class="viz-controls" style="margin-bottom:0.85rem">
        <button type="button" class="viz-chip-btn" data-http-key="get_ok">GET /api/tasks</button>
        <button type="button" class="viz-chip-btn" data-http-key="post_created">POST /api/tasks</button>
        <button type="button" class="viz-chip-btn" data-http-key="get_404">GET /api/tasks/999</button>
        <button type="button" class="viz-chip-btn" data-http-key="get_401">GET /api/admin (no token)</button>
      </div>
      <div class="viz-http-pipe">
        <span class="mono xs" data-http-reqline>GET /api/tasks</span>
        <div class="viz-http-wire"><span class="viz-http-dot" data-http-packet></span></div>
        <span class="status-dot success" data-http-status>200 OK</span>
      </div>
      <div class="output-block" data-http-body style="margin-top:0.65rem"></div>
    </div>`;
}

function renderAuthKeycardCartoon() {
  return `
    <div class="viz-card">
      <div class="viz-head"><span class="mono muted">ANIMATED ILLUSTRATION · HOTEL KEYCARD (JWT) LOGIN</span></div>
      <svg class="viz-svg" viewBox="0 0 640 155" role="img" aria-label="Animated cartoon showing user checking in, receiving a signed JWT keycard, and unlocking a protected API route">
        <rect x="18" y="24" width="150" height="90" rx="10" class="viz-box"/>
        <text x="93" y="58" text-anchor="middle" class="viz-title">1. Check In</text>
        <text x="93" y="78" text-anchor="middle" class="viz-sub">Email / Password</text>
        <text x="93" y="96" text-anchor="middle" class="viz-label-mono">(Authentication)</text>

        <rect x="242" y="24" width="156" height="90" rx="10" class="viz-box viz-box-accent"/>
        <text x="320" y="56" text-anchor="middle" class="viz-title">2. Signed JWT</text>
        <text x="320" y="76" text-anchor="middle" class="viz-sub">Stamped Keycard</text>
        <text x="320" y="96" text-anchor="middle" class="viz-label-mono">Bearer eyJhbG...</text>

        <rect x="470" y="24" width="152" height="90" rx="10" class="viz-box viz-box-ok"/>
        <text x="546" y="56" text-anchor="middle" class="viz-title">3. Room 304</text>
        <text x="546" y="76" text-anchor="middle" class="viz-sub">Checks Signature</text>
        <text x="546" y="96" text-anchor="middle" class="viz-label-mono">(Authorization ✓)</text>

        <line x1="172" y1="69" x2="238" y2="69" class="viz-track"/>
        <line x1="402" y1="69" x2="466" y2="69" class="viz-track"/>
        <circle r="5.5" cy="69" class="viz-packet-req">
          <animate attributeName="cx" values="175;235;175" dur="2.6s" repeatCount="indefinite"/>
        </circle>
        <circle r="5.5" cy="69" class="viz-packet-res">
          <animate attributeName="cx" values="405;463;405" dur="2.6s" begin="0.4s" repeatCount="indefinite"/>
        </circle>
        <text x="320" y="142" text-anchor="middle" class="viz-sub">Sign in once → receive a tamper-proof token → tap it on protected API endpoints.</text>
      </svg>
    </div>`;
}

function renderSqlRelationsCartoon() {
  return `
    <div class="viz-card">
      <div class="viz-head"><span class="mono muted">ANIMATED ILLUSTRATION · PRIMARY KEY → FOREIGN KEY</span></div>
      <svg class="viz-svg" viewBox="0 0 640 165" role="img" aria-label="Animated relational tables linking users.id primary key to orders.user_id foreign key">
        <!-- Users Table -->
        <rect x="20" y="20" width="230" height="106" rx="8" class="viz-box"/>
        <text x="34" y="42" class="viz-title">users (Parent)</text>
        <line x1="20" y1="52" x2="250" y2="52" class="viz-track"/>
        <rect x="28" y="60" width="214" height="24" rx="4" class="viz-highlight-row"/>
        <text x="36" y="76" class="viz-label-mono">PK id=1 | Lina | lina@dayro.dev</text>
        <text x="36" y="106" class="viz-sub">PK id=2 | Sam  | sam@dayro.dev</text>

        <!-- Orders Table -->
        <rect x="365" y="20" width="255" height="106" rx="8" class="viz-box"/>
        <text x="379" y="42" class="viz-title">orders (Child)</text>
        <line x1="365" y1="52" x2="620" y2="52" class="viz-track"/>
        <rect x="373" y="60" width="239" height="24" rx="4" class="viz-highlight-row"/>
        <text x="381" y="76" class="viz-label-mono">id=101 | FK user_id=1 | $19.00</text>
        <rect x="373" y="90" width="239" height="24" rx="4" class="viz-highlight-row"/>
        <text x="381" y="106" class="viz-label-mono">id=102 | FK user_id=1 | $42.00</text>

        <!-- Animated Relation Connectors -->
        <path d="M 250 72 C 308 72, 308 72, 365 72" fill="none" class="viz-stroke-accent" stroke-width="2" stroke-dasharray="5 4"/>
        <path d="M 250 72 C 308 72, 308 102, 365 102" fill="none" class="viz-stroke-accent" stroke-width="2" stroke-dasharray="5 4"/>
        <circle r="4.5" cy="72" class="viz-packet-req">
          <animate attributeName="cx" values="252;363;252" dur="2.8s" repeatCount="indefinite"/>
        </circle>
        <text x="320" y="150" text-anchor="middle" class="viz-sub">One email edit in users (id=1) automatically stays accurate for every order linked via user_id=1.</text>
      </svg>
    </div>`;
}

function renderCacheSimulator() {
  return `
    <div class="viz-card" data-visual="cache-hit-miss">
      <div class="viz-head">
        <span class="mono muted">INTERACTIVE LAB · REDIS STICKY NOTE VS POSTGRESQL CABINET</span>
        <div style="display:flex;gap:6px">
          <button type="button" class="viz-chip-btn active" data-cache-fetch>Fetch User Profile</button>
          <button type="button" class="viz-chip-btn" data-cache-clear>Clear Cache</button>
        </div>
      </div>
      <div class="viz-dom-grid">
        <div class="viz-state-box" data-cache-redis>
          <div class="xs mono muted" style="margin-bottom:4px">⚡ REDIS CACHE (RAM · ~3ms)</div>
          <div class="mono small" data-cache-note>(empty)</div>
        </div>
        <div class="viz-state-box" data-cache-db>
          <div class="xs mono muted" style="margin-bottom:4px">🗄️ POSTGRESQL DB (DISK · ~165ms)</div>
          <div class="mono small">users[42] = "Lina Ade"</div>
        </div>
      </div>
      <div class="viz-caption small" data-cache-log>Click <strong>Fetch User Profile</strong> twice to see a Cache Miss turn into an instant Cache Hit.</div>
    </div>`;
}

function renderGitPlayground() {
  return `
    <div class="viz-card" data-visual="git-branch-play">
      <div class="viz-head">
        <span class="mono muted">INTERACTIVE PLAYGROUND · GIT BRANCHING</span>
        <div style="display:flex;gap:6px;flex-wrap:wrap">
          <button type="button" class="viz-chip-btn" data-git-act="branch">git branch feature</button>
          <button type="button" class="viz-chip-btn active" data-git-act="commit">git commit</button>
          <button type="button" class="viz-chip-btn" data-git-act="merge">git merge</button>
          <button type="button" class="viz-chip-btn" data-git-act="reset">Reset</button>
        </div>
      </div>
      <svg class="viz-svg" viewBox="0 0 600 135" data-git-svg role="img" aria-label="Interactive Git commit and branch graph"></svg>
      <div class="viz-caption small muted" data-git-msg>Ready — click Branch, Commit, and Merge to watch Git history grow.</div>
    </div>`;
}

function renderDockerCartoon() {
  return `
    <div class="viz-card">
      <div class="viz-head"><span class="mono muted">ANIMATED ILLUSTRATION · DOCKER SHIPPING CONTAINER</span></div>
      <svg class="viz-svg" viewBox="0 0 640 160" role="img" aria-label="Animated cartoon showing Dockerfile packed into a sealed container shipped identically to laptop and cloud">
        <rect x="20" y="30" width="145" height="86" rx="8" class="viz-box"/>
        <text x="92" y="64" text-anchor="middle" class="viz-title">Dockerfile</text>
        <text x="92" y="84" text-anchor="middle" class="viz-sub">App + Runtime</text>
        <text x="92" y="102" text-anchor="middle" class="viz-label-mono">(Packing List)</text>

        <!-- Animated Floating Shipping Container -->
        <g>
          <animateTransform attributeName="transform" type="translate" values="0,0; 0,-5; 0,0" dur="2.6s" repeatCount="indefinite"/>
          <rect x="234" y="24" width="172" height="92" rx="8" class="viz-box viz-box-accent"/>
          <line x1="258" y1="34" x2="258" y2="106" class="viz-track"/>
          <line x1="382" y1="34" x2="382" y2="106" class="viz-track"/>
          <text x="320" y="62" text-anchor="middle" class="viz-title">Docker Image</text>
          <text x="320" y="82" text-anchor="middle" class="viz-sub">Sealed Container</text>
          <text x="320" y="100" text-anchor="middle" class="viz-label-mono">Same everywhere!</text>
        </g>

        <rect x="472" y="20" width="148" height="44" rx="8" class="viz-box viz-box-ok"/>
        <text x="546" y="46" text-anchor="middle" class="viz-sub">💻 Your Laptop ✓</text>

        <rect x="472" y="76" width="148" height="44" rx="8" class="viz-box viz-box-ok"/>
        <text x="546" y="102" text-anchor="middle" class="viz-sub">☁️ Render Cloud ✓</text>

        <line x1="168" y1="73" x2="230" y2="73" class="viz-track"/>
        <line x1="410" y1="54" x2="468" y2="42" class="viz-track"/>
        <line x1="410" y1="86" x2="468" y2="98" class="viz-track"/>
        <text x="320" y="148" text-anchor="middle" class="viz-sub">Everything your app needs travels inside one sealed box — ending "works on my machine" surprises.</text>
      </svg>
    </div>`;
}

function renderCicdCartoon() {
  return `
    <div class="viz-card">
      <div class="viz-head"><span class="mono muted">ANIMATED ILLUSTRATION · CI/CD AUTOMATED PIPELINE</span></div>
      <svg class="viz-svg" viewBox="0 0 640 155" role="img" aria-label="Animated CI/CD pipeline moving git push through Build, Tests, and Live Cloud">
        <line x1="32" y1="98" x2="608" y2="98" class="viz-track" stroke-width="3"/>
        <circle r="5" cy="98" class="viz-packet-res">
          <animate attributeName="cx" values="55;225;395;565;55" dur="4.2s" repeatCount="indefinite"/>
        </circle>

        <rect x="24" y="24" width="122" height="60" rx="8" class="viz-box"/>
        <text x="85" y="50" text-anchor="middle" class="viz-title">1. git push</text>
        <text x="85" y="68" text-anchor="middle" class="viz-label-mono">main branch</text>

        <rect x="180" y="24" width="122" height="60" rx="8" class="viz-box viz-box-accent"/>
        <text x="241" y="50" text-anchor="middle" class="viz-title">2. CI Build</text>
        <text x="241" y="68" text-anchor="middle" class="viz-label-mono">Compile ✓</text>

        <rect x="336" y="24" width="122" height="60" rx="8" class="viz-box viz-box-accent"/>
        <text x="397" y="50" text-anchor="middle" class="viz-title">3. Tests</text>
        <text x="397" y="68" text-anchor="middle" class="viz-label-mono">18 / 18 Pass ✓</text>

        <rect x="492" y="24" width="124" height="60" rx="8" class="viz-box viz-box-ok"/>
        <text x="554" y="50" text-anchor="middle" class="viz-title">4. Cloud Live</text>
        <text x="554" y="68" text-anchor="middle" class="viz-label-mono">HTTPS 200 ●</text>

        <text x="320" y="138" text-anchor="middle" class="viz-sub">Every push is automatically built and tested before going live over HTTPS.</text>
      </svg>
    </div>`;
}

function renderJsArrayLab() {
  return `
    <div class="viz-card" data-visual="js-array-lab">
      <div class="viz-head"><span class="mono muted">INTERACTIVE LAB · JAVASCRIPT .filter() &amp; .map()</span></div>
      <div class="viz-controls">
        <button type="button" class="viz-chip-btn" data-arr-filter="all">All (4 items)</button>
        <button type="button" class="viz-chip-btn" data-arr-filter="cheap">.filter(price &lt;= $15)</button>
        <button type="button" class="viz-chip-btn" data-arr-filter="stock">.filter(inStock)</button>
        <button type="button" class="viz-chip-btn" data-arr-map>.map(UPPERCASE)</button>
      </div>
      <div style="display:flex;gap:8px;flex-wrap:wrap;min-height:44px;align-items:center" data-arr-out></div>
      <div class="viz-caption mono xs" data-arr-code></div>
    </div>`;
}

function renderCssGridLab() {
  return `
    <div class="viz-card" data-visual="css-grid-lab">
      <div class="viz-head"><span class="mono muted">INTERACTIVE SANDBOX · CSS GRID COLUMNS</span></div>
      <div class="viz-controls">
        <div class="viz-ctrl-group">
          <span class="xs mono muted">columns</span>
          <button type="button" class="viz-chip-btn" data-grid-cols="repeat(2, 1fr)">2 cols</button>
          <button type="button" class="viz-chip-btn" data-grid-cols="repeat(3, 1fr)">3 cols</button>
          <button type="button" class="viz-chip-btn" data-grid-cols="1fr 2fr">sidebar 1:2</button>
        </div>
        <div class="viz-ctrl-group">
          <span class="xs mono muted">gap</span>
          <button type="button" class="viz-chip-btn" data-grid-gap="6px">6px</button>
          <button type="button" class="viz-chip-btn" data-grid-gap="16px">16px</button>
        </div>
      </div>
      <div style="display:grid;padding:0.75rem;border:1px dashed var(--border-strong);border-radius:var(--radius-sm);background:var(--surface)" data-grid-stage>
        <div class="viz-flex-item">Card 1</div>
        <div class="viz-flex-item accent">Card 2</div>
        <div class="viz-flex-item success">Card 3</div>
        <div class="viz-flex-item">Card 4</div>
      </div>
      <div class="viz-caption mono xs" data-grid-code></div>
    </div>`;
}

function renderTsShieldCartoon() {
  return `
    <div class="viz-card">
      <div class="viz-head"><span class="mono muted">ANIMATED ILLUSTRATION · TYPESCRIPT COMPILE-TIME SHIELD</span></div>
      <svg class="viz-svg" viewBox="0 0 640 150" role="img" aria-label="Comparison showing plain JavaScript crashing in production vs TypeScript catching typos inside the editor">
        <rect x="18" y="20" width="280" height="96" rx="8" class="viz-box"/>
        <text x="34" y="44" class="viz-title">Plain JavaScript</text>
        <text x="34" y="66" class="viz-label-mono">user.emial.toLowerCase()</text>
        <text x="34" y="92" class="viz-sub" style="fill:var(--danger)">✗ Crashes live when a user clicks!</text>

        <rect x="342" y="20" width="280" height="96" rx="8" class="viz-box viz-box-ok"/>
        <text x="358" y="44" class="viz-title">TypeScript Shield</text>
        <text x="358" y="66" class="viz-label-mono">Property 'emial' does not exist!</text>
        <text x="358" y="92" class="viz-sub" style="fill:var(--success)">✓ Caught red-underlined before deploy</text>

        <text x="320" y="138" text-anchor="middle" class="viz-sub">TypeScript adds gentle guardrails on top of JavaScript and compiles back to normal JS for the browser.</text>
      </svg>
    </div>`;
}

function renderSqlIndexRace() {
  return `
    <div class="viz-card" data-visual="sql-index-race">
      <div class="viz-head">
        <span class="mono muted">INTERACTIVE RACE · FULL TABLE SCAN VS B-TREE INDEX</span>
        <button type="button" class="viz-chip-btn active" data-race-run>Run Query Race →</button>
      </div>
      <div class="form-stack" style="gap:0.65rem">
        <div>
          <div style="display:flex;justify-content:space-between;margin-bottom:4px" class="xs mono"><span>With Index (B-Tree)</span><span class="muted">~2ms</span></div>
          <div class="progress-track" style="height:8px"><div class="progress-fill success" style="width:12%" data-race-idx></div></div>
        </div>
        <div>
          <div style="display:flex;justify-content:space-between;margin-bottom:4px" class="xs mono"><span>No Index (Full Scan 100k rows)</span><span class="muted">~420ms</span></div>
          <div class="progress-track" style="height:8px"><div class="progress-fill" style="width:12%;background:var(--warning)" data-race-scan></div></div>
        </div>
      </div>
      <div class="viz-caption small" data-race-msg>Click <strong>Run Query Race</strong> to compare finding <code>email = 'lina@dayro.dev'</code> with vs without an index.</div>
    </div>`;
}

function renderAcidTransactionSim() {
  return `
    <div class="viz-card" data-visual="acid-transaction">
      <div class="viz-head">
        <span class="mono muted">INTERACTIVE SIMULATOR · ACID BANK TRANSFER ($50)</span>
        <div style="display:flex;gap:6px;flex-wrap:wrap">
          <button type="button" class="viz-chip-btn" data-tx-act="unsafe">Crash (No TX)</button>
          <button type="button" class="viz-chip-btn" data-tx-act="safe">Crash (With TX)</button>
          <button type="button" class="viz-chip-btn active" data-tx-act="commit">Success (COMMIT)</button>
        </div>
      </div>
      <div class="viz-dom-grid">
        <div class="viz-state-box">
          <div class="xs mono muted">ALICE'S ACCOUNT</div>
          <div style="font-size:1.35rem;font-weight:650" class="tabular" data-tx-a>$100</div>
        </div>
        <div class="viz-state-box">
          <div class="xs mono muted">BOB'S ACCOUNT</div>
          <div style="font-size:1.35rem;font-weight:650" class="tabular" data-tx-b>$100</div>
        </div>
      </div>
      <div class="viz-caption small" data-tx-log>Test how a database Transaction guarantees all-or-nothing safety if the server crashes mid-transfer.</div>
    </div>`;
}

function renderDnsHttpsCartoon() {
  return `
    <div class="viz-card">
      <div class="viz-head"><span class="mono muted">ANIMATED ILLUSTRATION · DNS → HTTPS PADLOCK → YOUR APP</span></div>
      <svg class="viz-svg" viewBox="0 0 640 155" role="img" aria-label="Animated journey showing DNS lookup, HTTPS TLS encryption, reverse proxy, and app container">
        <rect x="14" y="26" width="124" height="82" rx="8" class="viz-box"/>
        <text x="76" y="56" text-anchor="middle" class="viz-title">1. DNS</text>
        <text x="76" y="74" text-anchor="middle" class="viz-sub">Phonebook</text>
        <text x="76" y="92" text-anchor="middle" class="viz-label-mono">dayro.dev → IP</text>

        <rect x="176" y="26" width="130" height="82" rx="8" class="viz-box viz-box-ok"/>
        <text x="241" y="56" text-anchor="middle" class="viz-title">2. HTTPS / TLS</text>
        <text x="241" y="74" text-anchor="middle" class="viz-sub">Encrypted Tunnel</text>
        <text x="241" y="92" text-anchor="middle" class="viz-label-mono">🔒 Certificate ✓</text>

        <rect x="344" y="26" width="130" height="82" rx="8" class="viz-box viz-box-accent"/>
        <text x="409" y="56" text-anchor="middle" class="viz-title">3. Reverse Proxy</text>
        <text x="409" y="74" text-anchor="middle" class="viz-sub">Front Door</text>
        <text x="409" y="92" text-anchor="middle" class="viz-label-mono">Render / Nginx</text>

        <rect x="512" y="26" width="114" height="82" rx="8" class="viz-box"/>
        <text x="569" y="56" text-anchor="middle" class="viz-title">4. Your App</text>
        <text x="569" y="74" text-anchor="middle" class="viz-sub">Port :8080</text>
        <text x="569" y="92" text-anchor="middle" class="viz-label-mono">200 OK</text>

        <line x1="140" y1="67" x2="174" y2="67" class="viz-track"/>
        <line x1="308" y1="67" x2="342" y2="67" class="viz-track"/>
        <line x1="476" y1="67" x2="510" y2="67" class="viz-track"/>
        <circle r="4.5" cy="67" class="viz-packet-res">
          <animate attributeName="cx" values="142;338;508;142" dur="3.6s" repeatCount="indefinite"/>
        </circle>
        <text x="320" y="140" text-anchor="middle" class="viz-sub">DNS finds the address → TLS locks the tunnel → the Reverse Proxy forwards traffic cleanly to your container.</text>
      </svg>
    </div>`;
}

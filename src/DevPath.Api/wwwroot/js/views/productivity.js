import { api } from '../api.js?v=7';
import { THEMES, normalizeThemeId, esc, safeUrl, renderMarkdown, stageBadge, formatDate, formatDateTime, toast, openModal, closeModal, confirmDialog } from '../utils.js?v=7';

// ================== DEBUGGING JOURNAL ==================
export async function renderDebugging(container) {
  let filters = { q: '', language: '', errorCategory: '', difficulty: '' };
  const topics = await api.get('/topics');

  const load = async () => {
    const qs = new URLSearchParams();
    Object.entries(filters).forEach(([k, v]) => { if (v) qs.set(k, v); });
    const records = await api.get(`/debugging-journal?${qs.toString()}`);

    container.innerHTML = `
      <div class="toolbar">
        <div class="toolbar-filters">
          <input type="text" id="dbg-q" placeholder="Search error, root cause, lessons..." value="${esc(filters.q)}" style="width:230px" />
          <input type="text" id="dbg-lang" placeholder="Language (e.g. C#)" value="${esc(filters.language)}" style="width:130px" />
          <input type="text" id="dbg-cat" placeholder="Error Category" value="${esc(filters.errorCategory)}" style="width:150px" />
          <select id="dbg-diff" style="width:130px">
            <option value="">All Difficulty</option>
            ${['Beginner', 'Intermediate', 'Advanced'].map(d => `<option value="${d}" ${filters.difficulty === d ? 'selected' : ''}>${d}</option>`).join('')}
          </select>
        </div>
        <button class="btn btn-primary" id="new-dbg-btn">+ Log Debugging Case</button>
      </div>

      ${records.length === 0
        ? '<div class="empty-state">No debugging records yet. Log real bugs, root causes, and investigation steps to sharpen troubleshooting skill.</div>'
        : `<div class="form-stack">${records.map(r => `
            <article class="card">
              <div class="card-header">
                <div>
                  <h3>${esc(r.title)}</h3>
                  <div class="small muted">
                    ${esc(r.language)} ${r.framework ? `&middot; ${esc(r.framework)}` : ''} &middot; ${esc(r.errorCategory)} &middot; ${esc(r.difficulty)}
                    ${r.topicTitle ? ` &middot; Topic: ${esc(r.topicTitle)}` : ''}
                  </div>
                </div>
                <div style="display:flex;gap:4px;align-items:center">
                  <span class="badge ${r.resolved ? 'badge-success' : 'badge-warning'}">${r.resolved ? 'Resolved' : 'Open'}</span>
                  <span class="badge ${r.usedExternalAssistance ? 'badge-warning' : 'badge-info'}">${r.usedExternalAssistance ? 'Assisted' : 'Independent'}</span>
                  <button class="btn btn-sm btn-ghost" data-edit-dbg="${r.id}">Edit</button>
                  <button class="btn btn-sm btn-danger" data-del-dbg="${r.id}">Delete</button>
                </div>
              </div>
              <p><strong>Problem:</strong> ${esc(r.problemDescription)}</p>
              ${r.errorMessage ? `<pre class="code-block"><code>${esc(r.errorMessage)}</code></pre>` : ''}
              <div class="grid grid-2 small" style="margin-top:0.5rem">
                <div><strong>Location:</strong> ${esc(r.codeLocation || '—')}<br/><strong>Initial Hypothesis:</strong> ${esc(r.initialHypothesis || '—')}<br/><strong>Investigation:</strong> ${esc(r.investigationSteps || '—')}</div>
                <div><strong>Root Cause:</strong> ${esc(r.rootCause || '—')}<br/><strong>Solution:</strong> ${esc(r.solution || '—')}<br/><strong>Lessons Learned:</strong> ${esc(r.lessonsLearned || '—')}</div>
              </div>
            </article>
          `).join('')}</div>`
      }
    `;

    container.querySelector('#dbg-q').addEventListener('change', e => { filters.q = e.target.value; load(); });
    container.querySelector('#dbg-lang').addEventListener('change', e => { filters.language = e.target.value; load(); });
    container.querySelector('#dbg-cat').addEventListener('change', e => { filters.errorCategory = e.target.value; load(); });
    container.querySelector('#dbg-diff').addEventListener('change', e => { filters.difficulty = e.target.value; load(); });
    container.querySelector('#new-dbg-btn').addEventListener('click', () => openDebugModal(null, topics, load));

    container.querySelectorAll('[data-edit-dbg]').forEach(btn => {
      btn.addEventListener('click', () => {
        const rec = records.find(x => x.id === btn.dataset.editDbg);
        openDebugModal(rec, topics, load);
      });
    });

    container.querySelectorAll('[data-del-dbg]').forEach(btn => {
      btn.addEventListener('click', () => {
        confirmDialog('Delete Debugging Case', 'Remove this debugging journal entry permanently?', async () => {
          await api.del(`/debugging-journal/${btn.dataset.delDbg}`);
          toast('Record deleted', 'success');
          await load();
        });
      });
    });
  };

  await load();
}

function openDebugModal(existing, topics, onSaved) {
  openModal(existing ? 'Edit Debugging Record' : 'New Debugging Record', `
    <form id="dbg-form" class="form-stack">
      <label><span>Case Title</span><input type="text" name="title" required value="${esc(existing?.title || '')}" placeholder="e.g., Captive Dependency on Scoped DbContext" /></label>
      <div class="form-row">
        <label><span>Language</span><input type="text" name="language" required value="${esc(existing?.language || 'C#')}" /></label>
        <label><span>Framework</span><input type="text" name="framework" value="${esc(existing?.framework || 'ASP.NET Core')}" /></label>
      </div>
      <div class="form-row">
        <label><span>Error Category</span><input type="text" name="errorCategory" required value="${esc(existing?.errorCategory || 'Runtime Exception')}" placeholder="NullReference, DI, SQL, Async..." /></label>
        <label><span>Difficulty</span>
          <select name="difficulty">${['Beginner', 'Intermediate', 'Advanced'].map(d => `<option value="${d}" ${existing?.difficulty === d ? 'selected' : ''}>${d}</option>`).join('')}</select>
        </label>
      </div>
      <label><span>Linked Topic (optional)</span>
        <select name="topicId">
          <option value="">None</option>
          ${topics.map(t => `<option value="${t.id}" ${existing?.topicId === t.id ? 'selected' : ''}>${esc(t.courseTitle)} &rarr; ${esc(t.title)}</option>`).join('')}
        </select>
      </label>
      <label><span>Problem Description</span><textarea name="problemDescription" required>${esc(existing?.problemDescription || '')}</textarea></label>
      <label><span>Error Message / Stack Trace</span><textarea name="errorMessage" class="code-input">${esc(existing?.errorMessage || '')}</textarea></label>
      <label><span>Code Location</span><input type="text" name="codeLocation" value="${esc(existing?.codeLocation || '')}" placeholder="src/Api/Services/OrderService.cs:42" /></label>
      <label><span>Initial Hypothesis</span><textarea name="initialHypothesis">${esc(existing?.initialHypothesis || '')}</textarea></label>
      <label><span>Investigation Steps</span><textarea name="investigationSteps">${esc(existing?.investigationSteps || '')}</textarea></label>
      <label><span>Root Cause</span><textarea name="rootCause">${esc(existing?.rootCause || '')}</textarea></label>
      <label><span>Solution</span><textarea name="solution">${esc(existing?.solution || '')}</textarea></label>
      <label><span>Lessons Learned</span><textarea name="lessonsLearned">${esc(existing?.lessonsLearned || '')}</textarea></label>
      <div class="form-row">
        <label class="inline-check"><input type="checkbox" name="usedExternalAssistance" ${existing?.usedExternalAssistance ? 'checked' : ''} /> Used external assistance</label>
        <label class="inline-check"><input type="checkbox" name="resolved" ${(existing?.resolved ?? true) ? 'checked' : ''} /> Resolved</label>
      </div>
      <div class="modal-actions">
        <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
        <button type="submit" class="btn btn-primary">Save Record</button>
      </div>
    </form>
  `, (body) => {
    body.querySelector('#m-cancel').addEventListener('click', closeModal);
    body.querySelector('#dbg-form').addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      const payload = {
        topicId: fd.get('topicId') || null,
        title: fd.get('title'),
        language: fd.get('language'),
        framework: fd.get('framework'),
        errorCategory: fd.get('errorCategory'),
        difficulty: fd.get('difficulty'),
        problemDescription: fd.get('problemDescription'),
        errorMessage: fd.get('errorMessage'),
        codeLocation: fd.get('codeLocation'),
        initialHypothesis: fd.get('initialHypothesis'),
        investigationSteps: fd.get('investigationSteps'),
        rootCause: fd.get('rootCause'),
        solution: fd.get('solution'),
        lessonsLearned: fd.get('lessonsLearned'),
        usedExternalAssistance: fd.get('usedExternalAssistance') === 'on',
        resolved: fd.get('resolved') === 'on'
      };
      if (existing) await api.put(`/debugging-journal/${existing.id}`, payload);
      else await api.post('/debugging-journal', payload);
      closeModal();
      toast('Debugging case saved', 'success');
      await onSaved();
    });
  });
}

// ================== PROJECTS & PORTFOLIO ==================
export async function renderProjects(container) {
  const [courses, topics] = await Promise.all([api.get('/courses'), api.get('/topics')]);

  const load = async () => {
    const projects = await api.get('/projects');

    container.innerHTML = `
      <div class="toolbar">
        <p class="muted" style="margin:0">Track real engineering projects, milestones, tasks, repositories, and the verified competencies demonstrated in working software.</p>
        <button class="btn btn-primary" id="new-proj-btn">+ New Project</button>
      </div>

      ${projects.length === 0
        ? '<div class="empty-state">No portfolio projects yet. Add a project and link it to courses and topics to prove real-world application.</div>'
        : `<div class="form-stack">${projects.map(p => `
            <article class="card">
              <div class="card-header">
                <div>
                  <h3>${esc(p.name)}</h3>
                  <div class="small muted">
                    Status: <strong>${esc(p.status)}</strong> &middot; Tasks: ${p.taskCompletionPercent}%
                    ${p.gitHubRepoUrl && safeUrl(p.gitHubRepoUrl) ? ` &middot; <a href="${esc(safeUrl(p.gitHubRepoUrl))}" target="_blank" rel="noopener noreferrer">GitHub &#8599;</a>` : ''}
                    ${p.deploymentUrl && safeUrl(p.deploymentUrl) ? ` &middot; <a href="${esc(safeUrl(p.deploymentUrl))}" target="_blank" rel="noopener noreferrer">Live App &#8599;</a>` : ''}
                  </div>
                </div>
                <div style="display:flex;gap:4px;flex-wrap:wrap">
                  <button class="btn btn-sm btn-secondary" data-add-task="${p.id}">+ Task</button>
                  <button class="btn btn-sm btn-secondary" data-add-ms="${p.id}">+ Milestone</button>
                  <button class="btn btn-sm btn-primary" data-link-skill="${p.id}">+ Link Skill</button>
                  <button class="btn btn-sm btn-ghost" data-edit-proj="${p.id}">Edit</button>
                  <button class="btn btn-sm btn-danger" data-del-proj="${p.id}" data-name="${esc(p.name)}">Delete</button>
                </div>
              </div>
              <p>${esc(p.description)}</p>
              <div style="display:flex;gap:4px;flex-wrap:wrap;margin-bottom:0.75rem">
                ${p.technologies.map(t => `<span class="badge badge-primary">${esc(t)}</span>`).join('')}
                ${p.skillsPractised.map(s => `<span class="badge">${esc(s)}</span>`).join('')}
              </div>

              <div class="grid grid-3">
                <div>
                  <h4 class="small muted">MILESTONES (${p.milestones.length})</h4>
                  ${p.milestones.length === 0 ? '<p class="small muted">None yet.</p>' : p.milestones.map(m => `
                    <label class="inline-check small" style="margin-bottom:4px">
                      <input type="checkbox" data-toggle-ms="${p.id}|${m.id}" ${m.isCompleted ? 'checked' : ''} />
                      <span>${esc(m.title)} ${m.dueDateUtc ? `(${formatDate(m.dueDateUtc)})` : ''}</span>
                    </label>`).join('')}
                </div>
                <div>
                  <h4 class="small muted">TASKS (${p.tasks.length})</h4>
                  ${p.tasks.length === 0 ? '<p class="small muted">None yet.</p>' : p.tasks.map(t => `
                    <label class="inline-check small" style="margin-bottom:4px">
                      <input type="checkbox" data-toggle-task="${p.id}|${t.id}" ${t.isCompleted ? 'checked' : ''} />
                      <span>${esc(t.title)}</span>
                    </label>`).join('')}
                </div>
                <div>
                  <h4 class="small muted">DEMONSTRATED SKILLS (${p.skillLinks.length})</h4>
                  ${p.skillLinks.length === 0 ? '<p class="small muted">Link a course or topic.</p>' : p.skillLinks.map(s => `
                    <div class="small" style="margin-bottom:4px">
                      <strong>${esc(s.topicTitle || s.courseTitle || 'Skill')}</strong>
                      ${s.topicStage ? stageBadge(s.topicStage) : ''}
                      ${s.skillNote ? `<div class="muted">${esc(s.skillNote)}</div>` : ''}
                    </div>`).join('')}
                </div>
              </div>
              ${(p.technicalChallenges || p.lessonsLearned) ? `
                <div class="grid grid-2 small" style="margin-top:0.75rem;padding-top:0.65rem;border-top:1px solid var(--border)">
                  <div><strong>Technical Challenges:</strong> ${esc(p.technicalChallenges || '—')}</div>
                  <div><strong>Lessons Learned:</strong> ${esc(p.lessonsLearned || '—')}</div>
                </div>` : ''}
            </article>
          `).join('')}</div>`
      }
    `;

    container.querySelector('#new-proj-btn').addEventListener('click', () => openProjectModal(null, load));
    container.querySelectorAll('[data-edit-proj]').forEach(b => b.addEventListener('click', () => openProjectModal(projects.find(x => x.id === b.dataset.editProj), load)));
    container.querySelectorAll('[data-del-proj]').forEach(b => b.addEventListener('click', () => {
      confirmDialog('Delete Project', `Delete "${b.dataset.name}"?`, async () => {
        await api.del(`/projects/${b.dataset.delProj}`);
        toast('Project deleted', 'success');
        await load();
      });
    }));

    container.querySelectorAll('[data-add-task]').forEach(b => b.addEventListener('click', () => {
      openModal('Add Project Task', `
        <form id="pt-form" class="form-stack">
          <label><span>Task Title</span><input type="text" name="title" required /></label>
          <div class="modal-actions"><button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button><button type="submit" class="btn btn-primary">Add</button></div>
        </form>
      `, (body) => {
        body.querySelector('#m-cancel').addEventListener('click', closeModal);
        body.querySelector('#pt-form').addEventListener('submit', async (e) => {
          e.preventDefault();
          await api.post(`/projects/${b.dataset.addTask}/tasks`, { title: new FormData(e.target).get('title'), isCompleted: false, sortOrder: 1 });
          closeModal();
          await load();
        });
      });
    }));

    container.querySelectorAll('[data-add-ms]').forEach(b => b.addEventListener('click', () => {
      openModal('Add Milestone', `
        <form id="pm-form" class="form-stack">
          <label><span>Milestone Title</span><input type="text" name="title" required /></label>
          <label><span>Due Date</span><input type="date" name="dueDate" /></label>
          <div class="modal-actions"><button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button><button type="submit" class="btn btn-primary">Add</button></div>
        </form>
      `, (body) => {
        body.querySelector('#m-cancel').addEventListener('click', closeModal);
        body.querySelector('#pm-form').addEventListener('submit', async (e) => {
          e.preventDefault();
          const fd = new FormData(e.target);
          await api.post(`/projects/${b.dataset.addMs}/milestones`, {
            title: fd.get('title'),
            dueDateUtc: fd.get('dueDate') ? new Date(fd.get('dueDate')).toISOString() : null,
            isCompleted: false,
            sortOrder: 1
          });
          closeModal();
          await load();
        });
      });
    }));

    container.querySelectorAll('[data-link-skill]').forEach(b => b.addEventListener('click', () => {
      openModal('Link Demonstrated Skill / Competency', `
        <form id="ps-form" class="form-stack">
          <label><span>Course (optional)</span>
            <select name="courseId"><option value="">Select Course</option>${courses.map(c => `<option value="${c.id}">${esc(c.title)}</option>`).join('')}</select>
          </label>
          <label><span>Specific Topic (optional)</span>
            <select name="topicId"><option value="">Select Topic</option>${topics.map(t => `<option value="${t.id}">${esc(t.courseTitle)} &rarr; ${esc(t.title)}</option>`).join('')}</select>
          </label>
          <label><span>How was this skill applied?</span><input type="text" name="skillNote" placeholder="e.g., Built JWT auth middleware and EF Core migrations" /></label>
          <div class="modal-actions"><button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button><button type="submit" class="btn btn-primary">Link Skill</button></div>
        </form>
      `, (body) => {
        body.querySelector('#m-cancel').addEventListener('click', closeModal);
        body.querySelector('#ps-form').addEventListener('submit', async (e) => {
          e.preventDefault();
          const fd = new FormData(e.target);
          try {
            await api.post(`/projects/${b.dataset.linkSkill}/skills`, {
              courseId: fd.get('courseId') || null,
              topicId: fd.get('topicId') || null,
              skillNote: fd.get('skillNote')
            });
            closeModal();
            toast('Skill linked to project', 'success');
            await load();
          } catch (err) { toast(err.message, 'error'); }
        });
      });
    }));

    container.querySelectorAll('[data-toggle-task]').forEach(cb => cb.addEventListener('change', async () => {
      const [pid, tid] = cb.dataset.toggleTask.split('|');
      const proj = projects.find(x => x.id === pid);
      const task = proj.tasks.find(x => x.id === tid);
      await api.put(`/projects/${pid}/tasks/${tid}`, { milestoneId: task.milestoneId, title: task.title, isCompleted: cb.checked, sortOrder: task.sortOrder });
      await load();
    }));

    container.querySelectorAll('[data-toggle-ms]').forEach(cb => cb.addEventListener('change', async () => {
      const [pid, mid] = cb.dataset.toggleMs.split('|');
      const proj = projects.find(x => x.id === pid);
      const ms = proj.milestones.find(x => x.id === mid);
      await api.put(`/projects/${pid}/milestones/${mid}`, { title: ms.title, description: ms.description, dueDateUtc: ms.dueDateUtc, isCompleted: cb.checked, sortOrder: ms.sortOrder });
      await load();
    }));
  };

  await load();
}

function openProjectModal(existing, onSaved) {
  const templates = [
    { label: 'Beginner — Console Calculator CLI', name: 'Console Calculator CLI', tech: 'C#, .NET 10', desc: 'Interactive command-line calculator validating numeric input, handling division-by-zero cleanly, and keeping calculation history in a List<string>.' },
    { label: 'Beginner — Student Records & Inventory CLI', name: 'Student & Inventory CLI', tech: 'C#, Collections, LINQ', desc: 'Menu-driven CLI managing student grades or product inventory using Dictionary<string, T>, records, and LINQ filtering.' },
    { label: 'Early Backend — REST CRUD API with Validation', name: 'Validated Notes & Tasks REST API', tech: 'C#, ASP.NET Core, Swagger', desc: 'Clean ASP.NET Core Web API with separate Request/Response DTOs, DataAnnotations validation, RFC 7807 ProblemDetails, and accurate HTTP status codes.' },
    { label: 'Intermediate — PostgreSQL + JWT RBAC Inventory API', name: 'Inventory & Orders Backend API', tech: 'C#, ASP.NET Core, EF Core, PostgreSQL, JWT, xUnit', desc: 'Authenticated multi-user backend persisted in PostgreSQL with EF Core migrations, ACID checkout transactions, RBAC + ownership checks, and xUnit integration tests.' },
    { label: 'Advanced Capstone — Dockerized Multi-User Backend', name: 'Production Multi-User Backend Capstone', tech: 'C#, ASP.NET Core, PostgreSQL, Docker, GitHub Actions', desc: 'Complete deployed multi-user backend with JWT auth, per-user isolation, rate limiting, DB-aware /health checks, xUnit CI pipeline, and multi-stage Dockerfile.' }
  ];

  openModal(existing ? 'Edit Project' : 'New Portfolio Project', `
    <form id="proj-form" class="form-stack">
      ${!existing ? `
        <label><span>Optional Progressive Project Blueprint (editable)</span>
          <select id="proj-template-sel">
            <option value="">Start from blank custom project...</option>
            ${templates.map((t, i) => `<option value="${i}">${esc(t.label)}</option>`).join('')}
          </select>
        </label>` : ''}
      <label><span>Project Name</span><input type="text" name="name" required value="${esc(existing?.name || '')}" /></label>
      <label><span>Description</span><textarea name="description">${esc(existing?.description || '')}</textarea></label>
      <div class="form-row">
        <label><span>Technologies (comma-separated)</span><input type="text" name="technologies" value="${esc((existing?.technologies || []).join(', '))}" placeholder="C#, ASP.NET Core, PostgreSQL" /></label>
        <label><span>Status</span>
          <select name="status">${['Planned', 'Active', 'Completed', 'Archived'].map(s => `<option value="${s}" ${existing?.status === s ? 'selected' : ''}>${s}</option>`).join('')}</select>
        </label>
      </div>
      <div class="form-row">
        <label><span>GitHub Repo URL</span><input type="url" name="gitHubRepoUrl" value="${esc(existing?.gitHubRepoUrl || '')}" /></label>
        <label><span>Deployment URL</span><input type="url" name="deploymentUrl" value="${esc(existing?.deploymentUrl || '')}" /></label>
      </div>
      <label><span>Technical Challenges</span><textarea name="technicalChallenges">${esc(existing?.technicalChallenges || '')}</textarea></label>
      <label><span>Lessons Learned</span><textarea name="lessonsLearned">${esc(existing?.lessonsLearned || '')}</textarea></label>
      <div class="modal-actions">
        <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
        <button type="submit" class="btn btn-primary">Save Project</button>
      </div>
    </form>
  `, (body) => {
    body.querySelector('#m-cancel').addEventListener('click', closeModal);
    body.querySelector('#proj-template-sel')?.addEventListener('change', (e) => {
      const tpl = templates[Number(e.target.value)];
      if (!tpl) return;
      const form = body.querySelector('#proj-form');
      form.querySelector('[name="name"]').value = tpl.name;
      form.querySelector('[name="description"]').value = tpl.desc;
      form.querySelector('[name="technologies"]').value = tpl.tech;
    });
    body.querySelector('#proj-form').addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      const payload = {
        name: fd.get('name'),
        description: fd.get('description'),
        technologies: String(fd.get('technologies') || '').split(',').map(x => x.trim()).filter(Boolean),
        skillsPractised: [],
        gitHubRepoUrl: fd.get('gitHubRepoUrl'),
        deploymentUrl: fd.get('deploymentUrl'),
        status: fd.get('status'),
        technicalChallenges: fd.get('technicalChallenges'),
        lessonsLearned: fd.get('lessonsLearned')
      };
      if (existing) await api.put(`/projects/${existing.id}`, payload);
      else await api.post('/projects', payload);
      closeModal();
      toast('Project saved', 'success');
      await onSaved();
    });
  });
}

// ================== REVISION CENTRE ==================
export async function renderRevisions(container) {
  let dueOnly = false;
  const topics = await api.get('/topics');

  const load = async () => {
    const [items, history] = await Promise.all([
      api.get(`/revisions?dueOnly=${dueOnly}`),
      api.get('/revisions/history')
    ]);

    container.innerHTML = `
      <div class="toolbar">
        <div class="toolbar-filters">
          <label class="inline-check"><input type="checkbox" id="rev-due-only" ${dueOnly ? 'checked' : ''} /> Show Due Only</label>
        </div>
        <button class="btn btn-primary" id="schedule-topic-btn">+ Schedule Topic for Revision</button>
      </div>

      ${items.length === 0
        ? '<div class="empty-state" style="margin-bottom:1rem">No topics scheduled for revision yet. Completing lessons or assessments automatically adds topics here, or click "+ Schedule Topic".</div>'
        : `<div class="grid grid-2" style="margin-bottom:1.2rem">${items.map(r => `
            <article class="card">
              <div class="card-header">
                <div>
                  <div class="small muted">${esc(r.courseTitle)}</div>
                  <h3>${esc(r.topicTitle)}</h3>
                </div>
                <div style="display:flex;gap:4px">
                  ${stageBadge(r.competencyStage)}
                  <span class="badge ${r.isOverdue ? 'badge-danger' : r.isDueNow ? 'badge-warning' : 'badge-info'}">
                    ${r.isOverdue ? 'Overdue' : r.isDueNow ? 'Due Now' : `Next: ${formatDate(r.nextDueAtUtc)}`}
                  </span>
                </div>
              </div>
              <div class="small muted" style="margin-bottom:0.65rem">
                Intervals: [${r.intervalsDays.join(', ')}] days &middot; Step ${r.currentStepIndex + 1}/${r.intervalsDays.length} &middot; Streak: ${r.consecutivePasses}
              </div>
              ${r.revisionSummaryMarkdown ? `<details style="margin-bottom:0.75rem"><summary class="small" style="cursor:pointer;color:var(--primary)">Reveal Revision Summary</summary><div style="margin-top:0.5rem">${renderMarkdown(r.revisionSummaryMarkdown)}</div></details>` : ''}
              ${r.quickReviewQuestions.length > 0 ? `<details style="margin-bottom:0.75rem"><summary class="small" style="cursor:pointer;color:var(--primary)">Quick Recall Prompts (${r.quickReviewQuestions.length})</summary><ul class="small" style="margin-top:0.4rem">${r.quickReviewQuestions.map(q => `<li>${esc(q.promptMarkdown)}</li>`).join('')}</ul></details>` : ''}
              <div style="display:flex;gap:0.4rem">
                <button class="btn btn-sm btn-primary" data-do-review="${r.scheduleId}" data-title="${esc(r.topicTitle)}">Log Recall Review</button>
                <button class="btn btn-sm btn-ghost" data-edit-intervals="${r.scheduleId}" data-cur="${r.intervalsDays.join(',')}">Custom Intervals</button>
              </div>
            </article>
          `).join('')}</div>`
      }

      <section class="card">
        <div class="card-header"><h3>Revision History</h3></div>
        ${history.length === 0
          ? '<p class="muted small">No completed reviews yet.</p>'
          : `<div class="table-wrap"><table>
              <thead><tr><th>Topic</th><th>Date</th><th>Recall</th><th>Outcome</th><th>Interval Shift</th><th>Notes</th></tr></thead>
              <tbody>${history.map(h => `
                <tr>
                  <td><strong>${esc(h.topicTitle)}</strong></td>
                  <td class="small muted">${formatDateTime(h.reviewedAtUtc)}</td>
                  <td>${h.recallRating} / 5</td>
                  <td><span class="badge ${h.outcome === 'Passed' ? 'badge-success' : h.outcome === 'Struggled' ? 'badge-warning' : 'badge-danger'}">${esc(h.outcome)}</span></td>
                  <td class="small">${h.intervalBeforeDays}d &rarr; ${h.intervalAfterDays}d</td>
                  <td class="small muted">${esc(h.notes || '—')}</td>
                </tr>`).join('')}
              </tbody>
            </table></div>`
        }
      </section>
    `;

    container.querySelector('#rev-due-only').addEventListener('change', e => { dueOnly = e.target.checked; load(); });
    container.querySelector('#schedule-topic-btn').addEventListener('click', () => {
      openModal('Schedule Topic for Revision', `
        <form id="sch-form" class="form-stack">
          <label><span>Topic</span>
            <select name="topicId" required>${topics.map(t => `<option value="${t.id}">${esc(t.courseTitle)} &rarr; ${esc(t.title)}</option>`).join('')}</select>
          </label>
          <label class="inline-check"><input type="checkbox" name="dueNow" checked /> Mark due immediately</label>
          <div class="modal-actions"><button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button><button type="submit" class="btn btn-primary">Schedule</button></div>
        </form>
      `, (body) => {
        body.querySelector('#m-cancel').addEventListener('click', closeModal);
        body.querySelector('#sch-form').addEventListener('submit', async (e) => {
          e.preventDefault();
          const fd = new FormData(e.target);
          await api.post(`/revisions/topic/${fd.get('topicId')}/schedule?dueNow=${fd.get('dueNow') === 'on'}`);
          closeModal();
          toast('Topic added to Revision Centre', 'success');
          await load();
        });
      });
    });

    container.querySelectorAll('[data-do-review]').forEach(btn => {
      btn.addEventListener('click', () => {
        openModal(`Log Revision: ${btn.dataset.title}`, `
          <form id="rev-log-form" class="form-stack">
            <label><span>Self-Assessed Recall (1 = forgot, 5 = effortless recall)</span>
              <select name="recallRating">${[5, 4, 3, 2, 1].map(n => `<option value="${n}">${n} / 5</option>`).join('')}</select>
            </label>
            <label><span>Outcome</span>
              <select name="outcome">
                <option value="Passed">Passed (advance interval)</option>
                <option value="Struggled">Struggled (shorten interval)</option>
                <option value="Failed">Failed (reset to day 1 &amp; mark Needs Revision)</option>
              </select>
            </label>
            <label><span>Review Notes</span><textarea name="notes" placeholder="What did you recall easily vs forget?"></textarea></label>
            <div class="modal-actions"><button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button><button type="submit" class="btn btn-primary">Save Review</button></div>
          </form>
        `, (body) => {
          body.querySelector('#m-cancel').addEventListener('click', closeModal);
          body.querySelector('#rev-log-form').addEventListener('submit', async (e) => {
            e.preventDefault();
            const fd = new FormData(e.target);
            const outcome = fd.get('outcome');
            await api.post(`/revisions/${btn.dataset.doReview}/review`, {
              recallRating: Number(fd.get('recallRating')),
              outcome,
              notes: fd.get('notes')
            });
            closeModal();
            toast(outcome === 'Failed' ? 'Revision logged — topic returned to Needs Revision' : 'Revision logged & next date scheduled', 'success');
            await load();
          });
        });
      });
    });

    container.querySelectorAll('[data-edit-intervals]').forEach(btn => {
      btn.addEventListener('click', () => {
        openModal('Customize Revision Intervals', `
          <form id="int-form" class="form-stack">
            <label><span>Intervals in days (comma-separated)</span><input type="text" name="intervals" required value="${esc(btn.dataset.cur)}" /></label>
            <div class="modal-actions"><button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button><button type="submit" class="btn btn-primary">Update</button></div>
          </form>
        `, (body) => {
          body.querySelector('#m-cancel').addEventListener('click', closeModal);
          body.querySelector('#int-form').addEventListener('submit', async (e) => {
            e.preventDefault();
            const vals = String(new FormData(e.target).get('intervals')).split(',').map(x => Number(x.trim())).filter(n => n > 0);
            await api.put(`/revisions/${btn.dataset.editIntervals}/intervals`, { intervalsDays: vals });
            closeModal();
            toast('Intervals updated', 'success');
            await load();
          });
        });
      });
    });
  };

  await load();
}

// ================== SETTINGS & DYNAMIC TAXONOMY ==================
export async function renderSettings(container, onProfileUpdated) {
  const [profile, categories, technologies] = await Promise.all([
    api.get('/auth/me'),
    api.get('/categories'),
    api.get('/technologies')
  ]);

  container.innerHTML = `
    <div class="hub-header">
      <div>
        <h1 style="margin:0">Settings &amp; Preferences</h1>
        <p>Customize your study timer, spaced-repetition intervals, theme, and custom learning domains.</p>
      </div>
    </div>
    <div class="grid grid-2" style="margin-bottom:1.25rem">
      <section class="card">
        <h3>Profile, Timer &amp; Spaced Repetition</h3>
        <form id="settings-form" class="form-stack">
          <label><span>Display Name</span><input type="text" name="displayName" value="${esc(profile.displayName)}" /></label>
          <div class="form-row">
            <label><span>Focus Session (minutes)</span><input type="number" name="focusDurationMinutes" min="5" max="180" value="${profile.focusDurationMinutes}" /></label>
            <label><span>Break Duration (minutes)</span><input type="number" name="breakDurationMinutes" min="1" max="60" value="${profile.breakDurationMinutes}" /></label>
          </div>
          <label><span>Default Revision Intervals (days, comma-separated)</span>
            <input type="text" name="intervals" value="${profile.revisionIntervalsDays.join(', ')}" />
          </label>
          <label><span>Theme (5 Curated Themes)</span>
            <input type="hidden" name="themePreference" id="settings-theme-val" value="${esc(normalizeThemeId(profile.themePreference))}" />
            <div class="theme-cards" id="settings-theme-cards">
              ${THEMES.map(t => {
                const active = normalizeThemeId(profile.themePreference) === t.id;
                return `<button type="button" class="theme-card-btn ${active ? 'active' : ''}" data-pick-setting-theme="${t.id}">
                  <span class="theme-swatch" data-theme-pick="${t.id}" style="pointer-events:none"></span>
                  <span>${esc(t.label)}</span>
                </button>`;
              }).join('')}
            </div>
          </label>
          <button type="submit" class="btn btn-primary">Save Settings</button>
        </form>
      </section>

      <section class="card">
        <h3>Extensible Learning Domains</h3>
        <p class="small muted">Add new categories, languages, frameworks, or engineering disciplines without touching code or database schemas.</p>

        <h4 class="small" style="margin-top:0.75rem">Course Categories</h4>
        <div style="display:flex;gap:4px;flex-wrap:wrap;margin-bottom:0.6rem">
          ${categories.map(c => `<span class="badge">${esc(c.name)} (${c.courseCount})</span>`).join('')}
        </div>
        <form id="cat-form" style="display:flex;gap:0.5rem;margin-bottom:1rem">
          <input type="text" name="name" required placeholder="e.g., AI & Machine Learning, Cybersecurity" />
          <button type="submit" class="btn btn-secondary">Add</button>
        </form>

        <h4 class="small">Technologies &amp; Languages</h4>
        <div style="display:flex;gap:4px;flex-wrap:wrap;margin-bottom:0.6rem">
          ${technologies.map(t => `<span class="badge badge-primary">${esc(t.name)} (${esc(t.kind)})</span>`).join('')}
        </div>
        <form id="tech-form" style="display:flex;gap:0.5rem">
          <input type="text" name="name" required placeholder="e.g., Python, Rust, Kubernetes" />
          <select name="kind" style="width:140px">
            ${['Language', 'Framework', 'Tool', 'Database', 'Cloud', 'Discipline'].map(k => `<option value="${k}">${k}</option>`).join('')}
          </select>
          <button type="submit" class="btn btn-secondary">Add</button>
        </form>

        <div style="margin-top:1.1rem;padding-top:0.9rem;border-top:1px solid var(--border)">
          <h4 class="small">Starter Curriculum Updates</h4>
          <p class="small muted">Safely import the redesigned 6-stage DAYRO Academy starter curriculum and newly authored lessons alongside your existing courses without modifying or deleting any progress.</p>
          <button type="button" class="btn btn-secondary btn-sm" id="sync-starter-btn">Sync New Starter Lessons</button>
        </div>
      </section>
    </div>
  `;

  container.querySelectorAll('[data-pick-setting-theme]').forEach(btn => {
    btn.addEventListener('click', () => {
      const val = btn.dataset.pickSettingTheme;
      container.querySelector('#settings-theme-val').value = val;
      container.querySelectorAll('[data-pick-setting-theme]').forEach(b => b.classList.toggle('active', b === btn));
      document.documentElement.setAttribute('data-theme', val);
    });
  });

  container.querySelector('#settings-form').addEventListener('submit', async (e) => {
    e.preventDefault();
    const fd = new FormData(e.target);
    const intervals = String(fd.get('intervals') || '').split(',').map(x => Number(x.trim())).filter(n => n > 0);
    const updated = await api.put('/auth/settings', {
      displayName: fd.get('displayName'),
      focusDurationMinutes: Number(fd.get('focusDurationMinutes')) || 25,
      breakDurationMinutes: Number(fd.get('breakDurationMinutes')) || 5,
      revisionIntervalsDays: intervals,
      themePreference: fd.get('themePreference')
    });
    toast('Settings updated', 'success');
    onProfileUpdated(updated);
  });

  container.querySelector('#cat-form').addEventListener('submit', async (e) => {
    e.preventDefault();
    try {
      await api.post('/categories', { name: new FormData(e.target).get('name') });
      toast('Category added', 'success');
      await renderSettings(container, onProfileUpdated);
    } catch (err) { toast(err.message, 'error'); }
  });

  container.querySelector('#tech-form').addEventListener('submit', async (e) => {
    e.preventDefault();
    const fd = new FormData(e.target);
    try {
      await api.post('/technologies', { name: fd.get('name'), kind: fd.get('kind') });
      toast('Technology added', 'success');
      await renderSettings(container, onProfileUpdated);
    } catch (err) { toast(err.message, 'error'); }
  });

  container.querySelector('#sync-starter-btn')?.addEventListener('click', async (e) => {
    const btn = e.currentTarget;
    btn.disabled = true;
    try {
      const res = await api.post('/curriculum/sync-starter-content');
      toast(res.addedTopics > 0
        ? `Imported ${res.addedTopics} newly authored starter topic(s) into empty modules!`
        : 'Your starter curriculum is already up to date.', 'success');
    } catch (err) { toast(err.message, 'error'); }
    finally { btn.disabled = false; }
  });
}

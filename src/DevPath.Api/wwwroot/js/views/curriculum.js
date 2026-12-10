import { api } from '../api.js';
import { esc, safeUrl, renderMarkdown, renderCodeBlock, bindCopyButtons, stageBadge, tierBadge, toast, openModal, closeModal, confirmDialog } from '../utils.js';

// ================== LEARNING PATHS ==================
export async function renderLearningPaths(container, navigate) {
  const [paths, allCourses] = await Promise.all([
    api.get('/learning-paths?includeArchived=true'),
    api.get('/courses?includeArchived=false')
  ]);

  let selectedPathId = paths[0]?.id || null;
  let detail = selectedPathId ? await api.get(`/learning-paths/${selectedPathId}`) : null;

  const draw = async () => {
    container.innerHTML = `
      <div class="toolbar">
        <div>
          <p class="muted" style="margin:0">Organize reusable courses into language-agnostic career or engineering learning paths.</p>
        </div>
        <button class="btn btn-primary" id="new-path-btn">+ New Learning Path</button>
      </div>

      ${paths.length === 0
        ? '<div class="empty-state">No learning paths yet. Create your first path (e.g., C# Backend, Python, DevOps, AI/ML).</div>'
        : `<div class="split-layout">
            <div class="card">
              <div class="card-header"><h3>Your Paths (${paths.length})</h3></div>
              <div class="form-stack">
                ${paths.map(p => `
                  <div class="tree-topic-item ${p.id === selectedPathId ? 'active' : ''}" data-select-path="${p.id}" style="border:1px solid var(--border);border-radius:6px;flex-direction:column;align-items:stretch">
                    <div style="display:flex;justify-content:space-between;align-items:center">
                      <strong>${esc(p.title)}</strong>
                      <span class="badge">${p.progressPercent}%</span>
                    </div>
                    <div class="small muted">${esc(p.targetDiscipline || 'General')} &middot; ${p.totalCourses} courses</div>
                  </div>
                `).join('')}
              </div>
            </div>

            <div class="card">
              ${!detail ? '<div class="empty-state">Select a learning path.</div>' : `
                <div class="card-header">
                  <div>
                    <h3>${esc(detail.title)}</h3>
                    <div class="small muted">${esc(detail.targetDiscipline)} &middot; Est. ${detail.estimatedHours}h &middot; Progress: ${detail.progressPercent}%</div>
                  </div>
                  <div class="toolbar-filters">
                    <button class="btn btn-sm btn-primary" id="attach-course-btn">+ Add Course</button>
                    <button class="btn btn-sm btn-secondary" id="edit-path-btn">Edit</button>
                    <button class="btn btn-sm btn-danger" id="delete-path-btn">Delete</button>
                  </div>
                </div>
                <p>${esc(detail.description)}</p>
                <div class="alert" style="margin-bottom:1rem"><strong>Completion Criteria:</strong> ${esc(detail.completionCriteria)}</div>
                <div class="progress-track" style="margin-bottom:1rem"><div class="progress-fill ${detail.progressPercent >= 100 ? 'success' : ''}" style="width:${detail.progressPercent}%"></div></div>

                ${detail.courses.length === 0
                  ? '<div class="empty-state">No courses attached yet. Add existing courses or create new ones in Courses.</div>'
                  : `<div class="table-wrap"><table>
                      <thead><tr><th>#</th><th>Course</th><th>Type</th><th>Prerequisite</th><th>Progress</th><th>Actions</th></tr></thead>
                      <tbody>${detail.courses.map((c, idx) => `
                        <tr>
                          <td>${c.sortOrder}</td>
                          <td>
                            <a href="#curriculum" data-open-course="${c.courseId}"><strong>${esc(c.courseTitle)}</strong></a>
                            <div class="small muted">${esc(c.technology)} &middot; ${esc(c.difficulty)} &middot; ${c.masteredTopics}/${c.totalTopics} mastered</div>
                          </td>
                          <td><span class="badge ${c.isRequired ? 'badge-primary' : ''}">${c.isRequired ? 'Required' : 'Optional'}</span></td>
                          <td class="small muted">${esc(c.prerequisiteCourseTitle || 'None')}</td>
                          <td style="min-width:120px">
                            <div class="small">${c.courseProgressPercent}%</div>
                            <div class="progress-track"><div class="progress-fill" style="width:${c.courseProgressPercent}%"></div></div>
                          </td>
                          <td>
                            <div style="display:flex;gap:4px">
                              ${idx > 0 ? `<button class="btn btn-sm btn-ghost" data-move-up="${c.courseId}" title="Move Up">&uarr;</button>` : ''}
                              <button class="btn btn-sm btn-secondary" data-open-course="${c.courseId}">Study</button>
                              <button class="btn btn-sm btn-danger" data-detach="${c.courseId}">Remove</button>
                            </div>
                          </td>
                        </tr>`).join('')}
                      </tbody>
                    </table></div>`
                }
              `}
            </div>
          </div>`
      }
    `;

    container.querySelector('#new-path-btn')?.addEventListener('click', () => openPathModal(null, async () => renderLearningPaths(container, navigate)));
    container.querySelector('#edit-path-btn')?.addEventListener('click', () => openPathModal(detail, async () => renderLearningPaths(container, navigate)));
    container.querySelector('#delete-path-btn')?.addEventListener('click', () => {
      confirmDialog('Delete Learning Path', `Delete "${detail.title}"? Courses inside it will NOT be deleted.`, async () => {
        await api.del(`/learning-paths/${detail.id}`);
        toast('Learning path deleted', 'success');
        await renderLearningPaths(container, navigate);
      });
    });

    container.querySelectorAll('[data-select-path]').forEach(el => {
      el.addEventListener('click', async () => {
        selectedPathId = el.dataset.selectPath;
        detail = await api.get(`/learning-paths/${selectedPathId}`);
        await draw();
      });
    });

    container.querySelectorAll('[data-open-course]').forEach(el => {
      el.addEventListener('click', (e) => {
        e.preventDefault();
        navigate('curriculum', { courseId: el.dataset.openCourse });
      });
    });

    container.querySelector('#attach-course-btn')?.addEventListener('click', () => {
      openModal('Attach Course to Path', `
        <form id="attach-form" class="form-stack">
          <label><span>Course</span>
            <select name="courseId" required>
              ${allCourses.map(c => `<option value="${c.id}">${esc(c.title)} (${esc(c.technology || 'General')})</option>`).join('')}
            </select>
          </label>
          <div class="form-row">
            <label><span>Order</span><input type="number" name="sortOrder" value="${detail.courses.length + 1}" min="1" /></label>
            <label><span>Prerequisite Course (optional)</span>
              <select name="prerequisiteCourseId">
                <option value="">None</option>
                ${detail.courses.map(c => `<option value="${c.courseId}">${esc(c.courseTitle)}</option>`).join('')}
              </select>
            </label>
          </div>
          <label class="inline-check"><input type="checkbox" name="isRequired" checked /> Required for path completion</label>
          <div class="modal-actions">
            <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
            <button type="submit" class="btn btn-primary">Attach Course</button>
          </div>
        </form>
      `, (body) => {
        body.querySelector('#m-cancel').addEventListener('click', closeModal);
        body.querySelector('#attach-form').addEventListener('submit', async (e) => {
          e.preventDefault();
          const fd = new FormData(e.target);
          try {
            detail = await api.post(`/learning-paths/${detail.id}/courses`, {
              courseId: fd.get('courseId'),
              sortOrder: Number(fd.get('sortOrder')) || 1,
              isRequired: fd.get('isRequired') === 'on',
              prerequisiteCourseId: fd.get('prerequisiteCourseId') || null
            });
            closeModal();
            toast('Course added to learning path', 'success');
            await draw();
          } catch (err) { toast(err.message, 'error'); }
        });
      });
    });

    container.querySelectorAll('[data-detach]').forEach(btn => {
      btn.addEventListener('click', async () => {
        await api.del(`/learning-paths/${detail.id}/courses/${btn.dataset.detach}`);
        detail = await api.get(`/learning-paths/${detail.id}`);
        toast('Course removed from path', 'success');
        await draw();
      });
    });

    container.querySelectorAll('[data-move-up]').forEach(btn => {
      btn.addEventListener('click', async () => {
        const idx = detail.courses.findIndex(c => c.courseId === btn.dataset.moveUp);
        if (idx <= 0) return;
        const reordered = [...detail.courses];
        [reordered[idx - 1], reordered[idx]] = [reordered[idx], reordered[idx - 1]];
        const payload = reordered.map((c, i) => ({ id: c.linkId, sortOrder: i + 1 }));
        detail = await api.put(`/learning-paths/${detail.id}/courses/reorder`, payload);
        await draw();
      });
    });
  };

  await draw();
}

function openPathModal(existing, onSaved) {
  openModal(existing ? 'Edit Learning Path' : 'Create Learning Path', `
    <form id="path-form" class="form-stack">
      <label><span>Title</span><input type="text" name="title" required value="${esc(existing?.title || '')}" placeholder="e.g., Python Backend & Data Engineering" /></label>
      <label><span>Target Discipline</span><input type="text" name="targetDiscipline" value="${esc(existing?.targetDiscipline || '')}" placeholder="e.g., Backend Engineering, DevOps, AI/ML" /></label>
      <label><span>Description</span><textarea name="description">${esc(existing?.description || '')}</textarea></label>
      <div class="form-row">
        <label><span>Estimated Hours</span><input type="number" name="estimatedHours" step="1" min="0" value="${existing?.estimatedHours ?? 80}" /></label>
        <label><span>Completion Criteria</span><input type="text" name="completionCriteria" value="${esc(existing?.completionCriteria || 'Master all required courses and build a capstone project.')}" /></label>
      </div>
      <div class="modal-actions">
        <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
        <button type="submit" class="btn btn-primary">Save</button>
      </div>
    </form>
  `, (body) => {
    body.querySelector('#m-cancel').addEventListener('click', closeModal);
    body.querySelector('#path-form').addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      const payload = {
        title: fd.get('title'),
        targetDiscipline: fd.get('targetDiscipline'),
        description: fd.get('description'),
        estimatedHours: Number(fd.get('estimatedHours')) || 0,
        completionCriteria: fd.get('completionCriteria'),
        isArchived: existing?.isArchived || false
      };
      try {
        if (existing) await api.put(`/learning-paths/${existing.id}`, payload);
        else await api.post('/learning-paths', payload);
        closeModal();
        toast('Learning path saved', 'success');
        await onSaved();
      } catch (err) { toast(err.message, 'error'); }
    });
  });
}

// ================== COURSES ==================
export async function renderCourses(container, navigate) {
  const categories = await api.get('/categories');
  let filters = { q: '', status: '', includeArchived: false };

  const load = async () => {
    const qs = new URLSearchParams();
    if (filters.q) qs.set('q', filters.q);
    if (filters.status) qs.set('status', filters.status);
    if (filters.includeArchived) qs.set('includeArchived', 'true');
    const courses = await api.get(`/courses?${qs.toString()}`);

    container.innerHTML = `
      <div class="toolbar">
        <div class="toolbar-filters">
          <input type="text" id="course-search" placeholder="Search courses or technologies..." value="${esc(filters.q)}" style="width:240px" />
          <select id="course-status-filter" style="width:150px">
            <option value="">All Statuses</option>
            ${['NotStarted', 'Active', 'Paused', 'Completed', 'Archived'].map(s =>
              `<option value="${s}" ${filters.status === s ? 'selected' : ''}>${s}</option>`).join('')}
          </select>
          <label class="inline-check small"><input type="checkbox" id="show-archived" ${filters.includeArchived ? 'checked' : ''} /> Show Archived</label>
        </div>
        <button class="btn btn-primary" id="new-course-btn">+ New Course</button>
      </div>

      ${courses.length === 0
        ? '<div class="empty-state">No courses match your filters. Create a course for any language, framework, or discipline.</div>'
        : `<div class="grid grid-3">${courses.map(c => `
            <article class="card interactive" style="display:flex;flex-direction:column;justify-content:space-between;gap:0.75rem">
              <div>
                <div style="display:flex;justify-content:space-between;gap:0.5rem;align-items:flex-start;margin-bottom:0.4rem">
                  <span class="badge badge-primary">${esc(c.technology || 'General')}</span>
                  <span class="badge ${c.status === 'Completed' ? 'badge-success' : c.status === 'Active' ? 'badge-info' : c.status === 'Paused' ? 'badge-warning' : ''}">${esc(c.status)}</span>
                </div>
                <h3 style="margin-bottom:0.35rem">${esc(c.title)}</h3>
                <p class="small muted">${esc(c.description)}</p>
                <div class="small muted" style="margin-bottom:0.5rem">
                  ${esc(c.difficulty)} &middot; ${c.moduleCount} modules &middot; ${c.topicCount} topics &middot; ${c.estimatedHours}h
                </div>
                <div style="display:flex;justify-content:space-between" class="small">
                  <span>Competency Progress</span><strong>${c.progressPercent}%</strong>
                </div>
                <div class="progress-track" style="margin-top:4px"><div class="progress-fill ${c.progressPercent >= 100 ? 'success' : ''}" style="width:${c.progressPercent}%"></div></div>
              </div>

              <div style="display:flex;gap:0.4rem;flex-wrap:wrap;padding-top:0.5rem;border-top:1px solid var(--border)">
                <button class="btn btn-sm btn-primary" data-open-curr="${c.id}">Open Curriculum</button>
                ${!c.isEnrolled ? `<button class="btn btn-sm btn-success" data-enrol="${c.id}">Enrol</button>` : ''}
                ${c.status === 'Active' ? `<button class="btn btn-sm btn-secondary" data-set-status="${c.id}" data-val="Paused">Pause</button>` : ''}
                ${c.status === 'Paused' || c.status === 'NotStarted' ? `<button class="btn btn-sm btn-secondary" data-set-status="${c.id}" data-val="Active">Resume</button>` : ''}
                <button class="btn btn-sm btn-ghost" data-edit-course="${c.id}">Edit</button>
                <button class="btn btn-sm btn-danger" data-del-course="${c.id}" data-title="${esc(c.title)}">Delete</button>
              </div>
            </article>
          `).join('')}</div>`
      }
    `;

    container.querySelector('#course-search').addEventListener('change', (e) => { filters.q = e.target.value; load(); });
    container.querySelector('#course-status-filter').addEventListener('change', (e) => { filters.status = e.target.value; load(); });
    container.querySelector('#show-archived').addEventListener('change', (e) => { filters.includeArchived = e.target.checked; load(); });
    container.querySelector('#new-course-btn').addEventListener('click', () => openCourseModal(null, categories, load));

    container.querySelectorAll('[data-open-curr]').forEach(b => b.addEventListener('click', () => navigate('curriculum', { courseId: b.dataset.openCurr })));
    container.querySelectorAll('[data-enrol]').forEach(b => b.addEventListener('click', async () => {
      await api.post(`/courses/${b.dataset.enrol}/enrol`);
      toast('Enrolled in course', 'success');
      await load();
    }));
    container.querySelectorAll('[data-set-status]').forEach(b => b.addEventListener('click', async () => {
      await api.patch(`/courses/${b.dataset.setStatus}/status`, { status: b.dataset.val });
      toast(`Course marked ${b.dataset.val}`, 'success');
      await load();
    }));
    container.querySelectorAll('[data-edit-course]').forEach(b => b.addEventListener('click', async () => {
      const detail = await api.get(`/courses/${b.dataset.editCourse}`);
      openCourseModal(detail, categories, load);
    }));
    container.querySelectorAll('[data-del-course]').forEach(b => b.addEventListener('click', () => {
      confirmDialog('Delete Course', `Permanently delete "${b.dataset.title}" and its modules/topics?`, async () => {
        await api.del(`/courses/${b.dataset.delCourse}`);
        toast('Course deleted', 'success');
        await load();
      });
    }));
  };

  await load();
}

function openCourseModal(existing, categories, onSaved) {
  openModal(existing ? 'Edit Course' : 'Create New Course', `
    <form id="course-form" class="form-stack">
      <label><span>Course Title</span><input type="text" name="title" required value="${esc(existing?.title || '')}" placeholder="e.g., Python FastAPI Backend, Docker & Containers" /></label>
      <div class="form-row">
        <label><span>Language / Technology</span><input type="text" name="technology" value="${esc(existing?.technology || '')}" placeholder="e.g., C#, Python, Go, SQL, Docker" /></label>
        <label><span>Category</span>
          <select name="categoryId">
            <option value="">Uncategorized</option>
            ${categories.map(cat => `<option value="${cat.id}" ${existing?.categoryId === cat.id ? 'selected' : ''}>${esc(cat.name)}</option>`).join('')}
          </select>
        </label>
      </div>
      <div class="form-row">
        <label><span>Difficulty</span>
          <select name="difficulty">
            ${['Beginner', 'Intermediate', 'Advanced'].map(d => `<option value="${d}" ${existing?.difficulty === d ? 'selected' : ''}>${d}</option>`).join('')}
          </select>
        </label>
        <label><span>Estimated Hours</span><input type="number" name="estimatedHours" min="0" step="1" value="${existing?.estimatedHours ?? 20}" /></label>
      </div>
      <label><span>Description</span><textarea name="description">${esc(existing?.description || '')}</textarea></label>
      <label><span>Learning Objectives (one per line)</span><textarea name="objectives">${esc((existing?.learningObjectives || []).join('\n'))}</textarea></label>
      <label><span>Prerequisites</span><input type="text" name="prerequisites" value="${esc(existing?.prerequisites || '')}" /></label>
      <label><span>Personal Notes</span><textarea name="personalNotes">${esc(existing?.personalNotes || '')}</textarea></label>
      ${existing ? `
        <div class="form-row">
          <label><span>Status</span>
            <select name="status">
              ${['NotStarted', 'Active', 'Paused', 'Completed', 'Archived'].map(s => `<option value="${s}" ${existing.status === s ? 'selected' : ''}>${s}</option>`).join('')}
            </select>
          </label>
          <label class="inline-check" style="margin-top:1.4rem"><input type="checkbox" name="isArchived" ${existing.isArchived ? 'checked' : ''} /> Archived</label>
        </div>` : ''}
      <div class="modal-actions">
        <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
        <button type="submit" class="btn btn-primary">Save Course</button>
      </div>
    </form>
  `, (body) => {
    body.querySelector('#m-cancel').addEventListener('click', closeModal);
    body.querySelector('#course-form').addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      const objectives = String(fd.get('objectives') || '').split(/\r?\n/).map(x => x.trim()).filter(Boolean);
      const payload = {
        title: fd.get('title'),
        technology: fd.get('technology'),
        categoryId: fd.get('categoryId') || null,
        difficulty: fd.get('difficulty'),
        estimatedHours: Number(fd.get('estimatedHours')) || 0,
        description: fd.get('description'),
        learningObjectives: objectives,
        prerequisites: fd.get('prerequisites'),
        personalNotes: fd.get('personalNotes'),
        status: fd.get('status') || 'Active',
        isArchived: fd.get('isArchived') === 'on'
      };
      try {
        if (existing) await api.put(`/courses/${existing.id}`, payload);
        else await api.post('/courses', payload);
        closeModal();
        toast('Course saved', 'success');
        await onSaved();
      } catch (err) { toast(err.message, 'error'); }
    });
  });
}

// ================== CURRICULUM & INTERACTIVE TEACHING STUDIO ==================
export async function renderCurriculum(container, navigate, params = {}) {
  const courses = await api.get('/courses?includeArchived=false');
  if (courses.length === 0) {
    container.innerHTML = '<div class="empty-state">Create a course first to author modules, topics, and interactive lessons.</div>';
    return;
  }

  let selectedCourseId = params.courseId && courses.some(c => c.id === params.courseId) ? params.courseId : courses[0].id;
  let courseDetail = await api.get(`/courses/${selectedCourseId}`);
  let selectedTopicId = params.topicId || courseDetail.modules.flatMap(m => m.topics)[0]?.id || null;
  let topicDetail = selectedTopicId ? await api.get(`/topics/${selectedTopicId}`) : null;
  let activeTab = 'lessons'; // lessons | mastery | exercises | resources
  let tierFilter = ''; // '' | Essential | Applied | Advanced

  const refreshCourseAndTopic = async (keepTopicId = selectedTopicId) => {
    courseDetail = await api.get(`/courses/${selectedCourseId}`);
    const allTopics = courseDetail.modules.flatMap(m => m.topics);
    selectedTopicId = keepTopicId && allTopics.some(t => t.id === keepTopicId) ? keepTopicId : (allTopics[0]?.id || null);
    topicDetail = selectedTopicId ? await api.get(`/topics/${selectedTopicId}`) : null;
    draw();
  };

  const draw = () => {
    container.innerHTML = `
      <div class="toolbar">
        <div class="toolbar-filters">
          <select id="curr-course-select" style="min-width:260px">
            ${courses.map(c => `<option value="${c.id}" ${c.id === selectedCourseId ? 'selected' : ''}>${esc(c.title)} (${c.progressPercent}%)</option>`).join('')}
          </select>
          <select id="curr-tier-filter" style="width:155px" title="Filter topics by classification tier">
            <option value="">All Tiers</option>
            ${['Essential', 'Applied', 'Advanced'].map(tr => `<option value="${tr}" ${tierFilter === tr ? 'selected' : ''}>${tr}</option>`).join('')}
          </select>
          <span class="badge badge-primary">${esc(courseDetail.technology || 'General')}</span>
          <span class="small muted">${courseDetail.modules.length} modules &middot; Course progress: <strong>${courseDetail.progressPercent}%</strong></span>
        </div>
        <div class="toolbar-filters">
          <button class="btn btn-sm btn-primary" id="add-module-btn">+ Add Module</button>
        </div>
      </div>

      <div class="split-layout">
        <!-- Left Tree: Modules & Topics -->
        <aside class="card" style="max-height:78vh;overflow-y:auto;padding:0.85rem">
          <div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:0.65rem">
            <strong>Course Outline</strong>
            <span class="small muted">Core vs Optional</span>
          </div>
          ${courseDetail.modules.length === 0
            ? '<p class="small muted">No modules yet. Add your first module.</p>'
            : courseDetail.modules.map(m => `
                <div class="tree-module">
                  <div class="tree-module-head">
                    <span>${m.sortOrder}. ${esc(m.title)} ${m.isRequired ? '' : '<span class="badge" style="margin-left:4px">Opt</span>'}</span>
                    <button class="btn btn-sm btn-ghost" data-add-topic="${m.id}" title="Add Topic" style="padding:1px 6px">+</button>
                  </div>
                  ${m.topics.filter(t => !tierFilter || t.tier === tierFilter).length === 0
                    ? `<div class="tree-topic-item muted small" data-add-topic="${m.id}">${m.topics.length === 0 ? 'No topics yet &mdash; click + to author' : `No ${esc(tierFilter)} topics in this module`}</div>`
                    : m.topics.filter(t => !tierFilter || t.tier === tierFilter).map(t => `
                        <div class="tree-topic-item ${t.id === selectedTopicId ? 'active' : ''}" data-select-topic="${t.id}">
                          <span style="min-width:0">${esc(t.title)}</span>
                          <span style="display:flex;gap:3px;flex-shrink:0;align-items:center">${tierBadge(t.tier)}${stageBadge(t.effectiveStage)}</span>
                        </div>`).join('')
                  }
                </div>`).join('')
          }
        </aside>

        <!-- Right Workspace: Interactive Lesson Reader + Competency & Mastery -->
        <section>
          ${!topicDetail
            ? `<div class="card empty-state">
                <h3>Select or Author a Topic</h3>
                <p>Foundational C# &amp; .NET modules come pre-authored with complete lessons, walkthroughs, exercises, and assessments. For any unauthored module, click <strong>+</strong> beside the module to add a custom topic and interactive lessons.</p>
              </div>`
            : renderTopicWorkspace(topicDetail, activeTab)
          }
        </section>
      </div>
    `;

    // Bind course selector & outline controls
    container.querySelector('#curr-course-select').addEventListener('change', async (e) => {
      selectedCourseId = e.target.value;
      await refreshCourseAndTopic(null);
    });
    container.querySelector('#curr-tier-filter')?.addEventListener('change', (e) => {
      tierFilter = e.target.value;
      draw();
    });

    container.querySelector('#add-module-btn').addEventListener('click', () => {
      openModal('Add Module', `
        <form id="mod-form" class="form-stack">
          <label><span>Module Title</span><input type="text" name="title" required /></label>
          <label><span>Description</span><textarea name="description"></textarea></label>
          <div class="form-row">
            <label><span>Difficulty</span><select name="difficulty"><option>Beginner</option><option>Intermediate</option><option>Advanced</option></select></label>
            <label><span>Est. Minutes</span><input type="number" name="estimatedMinutes" value="60" min="5" /></label>
          </div>
          <label class="inline-check"><input type="checkbox" name="isRequired" checked /> Required for course completion</label>
          <div class="modal-actions">
            <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
            <button type="submit" class="btn btn-primary">Create Module</button>
          </div>
        </form>
      `, (body) => {
        body.querySelector('#m-cancel').addEventListener('click', closeModal);
        body.querySelector('#mod-form').addEventListener('submit', async (e) => {
          e.preventDefault();
          const fd = new FormData(e.target);
          await api.post('/modules', {
            courseId: selectedCourseId,
            title: fd.get('title'),
            description: fd.get('description'),
            difficulty: fd.get('difficulty'),
            estimatedMinutes: Number(fd.get('estimatedMinutes')) || 60,
            sortOrder: courseDetail.modules.length + 1,
            isRequired: fd.get('isRequired') === 'on'
          });
          closeModal();
          toast('Module added', 'success');
          await refreshCourseAndTopic();
        });
      });
    });

    container.querySelectorAll('[data-add-topic]').forEach(btn => {
      btn.addEventListener('click', (e) => {
        e.stopPropagation();
        const modId = btn.dataset.addTopic;
        openModal('Add Topic', `
          <form id="topic-form" class="form-stack">
            <label><span>Topic Title</span><input type="text" name="title" required placeholder="e.g., Async/Await & CancellationTokens" /></label>
            <label><span>Description</span><textarea name="description"></textarea></label>
            <div class="form-row">
              <label><span>Difficulty</span><select name="difficulty"><option>Beginner</option><option>Intermediate</option><option>Advanced</option></select></label>
              <label><span>Classification Tier</span><select name="tier"><option value="Essential">Essential (Core)</option><option value="Applied">Applied (Feature/Project)</option><option value="Advanced">Advanced (Optional)</option></select></label>
              <label><span>Est. Minutes</span><input type="number" name="estimatedMinutes" value="35" min="5" /></label>
            </div>
            <label><span>Revision Summary (Markdown)</span><textarea name="revisionSummaryMarkdown" placeholder="Key takeaways for spaced-repetition recall..."></textarea></label>
            <div class="modal-actions">
              <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
              <button type="submit" class="btn btn-primary">Create Topic</button>
            </div>
          </form>
        `, (body) => {
          body.querySelector('#m-cancel').addEventListener('click', closeModal);
          body.querySelector('#topic-form').addEventListener('submit', async (ev) => {
            ev.preventDefault();
            const fd = new FormData(ev.target);
            const created = await api.post('/topics', {
              moduleId: modId,
              title: fd.get('title'),
              description: fd.get('description'),
              difficulty: fd.get('difficulty'),
              tier: fd.get('tier') || 'Essential',
              estimatedMinutes: Number(fd.get('estimatedMinutes')) || 35,
              sortOrder: 0,
              isRequired: (fd.get('tier') || 'Essential') !== 'Advanced',
              revisionSummaryMarkdown: fd.get('revisionSummaryMarkdown')
            });
            closeModal();
            toast('Topic created', 'success');
            await refreshCourseAndTopic(created.id);
          });
        });
      });
    });

    container.querySelectorAll('[data-select-topic]').forEach(el => {
      el.addEventListener('click', async () => {
        selectedTopicId = el.dataset.selectTopic;
        topicDetail = await api.get(`/topics/${selectedTopicId}`);
        draw();
      });
    });

    if (!topicDetail) return;

    // Bind Topic tabs
    container.querySelectorAll('[data-topic-tab]').forEach(t => {
      t.addEventListener('click', () => { activeTab = t.dataset.topicTab; draw(); });
    });

    // Lesson complete toggle
    container.querySelectorAll('[data-toggle-lesson]').forEach(btn => {
      btn.addEventListener('click', async () => {
        const lid = btn.dataset.toggleLesson;
        const nextVal = btn.dataset.next === 'true';
        await api.post(`/lessons/${lid}/complete?completed=${nextVal}`);
        toast(nextVal ? 'Lesson marked completed (mastery still requires practice, assessment & teach-back)' : 'Lesson unmarked', 'success');
        await refreshCourseAndTopic(selectedTopicId);
      });
    });

    // Inline Knowledge Check interaction (evaluated strictly on the backend!)
    container.querySelectorAll('[data-kc-check]').forEach(btn => {
      btn.addEventListener('click', async () => {
        const secId = btn.dataset.kcCheck;
        const card = container.querySelector(`[data-kc-box="${secId}"]`);
        const chosen = card.querySelector(`input[name="kc-${secId}"]:checked`);
        const feedback = card.querySelector('.kc-feedback');
        if (!chosen) { toast('Select an option first', 'error'); return; }
        btn.disabled = true;
        try {
          const result = await api.post(`/lesson-sections/${secId}/check`, {
            selectedIndex: Number(chosen.value)
          });
          feedback.className = `kc-feedback alert ${result.isCorrect ? 'alert-success' : 'alert-warning'}`;
          feedback.innerHTML = `<strong>${result.isCorrect ? 'Correct!' : 'Think it through & try again:'}</strong> ${renderMarkdown(result.feedback || '')}`;
          feedback.classList.remove('hidden');
        } catch (err) {
          toast(err.message, 'error');
        } finally {
          btn.disabled = false;
        }
      });
    });

    // Add Lesson
    container.querySelector('#add-lesson-btn')?.addEventListener('click', () => {
      openModal('Add Lesson', `
        <form id="lesson-form" class="form-stack">
          <label><span>Lesson Title</span><input type="text" name="title" required /></label>
          <div class="form-row">
            <label><span>Lesson Type</span>
              <select name="lessonType">
                ${['ConceptualExplanation', 'ReadingMaterial', 'VideoResource', 'Documentation', 'CodingExercise', 'Project', 'DebuggingExercise', 'KnowledgeAssessment'].map(t => `<option value="${t}">${t}</option>`).join('')}
              </select>
            </label>
            <label><span>Est. Minutes</span><input type="number" name="estimatedMinutes" value="20" min="1" /></label>
          </div>
          <label><span>Summary</span><textarea name="summary"></textarea></label>
          <label><span>External URL (optional)</span><input type="url" name="externalUrl" placeholder="https://..." /></label>
          <div class="modal-actions">
            <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
            <button type="submit" class="btn btn-primary">Add Lesson</button>
          </div>
        </form>
      `, (body) => {
        body.querySelector('#m-cancel').addEventListener('click', closeModal);
        body.querySelector('#lesson-form').addEventListener('submit', async (e) => {
          e.preventDefault();
          const fd = new FormData(e.target);
          await api.post('/lessons', {
            topicId: topicDetail.id,
            title: fd.get('title'),
            lessonType: fd.get('lessonType'),
            summary: fd.get('summary'),
            sortOrder: 0,
            estimatedMinutes: Number(fd.get('estimatedMinutes')) || 20,
            externalUrl: fd.get('externalUrl')
          });
          closeModal();
          toast('Lesson added', 'success');
          await refreshCourseAndTopic(selectedTopicId);
        });
      });
    });

    // Add Section to a Lesson
    container.querySelectorAll('[data-add-section]').forEach(btn => {
      btn.addEventListener('click', () => {
        const lessonId = btn.dataset.addSection;
        openModal('Add Structured Lesson Section', `
          <form id="sec-form" class="form-stack">
            <div class="form-row">
              <label><span>Section Type</span>
                <select name="sectionType">
                  ${['Explanation', 'Terminology', 'CodeExample', 'Walkthrough', 'Diagram', 'CommonMistakes', 'Summary'].map(s => `<option value="${s}">${s}</option>`).join('')}
                </select>
              </label>
              <label><span>Code Language</span><input type="text" name="codeLanguage" value="csharp" /></label>
            </div>
            <label><span>Section Title</span><input type="text" name="title" required /></label>
            <label><span>Content (Markdown)</span><textarea name="contentMarkdown" rows="5"></textarea></label>
            <label><span>Code Example (optional)</span><textarea name="codeSnippet" class="code-input"></textarea></label>
            <label><span>Expected Output (optional)</span><textarea name="expectedOutput"></textarea></label>
            <div class="modal-actions">
              <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
              <button type="submit" class="btn btn-primary">Save Section</button>
            </div>
          </form>
        `, (body) => {
          body.querySelector('#m-cancel').addEventListener('click', closeModal);
          body.querySelector('#sec-form').addEventListener('submit', async (e) => {
            e.preventDefault();
            const fd = new FormData(e.target);
            await api.post('/lesson-sections', {
              lessonId,
              sortOrder: 0,
              sectionType: fd.get('sectionType'),
              title: fd.get('title'),
              contentMarkdown: fd.get('contentMarkdown'),
              codeSnippet: fd.get('codeSnippet'),
              codeLanguage: fd.get('codeLanguage'),
              expectedOutput: fd.get('expectedOutput')
            });
            closeModal();
            toast('Lesson section added', 'success');
            await refreshCourseAndTopic(selectedTopicId);
          });
        });
      });
    });

    // Teach-back form
    container.querySelector('#teachback-form')?.addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      try {
        await api.put(`/competencies/topic/${topicDetail.id}/teach-back`, {
          teachBackText: fd.get('teachBackText'),
          confidenceRating: Number(fd.get('confidenceRating')) || 3
        });
        toast('Teach-back explanation saved & mastery re-evaluated', 'success');
        await refreshCourseAndTopic(selectedTopicId);
      } catch (err) { toast(err.message, 'error'); }
    });

    // Manual override modal
    container.querySelector('#override-btn')?.addEventListener('click', () => {
      openModal('Manual Competency Override', `
        <p class="help-text">Manual overrides are recorded <strong>separately</strong> from verified mastery so you always know which topics passed full evidence checks.</p>
        <form id="override-form" class="form-stack">
          <label><span>Override Stage</span>
            <select name="overrideStage">
              <option value="">Clear Manual Override (use verified stage)</option>
              ${['Learning', 'Practising', 'AssessmentPending', 'NeedsRevision', 'Proficient', 'Mastered'].map(s =>
                `<option value="${s}" ${topicDetail.competency.manualOverrideStage === s ? 'selected' : ''}>${s}</option>`).join('')}
            </select>
          </label>
          <label><span>Justification (required, min 5 chars)</span>
            <textarea name="reason" required minlength="5" placeholder="Why are you manually overriding this topic stage?">${esc(topicDetail.competency.manualOverrideReason || '')}</textarea>
          </label>
          <div class="modal-actions">
            <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
            <button type="submit" class="btn btn-primary">Save Override</button>
          </div>
        </form>
      `, (body) => {
        body.querySelector('#m-cancel').addEventListener('click', closeModal);
        body.querySelector('#override-form').addEventListener('submit', async (e) => {
          e.preventDefault();
          const fd = new FormData(e.target);
          await api.post(`/competencies/topic/${topicDetail.id}/override`, {
            overrideStage: fd.get('overrideStage') || null,
            reason: fd.get('reason')
          });
          closeModal();
          toast('Override updated', 'success');
          await refreshCourseAndTopic(selectedTopicId);
        });
      });
    });

    // Add External Resource
    container.querySelector('#add-resource-btn')?.addEventListener('click', () => {
      openModal('Add External Resource', `
        <form id="res-form" class="form-stack">
          <label><span>Title</span><input type="text" name="title" required /></label>
          <div class="form-row">
            <label><span>Provider</span><input type="text" name="provider" placeholder="e.g., Microsoft Learn, PostgreSQL Docs" /></label>
            <label><span>Resource Type</span><input type="text" name="resourceType" value="Documentation" /></label>
          </div>
          <label><span>URL</span><input type="url" name="url" required placeholder="https://..." /></label>
          <label><span>Why Recommended</span><textarea name="recommendationReason"></textarea></label>
          <label class="inline-check"><input type="checkbox" name="isRequired" /> Required reading</label>
          <div class="modal-actions">
            <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
            <button type="submit" class="btn btn-primary">Save Resource</button>
          </div>
        </form>
      `, (body) => {
        body.querySelector('#m-cancel').addEventListener('click', closeModal);
        body.querySelector('#res-form').addEventListener('submit', async (e) => {
          e.preventDefault();
          const fd = new FormData(e.target);
          await api.post('/resources', {
            topicId: topicDetail.id,
            title: fd.get('title'),
            provider: fd.get('provider'),
            resourceType: fd.get('resourceType'),
            url: fd.get('url'),
            recommendationReason: fd.get('recommendationReason'),
            isRequired: fd.get('isRequired') === 'on'
          });
          closeModal();
          toast('Resource linked', 'success');
          await refreshCourseAndTopic(selectedTopicId);
        });
      });
    });

    // Quick navigation to Assessments or Coding Lab
    container.querySelectorAll('[data-jump-assessments]').forEach(b => b.addEventListener('click', () => navigate('assessments')));
    container.querySelectorAll('[data-jump-lab]').forEach(b => b.addEventListener('click', () => navigate('coding-lab')));
    bindCopyButtons(container);
  };

  draw();
}

function renderTopicWorkspace(topic, activeTab) {
  const c = topic.competency;
  return `
    <div class="card" style="margin-bottom:1rem">
      <div class="card-header">
        <div>
          <div class="small muted">${esc(topic.courseTitle)} &rarr; ${esc(topic.moduleTitle)}</div>
          <h2 style="margin:0.15rem 0">${esc(topic.title)}</h2>
        </div>
        <div style="display:flex;gap:0.4rem;align-items:center;flex-wrap:wrap">
          ${tierBadge(topic.tier)}
          ${stageBadge(c.effectiveStage)}
          ${c.hasManualOverride ? `<span class="badge badge-warning" title="Verified stage: ${esc(c.computedStage)}">Manual Override</span>` : ''}
          <span class="badge">${c.masteryCompletionPercent}% Evidence</span>
        </div>
      </div>
      <p class="muted" style="margin-bottom:0.65rem">${esc(topic.description)}</p>
      ${topic.learningObjectives.length > 0 ? `
        <div class="small"><strong>Learning Objectives:</strong>
          <ul style="margin:0.3rem 0 0.5rem 1.2rem">${topic.learningObjectives.map(o => `<li>${esc(o)}</li>`).join('')}</ul>
        </div>` : ''}
      ${topic.prerequisites.length > 0 ? `
        <div class="small muted" style="display:flex;gap:0.4rem;flex-wrap:wrap;align-items:center">
          <strong>Prerequisites:</strong>
          ${topic.prerequisites.map(p => `<span class="badge">${esc(p.title)} (${esc(p.stage)})</span>`).join('')}
        </div>` : ''}
    </div>

    <div class="tabs">
      <button class="tab ${activeTab === 'lessons' ? 'active' : ''}" data-topic-tab="lessons">Interactive Lessons (${topic.lessons.length})</button>
      <button class="tab ${activeTab === 'mastery' ? 'active' : ''}" data-topic-tab="mastery">Competency &amp; Teach-Back</button>
      <button class="tab ${activeTab === 'exercises' ? 'active' : ''}" data-topic-tab="exercises">Practice &amp; Assessments (${topic.codingExercises.length + topic.assessments.length})</button>
      <button class="tab ${activeTab === 'resources' ? 'active' : ''}" data-topic-tab="resources">External Resources (${topic.resources.length})</button>
    </div>

    ${activeTab === 'lessons' ? renderLessonsTab(topic) : ''}
    ${activeTab === 'mastery' ? renderMasteryTab(topic) : ''}
    ${activeTab === 'exercises' ? renderTopicPracticeTab(topic) : ''}
    ${activeTab === 'resources' ? renderTopicResourcesTab(topic) : ''}
  `;
}

function renderLessonsTab(topic) {
  return `
    <div style="display:flex;justify-content:flex-end;margin-bottom:0.75rem">
      <button class="btn btn-sm btn-primary" id="add-lesson-btn">+ Add Lesson</button>
    </div>
    ${topic.lessons.length === 0
      ? '<div class="card empty-state">No lessons authored for this topic yet. Click "+ Add Lesson" to build structured teaching content.</div>'
      : topic.lessons.map(l => `
          <div class="card" style="margin-bottom:1rem">
            <div class="card-header">
              <div>
                <div style="display:flex;gap:0.4rem;align-items:center">
                  <span class="badge">${esc(l.lessonType)}</span>
                  <span class="small muted">${l.estimatedMinutes} min</span>
                  ${l.isCompleted ? '<span class="badge badge-success">Completed</span>' : ''}
                </div>
                <h3 style="margin-top:0.3rem">${esc(l.title)}</h3>
              </div>
              <div style="display:flex;gap:0.4rem">
                <button class="btn btn-sm btn-ghost" data-add-section="${l.id}">+ Section</button>
                <button class="btn btn-sm ${l.isCompleted ? 'btn-secondary' : 'btn-success'}" data-toggle-lesson="${l.id}" data-next="${!l.isCompleted}">
                  ${l.isCompleted ? 'Mark Incomplete' : 'Complete Lesson'}
                </button>
              </div>
            </div>
            ${l.summary ? `<p class="muted">${esc(l.summary)}</p>` : ''}
            ${l.externalUrl && safeUrl(l.externalUrl) ? `<p class="small"><a href="${esc(safeUrl(l.externalUrl))}" target="_blank" rel="noopener noreferrer">External Lesson Link &rarr;</a></p>` : ''}

            ${l.sections.map(s => renderLessonSection(s)).join('')}
          </div>`).join('')
    }
    ${topic.revisionSummaryMarkdown ? `
      <div class="card">
        <h3>Revision Cheat Sheet</h3>
        ${renderMarkdown(topic.revisionSummaryMarkdown)}
      </div>` : ''}
  `;
}

function renderLessonSection(s) {
  let kcHtml = '';
  if (s.sectionType === 'KnowledgeCheck' && s.interactivePayloadJson) {
    try {
      const payload = JSON.parse(s.interactivePayloadJson);
      kcHtml = `
        <div data-kc-box="${s.id}">
          <p><strong>${esc(payload.prompt)}</strong></p>
          <div class="form-stack" style="margin-bottom:0.75rem">
            ${(payload.options || []).map((opt, idx) => `
              <label class="inline-check">
                <input type="radio" name="kc-${s.id}" value="${idx}" />
                <span>${esc(opt)}</span>
              </label>`).join('')}
          </div>
          <button type="button" class="btn btn-sm btn-primary" data-kc-check="${s.id}">Check Answer</button>
          <div class="kc-feedback hidden" style="margin-top:0.65rem"></div>
        </div>`;
    } catch { /* fallback to markdown */ }
  }

  return `
    <div class="lesson-section type-${esc(s.sectionType)}">
      <div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:0.45rem">
        <h4>${esc(s.title)}</h4>
        <span class="badge">${esc(s.sectionType)}</span>
      </div>
      ${s.contentMarkdown ? renderMarkdown(s.contentMarkdown) : ''}
      ${s.codeSnippet ? `
        <div class="small muted">Code (${esc(s.codeLanguage)}):</div>
        ${renderCodeBlock(s.codeSnippet)}
      ` : ''}
      ${s.expectedOutput ? `
        <div class="small muted">Expected Output:</div>
        <div class="output-block">${esc(s.expectedOutput)}</div>
      ` : ''}
      ${s.diagramMermaid ? `
        <div class="small muted">Visual Flow Diagram:</div>
        <div class="diagram-box">${esc(s.diagramMermaid)}</div>
      ` : ''}
      ${kcHtml}
    </div>
  `;
}

function renderMasteryTab(topic) {
  const c = topic.competency;
  return `
    <div class="grid grid-2">
      <div class="card">
        <div class="card-header">
          <h3>Evidence-Based Mastery Requirements</h3>
          <button class="btn btn-sm btn-ghost" id="override-btn">Manual Override</button>
        </div>
        <p class="small muted">Topics only reach <strong>Verified Mastered</strong> when real evidence satisfies every configured requirement—never from ticking a checkbox.</p>

        <div class="progress-track" style="margin:0.65rem 0"><div class="progress-fill ${c.isVerifiedMastered ? 'success' : ''}" style="width:${c.masteryCompletionPercent}%"></div></div>
        <div class="small" style="margin-bottom:0.75rem">
          Verified Stage: ${stageBadge(c.computedStage)}
          ${c.hasManualOverride ? ` &nbsp; Override: ${stageBadge(c.manualOverrideStage)} <span class="small muted">(${esc(c.manualOverrideReason)})</span>` : ''}
        </div>

        <ul class="req-list">
          ${c.metRequirements.map(r => `<li class="req-item"><span class="req-ok">&#10003;</span><span>${esc(r)}</span></li>`).join('')}
          ${c.missingRequirements.map(r => `<li class="req-item"><span class="req-miss">&#9675;</span><span class="muted">${esc(r)}</span></li>`).join('')}
        </ul>
      </div>

      <div class="card">
        <h3>Explain in Your Own Words (Teach-Back)</h3>
        <p class="small muted">To verify genuine understanding, explain this concept clearly in your own words (minimum ${topic.masteryRules.minimumTeachBackWords} words), including why it matters and a common pitfall.</p>
        <form id="teachback-form" class="form-stack">
          <textarea name="teachBackText" rows="6" required placeholder="Explain the core idea, how it works under the hood, and when you would use it...">${esc(c.teachBackText)}</textarea>
          <label><span>Self-Assessed Confidence (1 = shaky, 5 = solid)</span>
            <select name="confidenceRating">
              ${[1, 2, 3, 4, 5].map(n => `<option value="${n}" ${(c.confidenceRating || 3) === n ? 'selected' : ''}>${n} / 5</option>`).join('')}
            </select>
          </label>
          <button type="submit" class="btn btn-primary">Save Teach-Back &amp; Re-Evaluate Mastery</button>
        </form>
      </div>
    </div>
  `;
}

function renderTopicPracticeTab(topic) {
  return `
    <div class="grid grid-2">
      <div class="card">
        <div class="card-header">
          <h3>Coding Exercises (${topic.codingExercises.length})</h3>
          <button class="btn btn-sm btn-primary" data-jump-lab>Open Coding Lab</button>
        </div>
        ${topic.codingExercises.length === 0
          ? '<p class="muted small">No exercises linked yet. Add one in the Coding Lab.</p>'
          : `<div class="form-stack">${topic.codingExercises.map(ex => `
              <div style="padding-bottom:0.6rem;border-bottom:1px solid var(--border)">
                <div style="display:flex;gap:0.4rem;align-items:center;margin-bottom:0.25rem">
                  <strong>${esc(ex.title)}</strong>
                  ${ex.isIndependentChallenge ? '<span class="badge badge-warning">Independent</span>' : ''}
                  ${ex.latestOutcome ? `<span class="badge ${ex.latestOutcome === 'Passed' ? 'badge-success' : ''}">${esc(ex.latestOutcome)}</span>` : ''}
                </div>
                <div class="small muted">${esc(ex.category)} &middot; ${ex.submissionCount} submission(s)</div>
              </div>`).join('')}
            </div>`
        }
      </div>

      <div class="card">
        <div class="card-header">
          <h3>Assessments (${topic.assessments.length})</h3>
          <button class="btn btn-sm btn-primary" data-jump-assessments>Open Assessments</button>
        </div>
        ${topic.assessments.length === 0
          ? '<p class="muted small">No assessments linked yet. Create one in Assessments.</p>'
          : `<div class="form-stack">${topic.assessments.map(a => `
              <div style="padding-bottom:0.6rem;border-bottom:1px solid var(--border)">
                <div style="display:flex;justify-content:space-between;align-items:center">
                  <strong>${esc(a.title)}</strong>
                  <span class="badge ${a.hasPassed ? 'badge-success' : ''}">${a.bestScorePercent !== null ? `Best: ${a.bestScorePercent}%` : 'Not Taken'}</span>
                </div>
                <div class="small muted">${a.totalQuestionsInBank} questions &middot; Pass >= ${a.passingScorePercent}%</div>
              </div>`).join('')}
            </div>`
        }
      </div>
    </div>
  `;
}

function renderTopicResourcesTab(topic) {
  return `
    <div class="card">
      <div class="card-header">
        <h3>Curated External Resources</h3>
        <button class="btn btn-sm btn-primary" id="add-resource-btn">+ Add Resource</button>
      </div>
      ${topic.resources.length === 0
        ? '<p class="muted small">No external links attached yet.</p>'
        : `<div class="form-stack">${topic.resources.map(r => {
            const href = safeUrl(r.url);
            return `
              <div style="display:flex;justify-content:space-between;gap:0.75rem;padding-bottom:0.65rem;border-bottom:1px solid var(--border)">
                <div>
                  <div>
                    ${href ? `<a href="${esc(href)}" target="_blank" rel="noopener noreferrer"><strong>${esc(r.title)}</strong> &#8599;</a>` : `<strong>${esc(r.title)}</strong>`}
                    <span class="badge" style="margin-left:6px">${esc(r.provider || r.resourceType)}</span>
                    ${r.isRequired ? '<span class="badge badge-primary">Required</span>' : '<span class="badge">Supplementary</span>'}
                  </div>
                  <div class="small muted">${esc(r.recommendationReason)}</div>
                </div>
              </div>`;
          }).join('')}</div>`
      }
    </div>
  `;
}

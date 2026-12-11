import { api } from '../api.js?v=7';
import { esc, safeUrl, renderMarkdown, renderCodeBlock, bindCopyButtons, stageBadge, tierBadge, renderSegmentedTabs, toast, openModal, closeModal, confirmDialog } from '../utils.js?v=7';

// ================== CATALOG HUB (LEARNING PATHS + ALL COURSES) ==================
export async function renderCatalogHub(container, navigate, params = {}) {
  let activeTab = params.tab === 'courses' ? 'courses' : 'paths';

  const draw = async () => {
    container.innerHTML = `
      <div class="hub-header">
        <div>
          <h1 style="margin:0">Course Catalog</h1>
          <p>Follow guided learning paths or create custom courses in any programming language.</p>
        </div>
        ${renderSegmentedTabs([
          { id: 'paths', label: 'Learning Paths' },
          { id: 'courses', label: 'All Courses' }
        ], activeTab)}
      </div>
      <div id="catalog-body"></div>
    `;

    container.querySelectorAll('[data-hub-tab]').forEach(btn => {
      btn.addEventListener('click', () => {
        activeTab = btn.dataset.hubTab;
        draw();
      });
    });

    const body = container.querySelector('#catalog-body');
    if (activeTab === 'courses') {
      await renderCoursesBody(body, navigate);
    } else {
      await renderLearningPathsBody(body, navigate);
    }
  };

  await draw();
}

async function renderLearningPathsBody(container, navigate) {
  const [paths, allCourses] = await Promise.all([
    api.get('/learning-paths?includeArchived=true'),
    api.get('/courses?includeArchived=false')
  ]);

  let selectedPathId = paths[0]?.id || null;
  let detail = selectedPathId ? await api.get(`/learning-paths/${selectedPathId}`) : null;

  const draw = async () => {
    container.innerHTML = `
      <div class="toolbar">
        <div class="toolbar-filters">
          ${paths.length > 1 ? `
            <select id="path-switcher" style="min-width:260px">
              ${paths.map(p => `<option value="${p.id}" ${p.id === selectedPathId ? 'selected' : ''}>${esc(p.title)} (${p.progressPercent}%)</option>`).join('')}
            </select>` : '<span class="small muted">Structured step-by-step roadmaps</span>'}
        </div>
        <button class="btn btn-primary" id="new-path-btn">+ New Learning Path</button>
      </div>

      ${!detail
        ? '<div class="empty-state">No learning paths yet. Create your first path (e.g., C# Backend, Python, DevOps, AI/ML).</div>'
        : `
          <div class="card" style="margin-bottom:1.25rem">
            <div class="card-header">
              <div>
                <div class="xs muted" style="text-transform:uppercase;letter-spacing:0.06em;font-weight:700;color:var(--primary)">${esc(detail.targetDiscipline || 'Learning Path')}</div>
                <h2 style="margin:0.2rem 0 0.35rem">${esc(detail.title)}</h2>
                <p class="muted" style="margin:0;max-width:740px">${esc(detail.description)}</p>
              </div>
              <div class="toolbar-filters">
                <button class="btn btn-sm btn-primary" id="attach-course-btn">+ Add Course</button>
                <button class="btn btn-sm btn-secondary" id="edit-path-btn">Edit</button>
                <button class="btn btn-sm btn-danger" id="delete-path-btn">Delete</button>
              </div>
            </div>
            <div style="display:flex;align-items:center;gap:1rem;flex-wrap:wrap;margin-top:0.5rem">
              <div style="flex:1;min-width:200px">
                <div style="display:flex;justify-content:space-between;margin-bottom:5px" class="small">
                  <span>Path Completion</span><strong>${detail.progressPercent}% &middot; Est. ${detail.estimatedHours}h</strong>
                </div>
                <div class="progress-track"><div class="progress-fill ${detail.progressPercent >= 100 ? 'success' : ''}" style="width:${detail.progressPercent}%"></div></div>
              </div>
            </div>
          </div>

          ${detail.courses.length === 0
            ? '<div class="empty-state">No courses attached yet. Click "+ Add Course" above.</div>'
            : `<div class="stage-grid">${detail.courses.map((c, idx) => `
                <article class="stage-card" data-open-course="${c.courseId}">
                  <div>
                    <div style="display:flex;align-items:center;justify-content:space-between;gap:0.5rem;margin-bottom:0.65rem">
                      <span class="stage-num ${c.courseProgressPercent >= 100 ? 'done' : ''}">${c.courseProgressPercent >= 100 ? '&#10003;' : idx + 1}</span>
                      <div style="display:flex;gap:4px;align-items:center">
                        <span class="badge ${c.isRequired ? 'badge-primary' : ''}">${c.isRequired ? 'Required' : 'Optional'}</span>
                        <span class="badge">${esc(c.difficulty)}</span>
                      </div>
                    </div>
                    <h3 style="margin-bottom:0.3rem">${esc(c.courseTitle)}</h3>
                    <div class="small muted">${esc(c.technology || 'General')} &middot; ${c.masteredTopics}/${c.totalTopics} topics mastered</div>
                    ${c.prerequisiteCourseTitle ? `<div class="xs muted" style="margin-top:0.35rem">Prereq: ${esc(c.prerequisiteCourseTitle)}</div>` : ''}
                  </div>
                  <div>
                    <div style="display:flex;justify-content:space-between;margin-bottom:5px" class="xs muted">
                      <span>Progress</span><strong>${c.courseProgressPercent}%</strong>
                    </div>
                    <div class="progress-track" style="margin-bottom:0.75rem"><div class="progress-fill ${c.courseProgressPercent >= 100 ? 'success' : ''}" style="width:${c.courseProgressPercent}%"></div></div>
                    <div style="display:flex;gap:0.4rem;justify-content:space-between;align-items:center">
                      <button type="button" class="btn btn-sm btn-primary" data-open-course="${c.courseId}">Start / Study</button>
                      <div style="display:flex;gap:4px">
                        ${idx > 0 ? `<button type="button" class="btn btn-sm btn-ghost" data-move-up="${c.courseId}" title="Move earlier">&uarr;</button>` : ''}
                        <button type="button" class="btn btn-sm btn-ghost" data-detach="${c.courseId}" title="Remove from path">&times;</button>
                      </div>
                    </div>
                  </div>
                </article>`).join('')}
              </div>`
          }
        `
      }
    `;

    container.querySelector('#path-switcher')?.addEventListener('change', async (e) => {
      selectedPathId = e.target.value;
      detail = await api.get(`/learning-paths/${selectedPathId}`);
      await draw();
    });

    container.querySelector('#new-path-btn')?.addEventListener('click', () => openPathModal(null, () => renderLearningPathsBody(container, navigate)));
    container.querySelector('#edit-path-btn')?.addEventListener('click', () => openPathModal(detail, () => renderLearningPathsBody(container, navigate)));
    container.querySelector('#delete-path-btn')?.addEventListener('click', () => {
      confirmDialog('Delete Learning Path', `Delete "${detail.title}"? The courses themselves will NOT be deleted.`, async () => {
        await api.del(`/learning-paths/${detail.id}`);
        toast('Learning path deleted', 'success');
        await renderLearningPathsBody(container, navigate);
      });
    });

    container.querySelectorAll('[data-open-course]').forEach(el => {
      el.addEventListener('click', (e) => {
        if (e.target.closest('[data-move-up]') || e.target.closest('[data-detach]')) return;
        navigate('learn', { courseId: el.dataset.openCourse });
      });
    });

    container.querySelector('#attach-course-btn')?.addEventListener('click', () => {
      openModal('Add Course to Path', `
        <form id="attach-form" class="form-stack">
          <label><span>Course</span>
            <select name="courseId" required>
              ${allCourses.map(c => `<option value="${c.id}">${esc(c.title)} (${esc(c.technology || 'General')})</option>`).join('')}
            </select>
          </label>
          <div class="form-row">
            <label><span>Order</span><input type="number" name="sortOrder" value="${detail.courses.length + 1}" min="1" /></label>
            <label><span>Prerequisite (optional)</span>
              <select name="prerequisiteCourseId">
                <option value="">None</option>
                ${detail.courses.map(c => `<option value="${c.courseId}">${esc(c.courseTitle)}</option>`).join('')}
              </select>
            </label>
          </div>
          <label class="inline-check"><input type="checkbox" name="isRequired" checked /> Required for path completion</label>
          <div class="modal-actions">
            <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
            <button type="submit" class="btn btn-primary">Add to Path</button>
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
            toast('Course added to path', 'success');
            await draw();
          } catch (err) { toast(err.message, 'error'); }
        });
      });
    });

    container.querySelectorAll('[data-detach]').forEach(btn => {
      btn.addEventListener('click', async (e) => {
        e.stopPropagation();
        await api.del(`/learning-paths/${detail.id}/courses/${btn.dataset.detach}`);
        detail = await api.get(`/learning-paths/${detail.id}`);
        toast('Course removed from path', 'success');
        await draw();
      });
    });

    container.querySelectorAll('[data-move-up]').forEach(btn => {
      btn.addEventListener('click', async (e) => {
        e.stopPropagation();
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
        <label><span>Estimated Hours</span><input type="number" name="estimatedHours" step="1" min="0" value="${existing?.estimatedHours ?? 20}" /></label>
        <label><span>Completion Criteria</span><input type="text" name="completionCriteria" value="${esc(existing?.completionCriteria || 'Master all required courses and build a capstone project.')}" /></label>
      </div>
      <div class="modal-actions">
        <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
        <button type="submit" class="btn btn-primary">Save Path</button>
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

async function renderCoursesBody(container, navigate) {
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
          <input type="text" id="course-search" placeholder="Search courses or languages..." value="${esc(filters.q)}" style="width:240px" />
          <select id="course-status-filter" style="width:155px">
            <option value="">All Statuses</option>
            ${['NotStarted', 'Active', 'Paused', 'Completed', 'Archived'].map(s =>
              `<option value="${s}" ${filters.status === s ? 'selected' : ''}>${s}</option>`).join('')}
          </select>
          <label class="inline-check small"><input type="checkbox" id="show-archived" ${filters.includeArchived ? 'checked' : ''} /> Archived</label>
        </div>
        <button class="btn btn-primary" id="new-course-btn">+ New Course</button>
      </div>

      ${courses.length === 0
        ? '<div class="empty-state">No courses match your filters. Create a course for any language, framework, or discipline.</div>'
        : `<div class="grid grid-3">${courses.map(c => `
            <article class="card" style="display:flex;flex-direction:column;justify-content:space-between;gap:0.85rem">
              <div>
                <div style="display:flex;justify-content:space-between;gap:0.5rem;align-items:center;margin-bottom:0.55rem">
                  <span class="badge badge-primary">${esc(c.technology || 'General')}</span>
                  <span class="badge ${c.status === 'Completed' ? 'badge-success' : c.status === 'Active' ? 'badge-info' : c.status === 'Paused' ? 'badge-warning' : ''}">${esc(c.status)}</span>
                </div>
                <h3 style="margin-bottom:0.35rem">${esc(c.title)}</h3>
                <p class="small muted">${esc(c.description)}</p>
                <div class="xs muted" style="margin-bottom:0.65rem">
                  ${esc(c.difficulty)} &middot; ${c.moduleCount} modules &middot; ${c.estimatedHours}h
                </div>
                <div style="display:flex;justify-content:space-between;margin-bottom:4px" class="xs muted">
                  <span>Progress</span><strong>${c.progressPercent}%</strong>
                </div>
                <div class="progress-track"><div class="progress-fill ${c.progressPercent >= 100 ? 'success' : ''}" style="width:${c.progressPercent}%"></div></div>
              </div>

              <div style="display:flex;gap:0.4rem;flex-wrap:wrap;padding-top:0.65rem;border-top:1px solid var(--border)">
                <button class="btn btn-sm btn-primary" data-open-curr="${c.id}">Open Lessons</button>
                ${!c.isEnrolled ? `<button class="btn btn-sm btn-success" data-enrol="${c.id}">Enrol</button>` : ''}
                ${c.status === 'Active' ? `<button class="btn btn-sm btn-secondary" data-set-status="${c.id}" data-val="Paused">Pause</button>` : ''}
                ${c.status === 'Paused' || c.status === 'NotStarted' ? `<button class="btn btn-sm btn-secondary" data-set-status="${c.id}" data-val="Active">Resume</button>` : ''}
                <button class="btn btn-sm btn-ghost" data-edit-course="${c.id}">Edit</button>
                <button class="btn btn-sm btn-ghost" style="color:var(--danger)" data-del-course="${c.id}" data-title="${esc(c.title)}">Delete</button>
              </div>
            </article>
          `).join('')}</div>`
      }
    `;

    container.querySelector('#course-search').addEventListener('change', (e) => { filters.q = e.target.value; load(); });
    container.querySelector('#course-status-filter').addEventListener('change', (e) => { filters.status = e.target.value; load(); });
    container.querySelector('#show-archived').addEventListener('change', (e) => { filters.includeArchived = e.target.checked; load(); });
    container.querySelector('#new-course-btn').addEventListener('click', () => openCourseModal(null, categories, load));

    container.querySelectorAll('[data-open-curr]').forEach(b => b.addEventListener('click', () => navigate('learn', { courseId: b.dataset.openCurr })));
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
      <label><span>Course Title</span><input type="text" name="title" required value="${esc(existing?.title || '')}" placeholder="e.g., Python FastAPI Backend, Docker Essentials" /></label>
      <div class="form-row">
        <label><span>Language / Technology</span><input type="text" name="technology" value="${esc(existing?.technology || '')}" placeholder="e.g., C#, Python, Go, SQL" /></label>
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
        <label><span>Estimated Hours</span><input type="number" name="estimatedHours" min="0" step="0.5" value="${existing?.estimatedHours ?? 4}" /></label>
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
          <label class="inline-check" style="margin-top:1.6rem"><input type="checkbox" name="isArchived" ${existing.isArchived ? 'checked' : ''} /> Archived</label>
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

// ================== LEARN CLASSROOM (DISTRACTION-FREE READER) ==================
export async function renderLearnClassroom(container, navigate, params = {}) {
  const courses = await api.get('/courses?includeArchived=false');
  if (courses.length === 0) {
    container.innerHTML = '<div class="empty-state"><h3>No Courses Yet</h3><p>Head to Catalog to create your first course.</p></div>';
    return;
  }

  let selectedCourseId = params.courseId && courses.some(c => c.id === params.courseId) ? params.courseId : courses[0].id;
  let courseDetail = await api.get(`/courses/${selectedCourseId}`);
  let selectedTopicId = params.topicId || courseDetail.modules.flatMap(m => m.topics)[0]?.id || null;
  let topicDetail = selectedTopicId ? await api.get(`/topics/${selectedTopicId}`) : null;
  let activeTab = 'lesson'; // lesson | mastery | practice
  let tierFilter = ''; // '' | Essential | Applied | Advanced
  let showSyllabus = true;
  let authorMode = false;

  const refreshCourseAndTopic = async (keepTopicId = selectedTopicId) => {
    courseDetail = await api.get(`/courses/${selectedCourseId}`);
    const allTopics = courseDetail.modules.flatMap(m => m.topics);
    selectedTopicId = keepTopicId && allTopics.some(t => t.id === keepTopicId) ? keepTopicId : (allTopics[0]?.id || null);
    topicDetail = selectedTopicId ? await api.get(`/topics/${selectedTopicId}`) : null;
    draw();
  };

  const dotClassForStage = (stage) => {
    if (stage === 'Mastered' || stage === 'Proficient') return 'done';
    if (stage === 'NeedsRevision') return 'warn';
    if (stage === 'Learning' || stage === 'Practising' || stage === 'AssessmentPending') return 'inprog';
    return '';
  };

  const draw = () => {
    const flatTopics = courseDetail.modules.flatMap(m => m.topics.filter(t => !tierFilter || t.tier === tierFilter));
    const currentIdx = flatTopics.findIndex(t => t.id === selectedTopicId);
    const prevTopic = currentIdx > 0 ? flatTopics[currentIdx - 1] : null;
    const nextTopic = currentIdx >= 0 && currentIdx < flatTopics.length - 1 ? flatTopics[currentIdx + 1] : null;

    container.innerHTML = `
      <!-- Minimal Classroom Topbar -->
      <div class="classroom-topbar">
        <div class="toolbar-filters">
          <button type="button" class="btn btn-sm btn-secondary" id="toggle-syllabus-btn" title="Show or hide course syllabus">
            ${showSyllabus ? 'Hide Syllabus' : 'Show Syllabus'}
          </button>
          <select id="curr-course-select" style="min-width:250px;max-width:360px">
            ${courses.map(c => `<option value="${c.id}" ${c.id === selectedCourseId ? 'selected' : ''}>${esc(c.title)} (${c.progressPercent}%)</option>`).join('')}
          </select>
        </div>

        <div class="toolbar-filters">
          <button type="button" class="btn btn-sm ${authorMode ? 'btn-primary' : 'btn-ghost'}" id="toggle-author-btn" title="Show curriculum authoring buttons">
            ${authorMode ? 'Done Editing' : 'Edit Curriculum'}
          </button>
          ${authorMode ? '<button type="button" class="btn btn-sm btn-primary" id="add-module-btn">+ Module</button>' : ''}
        </div>
      </div>

      <div class="classroom-layout ${showSyllabus ? '' : 'syllabus-hidden'}">
        <!-- Collapsible Syllabus Rail -->
        ${showSyllabus ? `
          <aside class="syllabus-rail">
            <div style="margin-bottom:0.85rem">
              <div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:0.45rem">
                <strong class="small">Course Syllabus</strong>
                <span class="xs muted">${courseDetail.progressPercent}% done</span>
              </div>
              <div class="progress-track" style="margin-bottom:0.75rem"><div class="progress-fill ${courseDetail.progressPercent >= 100 ? 'success' : ''}" style="width:${courseDetail.progressPercent}%"></div></div>
              <select id="curr-tier-filter" style="padding:0.4rem 0.65rem;font-size:12.5px">
                <option value="">Show All Topics</option>
                <option value="Essential" ${tierFilter === 'Essential' ? 'selected' : ''}>Core Only (Recommended)</option>
                <option value="Applied" ${tierFilter === 'Applied' ? 'selected' : ''}>Applied Practice</option>
                <option value="Advanced" ${tierFilter === 'Advanced' ? 'selected' : ''}>Optional Advanced</option>
              </select>
            </div>

            ${courseDetail.modules.length === 0
              ? '<p class="small muted">No modules yet.</p>'
              : courseDetail.modules.map(m => {
                  const visibleTopics = m.topics.filter(t => !tierFilter || t.tier === tierFilter);
                  if (tierFilter && visibleTopics.length === 0 && !authorMode) return '';
                  return `
                    <div class="syllabus-module">
                      <div class="syllabus-module-title">
                        <span class="truncate">${m.sortOrder}. ${esc(m.title)}</span>
                        ${authorMode ? `<button type="button" class="btn btn-sm btn-ghost" data-add-topic="${m.id}" style="padding:0 6px;min-height:22px">+</button>` : ''}
                      </div>
                      ${visibleTopics.length === 0
                        ? `<div class="xs muted" style="padding:0.35rem 0.5rem">Empty module</div>`
                        : visibleTopics.map(t => {
                            const dotCls = dotClassForStage(t.effectiveStage);
                            return `
                              <div class="syllabus-item ${t.id === selectedTopicId ? 'active' : ''}" data-select-topic="${t.id}">
                                <span class="syllabus-dot ${dotCls}">${dotCls === 'done' ? '&#10003;' : ''}</span>
                                <span style="min-width:0;flex:1">${esc(t.title)}</span>
                              </div>`;
                          }).join('')
                      }
                    </div>`;
                }).join('')
            }
          </aside>` : ''}

        <!-- Distraction-Free Lesson Reader -->
        <section class="lesson-reader">
          ${!topicDetail
            ? `<div class="card empty-state">
                <h3>Select a Lesson</h3>
                <p>Pick any topic from the syllabus on the left to start learning.</p>
              </div>`
            : renderTopicClassroom(topicDetail, activeTab, authorMode, prevTopic, nextTopic)
          }
        </section>
      </div>
    `;

    // Bind Classroom Controls
    container.querySelector('#toggle-syllabus-btn')?.addEventListener('click', () => { showSyllabus = !showSyllabus; draw(); });
    container.querySelector('#toggle-author-btn')?.addEventListener('click', () => { authorMode = !authorMode; draw(); });
    container.querySelector('#curr-course-select')?.addEventListener('change', async (e) => {
      selectedCourseId = e.target.value;
      await refreshCourseAndTopic(null);
    });
    container.querySelector('#curr-tier-filter')?.addEventListener('change', (e) => {
      tierFilter = e.target.value;
      draw();
    });

    container.querySelector('#add-module-btn')?.addEventListener('click', () => {
      openModal('Add Module', `
        <form id="mod-form" class="form-stack">
          <label><span>Module Title</span><input type="text" name="title" required /></label>
          <label><span>Description</span><textarea name="description"></textarea></label>
          <div class="form-row">
            <label><span>Difficulty</span><select name="difficulty"><option>Beginner</option><option>Intermediate</option><option>Advanced</option></select></label>
            <label><span>Est. Minutes</span><input type="number" name="estimatedMinutes" value="35" min="5" /></label>
          </div>
          <label class="inline-check"><input type="checkbox" name="isRequired" checked /> Required module</label>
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
            estimatedMinutes: Number(fd.get('estimatedMinutes')) || 35,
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
            <label><span>Topic Title</span><input type="text" name="title" required placeholder="e.g., Async/Await & CancellationToken" /></label>
            <label><span>Description</span><textarea name="description"></textarea></label>
            <div class="form-row">
              <label><span>Difficulty</span><select name="difficulty"><option>Beginner</option><option>Intermediate</option><option>Advanced</option></select></label>
              <label><span>Classification Tier</span><select name="tier"><option value="Essential">Core (Essential)</option><option value="Applied">Applied</option><option value="Advanced">Optional (Advanced)</option></select></label>
            </div>
            <label><span>Est. Minutes</span><input type="number" name="estimatedMinutes" value="30" min="5" /></label>
            <label><span>Revision Summary (Markdown)</span><textarea name="revisionSummaryMarkdown"></textarea></label>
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
              estimatedMinutes: Number(fd.get('estimatedMinutes')) || 30,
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
        activeTab = 'lesson';
        draw();
        window.scrollTo({ top: 0, behavior: 'smooth' });
      });
    });

    if (!topicDetail) return;

    container.querySelectorAll('[data-topic-tab]').forEach(t => {
      t.addEventListener('click', () => { activeTab = t.dataset.topicTab; draw(); });
    });

    container.querySelectorAll('[data-toggle-lesson]').forEach(btn => {
      btn.addEventListener('click', async () => {
        const lid = btn.dataset.toggleLesson;
        const nextVal = btn.dataset.next === 'true';
        await api.post(`/lessons/${lid}/complete?completed=${nextVal}`);
        toast(nextVal ? 'Lesson marked complete! Try the Quiz & Teach-Back to verify mastery.' : 'Lesson marked incomplete', 'success');
        await refreshCourseAndTopic(selectedTopicId);
      });
    });

    // Server-side Knowledge Check with Guided Hint
    container.querySelectorAll('[data-kc-check]').forEach(btn => {
      btn.addEventListener('click', async () => {
        const secId = btn.dataset.kcCheck;
        const card = container.querySelector(`[data-kc-box="${secId}"]`);
        const chosen = card.querySelector(`input[name="kc-${secId}"]:checked`);
        const feedback = card.querySelector('.kc-feedback');
        if (!chosen) { toast('Pick an answer first', 'error'); return; }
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

    container.querySelectorAll('[data-add-section]').forEach(btn => {
      btn.addEventListener('click', () => {
        const lessonId = btn.dataset.addSection;
        openModal('Add Lesson Section', `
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
            toast('Section added', 'success');
            await refreshCourseAndTopic(selectedTopicId);
          });
        });
      });
    });

    container.querySelector('#teachback-form')?.addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      try {
        await api.put(`/competencies/topic/${topicDetail.id}/teach-back`, {
          teachBackText: fd.get('teachBackText'),
          confidenceRating: Number(fd.get('confidenceRating')) || 3
        });
        toast('Teach-back saved & mastery updated', 'success');
        await refreshCourseAndTopic(selectedTopicId);
      } catch (err) { toast(err.message, 'error'); }
    });

    container.querySelector('#override-btn')?.addEventListener('click', () => {
      openModal('Manual Competency Override', `
        <p class="help-text">Manual overrides are tracked separately from verified mastery so your record stays honest.</p>
        <form id="override-form" class="form-stack">
          <label><span>Override Stage</span>
            <select name="overrideStage">
              <option value="">Clear Manual Override</option>
              ${['Learning', 'Practising', 'AssessmentPending', 'NeedsRevision', 'Proficient', 'Mastered'].map(s =>
                `<option value="${s}" ${topicDetail.competency.manualOverrideStage === s ? 'selected' : ''}>${s}</option>`).join('')}
            </select>
          </label>
          <label><span>Reason (min 5 chars)</span>
            <textarea name="reason" required minlength="5">${esc(topicDetail.competency.manualOverrideReason || '')}</textarea>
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

    container.querySelector('#add-resource-btn')?.addEventListener('click', () => {
      openModal('Add External Resource', `
        <form id="res-form" class="form-stack">
          <label><span>Title</span><input type="text" name="title" required /></label>
          <div class="form-row">
            <label><span>Provider</span><input type="text" name="provider" placeholder="e.g., Microsoft Learn" /></label>
            <label><span>Type</span><input type="text" name="resourceType" value="Documentation" /></label>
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

    container.querySelectorAll('[data-jump-quizzes]').forEach(b => b.addEventListener('click', () => navigate('practice', { tab: 'quizzes', courseId: selectedCourseId })));
    container.querySelectorAll('[data-jump-lab]').forEach(b => b.addEventListener('click', () => navigate('practice', { tab: 'lab' })));
    bindCopyButtons(container);
  };

  draw();
}

function renderTopicClassroom(topic, activeTab, authorMode, prevTopic, nextTopic) {
  const c = topic.competency;
  return `
    <!-- Clean Topic Header -->
    <div style="margin-bottom:1.15rem">
      <div class="small muted" style="margin-bottom:0.35rem">${esc(topic.courseTitle)} &middot; ${esc(topic.moduleTitle)} &middot; ~${topic.estimatedMinutes} min</div>
      <h1 style="margin-bottom:0.55rem">${esc(topic.title)}</h1>
      <div style="display:flex;gap:0.45rem;align-items:center;flex-wrap:wrap;margin-bottom:0.85rem">
        ${tierBadge(topic.tier)}
        ${stageBadge(c.effectiveStage)}
        <span class="badge">${c.masteryCompletionPercent}% Mastery Evidence</span>
        ${c.hasManualOverride ? '<span class="badge badge-warning">Placement / Override</span>' : ''}
      </div>
      <p class="muted" style="margin:0">${esc(topic.description)}</p>
    </div>

    <!-- Clean 3-Tab Classroom Navigation -->
    <div class="tabs">
      <button type="button" class="tab ${activeTab === 'lesson' ? 'active' : ''}" data-topic-tab="lesson">Lesson</button>
      <button type="button" class="tab ${activeTab === 'mastery' ? 'active' : ''}" data-topic-tab="mastery">Mastery &amp; Teach-Back</button>
      <button type="button" class="tab ${activeTab === 'practice' ? 'active' : ''}" data-topic-tab="practice">Practice &amp; Docs (${topic.codingExercises.length + topic.assessments.length + topic.resources.length})</button>
    </div>

    ${activeTab === 'lesson' ? renderCleanLessonView(topic, authorMode) : ''}
    ${activeTab === 'mastery' ? renderMasteryView(topic) : ''}
    ${activeTab === 'practice' ? renderPracticeAndDocsView(topic, authorMode) : ''}

    <!-- Prev / Next Lesson Footer (Codecademy / Coursera Style) -->
    <div class="lesson-nav-footer">
      <div>
        ${prevTopic
          ? `<button type="button" class="btn btn-secondary" data-select-topic="${prevTopic.id}">&larr; Previous: ${esc(prevTopic.title.length > 28 ? prevTopic.title.slice(0, 28) + '...' : prevTopic.title)}</button>`
          : '<span class="small muted">Start of course</span>'}
      </div>
      <div>
        ${nextTopic
          ? `<button type="button" class="btn btn-primary" data-select-topic="${nextTopic.id}">Next: ${esc(nextTopic.title.length > 28 ? nextTopic.title.slice(0, 28) + '...' : nextTopic.title)} &rarr;</button>`
          : '<span class="badge badge-success">End of Stage!</span>'}
      </div>
    </div>
  `;
}

function renderCleanLessonView(topic, authorMode) {
  return `
    ${authorMode ? `
      <div style="display:flex;justify-content:flex-end;margin-bottom:0.85rem">
        <button type="button" class="btn btn-sm btn-primary" id="add-lesson-btn">+ Add Lesson</button>
      </div>` : ''}

    ${topic.learningObjectives.length > 0 ? `
      <div class="lesson-callout" style="margin-top:0;margin-bottom:1.15rem">
        <div class="xs muted" style="font-weight:700;text-transform:uppercase;letter-spacing:0.06em;margin-bottom:0.4rem">What You Will Learn</div>
        <ul style="margin:0;padding-left:1.25rem;font-size:14px">
          ${topic.learningObjectives.map(o => `<li style="margin-bottom:0.25rem">${esc(o)}</li>`).join('')}
        </ul>
      </div>` : ''}

    ${topic.lessons.length === 0
      ? '<div class="card empty-state">No lessons authored yet. Turn on "Edit Curriculum" above to add structured lessons.</div>'
      : topic.lessons.map(l => `
          <article class="lesson-article">
            <div style="display:flex;justify-content:space-between;align-items:flex-start;gap:0.75rem;flex-wrap:wrap;margin-bottom:1rem">
              <div>
                <h2 style="margin-bottom:0.2rem">${esc(l.title)}</h2>
                <div class="small muted">${l.estimatedMinutes} min read ${l.isCompleted ? '&middot; <span style="color:var(--success);font-weight:600">Completed</span>' : ''}</div>
              </div>
              ${authorMode ? `<button type="button" class="btn btn-sm btn-secondary" data-add-section="${l.id}">+ Section</button>` : ''}
            </div>

            ${l.externalUrl && safeUrl(l.externalUrl) ? `<p class="small"><a href="${esc(safeUrl(l.externalUrl))}" target="_blank" rel="noopener noreferrer">Open External Material &rarr;</a></p>` : ''}

            <div class="lesson-prose">
              ${l.sections.map(s => renderCleanSection(s)).join('')}
            </div>

            <div style="margin-top:1.5rem;padding-top:1.15rem;border-top:1px solid var(--border);display:flex;align-items:center;justify-content:space-between;gap:0.75rem;flex-wrap:wrap">
              <span class="small muted">${l.isCompleted ? 'Great job — reinforce it with the Practice tab or Teach-Back.' : 'Finished reading and trying the check above?'}</span>
              <button type="button" class="btn ${l.isCompleted ? 'btn-secondary' : 'btn-success'}" data-toggle-lesson="${l.id}" data-next="${!l.isCompleted}">
                ${l.isCompleted ? 'Completed (Undo)' : 'Mark Lesson Complete'}
              </button>
            </div>
          </article>`).join('')
    }

    ${topic.revisionSummaryMarkdown ? `
      <details class="card" style="cursor:pointer">
        <summary style="font-weight:650;font-size:15px">Quick Revision Cheat Sheet</summary>
        <div style="margin-top:0.85rem;cursor:default">${renderMarkdown(topic.revisionSummaryMarkdown)}</div>
      </details>` : ''}
  `;
}

function renderCleanSection(s) {
  const isCallout = ['Terminology', 'CommonMistakes', 'Walkthrough', 'KnowledgeCheck'].includes(s.sectionType);
  let kcHtml = '';
  if (s.sectionType === 'KnowledgeCheck' && s.interactivePayloadJson) {
    try {
      const payload = JSON.parse(s.interactivePayloadJson);
      kcHtml = `
        <div data-kc-box="${s.id}" style="margin-top:0.5rem">
          <p style="font-weight:600;margin-bottom:0.75rem">${esc(payload.prompt)}</p>
          <div class="form-stack" style="gap:0.55rem;margin-bottom:0.9rem">
            ${(payload.options || []).map((opt, idx) => `
              <label class="kc-option">
                <input type="radio" name="kc-${s.id}" value="${idx}" />
                <span>${esc(opt)}</span>
              </label>`).join('')}
          </div>
          <button type="button" class="btn btn-primary" data-kc-check="${s.id}">Check Answer</button>
          <div class="kc-feedback hidden" style="margin-top:0.85rem"></div>
        </div>`;
    } catch { /* fallback */ }
  }

  return `
    <div class="${isCallout ? `lesson-callout type-${esc(s.sectionType)}` : 'lesson-block'}">
      <h3 style="margin-bottom:0.55rem">${esc(s.title)}</h3>
      ${s.contentMarkdown ? renderMarkdown(s.contentMarkdown) : ''}
      ${s.codeSnippet ? renderCodeBlock(s.codeSnippet) : ''}
      ${s.expectedOutput ? `
        <div class="xs muted" style="margin-top:0.5rem;font-weight:600">Expected Output</div>
        <div class="output-block">${esc(s.expectedOutput)}</div>
      ` : ''}
      ${s.diagramMermaid ? `<div class="diagram-box">${esc(s.diagramMermaid)}</div>` : ''}
      ${kcHtml}
    </div>
  `;
}

function renderMasteryView(topic) {
  const c = topic.competency;
  return `
    <div class="grid grid-2">
      <div class="card">
        <div class="card-header">
          <div>
            <h3 style="margin:0">Mastery Checklist</h3>
            <div class="xs muted">Verified through real evidence — never a single checkbox</div>
          </div>
          <button type="button" class="btn btn-sm btn-ghost" id="override-btn">Override</button>
        </div>

        <div class="progress-track" style="margin:0.75rem 0"><div class="progress-fill ${c.isVerifiedMastered ? 'success' : ''}" style="width:${c.masteryCompletionPercent}%"></div></div>
        <div class="small" style="margin-bottom:0.85rem">
          Verified: ${stageBadge(c.computedStage)}
          ${c.hasManualOverride ? ` &middot; Override: ${stageBadge(c.manualOverrideStage)}` : ''}
        </div>

        <ul class="req-list">
          ${c.metRequirements.map(r => `<li class="req-item"><span class="req-ok">&#10003;</span><span>${esc(r)}</span></li>`).join('')}
          ${c.missingRequirements.map(r => `<li class="req-item"><span class="req-miss">&#9675;</span><span class="muted">${esc(r)}</span></li>`).join('')}
        </ul>
      </div>

      <div class="card">
        <h3 style="margin-bottom:0.35rem">Explain in Your Own Words</h3>
        <p class="small muted">Write a clear ${topic.masteryRules.minimumTeachBackWords}+ word explanation as if teaching a friend. Explaining proves real understanding.</p>
        <form id="teachback-form" class="form-stack">
          <textarea name="teachBackText" rows="6" required placeholder="What does this concept solve, how does it work, and what mistake should beginners avoid?">${esc(c.teachBackText)}</textarea>
          <label><span>Confidence Level</span>
            <select name="confidenceRating">
              ${[1, 2, 3, 4, 5].map(n => `<option value="${n}" ${(c.confidenceRating || 3) === n ? 'selected' : ''}>${n} / 5</option>`).join('')}
            </select>
          </label>
          <button type="submit" class="btn btn-primary">Save Explanation</button>
        </form>
      </div>
    </div>
  `;
}

function renderPracticeAndDocsView(topic, authorMode) {
  return `
    <div class="form-stack">
      <div class="grid grid-2">
        <div class="card">
          <div class="card-header">
            <h3 style="margin:0">Hands-On Exercises (${topic.codingExercises.length})</h3>
            <button type="button" class="btn btn-sm btn-primary" data-jump-lab>Open Coding Lab &rarr;</button>
          </div>
          ${topic.codingExercises.length === 0
            ? '<p class="small muted" style="margin:0">No coding exercises linked yet.</p>'
            : `<div class="form-stack">${topic.codingExercises.map(ex => `
                <div style="padding-bottom:0.65rem;border-bottom:1px solid var(--border)">
                  <div style="display:flex;gap:0.4rem;align-items:center;flex-wrap:wrap;margin-bottom:2px">
                    <strong>${esc(ex.title)}</strong>
                    ${ex.latestOutcome ? `<span class="badge ${ex.latestOutcome === 'Passed' ? 'badge-success' : ''}">${esc(ex.latestOutcome)}</span>` : ''}
                  </div>
                  <div class="xs muted">${esc(ex.category)} &middot; ${ex.submissionCount} submission(s)</div>
                </div>`).join('')}
              </div>`
          }
        </div>

        <div class="card">
          <div class="card-header">
            <h3 style="margin:0">Topic Quiz (${topic.assessments.length})</h3>
            <button type="button" class="btn btn-sm btn-primary" data-jump-quizzes>Take Quiz &rarr;</button>
          </div>
          ${topic.assessments.length === 0
            ? '<p class="small muted" style="margin:0">No quiz linked yet.</p>'
            : `<div class="form-stack">${topic.assessments.map(a => `
                <div style="padding-bottom:0.65rem;border-bottom:1px solid var(--border)">
                  <div style="display:flex;justify-content:space-between;align-items:center;gap:0.5rem">
                    <strong>${esc(a.title)}</strong>
                    <span class="badge ${a.hasPassed ? 'badge-success' : ''}">${a.bestScorePercent !== null ? `Best: ${a.bestScorePercent}%` : 'Not Taken'}</span>
                  </div>
                  <div class="xs muted">${a.totalQuestionsInBank} questions &middot; Pass &ge; ${a.passingScorePercent}%</div>
                </div>`).join('')}
              </div>`
          }
        </div>
      </div>

      <div class="card">
        <div class="card-header">
          <div>
            <h3 style="margin:0">Official Docs &amp; Further Reading</h3>
            <div class="xs muted">Verified supplementary documentation</div>
          </div>
          ${authorMode ? '<button type="button" class="btn btn-sm btn-secondary" id="add-resource-btn">+ Add Link</button>' : ''}
        </div>
        ${topic.resources.length === 0
          ? '<p class="small muted" style="margin:0">No external documentation links added yet.</p>'
          : `<div class="form-stack">${topic.resources.map(r => {
              const href = safeUrl(r.url);
              return `
                <div style="display:flex;justify-content:space-between;align-items:center;gap:0.75rem;padding-bottom:0.65rem;border-bottom:1px solid var(--border)">
                  <div>
                    <strong>${esc(r.title)}</strong> <span class="badge" style="margin-left:4px">${esc(r.provider)}</span>
                    <div class="small muted">${esc(r.recommendationReason)}</div>
                  </div>
                  ${href ? `<a class="btn btn-sm btn-secondary" href="${esc(href)}" target="_blank" rel="noopener noreferrer">Read &rarr;</a>` : ''}
                </div>`;
            }).join('')}</div>`
        }
      </div>
    </div>
  `;
}

import { api } from '../api.js?v=18';
import { esc, humanizeLabel, safeUrl, renderMarkdown, renderCodeBlock, renderDiagram, bindCopyButtons, stageBadge, tierBadge, statusDot, renderSegmentedTabs, toast, openModal, closeModal } from '../utils.js?v=18';
import { bindVisualWidgets } from '../visuals.js?v=18';

// ================== CATALOG HUB (LEARNING PATHS + ALL COURSES) ==================
export async function renderCatalogHub(container, navigate, params = {}) {
  let activeTab = params.tab === 'courses' ? 'courses' : 'paths';

  const draw = async () => {
    container.innerHTML = `
      <div class="hub-header">
        <div>
          <h1>Course Catalog</h1>
          <p>Curated learning paths and structured stage-by-stage courses.</p>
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
  const paths = await api.get('/learning-paths?includeArchived=false');

  let selectedPathId = paths[0]?.id || null;
  let detail = selectedPathId ? await api.get(`/learning-paths/${selectedPathId}`) : null;

  const draw = async () => {
    container.innerHTML = `
      ${paths.length > 1 ? `
        <div class="toolbar">
          <div class="toolbar-filters">
            <select id="path-switcher" style="min-width:260px">
              ${paths.map(p => `<option value="${p.id}" ${p.id === selectedPathId ? 'selected' : ''}>${esc(p.title)} (${p.progressPercent}%)</option>`).join('')}
            </select>
          </div>
        </div>` : ''}

      ${!detail
        ? '<div class="empty-state">No learning paths available yet. Sync the latest curriculum in Settings.</div>'
        : `
          <div class="focus-banner" style="margin-bottom:1.25rem">
            <div class="focus-banner-body">
              <div class="focus-kicker">${esc(detail.targetDiscipline || 'Official Learning Path')}</div>
              <h2 class="focus-title">${esc(detail.title)}</h2>
              <p class="small muted" style="margin:0">${esc(detail.description)}</p>
            </div>
            <div style="min-width:210px;max-width:260px;flex:0 0 auto">
              <div style="display:flex;justify-content:space-between;margin-bottom:6px" class="xs">
                <span class="mono muted">PATH COMPLETION</span>
                <strong class="tabular">${detail.progressPercent}%</strong>
              </div>
              <div class="progress-track" style="margin-bottom:6px"><div class="progress-fill ${detail.progressPercent >= 100 ? 'success' : ''}" style="width:${detail.progressPercent}%"></div></div>
              <div class="xs muted tabular">${detail.courses.length} stages &middot; Est. ${detail.estimatedHours}h total</div>
            </div>
          </div>

          ${detail.courses.length === 0
            ? '<div class="empty-state">No courses attached to this path yet.</div>'
            : `<div class="index-list">${detail.courses.map((c, idx) => {
                const isDone = c.courseProgressPercent >= 100;
                const num = String(idx + 1).padStart(2, '0');
                return `
                  <div class="index-row" data-open-course="${c.courseId}" role="button" tabindex="0">
                    <div class="index-num">${num}</div>
                    <div style="min-width:0">
                      <div class="index-title truncate">${esc(c.courseTitle)}</div>
                      <div class="index-meta">
                        ${esc(c.technology || 'General')} &middot; ${esc(c.difficulty)} &middot; ${c.masteredTopics}/${c.totalTopics} topics
                        ${c.prerequisiteCourseTitle ? ` &middot; Prereq: ${esc(c.prerequisiteCourseTitle)}` : ''}
                      </div>
                    </div>
                    <div class="index-status-col">
                      ${isDone ? statusDot('Complete', 'success') : statusDot(c.isRequired ? 'Required' : 'Optional', c.isRequired ? 'accent' : '')}
                    </div>
                    <div class="index-prog">
                      <div class="index-prog-head">
                        <span class="muted">Progress</span>
                        <strong>${c.courseProgressPercent}%</strong>
                      </div>
                      <div class="progress-track"><div class="progress-fill ${isDone ? 'success' : ''}" style="width:${c.courseProgressPercent}%"></div></div>
                    </div>
                    <div class="index-action">Open &rarr;</div>
                  </div>`;
              }).join('')}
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

    container.querySelectorAll('[data-open-course]').forEach(el => {
      el.addEventListener('click', () => navigate('learn', { courseId: el.dataset.openCourse }));
      el.addEventListener('keydown', (e) => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault();
          navigate('learn', { courseId: el.dataset.openCourse });
        }
      });
    });
  };

  await draw();
}

async function renderCoursesBody(container, navigate) {
  let filters = { q: '', status: '' };

  const load = async () => {
    const qs = new URLSearchParams();
    if (filters.q) qs.set('q', filters.q);
    if (filters.status) qs.set('status', filters.status);
    const courses = await api.get(`/courses?${qs.toString()}`);

    const statusTone = (st) => st === 'Completed' ? 'success' : st === 'Active' ? 'accent' : st === 'Paused' ? 'warning' : '';

    container.innerHTML = `
      <div class="toolbar">
        <div class="toolbar-filters">
          <input type="text" id="course-search" placeholder="Search courses or topics..." value="${esc(filters.q)}" style="width:240px" />
          <select id="course-status-filter" style="width:155px">
            <option value="">All Statuses</option>
            ${['NotStarted', 'Active', 'Paused', 'Completed'].map(s =>
              `<option value="${s}" ${filters.status === s ? 'selected' : ''}>${s}</option>`).join('')}
          </select>
        </div>
        <span class="xs mono muted">${courses.length} COURSE${courses.length === 1 ? '' : 'S'}</span>
      </div>

      ${courses.length === 0
        ? '<div class="empty-state">No courses match your search filter.</div>'
        : `<div class="grid grid-2">${courses.map(c => `
            <article class="card" style="display:flex;flex-direction:column;justify-content:space-between;gap:0.9rem">
              <div>
                <div style="display:flex;justify-content:space-between;gap:0.5rem;align-items:center;margin-bottom:0.5rem">
                  <span class="mono muted">${esc(c.technology || 'General')}</span>
                  ${statusDot(humanizeLabel(c.status), statusTone(c.status))}
                </div>
                <h3 style="margin-bottom:0.35rem">${esc(c.title)}</h3>
                <p class="small muted">${esc(c.description)}</p>
                <div class="xs muted tabular" style="margin-bottom:0.7rem">
                  ${esc(c.difficulty)} &middot; ${c.moduleCount} modules &middot; ${c.estimatedHours}h
                </div>
                <div style="display:flex;justify-content:space-between;margin-bottom:5px" class="xs muted tabular">
                  <span>Progress</span><strong>${c.progressPercent}%</strong>
                </div>
                <div class="progress-track"><div class="progress-fill ${c.progressPercent >= 100 ? 'success' : ''}" style="width:${c.progressPercent}%"></div></div>
              </div>

              <div style="display:flex;gap:0.45rem;flex-wrap:wrap;padding-top:0.75rem;border-top:1px solid var(--border)">
                <button class="btn btn-sm btn-primary" data-open-curr="${c.id}">Open Lessons</button>
                ${!c.isEnrolled ? `<button class="btn btn-sm btn-success" data-enrol="${c.id}">Enrol</button>` : ''}
                ${c.status === 'Active' ? `<button class="btn btn-sm btn-secondary" data-set-status="${c.id}" data-val="Paused">Pause</button>` : ''}
                ${c.status === 'Paused' || c.status === 'NotStarted' ? `<button class="btn btn-sm btn-secondary" data-set-status="${c.id}" data-val="Active">Resume</button>` : ''}
              </div>
            </article>
          `).join('')}</div>`
      }
    `;

    container.querySelector('#course-search').addEventListener('change', (e) => { filters.q = e.target.value; load(); });
    container.querySelector('#course-status-filter').addEventListener('change', (e) => { filters.status = e.target.value; load(); });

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
  };

  await load();
}

// ================== LEARN CLASSROOM (DOCUMENTATION-GRADE READER) ==================
export async function renderLearnClassroom(container, navigate, params = {}) {
  // Parallelize course list + requested course + requested topic to eliminate 3-step waterfall!
  const [courses, prefetchedCourse, prefetchedTopic] = await Promise.all([
    api.get('/courses?includeArchived=false'),
    params.courseId ? api.get(`/courses/${params.courseId}`).catch(() => null) : Promise.resolve(null),
    params.topicId ? api.get(`/topics/${params.topicId}`).catch(() => null) : Promise.resolve(null)
  ]);
  if (courses.length === 0) {
    container.innerHTML = '<div class="empty-state"><h3>No Courses Loaded</h3><p>Open Settings to sync the official curriculum.</p></div>';
    return;
  }

  let selectedCourseId = params.courseId && courses.some(c => c.id === params.courseId) ? params.courseId : courses[0].id;
  let courseDetail = (prefetchedCourse && prefetchedCourse.id === selectedCourseId)
    ? prefetchedCourse
    : await api.get(`/courses/${selectedCourseId}`);
  const initialTopics = courseDetail.modules.flatMap(m => m.topics);
  let selectedTopicId = (params.topicId && initialTopics.some(t => t.id === params.topicId))
    ? params.topicId
    : (initialTopics[0]?.id || null);
  let topicDetail = selectedTopicId
    ? ((prefetchedTopic && prefetchedTopic.id === selectedTopicId) ? prefetchedTopic : await api.get(`/topics/${selectedTopicId}`))
    : null;
  let activeTab = 'lesson'; // lesson | mastery | practice
  let tierFilter = '';
  let showSyllabus = true;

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
      <!-- Clean Classroom Topbar -->
      <div class="classroom-topbar">
        <div class="toolbar-filters">
          <button type="button" class="btn btn-sm btn-secondary" id="toggle-syllabus-btn" title="Toggle syllabus">
            ${showSyllabus ? 'Hide Syllabus' : 'Show Syllabus'}
          </button>
          <select id="curr-course-select" style="min-width:250px;max-width:360px">
            ${courses.map(c => `<option value="${c.id}" ${c.id === selectedCourseId ? 'selected' : ''}>${esc(c.title)} (${c.progressPercent}%)</option>`).join('')}
          </select>
        </div>

        <div class="toolbar-filters">
          <span class="badge">${esc(courseDetail.technology || 'Curated Track')}</span>
          <span class="xs mono muted tabular">${courseDetail.progressPercent}% COMPLETE</span>
        </div>
      </div>

      <div class="classroom-layout ${showSyllabus ? '' : 'syllabus-hidden'}">
        ${showSyllabus ? `
          <aside class="syllabus-rail">
            <div style="margin-bottom:0.85rem">
              <div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:0.45rem">
                <span class="mono muted">SYLLABUS</span>
                <span class="xs mono muted tabular">${courseDetail.progressPercent}%</span>
              </div>
              <div class="progress-track" style="margin-bottom:0.7rem"><div class="progress-fill ${courseDetail.progressPercent >= 100 ? 'success' : ''}" style="width:${courseDetail.progressPercent}%"></div></div>
              <select id="curr-tier-filter" style="padding:0.38rem 0.6rem;font-size:12.5px">
                <option value="">All Topics</option>
                <option value="Essential" ${tierFilter === 'Essential' ? 'selected' : ''}>Core Only (Recommended)</option>
                <option value="Applied" ${tierFilter === 'Applied' ? 'selected' : ''}>Applied Practice</option>
                <option value="Advanced" ${tierFilter === 'Advanced' ? 'selected' : ''}>Optional Advanced</option>
              </select>
            </div>

            ${courseDetail.modules.length === 0
              ? '<p class="small muted">No modules yet.</p>'
              : courseDetail.modules.map(m => {
                  const visibleTopics = m.topics.filter(t => !tierFilter || t.tier === tierFilter);
                  if (tierFilter && visibleTopics.length === 0) return '';
                  return `
                    <div class="syllabus-module">
                      <div class="syllabus-module-title">
                        <span class="truncate">${String(m.sortOrder).padStart(2, '0')} &middot; ${esc(m.title)}</span>
                      </div>
                      ${visibleTopics.length === 0
                        ? '<div class="xs muted" style="padding:0.3rem 0.45rem">Empty module</div>'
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

        <section class="lesson-reader">
          ${!topicDetail
            ? `<div class="card empty-state">
                <h3>Select a Lesson</h3>
                <p>Choose any topic from the syllabus to begin.</p>
              </div>`
            : renderTopicClassroom(topicDetail, activeTab, prevTopic, nextTopic)
          }
        </section>
      </div>
    `;

    container.querySelector('#toggle-syllabus-btn')?.addEventListener('click', () => { showSyllabus = !showSyllabus; draw(); });
    container.querySelector('#curr-course-select')?.addEventListener('change', async (e) => {
      selectedCourseId = e.target.value;
      await refreshCourseAndTopic(null);
    });
    container.querySelector('#curr-tier-filter')?.addEventListener('change', (e) => {
      tierFilter = e.target.value;
      draw();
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
        toast(nextVal ? 'Lesson marked complete. Reinforce it with the Quiz or Teach-Back.' : 'Lesson marked incomplete', 'success');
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
        if (!chosen) { toast('Select an option first', 'error'); return; }
        btn.disabled = true;
        try {
          const result = await api.post(`/lesson-sections/${secId}/check`, {
            selectedIndex: Number(chosen.value)
          });
          feedback.className = `kc-feedback alert ${result.isCorrect ? 'alert-success' : 'alert-warning'}`;
          feedback.innerHTML = `<strong>${result.isCorrect ? 'Correct.' : 'Review & try again:'}</strong> ${renderMarkdown(result.feedback || '')}`;
          feedback.classList.remove('hidden');
        } catch (err) {
          toast(err.message, 'error');
        } finally {
          btn.disabled = false;
        }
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
        toast('Teach-back saved & mastery recalculated', 'success');
        await refreshCourseAndTopic(selectedTopicId);
      } catch (err) { toast(err.message, 'error'); }
    });

    container.querySelector('#override-btn')?.addEventListener('click', () => {
      openModal('Manual Competency Override', `
        <p class="help-text">Manual overrides are recorded separately from verified mastery so your engineering record stays accurate.</p>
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

    container.querySelectorAll('[data-jump-quizzes]').forEach(b => b.addEventListener('click', () => navigate('practice', { tab: 'quizzes', courseId: selectedCourseId })));
    container.querySelectorAll('[data-jump-lab]').forEach(b => b.addEventListener('click', () => navigate('practice', { tab: 'lab', courseId: selectedCourseId })));
    bindCopyButtons(container);
    bindVisualWidgets(container);

    // Silently prefetch the next lesson so "Next ->" opens instantaneously
    if (nextTopic?.id) api.prefetch(`/topics/${nextTopic.id}`);
  };

  draw();
}

function renderTopicClassroom(topic, activeTab, prevTopic, nextTopic) {
  const c = topic.competency;
  return `
    <div style="margin-bottom:1.1rem">
      <div class="xs mono muted" style="margin-bottom:0.4rem">${esc(topic.courseTitle)} &middot; ${esc(topic.moduleTitle)} &middot; ~${topic.estimatedMinutes} MIN</div>
      <h1 style="margin-bottom:0.55rem">${esc(topic.title)}</h1>
      <div style="display:flex;gap:0.75rem;align-items:center;flex-wrap:wrap;margin-bottom:0.75rem">
        ${stageBadge(c.effectiveStage)}
        ${tierBadge(topic.tier)}
        <span class="xs muted tabular">${c.masteryCompletionPercent}% mastery evidence</span>
        ${c.hasManualOverride ? '<span class="badge badge-warning">Placement / Override</span>' : ''}
      </div>
      <p class="small muted" style="margin:0">${esc(topic.description)}</p>
    </div>

    <div class="tabs">
      <button type="button" class="tab ${activeTab === 'lesson' ? 'active' : ''}" data-topic-tab="lesson">Lesson</button>
      <button type="button" class="tab ${activeTab === 'mastery' ? 'active' : ''}" data-topic-tab="mastery">Mastery &amp; Teach-Back</button>
      <button type="button" class="tab ${activeTab === 'practice' ? 'active' : ''}" data-topic-tab="practice">Practice &amp; Docs (${topic.codingExercises.length + topic.assessments.length + topic.resources.length})</button>
    </div>

    ${activeTab === 'lesson' ? renderCleanLessonView(topic) : ''}
    ${activeTab === 'mastery' ? renderMasteryView(topic) : ''}
    ${activeTab === 'practice' ? renderPracticeAndDocsView(topic) : ''}

    <div class="lesson-nav-footer">
      <div>
        ${prevTopic
          ? `<button type="button" class="btn btn-secondary btn-sm" data-select-topic="${prevTopic.id}">&larr; ${esc(prevTopic.title.length > 30 ? prevTopic.title.slice(0, 30) + '...' : prevTopic.title)}</button>`
          : '<span class="xs mono muted">START OF STAGE</span>'}
      </div>
      <div>
        ${nextTopic
          ? `<button type="button" class="btn btn-primary btn-sm" data-select-topic="${nextTopic.id}">${esc(nextTopic.title.length > 30 ? nextTopic.title.slice(0, 30) + '...' : nextTopic.title)} &rarr;</button>`
          : statusDot('End of Stage', 'success')}
      </div>
    </div>
  `;
}

function renderCleanLessonView(topic) {
  return `
    ${topic.learningObjectives.length > 0 ? `
      <div class="lesson-callout" style="margin-top:0;margin-bottom:1.1rem">
        <div class="xs mono muted" style="margin-bottom:0.4rem">LEARNING OBJECTIVES</div>
        <ul style="margin:0;padding-left:1.2rem;font-size:13.5px">
          ${topic.learningObjectives.map(o => `<li style="margin-bottom:0.25rem">${esc(o)}</li>`).join('')}
        </ul>
      </div>` : ''}

    ${topic.lessons.length === 0
      ? '<div class="card empty-state">No lessons authored for this topic yet.</div>'
      : topic.lessons.map(l => `
          <article class="lesson-article">
            <div style="display:flex;justify-content:space-between;align-items:flex-start;gap:0.75rem;flex-wrap:wrap;margin-bottom:1rem;padding-bottom:0.85rem;border-bottom:1px solid var(--border)">
              <div>
                <h2 style="margin-bottom:0.2rem">${esc(l.title)}</h2>
                <div class="xs muted">${l.estimatedMinutes} min read ${l.isCompleted ? `&middot; ${statusDot('Completed', 'success')}` : ''}</div>
              </div>
              ${l.externalUrl && safeUrl(l.externalUrl) ? `<a class="btn btn-sm btn-secondary" href="${esc(safeUrl(l.externalUrl))}" target="_blank" rel="noopener noreferrer">External Reference &#8599;</a>` : ''}
            </div>

            <div class="lesson-prose">
              ${l.sections.map(s => renderCleanSection(s)).join('')}
            </div>

            <div style="margin-top:1.4rem;padding-top:1rem;border-top:1px solid var(--border);display:flex;align-items:center;justify-content:space-between;gap:0.75rem;flex-wrap:wrap">
              <span class="small muted">${l.isCompleted ? 'Lesson complete. Validate understanding with a Quiz or Teach-Back.' : 'Finished reading and completing the check above?'}</span>
              <button type="button" class="btn ${l.isCompleted ? 'btn-secondary' : 'btn-primary'}" data-toggle-lesson="${l.id}" data-next="${!l.isCompleted}">
                ${l.isCompleted ? 'Mark Incomplete' : 'Mark Lesson Complete'}
              </button>
            </div>
          </article>`).join('')
    }

    ${topic.revisionSummaryMarkdown ? `
      <details class="card" style="cursor:pointer">
        <summary style="font-weight:600;font-size:14px">Revision Summary</summary>
        <div style="margin-top:0.8rem;cursor:default">${renderMarkdown(topic.revisionSummaryMarkdown)}</div>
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
          <p style="font-weight:600;margin-bottom:0.7rem">${esc(payload.prompt)}</p>
          <div class="form-stack" style="gap:0.5rem;margin-bottom:0.85rem">
            ${(payload.options || []).map((opt, idx) => `
              <label class="kc-option">
                <input type="radio" name="kc-${s.id}" value="${idx}" />
                <span>${esc(opt)}</span>
              </label>`).join('')}
          </div>
          <button type="button" class="btn btn-primary btn-sm" data-kc-check="${s.id}">Check Answer</button>
          <div class="kc-feedback hidden" style="margin-top:0.85rem"></div>
        </div>`;
    } catch { /* fallback */ }
  }

  return `
    <div class="${isCallout ? `lesson-callout type-${esc(s.sectionType)}` : 'lesson-block'}">
      <h3 style="margin-bottom:0.5rem">${esc(s.title)}</h3>
      ${s.contentMarkdown ? renderMarkdown(s.contentMarkdown) : ''}
      ${s.codeSnippet ? renderCodeBlock(s.codeSnippet, s.codeLanguage || 'csharp') : ''}
      ${s.expectedOutput ? `
        <div class="xs mono muted" style="margin-top:0.55rem">EXPECTED OUTPUT</div>
        <div class="output-block">${esc(s.expectedOutput)}</div>
      ` : ''}
      ${s.diagramMermaid ? renderDiagram(s.diagramMermaid) : ''}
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
            <h3>Mastery Requirements</h3>
            <div class="xs muted">Computed from verified evidence — never a single checkbox</div>
          </div>
          <button type="button" class="btn btn-sm btn-ghost" id="override-btn">Override</button>
        </div>

        <div class="progress-track" style="margin:0.65rem 0 0.8rem"><div class="progress-fill ${c.isVerifiedMastered ? 'success' : ''}" style="width:${c.masteryCompletionPercent}%"></div></div>
        <div class="small" style="display:flex;gap:0.85rem;align-items:center;flex-wrap:wrap;margin-bottom:0.9rem">
          <span>Verified: ${stageBadge(c.computedStage)}</span>
          ${c.hasManualOverride ? `<span>Override: ${stageBadge(c.manualOverrideStage)}</span>` : ''}
        </div>

        <ul class="req-list">
          ${c.metRequirements.map(r => `<li class="req-item"><span class="req-ok">&#10003;</span><span>${esc(r)}</span></li>`).join('')}
          ${c.missingRequirements.map(r => `<li class="req-item"><span class="req-miss">&#9675;</span><span class="muted">${esc(r)}</span></li>`).join('')}
        </ul>
      </div>

      <div class="card">
        <h3 style="margin-bottom:0.3rem">Teach-Back Explanation</h3>
        <p class="small muted">Explain this topic in your own words (${topic.masteryRules.minimumTeachBackWords}+ words) to verify durable understanding.</p>
        <form id="teachback-form" class="form-stack">
          <textarea name="teachBackText" rows="6" required placeholder="What problem does this solve, how does it work, and what common pitfall should be avoided?">${esc(c.teachBackText)}</textarea>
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

function renderPracticeAndDocsView(topic) {
  return `
    <div class="form-stack">
      <div class="grid grid-2">
        <div class="card">
          <div class="card-header">
            <h3>Hands-On Exercises (${topic.codingExercises.length})</h3>
            <button type="button" class="btn btn-sm btn-secondary" data-jump-lab>Open Coding Lab &rarr;</button>
          </div>
          ${topic.codingExercises.length === 0
            ? '<p class="small muted" style="margin:0">No coding exercises linked yet.</p>'
            : `<div class="list-rows">${topic.codingExercises.map(ex => `
                <div class="list-row">
                  <div style="min-width:0">
                    <div style="font-weight:550;font-size:13.5px">${esc(ex.title)}</div>
                    <div class="xs muted">${esc(ex.category)} &middot; ${ex.submissionCount} submission(s)</div>
                  </div>
                  ${ex.latestOutcome ? statusDot(ex.latestOutcome, ex.latestOutcome === 'Passed' ? 'success' : 'accent') : ''}
                </div>`).join('')}
              </div>`
          }
        </div>

        <div class="card">
          <div class="card-header">
            <h3>Topic Quiz (${topic.assessments.length})</h3>
            <button type="button" class="btn btn-sm btn-primary" data-jump-quizzes>Take Quiz &rarr;</button>
          </div>
          ${topic.assessments.length === 0
            ? '<p class="small muted" style="margin:0">No quiz linked yet.</p>'
            : `<div class="list-rows">${topic.assessments.map(a => `
                <div class="list-row">
                  <div style="min-width:0">
                    <div style="font-weight:550;font-size:13.5px">${esc(a.title)}</div>
                    <div class="xs muted">${a.totalQuestionsInBank} questions &middot; Pass &ge; ${a.passingScorePercent}%</div>
                  </div>
                  ${a.hasPassed
                    ? statusDot(`Passed ${a.bestScorePercent}%`, 'success')
                    : a.bestScorePercent !== null
                      ? statusDot(`Best ${a.bestScorePercent}%`, 'warning')
                      : statusDot('Not Taken', '')}
                </div>`).join('')}
              </div>`
          }
        </div>
      </div>

      <div class="card">
        <div class="card-header">
          <div>
            <h3>Official Documentation &amp; References</h3>
            <div class="xs muted">Verified external documentation</div>
          </div>
        </div>
        ${topic.resources.length === 0
          ? '<p class="small muted" style="margin:0">No external documentation links attached.</p>'
          : `<div class="list-rows">${topic.resources.map(r => {
              const href = safeUrl(r.url);
              return `
                <div class="list-row">
                  <div style="min-width:0">
                    <div style="font-weight:550;font-size:13.5px">${esc(r.title)} <span class="badge" style="margin-left:4px">${esc(r.provider)}</span></div>
                    <div class="xs muted">${esc(r.recommendationReason)}</div>
                  </div>
                  ${href ? `<a class="btn btn-sm btn-secondary" href="${esc(href)}" target="_blank" rel="noopener noreferrer">Read &#8599;</a>` : ''}
                </div>`;
            }).join('')}</div>`
        }
      </div>
    </div>
  `;
}

import { api } from '../api.js?v=19';
import { esc, humanizeLabel, stageBadge, statusDot, formatMinutes, formatDateTime, renderBarChart, renderDailySparkBars, renderSegmentedTabs } from '../utils.js?v=19';
import { renderProjects } from './productivity.js?v=19';

// ================== HOME (ARCHITECTURAL LEARNING WORKSPACE) ==================
export async function renderHome(container, navigate, user) {
  // Eliminates redundant /learning-paths & full 73-assessment fetch on Home!
  const [data, diagnostics] = await Promise.all([
    api.get('/dashboard'),
    api.get('/assessments?diagnosticOnly=true')
  ]);

  const paths = data.activeLearningPaths || [];
  let selectedPathId = paths[0]?.id || null;
  const pathDetailsCache = new Map();
  const getPathDetail = async (id) => {
    if (!id) return null;
    if (!pathDetailsCache.has(id)) {
      pathDetailsCache.set(id, await api.get(`/learning-paths/${id}`));
    }
    return pathDetailsCache.get(id);
  };

  let primaryPath = await getPathDetail(selectedPathId);

  // Silently warm the alternate track & course catalog so switching tabs is instant
  paths.slice(1).forEach(p => api.prefetch(`/learning-paths/${p.id}`));
  api.prefetch('/courses?includeArchived=false');

  const untakenDiagnostic = diagnostics.find(a => a.isDiagnosticPlacement && a.attemptCount === 0);
  const nextRec = data.recommendations.find(r => r.courseId && r.topicId) || data.recommendations[0] || null;
  const firstName = (user?.displayName || user?.username || 'Learner').split(' ')[0];

  const renderPathDirectory = () => {
    if (!primaryPath || primaryPath.courses.length === 0) return '';
    const currentCourse = primaryPath.courses.find(c => c.courseProgressPercent < 100) || primaryPath.courses[0];
    return `
      <section id="home-path-section">
        <div class="section-head">
          <div>
            <h2>${esc(primaryPath.title)}</h2>
            <div class="xs muted tabular">${primaryPath.progressPercent}% complete &middot; Est. ${primaryPath.estimatedHours}h total</div>
          </div>
          <div style="display:flex;align-items:center;gap:0.5rem;flex-wrap:wrap">
            ${paths.length > 1 ? renderSegmentedTabs(
              paths.map(p => ({
                id: p.id,
                label: p.title.includes('Fullstack') ? 'Fullstack (By Stack)' : 'C# & .NET Backend'
              })),
              selectedPathId,
              'data-home-path'
            ) : ''}
            <button type="button" class="btn btn-sm btn-ghost" data-go-route="catalog" data-go-tab="paths">Full Catalog &rarr;</button>
          </div>
        </div>

        <div class="index-list">
          ${primaryPath.courses.map((c, idx) => {
            const isDone = c.courseProgressPercent >= 100;
            const isCurrent = currentCourse && c.courseId === currentCourse.courseId;
            const num = String(idx + 1).padStart(2, '0');
            return `
              <div class="index-row ${isCurrent ? 'is-current' : ''}" data-open-stage="${c.courseId}" role="button" tabindex="0">
                <div class="index-num">${num}</div>
                <div style="min-width:0">
                  <div class="index-title truncate">${esc(c.courseTitle)}</div>
                  <div class="index-meta">${esc(c.technology || c.difficulty)} &middot; ${c.masteredTopics} / ${c.totalTopics} topics</div>
                </div>
                <div class="index-status-col">
                  ${isDone ? statusDot('Complete', 'success') : isCurrent ? statusDot('In Progress', 'accent') : statusDot('Flexible', '')}
                </div>
                <div class="index-prog">
                  <div class="index-prog-head">
                    <span class="muted">Completion</span>
                    <strong>${c.courseProgressPercent}%</strong>
                  </div>
                  <div class="progress-track"><div class="progress-fill ${isDone ? 'success' : ''}" style="width:${c.courseProgressPercent}%"></div></div>
                </div>
                <div class="index-action">Study &rarr;</div>
              </div>`;
          }).join('')}
        </div>
      </section>`;
  };

  const draw = () => {
    const currentCourse = primaryPath?.courses?.find(c => c.courseProgressPercent < 100) || primaryPath?.courses?.[0] || null;
    const heroCourseId = nextRec?.courseId || currentCourse?.courseId || '';
    const heroTopicId = nextRec?.topicId || '';
    const heroTitle = nextRec?.title || currentCourse?.courseTitle || 'Start Your Engineering Track';
    const heroSubtitle = nextRec?.reason || (currentCourse
      ? `${currentCourse.technology || 'Course'} · ${currentCourse.masteredTopics}/${currentCourse.totalTopics} topics mastered`
      : 'Select a stage below or open the curriculum to start.');
    const heroCtaLabel = data.topicsCompletedOrMasteredCount > 0 ? 'Continue Learning' : 'Start First Lesson';

    container.innerHTML = `
      <!-- Clean Left-Aligned Workspace Header -->
      <div class="hub-header">
        <div>
          <h1>Welcome back, ${esc(firstName)}</h1>
          <p>Resume your current lesson or pick any stack or learning track below.</p>
        </div>
        <div class="focus-actions">
          ${untakenDiagnostic ? `
            <button type="button" class="btn btn-secondary" id="hero-placement-btn">
              Placement Diagnostic
            </button>` : ''}
          <button type="button" class="btn btn-primary" id="hero-continue-btn"
            data-course="${esc(heroCourseId)}" data-topic="${esc(heroTopicId)}" data-rectype="${esc(nextRec?.recommendationType || '')}">
            ${esc(heroCtaLabel)} &rarr;
          </button>
        </div>
      </div>

      <!-- Flat Architectural Current Focus Strip -->
      <section class="focus-banner">
        <div class="focus-banner-body">
          <div class="focus-kicker">${nextRec ? esc(humanizeLabel(nextRec.recommendationType)) : 'UP NEXT'}</div>
          <h2 class="focus-title">${esc(heroTitle)}</h2>
          <p class="small muted" style="margin:0">${esc(heroSubtitle)}</p>
        </div>
        <div style="min-width:210px;max-width:260px;flex:0 0 auto">
          <div style="display:flex;justify-content:space-between;align-items:baseline;margin-bottom:6px">
            <span class="mono muted">OVERALL TRACK</span>
            <strong class="tabular">${data.overallProgressPercent}%</strong>
          </div>
          <div class="progress-track" style="margin-bottom:6px">
            <div class="progress-fill ${data.overallProgressPercent >= 100 ? 'success' : ''}" style="width:${data.overallProgressPercent}%"></div>
          </div>
          <div class="xs muted tabular">${data.topicsCompletedOrMasteredCount} of ${data.totalTopicsCount} topics &middot; Verified ${data.verifiedMasteryPercent}%</div>
        </div>
      </section>

      <!-- Unified 4-Cell Hairline KPI Bar -->
      <div class="kpi-bar">
        <div class="kpi-cell">
          <div class="kpi-label">Progress</div>
          <div class="kpi-val">${data.overallProgressPercent}%</div>
          <div class="kpi-sub tabular">${data.topicsCompletedOrMasteredCount} / ${data.totalTopicsCount} topics</div>
        </div>
        <div class="kpi-cell">
          <div class="kpi-label">Verified Mastery</div>
          <div class="kpi-val">${data.verifiedMasteryPercent}%</div>
          <div class="kpi-sub">${data.enrolledCoursesCount} active &middot; ${data.completedCoursesCount} complete</div>
        </div>
        <div class="kpi-cell">
          <div class="kpi-label">Study Focus</div>
          <div class="kpi-val">${formatMinutes(data.totalFocusedStudyMinutes)}</div>
          <div class="kpi-sub">${data.currentStreakDays} day${data.currentStreakDays === 1 ? '' : 's'} streak</div>
        </div>
        <div class="kpi-cell clickable" data-go-route="practice" data-go-tab="revisions">
          <div class="kpi-label">Due for Review</div>
          <div class="kpi-val">${data.topicsAwaitingRevisionCount}</div>
          <div class="kpi-sub">${data.topicsAwaitingRevisionCount > 0 ? statusDot('Action needed', 'warning') : statusDot('Caught up', 'success')}</div>
        </div>
      </div>

      <!-- Switchable Learning Track Directory -->
      ${renderPathDirectory()}

      <!-- Clean 2-Column Bottom Split -->
      <div class="grid grid-2">
        <section class="card">
          <div class="card-header">
            <div>
              <h3>Recommended Next Steps</h3>
              <div class="xs muted">Derived from your assessment and exercise records</div>
            </div>
          </div>
          ${data.recommendations.length === 0
            ? '<p class="small muted" style="margin:0">Complete your first lesson or placement check to generate targeted recommendations.</p>'
            : `<div class="list-rows">${data.recommendations.slice(0, 4).map(r => `
                <div class="list-row">
                  <div style="min-width:0">
                    <div style="display:flex;gap:0.5rem;align-items:center;margin-bottom:2px;flex-wrap:wrap">
                      ${statusDot(humanizeLabel(r.recommendationType), r.priority === 'High' ? 'danger' : r.priority === 'Medium' ? 'warning' : 'accent')}
                      <strong class="truncate" style="font-size:13.5px">${esc(r.title)}</strong>
                    </div>
                    <div class="xs muted">${esc(r.reason)}</div>
                  </div>
                  <button type="button" class="btn btn-sm btn-secondary" data-rec-type="${esc(r.recommendationType)}" data-course="${esc(r.courseId || '')}" data-topic="${esc(r.topicId || '')}">Open</button>
                </div>`).join('')}
              </div>`
          }
        </section>

        <section class="card">
          <div class="card-header">
            <div>
              <h3>Reviews &amp; Recent Activity</h3>
              <div class="xs muted">Spaced-repetition queue and latest focus blocks</div>
            </div>
            <button type="button" class="btn btn-sm btn-ghost" data-go-route="practice" data-go-tab="revisions">Revision Queue &rarr;</button>
          </div>
          ${data.upcomingRevisions.length === 0 && data.recentStudySessions.length === 0
            ? '<p class="small muted" style="margin:0">Complete lessons or run the Focus Timer to populate your retention queue and study log.</p>'
            : `<div class="list-rows">
                ${data.upcomingRevisions.slice(0, 3).map(r => `
                  <div class="list-row">
                    <div style="min-width:0">
                      <div class="truncate" style="font-weight:550;font-size:13.5px">${esc(r.topicTitle)}</div>
                      <div class="xs muted">${esc(r.courseTitle)}</div>
                    </div>
                    ${statusDot(
                      r.isOverdue ? 'Overdue' : r.isDueNow ? 'Due Now' : formatDateTime(r.nextDueAtUtc),
                      r.isOverdue ? 'danger' : r.isDueNow ? 'warning' : ''
                    )}
                  </div>`).join('')}
                ${data.recentStudySessions.slice(0, 2).map(s => `
                  <div class="list-row">
                    <div style="min-width:0">
                      <div class="truncate" style="font-weight:500;font-size:13.5px">${esc(s.topicTitle || s.courseTitle || s.category)}</div>
                      <div class="xs muted">${esc(s.category)} &middot; ${formatDateTime(s.startedAtUtc)}</div>
                    </div>
                    <span class="mono muted tabular">${s.isActive ? statusDot('Live', 'success') : formatMinutes(s.durationMinutes)}</span>
                  </div>`).join('')}
              </div>`
          }
        </section>
      </div>
    `;

    container.querySelector('#hero-continue-btn')?.addEventListener('click', (e) => {
      const b = e.currentTarget;
      if (b.dataset.rectype === 'Revision') navigate('practice', { tab: 'revisions' });
      else if (b.dataset.rectype === 'Assessment') navigate('practice', { tab: 'quizzes' });
      else if (b.dataset.course) navigate('learn', { courseId: b.dataset.course, topicId: b.dataset.topic || undefined });
      else navigate('learn');
    });

    container.querySelector('#hero-placement-btn')?.addEventListener('click', () => {
      navigate('practice', { tab: 'quizzes' });
    });

    container.querySelectorAll('[data-home-path]').forEach(btn => {
      btn.addEventListener('click', async () => {
        selectedPathId = btn.dataset.homePath;
        primaryPath = await getPathDetail(selectedPathId);
        draw();
      });
    });

    container.querySelectorAll('[data-open-stage]').forEach(row => {
      row.addEventListener('click', () => navigate('learn', { courseId: row.dataset.openStage }));
      row.addEventListener('keydown', (e) => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault();
          navigate('learn', { courseId: row.dataset.openStage });
        }
      });
    });

    container.querySelectorAll('[data-go-route]').forEach(el => {
      el.addEventListener('click', () => navigate(el.dataset.goRoute, el.dataset.goTab ? { tab: el.dataset.goTab } : {}));
    });

    container.querySelectorAll('[data-rec-type]').forEach(btn => {
      btn.addEventListener('click', () => {
        const type = btn.dataset.recType;
        if (type === 'Revision') navigate('practice', { tab: 'revisions' });
        else if (type === 'Assessment') navigate('practice', { tab: 'quizzes' });
        else if (btn.dataset.course && btn.dataset.topic) {
          navigate('learn', { courseId: btn.dataset.course, topicId: btn.dataset.topic });
        } else {
          navigate('learn');
        }
      });
    });
  };

  draw();
}

// ================== PROGRESS HUB (ANALYTICS + PORTFOLIO PROJECTS) ==================
export async function renderProgressHub(container, navigate, params = {}) {
  let activeTab = params.tab === 'projects' ? 'projects' : 'analytics';

  const draw = async () => {
    container.innerHTML = `
      <div class="hub-header">
        <div>
          <h1>Progress &amp; Portfolio</h1>
          <p>Evidence-based mastery metrics and real engineering software you have shipped.</p>
        </div>
        ${renderSegmentedTabs([
          { id: 'analytics', label: 'Analytics & Mastery' },
          { id: 'projects', label: 'Projects Portfolio' }
        ], activeTab)}
      </div>
      <div id="progress-hub-body"></div>
    `;

    container.querySelectorAll('[data-hub-tab]').forEach(btn => {
      btn.addEventListener('click', () => {
        activeTab = btn.dataset.hubTab;
        draw();
      });
    });

    const body = container.querySelector('#progress-hub-body');
    if (activeTab === 'projects') {
      await renderProjects(body);
    } else {
      await renderAnalyticsBody(body);
    }
  };

  await draw();
}

async function renderAnalyticsBody(container) {
  const data = await api.get('/analytics/overview');
  const totalSubs = data.independentSubmissionsCount + data.assistedSubmissionsCount;
  const indepPct = totalSubs > 0 ? Math.round((data.independentSubmissionsCount / totalSubs) * 100) : 0;

  container.innerHTML = `
    <div class="kpi-bar" style="margin-bottom:1.35rem">
      <div class="kpi-cell">
        <div class="kpi-label">Revision Retention</div>
        <div class="kpi-val">${data.revisionSuccessRatePercent}%</div>
        <div class="kpi-sub">${data.totalRevisionsCompleted} reviews completed</div>
      </div>
      <div class="kpi-cell">
        <div class="kpi-label">30-Day Consistency</div>
        <div class="kpi-val">${data.studyDaysActiveLast30Days} / 30d</div>
        <div class="kpi-sub">Avg ${data.averageDailyStudyMinutesLast30Days} min / day</div>
      </div>
      <div class="kpi-cell">
        <div class="kpi-label">Coding Labs Passed</div>
        <div class="kpi-val">${data.practicalExercisesPassed} / ${data.practicalExercisesTotal}</div>
        <div class="kpi-sub">${indepPct}% independent</div>
      </div>
      <div class="kpi-cell">
        <div class="kpi-label">Debug Ratio</div>
        <div class="kpi-val">${data.independentDebuggingCount} : ${data.assistedDebuggingCount}</div>
        <div class="kpi-sub">Independent vs Assisted</div>
      </div>
    </div>

    <div class="grid grid-2" style="margin-bottom:1rem">
      <section class="card">
        <div class="card-header"><h3>Stage Completion</h3></div>
        ${renderBarChart(data.courseCompletionTrends, 100, '%')}
      </section>
      <section class="card">
        <div class="card-header"><h3>Competency Stage Breakdown</h3></div>
        ${renderBarChart(data.masteryDistribution)}
      </section>
    </div>

    <div class="grid grid-2" style="margin-bottom:1rem">
      <section class="card">
        <div class="card-header"><h3>Assessment Score Trend</h3></div>
        ${renderBarChart(data.assessmentPerformanceTrend, 100, '%')}
      </section>
      <section class="card">
        <div class="card-header"><h3>30-Day Study Activity</h3></div>
        ${renderDailySparkBars(data.studyConsistencyLast30Days)}
      </section>
    </div>

    <div class="grid grid-2">
      <section class="card">
        <div class="card-header"><h3>Topics Needing Attention</h3></div>
        ${data.weakestSubjects.length === 0
          ? '<p class="muted small">Complete lessons, quizzes, or coding exercises to surface weaker areas.</p>'
          : `<div class="table-wrap"><table>
              <thead><tr><th>Topic</th><th>Stage</th><th>Quiz Avg</th></tr></thead>
              <tbody>${data.weakestSubjects.map(s => `
                <tr>
                  <td><strong>${esc(s.topicTitle)}</strong><div class="xs muted">${esc(s.courseTitle)}</div></td>
                  <td>${stageBadge(s.stage)}</td>
                  <td class="tabular">${s.averageAssessmentScore !== null ? `${s.averageAssessmentScore}%` : '—'}</td>
                </tr>`).join('')}
              </tbody>
            </table></div>`
        }
      </section>

      <section class="card">
        <div class="card-header"><h3>Strongest Verified Topics</h3></div>
        ${data.strongestSubjects.length === 0
          ? '<p class="muted small">Earn verified competency evidence to populate your strongest topics.</p>'
          : `<div class="table-wrap"><table>
              <thead><tr><th>Topic</th><th>Stage</th><th>Score</th></tr></thead>
              <tbody>${data.strongestSubjects.map(s => `
                <tr>
                  <td><strong>${esc(s.topicTitle)}</strong><div class="xs muted">${esc(s.courseTitle)}</div></td>
                  <td>${stageBadge(s.stage)}</td>
                  <td class="tabular"><strong>${s.strengthScore}</strong></td>
                </tr>`).join('')}
              </tbody>
            </table></div>`
        }
      </section>
    </div>
  `;
}

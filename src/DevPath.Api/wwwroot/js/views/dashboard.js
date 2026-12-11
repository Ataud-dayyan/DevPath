import { api } from '../api.js?v=7';
import { esc, stageBadge, formatMinutes, formatDateTime, renderBarChart, renderDailySparkBars, renderProgressRing, renderSegmentedTabs } from '../utils.js?v=7';
import { renderProjects } from './productivity.js?v=7';

// ================== HOME (BEGINNER-FIRST LEARNING HUB) ==================
export async function renderHome(container, navigate, user) {
  const [data, assessments, paths] = await Promise.all([
    api.get('/dashboard'),
    api.get('/assessments'),
    api.get('/learning-paths?includeArchived=false')
  ]);

  const primaryPathId = paths[0]?.id || null;
  const primaryPath = primaryPathId ? await api.get(`/learning-paths/${primaryPathId}`) : null;
  const untakenDiagnostic = assessments.find(a => a.isDiagnosticPlacement && a.attemptCount === 0);
  const nextRec = data.recommendations.find(r => r.courseId && r.topicId) || data.recommendations[0] || null;
  const currentCourse = primaryPath?.courses?.find(c => c.courseProgressPercent < 100) || primaryPath?.courses?.[0] || null;
  const firstName = (user?.displayName || user?.username || 'Learner').split(' ')[0];

  const heroCourseId = nextRec?.courseId || currentCourse?.courseId || '';
  const heroTopicId = nextRec?.topicId || '';
  const heroTitle = nextRec?.title || currentCourse?.courseTitle || 'Start Your Engineering Journey';
  const heroSubtitle = nextRec?.reason || (currentCourse
    ? `${currentCourse.technology || 'Course'} · ${currentCourse.masteredTopics}/${currentCourse.totalTopics} topics mastered`
    : 'Pick a course in the Catalog or launch your interactive lessons.');
  const heroCtaLabel = data.topicsCompletedOrMasteredCount > 0 ? 'Continue Learning' : 'Start First Lesson';

  container.innerHTML = `
    <!-- Greeting -->
    <div style="margin-bottom:1.15rem">
      <h1 style="margin-bottom:0.2rem">Welcome back, ${esc(firstName)}</h1>
      <p class="muted" style="margin:0">Pick up right where you left off, or explore your learning stages below.</p>
    </div>

    <!-- Primary Hero: Continue Learning -->
    <section class="hero-card">
      <div class="hero-content">
        <div class="hero-eyebrow">${nextRec ? esc(nextRec.recommendationType) : 'Up Next'}</div>
        <h2 class="hero-title">${esc(heroTitle)}</h2>
        <p class="muted" style="margin:0">${esc(heroSubtitle)}</p>
        <div class="hero-actions">
          <button type="button" class="btn btn-primary btn-lg" id="hero-continue-btn"
            data-course="${esc(heroCourseId)}" data-topic="${esc(heroTopicId)}" data-rectype="${esc(nextRec?.recommendationType || '')}">
            ${esc(heroCtaLabel)} &rarr;
          </button>
          ${untakenDiagnostic ? `
            <button type="button" class="btn btn-secondary btn-lg" id="hero-placement-btn">
              Take Placement Test
            </button>` : ''}
        </div>
      </div>
      <div style="display:flex;align-items:center;gap:1rem">
        ${renderProgressRing(data.overallProgressPercent)}
        <div>
          <div class="small muted">Overall Progress</div>
          <div style="font-weight:700;font-size:1.05rem">${data.topicsCompletedOrMasteredCount} / ${data.totalTopicsCount} topics</div>
          <div class="xs muted">Verified mastery: ${data.verifiedMasteryPercent}%</div>
        </div>
      </div>
    </section>

    <!-- Compact 3-Metric Strip -->
    <div class="metric-strip">
      <div class="metric-tile">
        <div>
          <div class="metric-label">Learning Streak</div>
          <div class="metric-value">${data.currentStreakDays} day${data.currentStreakDays === 1 ? '' : 's'}</div>
        </div>
        <span class="badge badge-primary">${formatMinutes(data.totalFocusedStudyMinutes)} studied</span>
      </div>
      <div class="metric-tile">
        <div>
          <div class="metric-label">Active Courses</div>
          <div class="metric-value">${data.enrolledCoursesCount}</div>
        </div>
        <span class="badge badge-success">${data.completedCoursesCount} completed</span>
      </div>
      <div class="metric-tile" style="cursor:pointer" data-go-route="practice" data-go-tab="revisions">
        <div>
          <div class="metric-label">Due for Review</div>
          <div class="metric-value">${data.topicsAwaitingRevisionCount}</div>
        </div>
        <span class="badge ${data.topicsAwaitingRevisionCount > 0 ? 'badge-warning' : ''}">${data.topicsAwaitingRevisionCount > 0 ? 'Review now' : 'All caught up'}</span>
      </div>
    </div>

    <!-- Visual Learning Roadmap (Boot.dev / Coursera Style) -->
    ${primaryPath && primaryPath.courses.length > 0 ? `
      <section style="margin-bottom:1.75rem">
        <div class="section-head">
          <div>
            <h2 style="margin:0">${esc(primaryPath.title)}</h2>
            <div class="small muted">${primaryPath.progressPercent}% complete &middot; Est. ${primaryPath.estimatedHours}h total</div>
          </div>
          <button type="button" class="btn btn-sm btn-ghost" data-go-route="catalog" data-go-tab="paths">All Paths &rarr;</button>
        </div>

        <div class="stage-grid">
          ${primaryPath.courses.map((c, idx) => {
            const isDone = c.courseProgressPercent >= 100;
            const isCurrent = currentCourse && c.courseId === currentCourse.courseId;
            return `
              <article class="stage-card ${isCurrent ? 'is-current' : ''}" data-open-stage="${c.courseId}">
                <div>
                  <div style="display:flex;align-items:center;justify-content:space-between;gap:0.5rem;margin-bottom:0.65rem">
                    <span class="stage-num ${isDone ? 'done' : ''}">${isDone ? '&#10003;' : idx + 1}</span>
                    <div style="display:flex;gap:4px;align-items:center">
                      ${isCurrent ? '<span class="badge badge-primary">Current</span>' : ''}
                      <span class="badge">${esc(c.technology || c.difficulty)}</span>
                    </div>
                  </div>
                  <h3 style="margin-bottom:0.25rem;font-size:1rem">${esc(c.courseTitle)}</h3>
                  <div class="small muted">${c.masteredTopics} of ${c.totalTopics} topics mastered</div>
                </div>
                <div>
                  <div style="display:flex;justify-content:space-between;margin-bottom:5px" class="xs muted">
                    <span>Progress</span><strong>${c.courseProgressPercent}%</strong>
                  </div>
                  <div class="progress-track"><div class="progress-fill ${isDone ? 'success' : ''}" style="width:${c.courseProgressPercent}%"></div></div>
                </div>
              </article>`;
          }).join('')}
        </div>
      </section>` : ''}

    <!-- Calm 2-Column Bottom: Up Next & Upcoming Reviews -->
    <div class="grid grid-2">
      <section class="card">
        <div class="card-header">
          <div>
            <h3 style="margin:0">Recommended Next Steps</h3>
            <div class="xs muted">Tailored to your real quiz &amp; practice results</div>
          </div>
        </div>
        ${data.recommendations.length === 0
          ? '<p class="small muted" style="margin:0">Start your first lesson to unlock adaptive recommendations.</p>'
          : `<div class="form-stack">${data.recommendations.slice(0, 4).map(r => `
              <div style="display:flex;justify-content:space-between;align-items:center;gap:0.75rem;padding-bottom:0.75rem;border-bottom:1px solid var(--border)">
                <div style="min-width:0">
                  <div style="display:flex;gap:0.4rem;align-items:center;margin-bottom:2px">
                    <span class="badge ${r.priority === 'High' ? 'badge-danger' : r.priority === 'Medium' ? 'badge-warning' : 'badge-info'}">${esc(r.recommendationType)}</span>
                    <strong class="truncate">${esc(r.title)}</strong>
                  </div>
                  <div class="small muted">${esc(r.reason)}</div>
                </div>
                <button type="button" class="btn btn-sm btn-secondary" data-rec-type="${esc(r.recommendationType)}" data-course="${esc(r.courseId || '')}" data-topic="${esc(r.topicId || '')}">Open</button>
              </div>`).join('')}
            </div>`
        }
      </section>

      <section class="card">
        <div class="card-header">
          <div>
            <h3 style="margin:0">Upcoming Reviews &amp; Recent Activity</h3>
            <div class="xs muted">Spaced-repetition retention &amp; latest sessions</div>
          </div>
          <button type="button" class="btn btn-sm btn-ghost" data-go-route="practice" data-go-tab="revisions">Revision Queue &rarr;</button>
        </div>
        ${data.upcomingRevisions.length === 0 && data.recentStudySessions.length === 0
          ? '<p class="small muted" style="margin:0">Complete lessons or start the Focus Timer in the top bar — your retention schedule and study log will appear here.</p>'
          : `<div class="form-stack">
              ${data.upcomingRevisions.slice(0, 3).map(r => `
                <div style="display:flex;justify-content:space-between;gap:0.5rem;align-items:center;padding-bottom:0.65rem;border-bottom:1px solid var(--border)">
                  <div style="min-width:0">
                    <div class="truncate" style="font-weight:600">${esc(r.topicTitle)}</div>
                    <div class="xs muted">${esc(r.courseTitle)}</div>
                  </div>
                  <span class="badge ${r.isOverdue ? 'badge-danger' : r.isDueNow ? 'badge-warning' : 'badge-info'}">
                    ${r.isOverdue ? 'Overdue' : r.isDueNow ? 'Due Now' : formatDateTime(r.nextDueAtUtc)}
                  </span>
                </div>`).join('')}
              ${data.recentStudySessions.slice(0, 2).map(s => `
                <div style="display:flex;justify-content:space-between;gap:0.5rem;align-items:center">
                  <div style="min-width:0">
                    <div class="truncate" style="font-weight:500">${esc(s.topicTitle || s.courseTitle || s.category)}</div>
                    <div class="xs muted">${esc(s.category)} &middot; ${formatDateTime(s.startedAtUtc)}</div>
                  </div>
                  <span class="badge badge-primary">${s.isActive ? 'Live' : formatMinutes(s.durationMinutes)}</span>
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

  container.querySelectorAll('[data-open-stage]').forEach(card => {
    card.addEventListener('click', () => navigate('learn', { courseId: card.dataset.openStage }));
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
}

// ================== PROGRESS HUB (ANALYTICS + PORTFOLIO PROJECTS) ==================
export async function renderProgressHub(container, navigate, params = {}) {
  let activeTab = params.tab === 'projects' ? 'projects' : 'analytics';

  const draw = async () => {
    container.innerHTML = `
      <div class="hub-header">
        <div>
          <h1 style="margin:0">Progress &amp; Portfolio</h1>
          <p>Measure real verified mastery and showcase the projects you've built.</p>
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
    <div class="grid grid-4" style="margin-bottom:1.25rem">
      <div class="stat-card">
        <div>
          <div class="stat-label">Revision Rate</div>
          <div class="stat-value">${data.revisionSuccessRatePercent}%</div>
          <div class="stat-sub">${data.totalRevisionsCompleted} reviews done</div>
        </div>
        ${renderProgressRing(data.revisionSuccessRatePercent, 'success')}
      </div>
      <div class="stat-card">
        <div>
          <div class="stat-label">30-Day Consistency</div>
          <div class="stat-value">${data.studyDaysActiveLast30Days} / 30d</div>
          <div class="stat-sub">Avg ${data.averageDailyStudyMinutesLast30Days} min/day</div>
        </div>
      </div>
      <div class="stat-card">
        <div>
          <div class="stat-label">Coding Labs Passed</div>
          <div class="stat-value">${data.practicalExercisesPassed} / ${data.practicalExercisesTotal}</div>
          <div class="stat-sub">${indepPct}% independent</div>
        </div>
        ${renderProgressRing(indepPct)}
      </div>
      <div class="stat-card">
        <div>
          <div class="stat-label">Debug Independence</div>
          <div class="stat-value">${data.independentDebuggingCount} : ${data.assistedDebuggingCount}</div>
          <div class="stat-sub">Independent vs Assisted</div>
        </div>
      </div>
    </div>

    <div class="grid grid-2" style="margin-bottom:1.25rem">
      <section class="card">
        <div class="card-header"><h3 style="margin:0">Course Progress</h3></div>
        ${renderBarChart(data.courseCompletionTrends, 100, '%')}
      </section>
      <section class="card">
        <div class="card-header"><h3 style="margin:0">Competency Stage Breakdown</h3></div>
        ${renderBarChart(data.masteryDistribution)}
      </section>
    </div>

    <div class="grid grid-2" style="margin-bottom:1.25rem">
      <section class="card">
        <div class="card-header"><h3 style="margin:0">Quiz Score Trend</h3></div>
        ${renderBarChart(data.assessmentPerformanceTrend, 100, '%')}
      </section>
      <section class="card">
        <div class="card-header"><h3 style="margin:0">30-Day Study Activity</h3></div>
        ${renderDailySparkBars(data.studyConsistencyLast30Days)}
      </section>
    </div>

    <div class="grid grid-2">
      <section class="card">
        <div class="card-header"><h3 style="margin:0">Topics Needing Attention</h3></div>
        ${data.weakestSubjects.length === 0
          ? '<p class="muted small">Complete lessons, quizzes, or coding exercises to identify weak areas.</p>'
          : `<div class="table-wrap"><table>
              <thead><tr><th>Topic</th><th>Stage</th><th>Quiz Avg</th></tr></thead>
              <tbody>${data.weakestSubjects.map(s => `
                <tr>
                  <td><strong>${esc(s.topicTitle)}</strong><div class="xs muted">${esc(s.courseTitle)}</div></td>
                  <td>${stageBadge(s.stage)}</td>
                  <td>${s.averageAssessmentScore !== null ? `${s.averageAssessmentScore}%` : '—'}</td>
                </tr>`).join('')}
              </tbody>
            </table></div>`
        }
      </section>

      <section class="card">
        <div class="card-header"><h3 style="margin:0">Strongest Verified Topics</h3></div>
        ${data.strongestSubjects.length === 0
          ? '<p class="muted small">Earn competency evidence to see your strongest skills here.</p>'
          : `<div class="table-wrap"><table>
              <thead><tr><th>Topic</th><th>Stage</th><th>Strength</th></tr></thead>
              <tbody>${data.strongestSubjects.map(s => `
                <tr>
                  <td><strong>${esc(s.topicTitle)}</strong><div class="xs muted">${esc(s.courseTitle)}</div></td>
                  <td>${stageBadge(s.stage)}</td>
                  <td><strong>${s.strengthScore}</strong></td>
                </tr>`).join('')}
              </tbody>
            </table></div>`
        }
      </section>
    </div>
  `;
}

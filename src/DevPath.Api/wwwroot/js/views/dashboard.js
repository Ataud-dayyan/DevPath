import { api } from '../api.js';
import { esc, stageBadge, formatMinutes, formatDateTime, renderBarChart, renderDailySparkBars, renderProgressRing } from '../utils.js';

export async function renderDashboard(container, navigate) {
  const [data, assessments] = await Promise.all([
    api.get('/dashboard'),
    api.get('/assessments')
  ]);
  const untakenDiagnostic = assessments.find(a => a.isDiagnosticPlacement && a.attemptCount === 0);

  container.innerHTML = `
    ${untakenDiagnostic ? `
      <div class="card" style="margin-bottom:1rem;border-color:var(--primary);display:flex;justify-content:space-between;align-items:center;gap:1rem;flex-wrap:wrap">
        <div>
          <span class="badge badge-primary" style="margin-bottom:0.3rem">Placement Diagnostic</span>
          <h3 style="margin:0.15rem 0">${esc(untakenDiagnostic.title)}</h3>
          <p class="small muted" style="margin:0">Already know some programming or C#? Take the quick diagnostic to find your exact starting stage and skip familiar beginner material.</p>
        </div>
        <button type="button" class="btn btn-primary" data-go="assessments">Take Placement Diagnostic &rarr;</button>
      </div>` : ''}
    <div class="grid grid-4" style="margin-bottom:1rem">
      <div class="stat-card">
        <div>
          <div class="stat-label">Overall Progress</div>
          <div class="stat-value">${data.overallProgressPercent}%</div>
          <div class="stat-sub">Verified Mastery: ${data.verifiedMasteryPercent}%</div>
        </div>
        ${renderProgressRing(data.overallProgressPercent)}
      </div>
      <div class="stat-card">
        <div>
          <div class="stat-label">Courses Enrolled</div>
          <div class="stat-value">${data.enrolledCoursesCount}</div>
          <div class="stat-sub">${data.completedCoursesCount} completed &middot; ${data.activeLearningPathsCount} active path(s)</div>
        </div>
      </div>
      <div class="stat-card">
        <div>
          <div class="stat-label">Topics Mastered / Prof.</div>
          <div class="stat-value">${data.topicsCompletedOrMasteredCount} / ${data.totalTopicsCount}</div>
          <div class="stat-sub">${data.topicsAwaitingRevisionCount} awaiting revision</div>
        </div>
        ${renderProgressRing(data.verifiedMasteryPercent, 'success')}
      </div>
      <div class="stat-card">
        <div>
          <div class="stat-label">Focused Study Time</div>
          <div class="stat-value">${formatMinutes(data.totalFocusedStudyMinutes)}</div>
          <div class="stat-sub">Current streak: ${data.currentStreakDays} day(s)</div>
        </div>
      </div>
    </div>

    <div class="grid grid-2" style="margin-bottom:1rem">
      <section class="card">
        <div class="card-header">
          <h3>What Should I Learn Next?</h3>
          <span class="badge badge-primary">Adaptive Engine</span>
        </div>
        ${data.recommendations.length === 0
          ? '<div class="empty-state">Start a course or complete an assessment to unlock personalized recommendations.</div>'
          : `<div class="form-stack">${data.recommendations.map(r => `
              <div style="display:flex;justify-content:space-between;align-items:flex-start;gap:0.75rem;padding-bottom:0.65rem;border-bottom:1px solid var(--border)">
                <div>
                  <div style="display:flex;gap:0.4rem;align-items:center;margin-bottom:0.2rem">
                    <span class="badge ${r.priority === 'High' ? 'badge-danger' : r.priority === 'Medium' ? 'badge-warning' : 'badge-info'}">${esc(r.recommendationType)}</span>
                    <strong>${esc(r.title)}</strong>
                  </div>
                  <div class="small muted">${esc(r.reason)}</div>
                </div>
                <button class="btn btn-sm btn-secondary" data-rec-type="${esc(r.recommendationType)}" data-course="${esc(r.courseId || '')}" data-topic="${esc(r.topicId || '')}" data-assessment="${esc(r.assessmentId || '')}">Open</button>
              </div>`).join('')}
            </div>`
        }
      </section>

      <section class="card">
        <div class="card-header">
          <h3>Active Learning Paths</h3>
          <button class="btn btn-sm btn-ghost" data-go="learning-paths">Manage Paths</button>
        </div>
        ${data.activeLearningPaths.length === 0
          ? '<div class="empty-state">No active learning paths yet. Create one to organize your roadmap.</div>'
          : `<div class="form-stack">${data.activeLearningPaths.map(p => `
              <div>
                <div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:0.3rem">
                  <strong>${esc(p.title)}</strong>
                  <span class="small muted">${p.progressPercent}% &middot; ${p.completedRequiredCourses}/${p.requiredCourses} required courses</span>
                </div>
                <div class="progress-track"><div class="progress-fill ${p.progressPercent >= 100 ? 'success' : ''}" style="width:${p.progressPercent}%"></div></div>
                <div class="small muted" style="margin-top:0.25rem">${esc(p.targetDiscipline || 'Custom Path')} &middot; Est. ${p.estimatedHours}h</div>
              </div>`).join('')}
            </div>`
        }
      </section>
    </div>

    <div class="grid grid-2" style="margin-bottom:1rem">
      <section class="card">
        <div class="card-header">
          <h3>Competency Stage Distribution</h3>
          <button class="btn btn-sm btn-ghost" data-go="analytics">Full Analytics</button>
        </div>
        ${renderBarChart(data.masteryDistribution)}
      </section>

      <section class="card">
        <div class="card-header">
          <h3>Study Consistency (Last 14 Days)</h3>
          <span class="small muted">Minutes per day</span>
        </div>
        ${renderDailySparkBars(data.studyLast14Days)}
      </section>
    </div>

    <div class="grid grid-3">
      <section class="card">
        <div class="card-header">
          <h3>Upcoming Revisions</h3>
          <button class="btn btn-sm btn-ghost" data-go="revisions">Revision Centre</button>
        </div>
        ${data.upcomingRevisions.length === 0
          ? '<p class="muted small">No revisions scheduled yet. Complete lessons or assessments to build your retention queue.</p>'
          : `<div class="form-stack">${data.upcomingRevisions.slice(0, 5).map(r => `
              <div style="display:flex;justify-content:space-between;gap:0.5rem;align-items:center">
                <div>
                  <div style="font-weight:500">${esc(r.topicTitle)}</div>
                  <div class="small muted">${esc(r.courseTitle)}</div>
                </div>
                <span class="badge ${r.isOverdue ? 'badge-danger' : r.isDueNow ? 'badge-warning' : 'badge-info'}">
                  ${r.isOverdue ? 'Overdue' : r.isDueNow ? 'Due Now' : formatDateTime(r.nextDueAtUtc)}
                </span>
              </div>`).join('')}
            </div>`
        }
      </section>

      <section class="card">
        <div class="card-header">
          <h3>Recent Assessments</h3>
          <button class="btn btn-sm btn-ghost" data-go="assessments">View All</button>
        </div>
        ${data.recentAssessments.length === 0
          ? '<p class="muted small">No assessment attempts yet. Test your understanding in Assessments.</p>'
          : `<div class="form-stack">${data.recentAssessments.map(a => `
              <div style="display:flex;justify-content:space-between;gap:0.5rem;align-items:center">
                <div>
                  <div style="font-weight:500">${esc(a.assessmentTitle)}</div>
                  <div class="small muted">${formatDateTime(a.submittedAtUtc || a.startedAtUtc)}</div>
                </div>
                <span class="badge ${a.status === 'PendingReview' ? 'badge-warning' : a.passed ? 'badge-success' : 'badge-danger'}">
                  ${a.status === 'PendingReview' ? 'Pending Review' : `${a.scorePercent}%`}
                </span>
              </div>`).join('')}
            </div>`
        }
      </section>

      <section class="card">
        <div class="card-header">
          <h3>Recent Study Sessions</h3>
          <span class="small muted">Real logged time</span>
        </div>
        ${data.recentStudySessions.length === 0
          ? '<p class="muted small">No sessions logged yet. Start the Focus Timer above to begin tracking.</p>'
          : `<div class="form-stack">${data.recentStudySessions.map(s => `
              <div style="display:flex;justify-content:space-between;gap:0.5rem;align-items:center">
                <div>
                  <div style="font-weight:500">${esc(s.topicTitle || s.courseTitle || s.category)}</div>
                  <div class="small muted">${esc(s.category)} &middot; ${formatDateTime(s.startedAtUtc)}</div>
                </div>
                <span class="badge ${s.wasInterrupted ? 'badge-warning' : 'badge-primary'}">${s.isActive ? 'Live' : formatMinutes(s.durationMinutes)}</span>
              </div>`).join('')}
            </div>`
        }
      </section>
    </div>
  `;

  container.querySelectorAll('[data-go]').forEach(btn => {
    btn.addEventListener('click', () => navigate(btn.dataset.go));
  });

  container.querySelectorAll('[data-rec-type]').forEach(btn => {
    btn.addEventListener('click', () => {
      const type = btn.dataset.recType;
      if (type === 'Revision') navigate('revisions');
      else if (type === 'Assessment') navigate('assessments');
      else if (btn.dataset.course && btn.dataset.topic) {
        navigate('curriculum', { courseId: btn.dataset.course, topicId: btn.dataset.topic });
      } else {
        navigate('curriculum');
      }
    });
  });
}

export async function renderAnalytics(container, navigate) {
  const data = await api.get('/analytics/overview');
  const totalSubs = data.independentSubmissionsCount + data.assistedSubmissionsCount;
  const indepPct = totalSubs > 0 ? Math.round((data.independentSubmissionsCount / totalSubs) * 100) : 0;

  container.innerHTML = `
    <div class="grid grid-4" style="margin-bottom:1rem">
      <div class="stat-card">
        <div>
          <div class="stat-label">Revision Effectiveness</div>
          <div class="stat-value">${data.revisionSuccessRatePercent}%</div>
          <div class="stat-sub">${data.totalRevisionsCompleted} completed reviews</div>
        </div>
        ${renderProgressRing(data.revisionSuccessRatePercent, 'success')}
      </div>
      <div class="stat-card">
        <div>
          <div class="stat-label">Study Consistency (30d)</div>
          <div class="stat-value">${data.studyDaysActiveLast30Days} / 30 days</div>
          <div class="stat-sub">Avg ${data.averageDailyStudyMinutesLast30Days} min/day</div>
        </div>
      </div>
      <div class="stat-card">
        <div>
          <div class="stat-label">Practical Exercises Passed</div>
          <div class="stat-value">${data.practicalExercisesPassed} / ${data.practicalExercisesTotal}</div>
          <div class="stat-sub">${indepPct}% independent submissions</div>
        </div>
        ${renderProgressRing(indepPct)}
      </div>
      <div class="stat-card">
        <div>
          <div class="stat-label">Debugging Independence</div>
          <div class="stat-value">${data.independentDebuggingCount} : ${data.assistedDebuggingCount}</div>
          <div class="stat-sub">Independent vs Assisted cases</div>
        </div>
      </div>
    </div>

    <div class="grid grid-2" style="margin-bottom:1rem">
      <section class="card">
        <div class="card-header"><h3>Course Competency Progress</h3></div>
        ${renderBarChart(data.courseCompletionTrends, 100, '%')}
      </section>
      <section class="card">
        <div class="card-header"><h3>Topic Mastery Distribution</h3></div>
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
        <div class="card-header"><h3>Weakest Topics (Needs Attention)</h3></div>
        ${data.weakestSubjects.length === 0
          ? '<p class="muted small">Complete lessons, assessments, or exercises to identify weak areas.</p>'
          : `<div class="table-wrap"><table>
              <thead><tr><th>Topic</th><th>Stage</th><th>Avg Score</th><th>Strength</th></tr></thead>
              <tbody>${data.weakestSubjects.map(s => `
                <tr>
                  <td><strong>${esc(s.topicTitle)}</strong><div class="small muted">${esc(s.courseTitle)}</div></td>
                  <td>${stageBadge(s.stage)}</td>
                  <td>${s.averageAssessmentScore !== null ? `${s.averageAssessmentScore}%` : '—'}</td>
                  <td><strong>${s.strengthScore}</strong></td>
                </tr>`).join('')}
              </tbody>
            </table></div>`
        }
      </section>

      <section class="card">
        <div class="card-header"><h3>Strongest Verified Topics</h3></div>
        ${data.strongestSubjects.length === 0
          ? '<p class="muted small">Build verified competency evidence to see your strongest skills here.</p>'
          : `<div class="table-wrap"><table>
              <thead><tr><th>Topic</th><th>Stage</th><th>Indep. %</th><th>Strength</th></tr></thead>
              <tbody>${data.strongestSubjects.map(s => `
                <tr>
                  <td><strong>${esc(s.topicTitle)}</strong><div class="small muted">${esc(s.courseTitle)}</div></td>
                  <td>${stageBadge(s.stage)}</td>
                  <td>${s.independentExerciseRatio}%</td>
                  <td><strong>${s.strengthScore}</strong></td>
                </tr>`).join('')}
              </tbody>
            </table></div>`
        }
      </section>
    </div>
  `;
}

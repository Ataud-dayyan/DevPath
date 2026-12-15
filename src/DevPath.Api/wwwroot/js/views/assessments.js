import { api } from '../api.js?v=10';
import { esc, humanizeLabel, safeUrl, renderMarkdown, renderCodeBlock, bindCopyButtons, formatDateTime, statusDot, renderSegmentedTabs, toast, openModal, closeModal } from '../utils.js?v=10';
import { renderRevisions, renderDebugging } from './productivity.js?v=10';

// ================== PRACTICE HUB (QUIZZES · CODING LAB · REVISION · DEBUG LOG) ==================
export async function renderPracticeHub(container, navigate, params = {}) {
  let activeTab = ['quizzes', 'lab', 'revisions', 'debug'].includes(params.tab) ? params.tab : 'quizzes';
  let initialCourseId = params.courseId || '';

  const draw = async () => {
    container.innerHTML = `
      <div class="hub-header">
        <div>
          <h1>Practice &amp; Skill Checks</h1>
          <p>Assess real understanding, log coding lab solutions, review spaced retention, and track debugging investigations.</p>
        </div>
        ${renderSegmentedTabs([
          { id: 'quizzes', label: 'Quizzes & Placement' },
          { id: 'lab', label: 'Coding Lab' },
          { id: 'revisions', label: 'Revision Queue' },
          { id: 'debug', label: 'Debug Log' }
        ], activeTab)}
      </div>
      <div id="practice-hub-body"></div>
    `;

    container.querySelectorAll('[data-hub-tab]').forEach(btn => {
      btn.addEventListener('click', () => {
        activeTab = btn.dataset.hubTab;
        draw();
      });
    });

    const body = container.querySelector('#practice-hub-body');
    if (activeTab === 'lab') {
      await renderCodingLab(body, initialCourseId);
    } else if (activeTab === 'revisions') {
      await renderRevisions(body);
    } else if (activeTab === 'debug') {
      await renderDebugging(body);
    } else {
      await renderQuizzesBody(body, navigate, initialCourseId);
    }
    bindCopyButtons(body);
  };

  await draw();
}

// ================== QUIZZES & PLACEMENT DIAGNOSTIC ==================
async function renderQuizzesBody(container, navigate, initialCourseId = '') {
  let activeAttempt = null;
  let reviewResult = null;
  let timerInterval = null;
  let selectedCourseFilter = initialCourseId || '__first__';

  const stopAttemptTimer = () => {
    if (timerInterval) { clearInterval(timerInterval); timerInterval = null; }
  };

  const drawMain = async () => {
    stopAttemptTimer();
    const [assessments, attempts, courses] = await Promise.all([
      api.get('/assessments'),
      api.get('/attempts'),
      api.get('/courses?includeArchived=false')
    ]);

    if (selectedCourseFilter === '__first__') {
      selectedCourseFilter = courses[0]?.id || '';
    }

    if (activeAttempt) {
      drawActiveAttempt(container, activeAttempt, (result) => {
        stopAttemptTimer();
        activeAttempt = null;
        reviewResult = result;
        drawMain();
      }, () => {
        stopAttemptTimer();
        activeAttempt = null;
        drawMain();
      }, (iv) => { timerInterval = iv; });
      return;
    }

    if (reviewResult) {
      drawAttemptReview(container, reviewResult, navigate, async (updated) => {
        reviewResult = updated;
        await drawMain();
      }, () => {
        reviewResult = null;
        drawMain();
      });
      return;
    }

    const diagnostics = assessments.filter(a => a.isDiagnosticPlacement);
    const topicQuizzes = assessments.filter(a => !a.isDiagnosticPlacement);
    const visibleQuizzes = selectedCourseFilter
      ? topicQuizzes.filter(a => a.courseId === selectedCourseFilter)
      : topicQuizzes;

    container.innerHTML = `
      <!-- Flat Architectural Placement Diagnostic Panel -->
      ${diagnostics.map(d => `
        <section class="focus-banner" style="margin-bottom:1.35rem">
          <div class="focus-banner-body">
            <div class="focus-kicker">PLACEMENT DIAGNOSTIC</div>
            <h2 class="focus-title">${esc(d.title)}</h2>
            <p class="small muted" style="margin:0 0 0.55rem">${esc(d.description)}</p>
            <div class="xs mono muted tabular">
              ${d.totalQuestionsInBank} QUESTIONS &middot; ${d.timeLimitMinutes ? `${d.timeLimitMinutes} MIN` : 'UNTIMED'} &middot;
              ${d.bestScorePercent !== null ? `BEST SCORE ${d.bestScorePercent}%` : 'ADAPTIVE STAGE PLACEMENT'}
            </div>
          </div>
          <div>
            <button type="button" class="btn btn-primary btn-lg" data-start-ass="${d.id}" ${d.totalQuestionsInBank === 0 ? 'disabled' : ''}>
              ${d.attemptCount > 0 ? 'Retake Diagnostic' : 'Start Placement Test'} &rarr;
            </button>
          </div>
        </section>`).join('')}

      <!-- Clean Stage Filter Bar -->
      <div class="toolbar">
        <div class="toolbar-filters">
          <select id="quiz-course-filter" style="min-width:260px">
            ${courses.map(c => `<option value="${c.id}" ${c.id === selectedCourseFilter ? 'selected' : ''}>${esc(c.title)}</option>`).join('')}
            <option value="" ${selectedCourseFilter === '' ? 'selected' : ''}>All Stages (${topicQuizzes.length} quizzes)</option>
          </select>
        </div>
        <span class="xs mono muted tabular">${visibleQuizzes.length} QUIZ${visibleQuizzes.length === 1 ? '' : 'ZES'}</span>
      </div>

      <div class="grid grid-2" style="margin-bottom:1.35rem">
        ${visibleQuizzes.length === 0
          ? '<div class="card empty-state" style="grid-column:1/-1">No quizzes in this stage yet.</div>'
          : visibleQuizzes.map(a => `
              <article class="card" style="display:flex;flex-direction:column;justify-content:space-between;gap:0.85rem">
                <div>
                  <div style="display:flex;justify-content:space-between;align-items:center;gap:0.5rem;margin-bottom:0.4rem">
                    <span class="xs muted truncate">${esc(a.topicTitle || a.courseTitle || '')}</span>
                    ${a.hasPassed
                      ? statusDot(`Passed ${a.bestScorePercent}%`, 'success')
                      : a.bestScorePercent !== null
                        ? statusDot(`Best ${a.bestScorePercent}%`, 'warning')
                        : statusDot('Not Taken', '')}
                  </div>
                  <h3 style="margin-bottom:0.3rem">${esc(a.title)}</h3>
                  <div class="xs mono muted tabular">
                    ${a.totalQuestionsInBank} Q &middot; PASS &ge; ${a.passingScorePercent}%${a.timeLimitMinutes ? ` &middot; ${a.timeLimitMinutes}M` : ''}
                  </div>
                </div>
                <div style="display:flex;justify-content:flex-end;padding-top:0.65rem;border-top:1px solid var(--border)">
                  <button type="button" class="btn btn-sm ${a.hasPassed ? 'btn-secondary' : 'btn-primary'}" data-start-ass="${a.id}" ${a.totalQuestionsInBank === 0 ? 'disabled' : ''}>
                    ${a.attemptCount > 0 ? 'Retake Quiz' : 'Start Quiz'} &rarr;
                  </button>
                </div>
              </article>
            `).join('')
        }
      </div>

      ${attempts.length > 0 ? `
        <section class="card">
          <div class="card-header"><h3>Recent Attempts</h3></div>
          <div class="table-wrap"><table>
            <thead><tr><th>Assessment</th><th>Date</th><th>Status</th><th>Score</th><th></th></tr></thead>
            <tbody>${attempts.slice(0, 12).map(at => `
              <tr>
                <td><strong>${esc(at.assessmentTitle)}</strong><div class="xs muted">${esc(at.topicTitle || '')}</div></td>
                <td class="small muted">${formatDateTime(at.submittedAtUtc || at.startedAtUtc)}</td>
                <td>${statusDot(humanizeLabel(at.status), at.status === 'PendingReview' ? 'warning' : at.passed ? 'success' : 'danger')}</td>
                <td class="tabular"><strong>${at.scorePercent}%</strong></td>
                <td style="text-align:right">
                  ${at.status !== 'InProgress'
                    ? `<button type="button" class="btn btn-sm btn-secondary" data-review-attempt="${at.attemptId}">${at.status === 'PendingReview' ? 'Grade' : 'Review'}</button>`
                    : '<span class="xs muted">In Progress</span>'}
                </td>
              </tr>`).join('')}
            </tbody>
          </table></div>
        </section>` : ''}
    `;

    container.querySelector('#quiz-course-filter')?.addEventListener('change', (e) => {
      selectedCourseFilter = e.target.value;
      drawMain();
    });

    container.querySelectorAll('[data-start-ass]').forEach(btn => {
      btn.addEventListener('click', async () => {
        try {
          activeAttempt = await api.post(`/assessments/${btn.dataset.startAss}/attempts`);
          await drawMain();
        } catch (err) { toast(err.message, 'error'); }
      });
    });

    container.querySelectorAll('[data-review-attempt]').forEach(btn => {
      btn.addEventListener('click', async () => {
        reviewResult = await api.get(`/attempts/${btn.dataset.reviewAttempt}`);
        await drawMain();
      });
    });
  };

  await drawMain();
}

function drawActiveAttempt(container, attempt, onSubmitted, onCancel, setTimer) {
  container.innerHTML = `
    <div style="max-width:820px;margin:0 auto">
      <div class="card" style="margin-bottom:1.15rem">
        <div class="card-header" style="margin-bottom:0">
          <div>
            <div class="xs mono muted" style="margin-bottom:0.25rem">ASSESSMENT IN PROGRESS</div>
            <h2 style="margin-bottom:0.2rem">${esc(attempt.assessmentTitle)}</h2>
            <div class="small muted">Passing threshold: ${attempt.passingScorePercent}% &middot; Answer keys and explanations unlock after submission.</div>
          </div>
          <div style="display:flex;gap:0.5rem;align-items:center">
            ${attempt.timeLimitMinutes ? `<span class="badge badge-warning mono tabular" id="attempt-countdown">${attempt.timeLimitMinutes}:00</span>` : ''}
            <button type="button" class="btn btn-sm btn-secondary" id="cancel-attempt-btn">Exit</button>
          </div>
        </div>
      </div>

      <form id="attempt-form" class="form-stack">
        ${attempt.questions.map((q, idx) => `
          <div class="card">
            <div style="display:flex;justify-content:space-between;align-items:center;gap:0.5rem;margin-bottom:0.65rem">
              <span class="mono muted">QUESTION ${String(idx + 1).padStart(2, '0')} / ${String(attempt.questions.length).padStart(2, '0')}</span>
              <div style="display:flex;gap:5px">
                <span class="badge">${esc(humanizeLabel(q.questionType))}</span>
                <span class="badge tabular">${q.points} pt</span>
              </div>
            </div>
            ${renderMarkdown(q.promptMarkdown)}
            ${q.codeSnippet ? renderCodeBlock(q.codeSnippet, 'csharp') : ''}

            ${q.options.length > 0
              ? `<div class="form-stack" style="gap:0.5rem;margin-top:0.75rem">
                  ${q.options.map(o => `
                    <label class="kc-option">
                      <input type="${q.questionType === 'MultipleAnswer' ? 'checkbox' : 'radio'}" name="q-${q.questionId}" value="${o.id}" />
                      <span>${esc(o.label)}</span>
                    </label>`).join('')}
                </div>`
              : `<textarea name="text-${q.questionId}" rows="4" class="${q.questionType.includes('Code') ? 'code-input' : ''}" placeholder="Write your answer, explanation, or code here..."></textarea>`
            }
          </div>
        `).join('')}

        <div style="display:flex;justify-content:flex-end;gap:0.75rem">
          <button type="submit" class="btn btn-primary btn-lg">Submit Answers</button>
        </div>
      </form>
    </div>
  `;

  if (attempt.timeLimitMinutes) {
    let remaining = attempt.timeLimitMinutes * 60;
    const el = container.querySelector('#attempt-countdown');
    const iv = setInterval(() => {
      remaining--;
      if (remaining <= 0) {
        clearInterval(iv);
        el.textContent = 'Time up';
        return;
      }
      const m = Math.floor(remaining / 60);
      const s = remaining % 60;
      el.textContent = `${m}:${String(s).padStart(2, '0')}`;
    }, 1000);
    setTimer(iv);
  }

  container.querySelector('#cancel-attempt-btn').addEventListener('click', onCancel);
  container.querySelector('#attempt-form').addEventListener('submit', async (e) => {
    e.preventDefault();
    const answers = attempt.questions.map(q => {
      if (q.options.length > 0) {
        const checked = [...container.querySelectorAll(`input[name="q-${q.questionId}"]:checked`)].map(el => el.value);
        return { questionId: q.questionId, selectedOptionIds: checked, textResponse: '' };
      }
      const text = container.querySelector(`[name="text-${q.questionId}"]`)?.value || '';
      return { questionId: q.questionId, selectedOptionIds: [], textResponse: text };
    });

    try {
      const result = await api.post(`/attempts/${attempt.attemptId}/submit`, { answers });
      toast('Assessment submitted', 'success');
      onSubmitted(result);
    } catch (err) { toast(err.message, 'error'); }
  });
}

function drawAttemptReview(container, res, navigate, onGraded, onBack) {
  const needsManual = res.answers.filter(a => a.requiresManualGrading && a.pointsAwarded === null);
  const canApplyCredit = res.placementBreakdown?.some(s => s.recommendation === 'ReadyToSkip' || s.recommendation === 'TargetedRefresh');

  const recStatus = (rec) => {
    if (rec === 'ReadyToSkip') return statusDot('Ready to Skip', 'success');
    if (rec === 'TargetedRefresh') return statusDot('Quick Refresh', 'accent');
    if (rec === 'ReviewRecommended') return statusDot('Quick Review', 'warning');
    return statusDot('Start Here', '');
  };

  container.innerHTML = `
    <div style="max-width:880px;margin:0 auto">
      <div class="card" style="margin-bottom:1.15rem">
        <div class="card-header">
          <div>
            <div class="xs mono muted" style="margin-bottom:0.25rem">EVALUATION REPORT</div>
            <h2 style="margin-bottom:0.2rem">${esc(res.assessmentTitle)}</h2>
            <div class="small muted tabular">Score: <strong>${res.scorePercent}%</strong> (${res.totalPointsEarned} / ${res.totalPointsPossible} pts) &middot; Passing: ${res.passingScorePercent}%</div>
          </div>
          <button type="button" class="btn btn-sm btn-secondary" id="back-assessments-btn">&larr; Back to Quizzes</button>
        </div>

        ${res.status === 'PendingReview'
          ? '<div class="alert alert-warning">Contains written/code answers awaiting honest self-evaluation below.</div>'
          : res.isDiagnosticPlacement
            ? `<div class="alert alert-info">
                <div style="font-weight:650;margin-bottom:4px">Recommended Starting Stage: ${esc(res.recommendedStartingStage || 'Stage 1: Programming Foundations')}</div>
                <div class="muted">${esc(res.placementSummary || 'Review your stage-by-stage breakdown below and apply placement credit for stages you already know.')}</div>
              </div>`
            : res.passed
              ? '<div class="alert alert-success">Passed. Your competency evidence has been updated automatically.</div>'
              : '<div class="alert alert-danger">Did not reach passing score. Affected topics have been queued in Revision so you can reinforce them.</div>'
        }

        ${res.isDiagnosticPlacement && res.placementBreakdown?.length > 0 ? `
          <div style="margin-top:1.15rem">
            <div style="display:flex;justify-content:space-between;align-items:center;gap:0.5rem;flex-wrap:wrap;margin-bottom:0.65rem">
              <span class="mono muted">STAGE-BY-STAGE BREAKDOWN</span>
              ${canApplyCredit
                ? '<button type="button" class="btn btn-sm btn-primary" id="apply-placement-btn">Apply Placement Credit &amp; Queue Refreshes</button>'
                : ''}
            </div>
            <div class="table-wrap"><table>
              <thead><tr><th>Stage</th><th>Score</th><th>Verdict</th><th>Detailed Evaluation</th></tr></thead>
              <tbody>${res.placementBreakdown.map(s => `
                <tr>
                  <td><strong>${esc(s.stageTitle)}</strong></td>
                  <td style="white-space:nowrap" class="tabular"><strong>${s.accuracyPercent}%</strong> <span class="xs muted">(${s.questionsCorrect}/${s.questionsTotal})</span></td>
                  <td>${recStatus(s.recommendation)}</td>
                  <td class="small muted">${esc(s.evaluationNote || '')}</td>
                </tr>`).join('')}
              </tbody>
            </table></div>
          </div>` : ''}

        ${res.isDiagnosticPlacement && res.targetedRefreshTopics?.length > 0 ? `
          <div class="lesson-callout type-Walkthrough" style="margin-top:1rem;margin-bottom:0">
            <div style="font-weight:650;margin-bottom:0.35rem">Targeted Brain-Refresh Topics (No Full Stage Restart Required)</div>
            <p class="small muted" style="margin-bottom:0.7rem">Because you demonstrated mastery in higher stages, you only need to refresh the specific missed topic(s) below:</p>
            <div class="list-rows">
              ${res.targetedRefreshTopics.map(rt => `
                <div class="list-row">
                  <div>
                    <strong style="font-size:13.5px">${esc(rt.topicTitle)}</strong>
                    <div class="xs muted">${esc(rt.stageTitle)} &middot; ${rt.missedCount} question(s) missed</div>
                  </div>
                  <button type="button" class="btn btn-sm btn-secondary" data-refresh-course="${rt.courseId}" data-refresh-topic="${rt.topicId}">Refresh Topic &rarr;</button>
                </div>`).join('')}
            </div>
          </div>` : ''}
      </div>

      <form id="manual-grade-form" class="form-stack">
        ${res.answers.map((a, idx) => `
          <div class="card">
            <div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:0.55rem">
              <span class="mono muted">Q${String(idx + 1).padStart(2, '0')} &middot; ${esc(humanizeLabel(a.questionType))}</span>
              ${statusDot(
                a.pointsAwarded !== null ? `${a.pointsAwarded} / ${a.maxPoints} pts` : 'Needs Self-Review',
                a.isCorrect === true ? 'success' : a.isCorrect === false ? 'danger' : 'warning'
              )}
            </div>
            ${renderMarkdown(a.promptMarkdown)}
            ${a.codeSnippet ? renderCodeBlock(a.codeSnippet, 'csharp') : ''}

            ${a.optionsWithKey.length > 0
              ? `<ul class="req-list">${a.optionsWithKey.map(o => {
                  const chosen = a.selectedOptionIds.includes(o.id);
                  return `<li class="req-item">
                    <span>${o.isCorrect ? '<span class="req-ok">&#10003;</span>' : chosen ? '<span style="color:var(--danger)">&#10007;</span>' : '&bull;'}</span>
                    <span>${esc(o.label)} ${chosen ? '<span class="badge" style="margin-left:4px">Your choice</span>' : ''}</span>
                  </li>`;
                }).join('')}</ul>`
              : `<div style="margin:0.5rem 0"><div class="xs mono muted">YOUR ANSWER</div><div class="output-block">${esc(a.textResponse || '(No answer)')}</div></div>`
            }

            ${a.referenceAnswer ? `<div class="alert" style="margin-top:0.7rem"><strong>Reference Answer:</strong> ${esc(a.referenceAnswer)}</div>` : ''}
            ${a.explanationMarkdown ? `<div class="small muted" style="margin-top:0.55rem"><strong>Explanation:</strong> ${esc(a.explanationMarkdown)}</div>` : ''}

            ${a.requiresManualGrading ? `
              <div style="margin-top:0.85rem;padding-top:0.85rem;border-top:1px solid var(--border)" class="form-row">
                <label><span>Score (0 – ${a.maxPoints})</span>
                  <input type="number" step="0.5" min="0" max="${a.maxPoints}" name="pts-${a.attemptAnswerId}" value="${a.pointsAwarded ?? a.maxPoints}" />
                </label>
                <label><span>Verdict</span>
                  <select name="ok-${a.attemptAnswerId}">
                    <option value="true" ${a.isCorrect !== false ? 'selected' : ''}>Satisfactory / Correct</option>
                    <option value="false" ${a.isCorrect === false ? 'selected' : ''}>Needs Improvement</option>
                  </select>
                </label>
              </div>
              <label style="margin-top:0.5rem"><span>Notes</span>
                <input type="text" name="fb-${a.attemptAnswerId}" value="${esc(a.reviewerFeedback)}" placeholder="Compare against the reference answer..." />
              </label>
            ` : ''}
          </div>
        `).join('')}

        ${res.answers.some(a => a.requiresManualGrading) ? `
          <div style="display:flex;justify-content:flex-end">
            <button type="submit" class="btn btn-primary btn-lg">${needsManual.length > 0 ? 'Finalize Manual Score' : 'Update Evaluation'}</button>
          </div>` : ''}
      </form>
    </div>
  `;

  container.querySelector('#back-assessments-btn').addEventListener('click', onBack);
  container.querySelectorAll('[data-refresh-topic]').forEach(btn => {
    btn.addEventListener('click', () => {
      navigate('learn', { courseId: btn.dataset.refreshCourse, topicId: btn.dataset.refreshTopic });
    });
  });
  container.querySelector('#apply-placement-btn')?.addEventListener('click', async (e) => {
    const btn = e.currentTarget;
    btn.disabled = true;
    try {
      const outcome = await api.post(`/assessments/placement/${res.attemptId}/apply`, {});
      const refreshMsg = outcome.refreshTopicsQueued > 0
        ? ` and queued ${outcome.refreshTopicsQueued} missed topic(s) for quick refresh`
        : '';
      toast(`Credited ${outcome.creditedTopics} core topic(s)${refreshMsg}. Recommended start: ${outcome.recommendedStartingStage}`, 'success');
    } catch (err) {
      toast(err.message, 'error');
      btn.disabled = false;
    }
  });
  container.querySelector('#manual-grade-form')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    const grades = res.answers.filter(a => a.requiresManualGrading).map(a => ({
      attemptAnswerId: a.attemptAnswerId,
      pointsAwarded: Number(container.querySelector(`[name="pts-${a.attemptAnswerId}"]`).value) || 0,
      isCorrect: container.querySelector(`[name="ok-${a.attemptAnswerId}"]`).value === 'true',
      reviewerFeedback: container.querySelector(`[name="fb-${a.attemptAnswerId}"]`).value || ''
    }));
    const updated = await api.post(`/attempts/${res.attemptId}/grade`, { grades });
    toast('Evaluation saved', 'success');
    await onGraded(updated);
  });
}

// ================== CODING LAB ==================
async function renderCodingLab(container, initialCourseId = '') {
  let courseFilter = initialCourseId || '__first__';
  let categoryFilter = '';
  let indepOnly = false;

  const load = async () => {
    const qs = new URLSearchParams();
    if (categoryFilter) qs.set('category', categoryFilter);
    if (indepOnly) qs.set('independentOnly', 'true');

    const [exercises, submissions, courses] = await Promise.all([
      api.get(`/coding-lab/exercises?${qs.toString()}`),
      api.get('/coding-lab/submissions'),
      api.get('/courses?includeArchived=false')
    ]);

    if (courseFilter === '__first__') courseFilter = courses[0]?.id || '';
    const selectedCourseTitle = courses.find(c => c.id === courseFilter)?.title || '';
    const visibleExercises = courseFilter && selectedCourseTitle
      ? exercises.filter(ex => ex.courseTitle === selectedCourseTitle)
      : exercises;

    container.innerHTML = `
      <div class="toolbar">
        <div class="toolbar-filters">
          <select id="lab-course" style="min-width:230px">
            ${courses.map(c => `<option value="${c.id}" ${c.id === courseFilter ? 'selected' : ''}>${esc(c.title)}</option>`).join('')}
            <option value="" ${courseFilter === '' ? 'selected' : ''}>All Stages (${exercises.length})</option>
          </select>
          <select id="lab-cat" style="width:175px">
            <option value="">All Categories</option>
            ${['BuildFromScratch', 'ModifyExisting', 'DebugExisting', 'RefactorCode', 'ImplementFeature', 'WriteAutomatedTests', 'AnalyseCode']
              .map(c => `<option value="${c}" ${categoryFilter === c ? 'selected' : ''}>${esc(humanizeLabel(c))}</option>`).join('')}
          </select>
          <label class="inline-check small"><input type="checkbox" id="lab-indep" ${indepOnly ? 'checked' : ''} /> Independent only</label>
        </div>
        <span class="xs mono muted tabular">${visibleExercises.length} EXERCISE${visibleExercises.length === 1 ? '' : 'S'}</span>
      </div>

      <div class="grid grid-2" style="margin-bottom:1.35rem">
        ${visibleExercises.length === 0
          ? '<div class="card empty-state" style="grid-column:1/-1">No coding exercises match your filter.</div>'
          : visibleExercises.map(ex => `
              <article class="card" style="display:flex;flex-direction:column;justify-content:space-between;gap:0.8rem">
                <div>
                  <div style="display:flex;justify-content:space-between;align-items:center;gap:0.5rem;margin-bottom:0.4rem">
                    <span class="xs muted truncate">${esc(ex.topicTitle)}</span>
                    <div style="display:flex;gap:8px;align-items:center">
                      <span class="badge">${esc(humanizeLabel(ex.category))}</span>
                      ${ex.latestOutcome ? statusDot(ex.latestOutcome, ex.latestOutcome === 'Passed' ? 'success' : 'accent') : ''}
                    </div>
                  </div>
                  <h3 style="margin-bottom:0.45rem">${esc(ex.title)}</h3>
                  ${renderMarkdown(ex.instructionsMarkdown)}
                  ${ex.starterCode ? renderCodeBlock(ex.starterCode, 'csharp') : ''}
                </div>
                <div style="display:flex;justify-content:space-between;align-items:center;padding-top:0.65rem;border-top:1px solid var(--border)">
                  <span class="xs mono muted tabular">${ex.submissionCount} SUBMISSION${ex.submissionCount === 1 ? '' : 'S'}</span>
                  <button type="button" class="btn btn-sm btn-primary" data-submit-ex="${ex.id}" data-title="${esc(ex.title)}">Log Solution</button>
                </div>
              </article>
            `).join('')
        }
      </div>

      ${submissions.length > 0 ? `
        <section class="card">
          <div class="card-header"><h3>Your Recent Submissions</h3></div>
          <div class="table-wrap"><table>
            <thead><tr><th>Exercise</th><th>Outcome</th><th>Mode</th><th>Repo / Commit</th><th>Date</th></tr></thead>
            <tbody>${submissions.slice(0, 10).map(s => {
              const href = safeUrl(s.repoOrCommitUrl);
              return `<tr>
                <td><strong>${esc(s.exerciseTitle)}</strong><div class="xs muted">${esc(s.approachNotes)}</div></td>
                <td>${statusDot(s.outcome, s.outcome === 'Passed' ? 'success' : 'warning')}</td>
                <td><span class="badge">${s.completedIndependently ? 'Independent' : 'Assisted'}</span></td>
                <td>${href ? `<a href="${esc(href)}" target="_blank" rel="noopener noreferrer">View &#8599;</a>` : '—'}</td>
                <td class="small muted">${formatDateTime(s.submittedAtUtc)}</td>
              </tr>`;
            }).join('')}</tbody>
          </table></div>
        </section>` : ''}
    `;

    container.querySelector('#lab-course').addEventListener('change', (e) => { courseFilter = e.target.value; load(); });
    container.querySelector('#lab-cat').addEventListener('change', (e) => { categoryFilter = e.target.value; load(); });
    container.querySelector('#lab-indep').addEventListener('change', (e) => { indepOnly = e.target.checked; load(); });

    container.querySelectorAll('[data-submit-ex]').forEach(btn => {
      btn.addEventListener('click', () => {
        openModal(`Log Solution: ${btn.dataset.title}`, `
          <form id="sub-form" class="form-stack">
            <label><span>How did you solve and test it?</span><textarea name="approachNotes" required placeholder="Summarize your design, edge cases handled, and test output..."></textarea></label>
            <label><span>GitHub Repo or Commit URL (optional)</span><input type="url" name="repoOrCommitUrl" placeholder="https://github.com/..." /></label>
            <label><span>Key Code Excerpt (optional)</span><textarea name="submittedCode" class="code-input"></textarea></label>
            <label><span>Difficulties Encountered</span><textarea name="difficultiesNotes" placeholder="What tripped you up?"></textarea></label>
            <div class="form-row">
              <label><span>Outcome</span>
                <select name="outcome">
                  <option value="Passed">Passed</option>
                  <option value="Partial">Partial</option>
                  <option value="Blocked">Blocked</option>
                  <option value="InProgress">In Progress</option>
                </select>
              </label>
              <label class="inline-check" style="margin-top:1.55rem"><input type="checkbox" name="completedIndependently" checked /> Solved independently</label>
            </div>
            <div class="modal-actions">
              <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
              <button type="submit" class="btn btn-primary">Save Submission</button>
            </div>
          </form>
        `, (body) => {
          body.querySelector('#m-cancel').addEventListener('click', closeModal);
          body.querySelector('#sub-form').addEventListener('submit', async (e) => {
            e.preventDefault();
            const fd = new FormData(e.target);
            await api.post('/coding-lab/submissions', {
              codingExerciseId: btn.dataset.submitEx,
              approachNotes: fd.get('approachNotes'),
              repoOrCommitUrl: fd.get('repoOrCommitUrl'),
              submittedCode: fd.get('submittedCode'),
              difficultiesNotes: fd.get('difficultiesNotes'),
              outcome: fd.get('outcome'),
              completedIndependently: fd.get('completedIndependently') === 'on'
            });
            closeModal();
            toast('Solution logged & competency updated', 'success');
            await load();
          });
        });
      });
    });
  };

  await load();
}

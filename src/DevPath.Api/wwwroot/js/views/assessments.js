import { api } from '../api.js?v=7';
import { esc, safeUrl, renderMarkdown, renderCodeBlock, bindCopyButtons, formatDateTime, renderSegmentedTabs, toast, openModal, closeModal, confirmDialog } from '../utils.js?v=7';
import { renderRevisions, renderDebugging } from './productivity.js?v=7';

// ================== PRACTICE HUB (QUIZZES · CODING LAB · REVISION · DEBUG LOG) ==================
export async function renderPracticeHub(container, navigate, params = {}) {
  let activeTab = ['quizzes', 'lab', 'revisions', 'debug'].includes(params.tab) ? params.tab : 'quizzes';
  let initialCourseId = params.courseId || '';

  const draw = async () => {
    container.innerHTML = `
      <div class="hub-header">
        <div>
          <h1 style="margin:0">Practice &amp; Skill Checks</h1>
          <p>Test your knowledge, log hands-on code, review spaced flashcards, and record debugging cases.</p>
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
      await renderQuizzesBody(body, initialCourseId);
    }
    bindCopyButtons(body);
  };

  await draw();
}

// ================== QUIZZES & PLACEMENT DIAGNOSTIC ==================
async function renderQuizzesBody(container, initialCourseId = '') {
  let activeAttempt = null;
  let reviewResult = null;
  let timerInterval = null;
  let selectedCourseFilter = initialCourseId || '__first__';
  let manageMode = false;

  const stopAttemptTimer = () => {
    if (timerInterval) { clearInterval(timerInterval); timerInterval = null; }
  };

  const drawMain = async () => {
    stopAttemptTimer();
    const [assessments, attempts, courses, topics] = await Promise.all([
      api.get('/assessments'),
      api.get('/attempts'),
      api.get('/courses?includeArchived=false'),
      api.get('/topics')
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
      drawAttemptReview(container, reviewResult, async (updated) => {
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
      <!-- Placement Diagnostic Spotlight -->
      ${diagnostics.map(d => `
        <section class="hero-card" style="padding:1.45rem 1.65rem;margin-bottom:1.35rem">
          <div class="hero-content">
            <div class="hero-eyebrow">Placement Diagnostic</div>
            <h2 style="margin-bottom:0.35rem">${esc(d.title)}</h2>
            <p class="small muted" style="margin:0">${esc(d.description)}</p>
            <div class="xs muted" style="margin-top:0.5rem">
              ${d.totalQuestionsInBank} questions &middot; ${d.timeLimitMinutes ? `${d.timeLimitMinutes} min` : 'Untimed'} &middot;
              ${d.bestScorePercent !== null ? `Best score: <strong>${d.bestScorePercent}%</strong>` : 'Recommended if you already know some programming'}
            </div>
          </div>
          <div style="display:flex;gap:0.5rem;flex-wrap:wrap">
            <button type="button" class="btn btn-primary btn-lg" data-start-ass="${d.id}" ${d.totalQuestionsInBank === 0 ? 'disabled' : ''}>
              ${d.attemptCount > 0 ? 'Retake Placement Test' : 'Start Placement Test'} &rarr;
            </button>
          </div>
        </section>`).join('')}

      <!-- Clean Stage Filter Bar (No 40-Card Wall!) -->
      <div class="toolbar">
        <div class="toolbar-filters">
          <select id="quiz-course-filter" style="min-width:250px">
            ${courses.map(c => `<option value="${c.id}" ${c.id === selectedCourseFilter ? 'selected' : ''}>${esc(c.title)}</option>`).join('')}
            <option value="" ${selectedCourseFilter === '' ? 'selected' : ''}>All Courses (${topicQuizzes.length} quizzes)</option>
          </select>
          <span class="small muted">Showing ${visibleQuizzes.length} quiz${visibleQuizzes.length === 1 ? '' : 'zes'}</span>
        </div>
        <div class="toolbar-filters">
          <button type="button" class="btn btn-sm ${manageMode ? 'btn-primary' : 'btn-ghost'}" id="toggle-quiz-manage">
            ${manageMode ? 'Done Managing' : 'Manage Quizzes'}
          </button>
          ${manageMode ? '<button type="button" class="btn btn-sm btn-primary" id="new-assessment-btn">+ New Quiz</button>' : ''}
        </div>
      </div>

      <div class="grid grid-2" style="margin-bottom:1.35rem">
        ${visibleQuizzes.length === 0
          ? '<div class="card empty-state" style="grid-column:1/-1">No quizzes in this course yet.</div>'
          : visibleQuizzes.map(a => `
              <article class="card" style="display:flex;flex-direction:column;justify-content:space-between;gap:0.8rem">
                <div>
                  <div style="display:flex;justify-content:space-between;align-items:flex-start;gap:0.5rem;margin-bottom:0.35rem">
                    <div class="xs muted">${esc(a.topicTitle || a.courseTitle || '')}</div>
                    <span class="badge ${a.hasPassed ? 'badge-success' : a.bestScorePercent !== null ? 'badge-warning' : ''}">
                      ${a.hasPassed ? `Passed (${a.bestScorePercent}%)` : a.bestScorePercent !== null ? `Best: ${a.bestScorePercent}%` : 'Not Taken'}
                    </span>
                  </div>
                  <h3 style="margin-bottom:0.3rem">${esc(a.title)}</h3>
                  <div class="xs muted">
                    ${a.totalQuestionsInBank} question${a.totalQuestionsInBank === 1 ? '' : 's'} &middot; Pass &ge; ${a.passingScorePercent}%
                    ${a.timeLimitMinutes ? ` &middot; ${a.timeLimitMinutes}m` : ''}
                  </div>
                </div>
                <div style="display:flex;gap:0.45rem;flex-wrap:wrap">
                  <button type="button" class="btn btn-sm btn-primary" data-start-ass="${a.id}" ${a.totalQuestionsInBank === 0 ? 'disabled' : ''}>
                    ${a.attemptCount > 0 ? 'Retake Quiz' : 'Start Quiz'}
                  </button>
                  ${manageMode ? `
                    <button type="button" class="btn btn-sm btn-secondary" data-add-q="${a.id}" data-topic="${a.topicId || ''}">+ Question</button>
                    <button type="button" class="btn btn-sm btn-ghost" style="color:var(--danger)" data-del-ass="${a.id}" data-title="${esc(a.title)}">Delete</button>
                  ` : ''}
                </div>
              </article>
            `).join('')
        }
      </div>

      ${attempts.length > 0 ? `
        <section class="card">
          <div class="card-header"><h3 style="margin:0">Recent Attempts</h3></div>
          <div class="table-wrap"><table>
            <thead><tr><th>Quiz</th><th>Date</th><th>Status</th><th>Score</th><th></th></tr></thead>
            <tbody>${attempts.slice(0, 12).map(at => `
              <tr>
                <td><strong>${esc(at.assessmentTitle)}</strong><div class="xs muted">${esc(at.topicTitle || '')}</div></td>
                <td class="small muted">${formatDateTime(at.submittedAtUtc || at.startedAtUtc)}</td>
                <td><span class="badge ${at.status === 'PendingReview' ? 'badge-warning' : at.passed ? 'badge-success' : 'badge-danger'}">${esc(at.status)}</span></td>
                <td><strong>${at.scorePercent}%</strong></td>
                <td>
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
    container.querySelector('#toggle-quiz-manage')?.addEventListener('click', () => {
      manageMode = !manageMode;
      drawMain();
    });

    container.querySelector('#new-assessment-btn')?.addEventListener('click', () => {
      openModal('Create Quiz', `
        <form id="ass-form" class="form-stack">
          <label><span>Title</span><input type="text" name="title" required placeholder="e.g., LINQ & Deferred Execution Check" /></label>
          <label><span>Topic</span>
            <select name="topicId" required>
              ${topics.map(t => `<option value="${t.id}">${esc(t.courseTitle)} &rarr; ${esc(t.title)}</option>`).join('')}
            </select>
          </label>
          <label><span>Description</span><textarea name="description"></textarea></label>
          <div class="form-row">
            <label><span>Passing Score (%)</span><input type="number" name="passingScorePercent" value="75" min="1" max="100" /></label>
            <label><span>Time Limit (minutes, optional)</span><input type="number" name="timeLimitMinutes" min="1" placeholder="15" /></label>
          </div>
          <label class="inline-check"><input type="checkbox" name="randomizeQuestions" checked /> Randomize question order</label>
          <div class="modal-actions">
            <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
            <button type="submit" class="btn btn-primary">Create Quiz</button>
          </div>
        </form>
      `, (body) => {
        body.querySelector('#m-cancel').addEventListener('click', closeModal);
        body.querySelector('#ass-form').addEventListener('submit', async (e) => {
          e.preventDefault();
          const fd = new FormData(e.target);
          try {
            await api.post('/assessments', {
              topicId: fd.get('topicId'),
              title: fd.get('title'),
              description: fd.get('description'),
              passingScorePercent: Number(fd.get('passingScorePercent')) || 75,
              timeLimitMinutes: fd.get('timeLimitMinutes') ? Number(fd.get('timeLimitMinutes')) : null,
              randomizeQuestions: fd.get('randomizeQuestions') === 'on'
            });
            closeModal();
            toast('Quiz created', 'success');
            await drawMain();
          } catch (err) { toast(err.message, 'error'); }
        });
      });
    });

    container.querySelectorAll('[data-start-ass]').forEach(btn => {
      btn.addEventListener('click', async () => {
        try {
          activeAttempt = await api.post(`/assessments/${btn.dataset.startAss}/attempts`);
          await drawMain();
        } catch (err) { toast(err.message, 'error'); }
      });
    });

    container.querySelectorAll('[data-add-q]').forEach(btn => {
      btn.addEventListener('click', () => openAddQuestionModal(btn.dataset.addQ, btn.dataset.topic, topics, drawMain));
    });

    container.querySelectorAll('[data-del-ass]').forEach(btn => {
      btn.addEventListener('click', () => {
        confirmDialog('Delete Quiz', `Delete "${btn.dataset.title}" and its attempts?`, async () => {
          await api.del(`/assessments/${btn.dataset.delAss}`);
          toast('Quiz deleted', 'success');
          await drawMain();
        });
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

function openAddQuestionModal(assessmentId, defaultTopicId, topics, onSaved) {
  openModal('Add Question to Bank', `
    <form id="q-form" class="form-stack">
      <div class="form-row">
        <label><span>Question Type</span>
          <select name="questionType">
            ${['MultipleChoice', 'MultipleAnswer', 'TrueFalse', 'ShortAnswer', 'CodeOutputPrediction', 'CodeCorrection', 'PracticalCodingChallenge', 'ScenarioBased', 'DebuggingExercise', 'WrittenExplanation']
              .map(t => `<option value="${t}">${t}</option>`).join('')}
          </select>
        </label>
        <label><span>Topic</span>
          <select name="topicId" required>
            ${topics.map(t => `<option value="${t.id}" ${t.id === defaultTopicId ? 'selected' : ''}>${esc(t.title)}</option>`).join('')}
          </select>
        </label>
      </div>
      <div class="form-row">
        <label><span>Difficulty</span><select name="difficulty"><option>Beginner</option><option>Intermediate</option><option>Advanced</option></select></label>
        <label><span>Points</span><input type="number" name="points" value="1" step="0.5" min="0.5" /></label>
      </div>
      <label><span>Question Prompt</span><textarea name="promptMarkdown" required></textarea></label>
      <label><span>Code Snippet (optional)</span><textarea name="codeSnippet" class="code-input"></textarea></label>
      <label><span>Options (one per line; prefix correct option(s) with *)</span>
        <textarea name="optionsText" placeholder="*Correct option&#10;Distractor A&#10;Distractor B"></textarea>
      </label>
      <label><span>Reference Answer (for written/code answers)</span><textarea name="referenceAnswer"></textarea></label>
      <label><span>Explanation (revealed only after submission)</span><textarea name="explanationMarkdown"></textarea></label>
      <div class="modal-actions">
        <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
        <button type="submit" class="btn btn-primary">Add Question</button>
      </div>
    </form>
  `, (body) => {
    body.querySelector('#m-cancel').addEventListener('click', closeModal);
    body.querySelector('#q-form').addEventListener('submit', async (e) => {
      e.preventDefault();
      const fd = new FormData(e.target);
      const optLines = String(fd.get('optionsText') || '').split(/\r?\n/).map(l => l.trim()).filter(Boolean);
      const options = optLines.map((line, i) => ({
        label: line.startsWith('*') ? line.slice(1).trim() : line,
        isCorrect: line.startsWith('*'),
        sortOrder: i + 1
      }));
      try {
        await api.post('/questions', {
          assessmentId,
          topicId: fd.get('topicId'),
          questionType: fd.get('questionType'),
          difficulty: fd.get('difficulty'),
          points: Number(fd.get('points')) || 1,
          promptMarkdown: fd.get('promptMarkdown'),
          codeSnippet: fd.get('codeSnippet'),
          referenceAnswer: fd.get('referenceAnswer'),
          explanationMarkdown: fd.get('explanationMarkdown'),
          options
        });
        closeModal();
        toast('Question added', 'success');
        await onSaved();
      } catch (err) { toast(err.message, 'error'); }
    });
  });
}

function drawActiveAttempt(container, attempt, onSubmitted, onCancel, setTimer) {
  container.innerHTML = `
    <div style="max-width:820px;margin:0 auto">
      <div class="card" style="margin-bottom:1.15rem">
        <div class="card-header" style="margin-bottom:0">
          <div>
            <h2 style="margin-bottom:0.2rem">${esc(attempt.assessmentTitle)}</h2>
            <div class="small muted">Passing score: ${attempt.passingScorePercent}% &middot; Answers and explanations remain hidden until submission.</div>
          </div>
          <div style="display:flex;gap:0.5rem;align-items:center">
            ${attempt.timeLimitMinutes ? `<span class="badge badge-warning" id="attempt-countdown">${attempt.timeLimitMinutes}:00</span>` : ''}
            <button type="button" class="btn btn-sm btn-secondary" id="cancel-attempt-btn">Exit</button>
          </div>
        </div>
      </div>

      <form id="attempt-form" class="form-stack">
        ${attempt.questions.map((q, idx) => `
          <div class="card">
            <div style="display:flex;justify-content:space-between;gap:0.5rem;margin-bottom:0.65rem">
              <strong>Question ${idx + 1} of ${attempt.questions.length}</strong>
              <div style="display:flex;gap:4px">
                <span class="badge">${esc(q.questionType)}</span>
                <span class="badge">${q.points} pt</span>
              </div>
            </div>
            ${renderMarkdown(q.promptMarkdown)}
            ${q.codeSnippet ? renderCodeBlock(q.codeSnippet) : ''}

            ${q.options.length > 0
              ? `<div class="form-stack" style="gap:0.55rem;margin-top:0.75rem">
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
        el.textContent = 'Time up!';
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
      toast('Submitted!', 'success');
      onSubmitted(result);
    } catch (err) { toast(err.message, 'error'); }
  });
}

function drawAttemptReview(container, res, onGraded, onBack) {
  const needsManual = res.answers.filter(a => a.requiresManualGrading && a.pointsAwarded === null);

  container.innerHTML = `
    <div style="max-width:860px;margin:0 auto">
      <div class="card" style="margin-bottom:1.15rem">
        <div class="card-header">
          <div>
            <h2 style="margin-bottom:0.2rem">${esc(res.assessmentTitle)} — Results</h2>
            <div class="small muted">Score: <strong>${res.scorePercent}%</strong> (${res.totalPointsEarned} / ${res.totalPointsPossible} pts) &middot; Passing: ${res.passingScorePercent}%</div>
          </div>
          <button type="button" class="btn btn-secondary" id="back-assessments-btn">&larr; Back to Quizzes</button>
        </div>

        ${res.status === 'PendingReview'
          ? '<div class="alert alert-warning">Contains written/code answers awaiting honest self-evaluation below.</div>'
          : res.isDiagnosticPlacement
            ? `<div class="alert alert-info"><strong>Recommended Starting Stage:</strong> ${esc(res.recommendedStartingStage || 'Stage 1: Programming Foundations')}. Experienced learners who scored &ge; 80% on earlier stages can apply placement credit below.</div>`
            : res.passed
              ? '<div class="alert alert-success">Passed! Your competency evidence has been updated automatically.</div>'
              : '<div class="alert alert-danger">Did not reach passing score. Affected topics have been queued in Revision so you can strengthen them.</div>'
        }

        ${res.isDiagnosticPlacement && res.placementBreakdown?.length > 0 ? `
          <div style="margin-top:1rem">
            <div style="display:flex;justify-content:space-between;align-items:center;gap:0.5rem;flex-wrap:wrap;margin-bottom:0.65rem">
              <strong>Stage-by-Stage Placement Breakdown</strong>
              ${res.placementBreakdown.some(s => s.recommendation === 'ReadyToSkip')
                ? '<button type="button" class="btn btn-sm btn-primary" id="apply-placement-btn">Apply Placement Credit to Ready Stages</button>'
                : ''}
            </div>
            <div class="table-wrap"><table>
              <thead><tr><th>Stage</th><th>Accuracy</th><th>Correct</th><th>Recommendation</th></tr></thead>
              <tbody>${res.placementBreakdown.map(s => `
                <tr>
                  <td><strong>${esc(s.stageTitle)}</strong></td>
                  <td>${s.accuracyPercent}%</td>
                  <td>${s.correctCount} / ${s.questionsCount}</td>
                  <td><span class="badge ${s.recommendation === 'ReadyToSkip' ? 'badge-success' : s.recommendation === 'ReviewRecommended' ? 'badge-warning' : 'badge-info'}">${s.recommendation === 'ReadyToSkip' ? 'Ready to Skip' : s.recommendation === 'ReviewRecommended' ? 'Quick Review' : 'Start Here'}</span></td>
                </tr>`).join('')}
              </tbody>
            </table></div>
          </div>` : ''}
      </div>

      <form id="manual-grade-form" class="form-stack">
        ${res.answers.map((a, idx) => `
          <div class="card">
            <div style="display:flex;justify-content:space-between;margin-bottom:0.5rem">
              <strong>Q${idx + 1} (${esc(a.questionType)})</strong>
              <span class="badge ${a.isCorrect === true ? 'badge-success' : a.isCorrect === false ? 'badge-danger' : 'badge-warning'}">
                ${a.pointsAwarded !== null ? `${a.pointsAwarded} / ${a.maxPoints} pts` : 'Needs Self-Review'}
              </span>
            </div>
            ${renderMarkdown(a.promptMarkdown)}
            ${a.codeSnippet ? renderCodeBlock(a.codeSnippet) : ''}

            ${a.optionsWithKey.length > 0
              ? `<ul class="req-list">${a.optionsWithKey.map(o => {
                  const chosen = a.selectedOptionIds.includes(o.id);
                  return `<li class="req-item">
                    <span>${o.isCorrect ? '<span class="req-ok">&#10003;</span>' : chosen ? '<span style="color:var(--danger)">&#10007;</span>' : '&bull;'}</span>
                    <span>${esc(o.label)} ${chosen ? '<span class="badge">Your choice</span>' : ''}</span>
                  </li>`;
                }).join('')}</ul>`
              : `<div style="margin:0.5rem 0"><div class="xs muted">Your Answer</div><div class="output-block">${esc(a.textResponse || '(No answer)')}</div></div>`
            }

            ${a.referenceAnswer ? `<div class="alert" style="margin-top:0.7rem"><strong>Reference Answer:</strong> ${esc(a.referenceAnswer)}</div>` : ''}
            ${a.explanationMarkdown ? `<div class="small muted" style="margin-top:0.55rem"><strong>Why:</strong> ${esc(a.explanationMarkdown)}</div>` : ''}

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
                <input type="text" name="fb-${a.attemptAnswerId}" value="${esc(a.reviewerFeedback)}" placeholder="Compare with the reference answer..." />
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
  container.querySelector('#apply-placement-btn')?.addEventListener('click', async (e) => {
    const btn = e.currentTarget;
    btn.disabled = true;
    try {
      const outcome = await api.post(`/assessments/placement/${res.attemptId}/apply`, {});
      toast(`Applied placement credit to ${outcome.creditedTopics} core topic(s). Recommended start: ${outcome.recommendedStartingStage}`, 'success');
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

    const [exercises, submissions, courses, topics] = await Promise.all([
      api.get(`/coding-lab/exercises?${qs.toString()}`),
      api.get('/coding-lab/submissions'),
      api.get('/courses?includeArchived=false'),
      api.get('/topics')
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
            <option value="" ${courseFilter === '' ? 'selected' : ''}>All Courses (${exercises.length})</option>
          </select>
          <select id="lab-cat" style="width:180px">
            <option value="">All Categories</option>
            ${['BuildFromScratch', 'ModifyExisting', 'DebugExisting', 'RefactorCode', 'ImplementFeature', 'WriteAutomatedTests', 'AnalyseCode']
              .map(c => `<option value="${c}" ${categoryFilter === c ? 'selected' : ''}>${c}</option>`).join('')}
          </select>
          <label class="inline-check small"><input type="checkbox" id="lab-indep" ${indepOnly ? 'checked' : ''} /> Independent Only</label>
        </div>
        <button type="button" class="btn btn-primary" id="new-ex-btn">+ New Exercise</button>
      </div>

      <div class="grid grid-2" style="margin-bottom:1.35rem">
        ${visibleExercises.length === 0
          ? '<div class="card empty-state" style="grid-column:1/-1">No coding exercises match your filter.</div>'
          : visibleExercises.map(ex => `
              <article class="card" style="display:flex;flex-direction:column;justify-content:space-between;gap:0.75rem">
                <div>
                  <div style="display:flex;justify-content:space-between;align-items:flex-start;gap:0.5rem;margin-bottom:0.4rem">
                    <div class="xs muted">${esc(ex.topicTitle)}</div>
                    <div style="display:flex;gap:4px;flex-wrap:wrap">
                      <span class="badge">${esc(ex.category)}</span>
                      ${ex.latestOutcome ? `<span class="badge ${ex.latestOutcome === 'Passed' ? 'badge-success' : 'badge-info'}">${esc(ex.latestOutcome)}</span>` : ''}
                    </div>
                  </div>
                  <h3 style="margin-bottom:0.45rem">${esc(ex.title)}</h3>
                  ${renderMarkdown(ex.instructionsMarkdown)}
                  ${ex.starterCode ? renderCodeBlock(ex.starterCode) : ''}
                </div>
                <div style="display:flex;justify-content:space-between;align-items:center;padding-top:0.65rem;border-top:1px solid var(--border)">
                  <span class="xs muted">${ex.submissionCount} submission${ex.submissionCount === 1 ? '' : 's'}</span>
                  <button type="button" class="btn btn-sm btn-primary" data-submit-ex="${ex.id}" data-title="${esc(ex.title)}">Log Solution</button>
                </div>
              </article>
            `).join('')
        }
      </div>

      ${submissions.length > 0 ? `
        <section class="card">
          <div class="card-header"><h3 style="margin:0">Your Recent Submissions</h3></div>
          <div class="table-wrap"><table>
            <thead><tr><th>Exercise</th><th>Outcome</th><th>Mode</th><th>Repo / Commit</th><th>Date</th></tr></thead>
            <tbody>${submissions.slice(0, 10).map(s => {
              const href = safeUrl(s.repoOrCommitUrl);
              return `<tr>
                <td><strong>${esc(s.exerciseTitle)}</strong><div class="xs muted">${esc(s.approachNotes)}</div></td>
                <td><span class="badge ${s.outcome === 'Passed' ? 'badge-success' : 'badge-warning'}">${esc(s.outcome)}</span></td>
                <td><span class="badge ${s.completedIndependently ? 'badge-success' : ''}">${s.completedIndependently ? 'Independent' : 'Assisted'}</span></td>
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

    container.querySelector('#new-ex-btn').addEventListener('click', () => {
      openModal('Create Coding Exercise', `
        <form id="ex-form" class="form-stack">
          <label><span>Title</span><input type="text" name="title" required /></label>
          <label><span>Topic</span>
            <select name="topicId" required>
              ${topics.map(t => `<option value="${t.id}">${esc(t.courseTitle)} &rarr; ${esc(t.title)}</option>`).join('')}
            </select>
          </label>
          <div class="form-row">
            <label><span>Category</span>
              <select name="category">
                ${['BuildFromScratch', 'ModifyExisting', 'DebugExisting', 'RefactorCode', 'ImplementFeature', 'WriteAutomatedTests', 'AnalyseCode'].map(c => `<option value="${c}">${c}</option>`).join('')}
              </select>
            </label>
            <label><span>Difficulty</span><select name="difficulty"><option>Beginner</option><option>Intermediate</option><option>Advanced</option></select></label>
          </div>
          <label><span>Instructions</span><textarea name="instructionsMarkdown" required></textarea></label>
          <label><span>Starter Code (optional)</span><textarea name="starterCode" class="code-input"></textarea></label>
          <label class="inline-check"><input type="checkbox" name="isIndependentChallenge" checked /> Counts as Independent Mastery Challenge</label>
          <div class="modal-actions">
            <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
            <button type="submit" class="btn btn-primary">Create Exercise</button>
          </div>
        </form>
      `, (body) => {
        body.querySelector('#m-cancel').addEventListener('click', closeModal);
        body.querySelector('#ex-form').addEventListener('submit', async (e) => {
          e.preventDefault();
          const fd = new FormData(e.target);
          await api.post('/coding-lab/exercises', {
            topicId: fd.get('topicId'),
            title: fd.get('title'),
            category: fd.get('category'),
            difficulty: fd.get('difficulty'),
            instructionsMarkdown: fd.get('instructionsMarkdown'),
            starterCode: fd.get('starterCode'),
            acceptanceCriteria: [],
            isIndependentChallenge: fd.get('isIndependentChallenge') === 'on'
          });
          closeModal();
          toast('Exercise created', 'success');
          await load();
        });
      });
    });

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
              <label class="inline-check" style="margin-top:1.6rem"><input type="checkbox" name="completedIndependently" checked /> Solved independently</label>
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

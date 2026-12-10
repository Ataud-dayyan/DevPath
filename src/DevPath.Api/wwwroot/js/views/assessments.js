import { api } from '../api.js';
import { esc, safeUrl, renderMarkdown, formatDateTime, toast, openModal, closeModal, confirmDialog } from '../utils.js';

// ================== ASSESSMENTS ENGINE ==================
export async function renderAssessments(container) {
  let activeAttempt = null;
  let reviewResult = null;
  let timerInterval = null;

  const stopAttemptTimer = () => {
    if (timerInterval) { clearInterval(timerInterval); timerInterval = null; }
  };

  const drawMain = async () => {
    stopAttemptTimer();
    const [assessments, attempts, topics] = await Promise.all([
      api.get('/assessments'),
      api.get('/attempts'),
      api.get('/topics')
    ]);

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

    container.innerHTML = `
      <div class="toolbar">
        <p class="muted" style="margin:0">Reusable multi-format assessments with randomized draws, strict pre-submission answer hiding, objective auto-grading, and honest manual review for code/written responses.</p>
        <div class="toolbar-filters">
          <button class="btn btn-primary" id="new-assessment-btn">+ New Assessment</button>
        </div>
      </div>

      <div class="grid grid-2" style="margin-bottom:1rem">
        ${assessments.length === 0
          ? '<div class="card empty-state" style="grid-column:1/-1">No assessments created yet.</div>'
          : [...assessments].sort((a, b) => Number(!!b.isDiagnosticPlacement) - Number(!!a.isDiagnosticPlacement)).map(a => `
              <article class="card" ${a.isDiagnosticPlacement ? 'style="border-color:var(--primary)"' : ''}>
                <div class="card-header">
                  <div>
                    <div class="small muted">${a.isDiagnosticPlacement ? '<span class="badge badge-primary" style="margin-right:6px">Placement Diagnostic</span>' : ''}${esc(a.courseTitle || '')}${a.topicTitle ? ` &rarr; ${esc(a.topicTitle)}` : ''}</div>
                    <h3>${esc(a.title)}</h3>
                  </div>
                  <span class="badge ${a.hasPassed ? 'badge-success' : a.isDiagnosticPlacement ? 'badge-info' : 'badge-warning'}">${a.bestScorePercent !== null ? `Best: ${a.bestScorePercent}%` : (a.isDiagnosticPlacement ? 'Recommended First' : 'Not Taken')}</span>
                </div>
                <p class="small muted">${esc(a.description)}</p>
                <div class="small muted" style="margin-bottom:0.8rem">
                  ${a.totalQuestionsInBank} question(s) in bank &middot; Pass >= ${a.passingScorePercent}%
                  ${a.timeLimitMinutes ? ` &middot; Time limit: ${a.timeLimitMinutes}m` : ''}
                  &middot; ${a.attemptCount} attempt(s)
                </div>
                <div style="display:flex;gap:0.4rem;flex-wrap:wrap">
                  <button class="btn btn-sm btn-primary" data-start-ass="${a.id}" ${a.totalQuestionsInBank === 0 ? 'disabled' : ''}>Start Assessment</button>
                  <button class="btn btn-sm btn-secondary" data-add-q="${a.id}" data-topic="${a.topicId || ''}">+ Add Question</button>
                  <button class="btn btn-sm btn-danger" data-del-ass="${a.id}" data-title="${esc(a.title)}">Delete</button>
                </div>
              </article>
            `).join('')
        }
      </div>

      <section class="card">
        <div class="card-header"><h3>Attempt History</h3></div>
        ${attempts.length === 0
          ? '<p class="muted small">No attempts recorded yet.</p>'
          : `<div class="table-wrap"><table>
              <thead><tr><th>Assessment</th><th>Submitted</th><th>Status</th><th>Score</th><th>Action</th></tr></thead>
              <tbody>${attempts.map(at => `
                <tr>
                  <td><strong>${esc(at.assessmentTitle)}</strong><div class="small muted">${esc(at.topicTitle || '')}</div></td>
                  <td class="small muted">${formatDateTime(at.submittedAtUtc || at.startedAtUtc)}</td>
                  <td><span class="badge ${at.status === 'PendingReview' ? 'badge-warning' : at.passed ? 'badge-success' : 'badge-danger'}">${esc(at.status)}</span></td>
                  <td><strong>${at.scorePercent}%</strong></td>
                  <td>
                    ${at.status !== 'InProgress' ? `<button class="btn btn-sm btn-secondary" data-review-attempt="${at.attemptId}">${at.status === 'PendingReview' ? 'Grade & Review' : 'Review'}</button>` : '<span class="small muted">In Progress</span>'}
                  </td>
                </tr>`).join('')}
              </tbody>
            </table></div>`
        }
      </section>
    `;

    container.querySelector('#new-assessment-btn').addEventListener('click', () => {
      openModal('Create Assessment', `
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
            <button type="submit" class="btn btn-primary">Create</button>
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
            toast('Assessment created', 'success');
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
        confirmDialog('Delete Assessment', `Delete "${btn.dataset.title}" and its attempts?`, async () => {
          await api.del(`/assessments/${btn.dataset.delAss}`);
          toast('Assessment deleted', 'success');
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
          <select name="questionType" id="q-type-sel">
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
      <label><span>Reference Answer (for written/code/short answer)</span><textarea name="referenceAnswer"></textarea></label>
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
        toast('Question added to bank', 'success');
        await onSaved();
      } catch (err) { toast(err.message, 'error'); }
    });
  });
}

function drawActiveAttempt(container, attempt, onSubmitted, onCancel, setTimer) {
  container.innerHTML = `
    <div class="card" style="margin-bottom:1rem">
      <div class="card-header">
        <div>
          <h2>${esc(attempt.assessmentTitle)}</h2>
          <div class="small muted">Passing score: ${attempt.passingScorePercent}% &middot; Answers and explanations remain hidden until submission.</div>
        </div>
        <div style="display:flex;gap:0.5rem;align-items:center">
          ${attempt.timeLimitMinutes ? `<span class="badge badge-warning" id="attempt-countdown">${attempt.timeLimitMinutes}:00</span>` : ''}
          <button class="btn btn-sm btn-ghost" id="cancel-attempt-btn">Exit</button>
        </div>
      </div>
    </div>

    <form id="attempt-form" class="form-stack">
      ${attempt.questions.map((q, idx) => `
        <div class="card">
          <div style="display:flex;justify-content:space-between;gap:0.5rem;margin-bottom:0.5rem">
            <strong>Question ${idx + 1}</strong>
            <div>
              <span class="badge">${esc(q.questionType)}</span>
              <span class="badge">${q.points} pt</span>
              ${q.requiresManualGrading ? '<span class="badge badge-info">Manual Review</span>' : ''}
            </div>
          </div>
          ${renderMarkdown(q.promptMarkdown)}
          ${q.codeSnippet ? `<pre class="code-block"><code>${esc(q.codeSnippet)}</code></pre>` : ''}

          ${q.options.length > 0
            ? `<div class="form-stack" style="margin-top:0.5rem">
                ${q.options.map(o => `
                  <label class="inline-check">
                    <input type="${q.questionType === 'MultipleAnswer' ? 'checkbox' : 'radio'}" name="q-${q.questionId}" value="${o.id}" />
                    <span>${esc(o.label)}</span>
                  </label>`).join('')}
              </div>`
            : `<textarea name="text-${q.questionId}" rows="4" class="${q.questionType.includes('Code') ? 'code-input' : ''}" placeholder="Write your answer, explanation, or code solution here..."></textarea>`
          }
        </div>
      `).join('')}

      <div style="display:flex;justify-content:flex-end;gap:0.75rem">
        <button type="submit" class="btn btn-primary">Submit Assessment</button>
      </div>
    </form>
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
      toast('Assessment submitted!', 'success');
      onSubmitted(result);
    } catch (err) { toast(err.message, 'error'); }
  });
}

function drawAttemptReview(container, res, onGraded, onBack) {
  const needsManual = res.answers.filter(a => a.requiresManualGrading && a.pointsAwarded === null);

  container.innerHTML = `
    <div class="card" style="margin-bottom:1rem">
      <div class="card-header">
        <div>
          <h2>${esc(res.assessmentTitle)} — Attempt Results</h2>
          <div class="small muted">Status: <strong>${esc(res.status)}</strong> &middot; Score: <strong>${res.scorePercent}%</strong> (${res.totalPointsEarned} / ${res.totalPointsPossible} pts) &middot; Passing: ${res.passingScorePercent}%</div>
        </div>
        <button class="btn btn-secondary" id="back-assessments-btn">&larr; Back to Assessments</button>
      </div>

      ${res.status === 'PendingReview'
        ? '<div class="alert alert-warning">This attempt contains subjective or code answers awaiting honest manual evaluation below against the reference answer.</div>'
        : res.isDiagnosticPlacement
          ? `<div class="alert alert-info"><strong>Recommended Starting Stage:</strong> ${esc(res.recommendedStartingStage || 'Stage 1: Programming Foundations')}. Experienced learners who scored &ge; 80% on earlier stages can apply transparent placement credit below without repeating every beginner lesson.</div>`
          : res.passed
            ? '<div class="alert alert-success">Passed! Your topic competency evidence has been updated automatically.</div>'
            : '<div class="alert alert-danger">Did not reach passing score. Affected topics have been flagged for revision in your Revision Centre.</div>'
      }

      ${res.isDiagnosticPlacement && res.placementBreakdown?.length > 0 ? `
        <div style="margin-top:0.85rem">
          <div style="display:flex;justify-content:space-between;align-items:center;gap:0.5rem;flex-wrap:wrap;margin-bottom:0.5rem">
            <strong>Stage-by-Stage Placement Breakdown</strong>
            ${res.placementBreakdown.some(s => s.recommendation === 'ReadyToSkip')
              ? '<button type="button" class="btn btn-sm btn-primary" id="apply-placement-btn">Apply Placement Credit to Ready Stages</button>'
              : ''}
          </div>
          <div class="table-wrap"><table>
            <thead><tr><th>Learning Stage</th><th>Accuracy</th><th>Correct</th><th>Recommendation</th></tr></thead>
            <tbody>${res.placementBreakdown.map(s => `
              <tr>
                <td><strong>${esc(s.stageTitle)}</strong></td>
                <td>${s.accuracyPercent}%</td>
                <td>${s.correctCount} / ${s.questionsCount}</td>
                <td><span class="badge ${s.recommendation === 'ReadyToSkip' ? 'badge-success' : s.recommendation === 'ReviewRecommended' ? 'badge-warning' : 'badge-info'}">${s.recommendation === 'ReadyToSkip' ? 'Ready to Skip (&ge;80%)' : s.recommendation === 'ReviewRecommended' ? 'Quick Review' : 'Start Here'}</span></td>
              </tr>`).join('')}
            </tbody>
          </table></div>
        </div>` : ''}

      ${res.weakTopics.length > 0 ? `
        <div style="margin-top:0.75rem">
          <strong>Weak Topics Identified:</strong>
          ${res.weakTopics.map(w => `<span class="badge badge-danger" style="margin-left:6px">${esc(w.topicTitle)}: ${w.accuracyPercent}%</span>`).join('')}
        </div>` : ''}
    </div>

    <form id="manual-grade-form" class="form-stack">
      ${res.answers.map((a, idx) => `
        <div class="card">
          <div style="display:flex;justify-content:space-between;margin-bottom:0.4rem">
            <strong>Q${idx + 1} (${esc(a.questionType)})</strong>
            <span class="badge ${a.isCorrect === true ? 'badge-success' : a.isCorrect === false ? 'badge-danger' : 'badge-warning'}">
              ${a.pointsAwarded !== null ? `${a.pointsAwarded} / ${a.maxPoints} pts` : 'Pending Manual Review'}
            </span>
          </div>
          ${renderMarkdown(a.promptMarkdown)}
          ${a.codeSnippet ? `<pre class="code-block"><code>${esc(a.codeSnippet)}</code></pre>` : ''}

          ${a.optionsWithKey.length > 0
            ? `<ul class="req-list">${a.optionsWithKey.map(o => {
                const chosen = a.selectedOptionIds.includes(o.id);
                return `<li class="req-item">
                  <span>${o.isCorrect ? '<span class="req-ok">&#10003;</span>' : chosen ? '<span style="color:var(--danger)">&#10007;</span>' : '&bull;'}</span>
                  <span>${esc(o.label)} ${chosen ? '<span class="badge">Your choice</span>' : ''}</span>
                </li>`;
              }).join('')}</ul>`
            : `<div style="margin:0.5rem 0">
                <div class="small muted">Your Response:</div>
                <div class="output-block">${esc(a.textResponse || '(No answer submitted)')}</div>
               </div>`
          }

          ${a.referenceAnswer ? `<div class="alert" style="margin-top:0.6rem"><strong>Reference Answer:</strong> ${esc(a.referenceAnswer)}</div>` : ''}
          ${a.explanationMarkdown ? `<div class="small muted" style="margin-top:0.5rem"><strong>Explanation:</strong> ${esc(a.explanationMarkdown)}</div>` : ''}

          ${a.requiresManualGrading ? `
            <div style="margin-top:0.75rem;padding-top:0.75rem;border-top:1px solid var(--border)" class="form-row">
              <label><span>Self / Reviewer Points (0 – ${a.maxPoints})</span>
                <input type="number" step="0.5" min="0" max="${a.maxPoints}" name="pts-${a.attemptAnswerId}" value="${a.pointsAwarded ?? a.maxPoints}" />
              </label>
              <label><span>Verdict</span>
                <select name="ok-${a.attemptAnswerId}">
                  <option value="true" ${a.isCorrect !== false ? 'selected' : ''}>Satisfactory / Correct</option>
                  <option value="false" ${a.isCorrect === false ? 'selected' : ''}>Needs Improvement</option>
                </select>
              </label>
            </div>
            <label style="margin-top:0.5rem"><span>Evaluation Notes</span>
              <input type="text" name="fb-${a.attemptAnswerId}" value="${esc(a.reviewerFeedback)}" placeholder="What was strong or missed compared to the reference?" />
            </label>
          ` : ''}
        </div>
      `).join('')}

      ${res.answers.some(a => a.requiresManualGrading) ? `
        <div style="display:flex;justify-content:flex-end">
          <button type="submit" class="btn btn-primary">${needsManual.length > 0 ? 'Finalize Manual Evaluation & Score' : 'Update Manual Evaluation'}</button>
        </div>` : ''}
    </form>
  `;

  container.querySelector('#back-assessments-btn').addEventListener('click', onBack);
  container.querySelector('#apply-placement-btn')?.addEventListener('click', async (e) => {
    const btn = e.currentTarget;
    btn.disabled = true;
    try {
      const outcome = await api.post(`/assessments/placement/${res.attemptId}/apply`, {});
      toast(`Applied placement credit to ${outcome.creditedTopics} Essential topic(s). Recommended start: ${outcome.recommendedStartingStage}`, 'success');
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
    toast('Evaluation saved and topic mastery updated', 'success');
    await onGraded(updated);
  });
}

// ================== PRACTICAL CODING LABORATORY ==================
export async function renderCodingLab(container) {
  let categoryFilter = '';
  let indepOnly = false;

  const load = async () => {
    const qs = new URLSearchParams();
    if (categoryFilter) qs.set('category', categoryFilter);
    if (indepOnly) qs.set('independentOnly', 'true');

    const [exercises, submissions, topics] = await Promise.all([
      api.get(`/coding-lab/exercises?${qs.toString()}`),
      api.get('/coding-lab/submissions'),
      api.get('/topics')
    ]);

    container.innerHTML = `
      <div class="toolbar">
        <div class="toolbar-filters">
          <select id="lab-cat" style="width:200px">
            <option value="">All Categories</option>
            ${['BuildFromScratch', 'ModifyExisting', 'DebugExisting', 'RefactorCode', 'ImplementFeature', 'WriteAutomatedTests', 'AnalyseCode']
              .map(c => `<option value="${c}" ${categoryFilter === c ? 'selected' : ''}>${c}</option>`).join('')}
          </select>
          <label class="inline-check small"><input type="checkbox" id="lab-indep" ${indepOnly ? 'checked' : ''} /> Independent Challenges Only</label>
        </div>
        <button class="btn btn-primary" id="new-ex-btn">+ New Exercise</button>
      </div>

      <div class="grid grid-2" style="margin-bottom:1.2rem">
        ${exercises.length === 0
          ? '<div class="card empty-state" style="grid-column:1/-1">No coding exercises match your filter.</div>'
          : exercises.map(ex => `
              <article class="card">
                <div class="card-header">
                  <div>
                    <div class="small muted">${esc(ex.courseTitle)} &rarr; ${esc(ex.topicTitle)}</div>
                    <h3>${esc(ex.title)}</h3>
                  </div>
                  <div style="display:flex;gap:4px;flex-wrap:wrap">
                    <span class="badge">${esc(ex.category)}</span>
                    ${ex.isIndependentChallenge ? '<span class="badge badge-warning">Independent Challenge</span>' : ''}
                    ${ex.latestOutcome ? `<span class="badge ${ex.latestOutcome === 'Passed' ? 'badge-success' : 'badge-info'}">${esc(ex.latestOutcome)}</span>` : ''}
                  </div>
                </div>
                ${renderMarkdown(ex.instructionsMarkdown)}
                ${ex.starterCode ? `<pre class="code-block"><code>${esc(ex.starterCode)}</code></pre>` : ''}
                ${ex.acceptanceCriteria.length > 0 ? `
                  <div class="small" style="margin:0.5rem 0">
                    <strong>Acceptance Criteria:</strong>
                    <ul style="margin:0.25rem 0 0 1.2rem">${ex.acceptanceCriteria.map(c => `<li>${esc(c)}</li>`).join('')}</ul>
                  </div>` : ''}
                <div style="display:flex;justify-content:space-between;align-items:center;margin-top:0.75rem;padding-top:0.65rem;border-top:1px solid var(--border)">
                  <span class="small muted">${ex.submissionCount} submission(s) ${ex.hasPassedIndependently ? '&middot; Verified Independent' : ''}</span>
                  <button class="btn btn-sm btn-primary" data-submit-ex="${ex.id}" data-title="${esc(ex.title)}">Log Solution / Submission</button>
                </div>
              </article>
            `).join('')
        }
      </div>

      <section class="card">
        <div class="card-header"><h3>Recent Practical Submissions</h3></div>
        ${submissions.length === 0
          ? '<p class="muted small">No submissions recorded yet.</p>'
          : `<div class="table-wrap"><table>
              <thead><tr><th>Exercise</th><th>Outcome</th><th>Independence</th><th>GitHub / Commit</th><th>Date</th></tr></thead>
              <tbody>${submissions.map(s => {
                const href = safeUrl(s.repoOrCommitUrl);
                return `<tr>
                  <td><strong>${esc(s.exerciseTitle)}</strong><div class="small muted">${esc(s.approachNotes)}</div></td>
                  <td><span class="badge ${s.outcome === 'Passed' ? 'badge-success' : 'badge-warning'}">${esc(s.outcome)}</span></td>
                  <td><span class="badge ${s.completedIndependently ? 'badge-success' : ''}">${s.completedIndependently ? 'Independent' : 'Assisted'}</span></td>
                  <td>${href ? `<a href="${esc(href)}" target="_blank" rel="noopener noreferrer">View Repo &#8599;</a>` : '—'}</td>
                  <td class="small muted">${formatDateTime(s.submittedAtUtc)}</td>
                </tr>`;
              }).join('')}</tbody>
            </table></div>`
        }
      </section>
    `;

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
          <label><span>Acceptance Criteria (one per line)</span><textarea name="criteria"></textarea></label>
          <label class="inline-check"><input type="checkbox" name="isIndependentChallenge" /> Counts as Independent Mastery Challenge</label>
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
            acceptanceCriteria: String(fd.get('criteria') || '').split(/\r?\n/).map(x => x.trim()).filter(Boolean),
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
        openModal(`Submit Solution: ${btn.dataset.title}`, `
          <form id="sub-form" class="form-stack">
            <label><span>Approach &amp; Design Notes</span><textarea name="approachNotes" required placeholder="How did you design and test your solution?"></textarea></label>
            <label><span>GitHub Repository or Commit URL</span><input type="url" name="repoOrCommitUrl" placeholder="https://github.com/..." /></label>
            <label><span>Key Code Excerpt (optional)</span><textarea name="submittedCode" class="code-input"></textarea></label>
            <label><span>Difficulties Encountered</span><textarea name="difficultiesNotes" placeholder="What tripped you up or took extra debugging?"></textarea></label>
            <div class="form-row">
              <label><span>Outcome</span>
                <select name="outcome">
                  <option value="Passed">Passed (All Criteria Met)</option>
                  <option value="Partial">Partial</option>
                  <option value="Blocked">Blocked</option>
                  <option value="InProgress">InProgress</option>
                </select>
              </label>
              <label class="inline-check" style="margin-top:1.4rem"><input type="checkbox" name="completedIndependently" checked /> Completed independently (no solution lookup)</label>
            </div>
            <div class="modal-actions">
              <button type="button" class="btn btn-secondary" id="m-cancel">Cancel</button>
              <button type="submit" class="btn btn-primary">Record Submission</button>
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
            toast('Submission recorded & topic mastery re-evaluated', 'success');
            await load();
          });
        });
      });
    });
  };

  await load();
}

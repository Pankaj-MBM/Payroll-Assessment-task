import { api, ApiError } from './api.js';
import { escapeHtml, formatDateTime, formatMoney, monthName, periodLabel } from './format.js';

const PAGE_SIZES = [5, 10, 25, 50];
const DEFAULT_PAGE_SIZE = 10;
const YEARS_TO_SHOW = 6;

const $ = (id) => document.getElementById(id);

const monthSelect = $('month-select');
const yearSelect = $('year-select');
const alertBox = $('alert');
const statsSection = $('stats');
const resultsTitle = $('results-title');
const statusBadge = $('status-badge');
const resultsNote = $('results-note');
const missingBox = $('missing-attendance');
const resultsBody = $('results-body');
const runButton = $('run-button');
const paginationNav = $('pagination');
const pageSizeSelect = $('page-size');
const pageInfo = $('page-info');
const prevButton = $('prev-page');
const nextButton = $('next-page');
const confirmDialog = $('confirm-dialog');
const confirmText = $('confirm-text');
const toast = $('toast');

const today = new Date();
const currentMonth = today.getMonth() + 1;
const currentYear = today.getFullYear();

const state = {
  month: currentMonth,
  year: currentYear,
  page: 1,
  pageSize: DEFAULT_PAGE_SIZE,
  preview: null,
  running: false,
  controller: null,
};

function isFutureMonth(month, year) {
  return year > currentYear || (year === currentYear && month > currentMonth);
}

// ---------- month / year picker + url ----------

function readStateFromUrl() {
  const params = new URLSearchParams(window.location.search);
  const month = Number(params.get('month'));
  const year = Number(params.get('year'));
  const pageSize = Number(params.get('pageSize'));

  if (year <= currentYear && year > currentYear - YEARS_TO_SHOW) state.year = year;
  if (month >= 1 && month <= 12 && !isFutureMonth(month, state.year)) state.month = month;
  if (PAGE_SIZES.includes(pageSize)) state.pageSize = pageSize;
  state.page = Math.max(1, Number(params.get('page')) || 1);
}

// keep the selection in the url so a refresh shows the same month/page
function updateUrl() {
  const params = new URLSearchParams({ month: state.month, year: state.year });
  if (state.page > 1) params.set('page', state.page);
  if (state.pageSize !== DEFAULT_PAGE_SIZE) params.set('pageSize', state.pageSize);
  window.history.replaceState(null, '', `?${params}`);
}

function fillDropdowns() {
  yearSelect.innerHTML = '';
  for (let year = currentYear; year > currentYear - YEARS_TO_SHOW; year--) {
    yearSelect.add(new Option(year, year, false, year === state.year));
  }

  monthSelect.innerHTML = '';
  for (let month = 1; month <= 12; month++) {
    const option = new Option(monthName(month), month, false, month === state.month);
    option.disabled = isFutureMonth(month, state.year);
    monthSelect.add(option);
  }

  pageSizeSelect.value = state.pageSize;
}

function onMonthOrYearChange() {
  state.year = Number(yearSelect.value);
  state.month = Number(monthSelect.value);
  if (isFutureMonth(state.month, state.year)) state.month = currentMonth;
  state.page = 1;
  fillDropdowns();
  loadPayroll();
}

// ---------- loading ----------

// Shows the saved payroll if it was already run, otherwise shows a preview.
async function loadPayroll() {
  // cancel the previous request if user changes month quickly
  if (state.controller) state.controller.abort();
  const controller = new AbortController();
  state.controller = controller;

  updateUrl();
  hideAlert();
  showLoading();

  try {
    const result = await api.getPayrollRun(state.month, state.year, state.page, state.pageSize, controller.signal);

    if (result.items.length === 0 && state.page > 1) {
      state.page = result.pagination.totalPages;
      return loadPayroll();
    }
    showFinalisedPayroll(result);
  } catch (err) {
    if (controller.signal.aborted) return;

    if (err instanceof ApiError && err.status === 404) {
      await loadPreview(controller);
    } else {
      showLoadError(err);
    }
  } finally {
    if (state.controller === controller) resultsBody.setAttribute('aria-busy', 'false');
  }
}

async function loadPreview(controller) {
  try {
    const preview = await api.getPreview(state.month, state.year, controller.signal);
    showPreview(preview);
  } catch (err) {
    if (controller.signal.aborted) return;
    // someone ran it in the meantime
    if (err instanceof ApiError && err.status === 409) return loadPayroll();
    showLoadError(err);
  }
}

function showLoading() {
  resultsBody.setAttribute('aria-busy', 'true');
  resultsTitle.textContent = `Salary register · ${periodLabel(state.month, state.year)}`;
  statusBadge.hidden = true;
  resultsNote.hidden = true;
  missingBox.hidden = true;
  runButton.hidden = true;
  paginationNav.hidden = true;
  statsSection.hidden = false;
  statsSection.classList.add('is-loading');

  const row = `<tr>${'<td><span class="skeleton"></span></td>'.repeat(8)}</tr>`;
  resultsBody.innerHTML = `
    <div class="table-wrap">
      <table class="table"><caption class="sr-only">Loading payroll</caption>
        <tbody>${row.repeat(5)}</tbody>
      </table>
    </div>`;
}

// ---------- rendering ----------

function showTotals(totals) {
  statsSection.classList.remove('is-loading');
  statsSection.hidden = false;
  $('stat-employees').textContent = totals.employeeCount;
  $('stat-gross').textContent = formatMoney(totals.totalGrossPay);
  $('stat-pf').textContent = formatMoney(totals.totalPFDeduction);
  $('stat-pt').textContent = formatMoney(totals.totalProfessionalTax);
  $('stat-net').textContent = formatMoney(totals.totalNetPay);
}

function setBadge(text, type) {
  statusBadge.textContent = text;
  statusBadge.className = `badge badge--${type}`;
  statusBadge.hidden = false;
}

function setNote(text) {
  resultsNote.textContent = text;
  resultsNote.hidden = !text;
}

function showFinalisedPayroll({ run, items, pagination }) {
  state.preview = null;
  showTotals(run);
  setBadge('Finalised', 'success');
  setNote(`Run #${run.payrollRunId} · Finalised on ${formatDateTime(run.finalisedAt)}`);
  runButton.hidden = true;
  missingBox.hidden = true;

  resultsBody.innerHTML = buildTable(items, run.payrollRunId, run);
  showPagination(pagination);
}

function showPreview(preview) {
  state.preview = preview;
  paginationNav.hidden = true;

  if (preview.items.length === 0 && preview.missingAttendance.length === 0) {
    statsSection.hidden = true;
    statusBadge.hidden = true;
    missingBox.hidden = true;
    runButton.hidden = true;
    setNote('');
    resultsBody.innerHTML = emptyState('No employees to pay',
      `No employee was working in ${periodLabel(preview.month, preview.year)}.`);
    return;
  }

  showTotals(preview);
  setBadge('Draft · not saved', 'warning');
  setNote('Calculated from the attendance entered so far. Nothing is saved until the payroll is run.');
  showMissingAttendance(preview.missingAttendance);

  runButton.hidden = false;
  runButton.disabled = !preview.canRun || state.running;
  runButton.title = preview.canRun ? '' : 'Enter the missing attendance first';

  resultsBody.innerHTML = preview.items.length
    ? buildTable(preview.items, null, preview)
    : emptyState('No attendance entered yet', 'Enter attendance for this month to see the payroll.');
}

function showMissingAttendance(employees) {
  if (!employees.length) {
    missingBox.hidden = true;
    return;
  }

  const list = employees
    .map((e) => `<li>${escapeHtml(e.employeeCode)} · ${escapeHtml(e.name)} <span class="muted">(${escapeHtml(e.department)})</span></li>`)
    .join('');

  missingBox.innerHTML = `
    <strong>Attendance missing for ${employees.length} employee${employees.length > 1 ? 's' : ''}.</strong>
    Payroll can't be run until it is entered.
    <ul>${list}</ul>`;
  missingBox.hidden = false;
}

// runId = null for preview (no payslip links yet)
// totals are for the whole run, not only the rows on this page
function buildTable(items, runId, totals) {
  const totalLabel = `Total (${totals.employeeCount} employee${totals.employeeCount > 1 ? 's' : ''})`;
  const rows = items.map((item) => `
    <tr>
      <th scope="row">
        <span class="emp__name">${escapeHtml(item.name)}</span>
        <span class="emp__meta">${escapeHtml(item.employeeCode)} · ${escapeHtml(item.department)}</span>
      </th>
      <td class="num">${formatMoney(item.basicSalary)}</td>
      <td class="num">${item.workingDays}</td>
      <td class="num ${item.daysPresent === 0 ? 'is-zero' : ''}">${item.daysPresent}</td>
      <td class="num">${formatMoney(item.grossPay)}</td>
      <td class="num">${formatMoney(item.pfDeduction)}</td>
      <td class="num">${formatMoney(item.professionalTax)}</td>
      <td class="num strong">${formatMoney(item.netPay)}</td>
      ${runId ? `<td class="actions">
        <a class="link" href="payslip.html?runId=${runId}&employeeId=${item.employeeId}" target="_blank" rel="noopener">
          Payslip<span class="sr-only"> of ${escapeHtml(item.name)}</span>
        </a>
      </td>` : ''}
    </tr>`).join('');

  return `
    <div class="table-wrap">
      <table class="table">
        <caption class="sr-only">Payroll for ${periodLabel(state.month, state.year)}</caption>
        <thead>
          <tr>
            <th scope="col">Employee</th>
            <th scope="col" class="num">Basic salary</th>
            <th scope="col" class="num">Working days</th>
            <th scope="col" class="num">Days present</th>
            <th scope="col" class="num">Gross pay</th>
            <th scope="col" class="num">PF (12%)</th>
            <th scope="col" class="num">Prof. tax</th>
            <th scope="col" class="num">Net pay</th>
            ${runId ? '<th scope="col"><span class="sr-only">Payslip</span></th>' : ''}
          </tr>
        </thead>
        <tbody>${rows}</tbody>
        <tfoot>
          <tr>
            <th scope="row">${totalLabel}</th>
            <td colspan="3"></td>
            <td class="num">${formatMoney(totals.totalGrossPay)}</td>
            <td class="num">${formatMoney(totals.totalPFDeduction)}</td>
            <td class="num">${formatMoney(totals.totalProfessionalTax)}</td>
            <td class="num">${formatMoney(totals.totalNetPay)}</td>
            ${runId ? '<td></td>' : ''}
          </tr>
        </tfoot>
      </table>
    </div>`;
}

function showPagination({ page, pageSize, totalCount, totalPages }) {
  // no need for paging if everything fits in the smallest page size
  paginationNav.hidden = totalCount <= PAGE_SIZES[0];

  const from = (page - 1) * pageSize + 1;
  const to = Math.min(page * pageSize, totalCount);
  pageInfo.textContent = `${from}–${to} of ${totalCount}`;
  prevButton.disabled = page <= 1;
  nextButton.disabled = page >= totalPages;
}

function emptyState(title, text) {
  return `
    <div class="empty">
      <p class="empty__title">${escapeHtml(title)}</p>
      <p class="muted">${escapeHtml(text)}</p>
    </div>`;
}

function showLoadError(err) {
  statsSection.hidden = true;
  statusBadge.hidden = true;
  missingBox.hidden = true;
  runButton.hidden = true;
  paginationNav.hidden = true;
  setNote('');

  // 400 = the month itself is not valid (e.g. future month), retry won't help
  if (err instanceof ApiError && err.status === 400) {
    resultsBody.innerHTML = emptyState('Nothing to show for this month', err.userMessage);
    return;
  }

  const message = err instanceof ApiError ? err.userMessage : 'Something went wrong while loading the payroll.';
  resultsBody.innerHTML = `
    <div class="empty empty--error">
      <p class="empty__title">Couldn't load the payroll</p>
      <p class="muted">${escapeHtml(message)}</p>
      <button type="button" class="btn btn--ghost" id="retry-button">Try again</button>
    </div>`;
  $('retry-button').addEventListener('click', loadPayroll);
}

// ---------- run payroll ----------

function askForConfirmation(preview) {
  confirmText.textContent =
    `Payroll for ${periodLabel(preview.month, preview.year)} will be saved for ${preview.employeeCount} ` +
    `employee${preview.employeeCount > 1 ? 's' : ''} with a total net pay of ${formatMoney(preview.totalNetPay)}.`;

  confirmDialog.returnValue = '';
  confirmDialog.showModal();

  return new Promise((resolve) => {
    confirmDialog.addEventListener('close', () => resolve(confirmDialog.returnValue === 'confirm'), { once: true });
  });
}

function setRunning(running) {
  state.running = running;
  runButton.disabled = running || !state.preview?.canRun;
  runButton.classList.toggle('is-busy', running);
  runButton.textContent = running ? 'Running payroll…' : 'Run payroll';
  monthSelect.disabled = running;
  yearSelect.disabled = running;
}

async function runPayroll() {
  const preview = state.preview;
  if (state.running || !preview?.canRun) return; // stops double clicks

  const confirmed = await askForConfirmation(preview);
  if (!confirmed) return;

  const period = periodLabel(preview.month, preview.year);
  let error = null;

  setRunning(true);
  try {
    const result = await api.runPayroll(preview.month, preview.year);
    showToast(`Payroll for ${period} is finalised for ${result.run.employeeCount} employees.`);
  } catch (err) {
    error = err;
  } finally {
    setRunning(false);
  }

  // reload in every case - after a network error this shows if the run was actually saved
  state.page = 1;
  await loadPayroll();

  if (error) showRunError(error, period);
}

function showRunError(err, period) {
  if (!(err instanceof ApiError)) {
    showAlert('error', "Payroll wasn't run", 'Something went wrong. Please try again.');
  } else if (err.status === 409) {
    showAlert('info', 'Already run', `Payroll for ${period} was already run by someone else. Showing the saved payroll.`);
  } else if (err.status === 422) {
    showAlert('error', err.problem.title || "Payroll can't be run", err.userMessage, err.problem.employees);
  } else if (err.status === 0) {
    showAlert('error', 'Connection problem', `${err.userMessage} The page below shows whether the payroll was saved.`);
  } else {
    showAlert('error', "Payroll wasn't run", err.userMessage);
  }
}

// ---------- alert + toast ----------

function showAlert(type, title, message, items = []) {
  const list = items?.length ? `<ul>${items.map((i) => `<li>${escapeHtml(i)}</li>`).join('')}</ul>` : '';
  alertBox.className = `alert alert--${type}`;
  alertBox.innerHTML = `<strong>${escapeHtml(title)}</strong> <span>${escapeHtml(message)}</span>${list}`;
  alertBox.hidden = false;
}

function hideAlert() {
  alertBox.hidden = true;
}

let toastTimer;
function showToast(message) {
  toast.textContent = message;
  toast.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { toast.hidden = true; }, 5000);
}

// ---------- events ----------

monthSelect.addEventListener('change', onMonthOrYearChange);
yearSelect.addEventListener('change', onMonthOrYearChange);
runButton.addEventListener('click', runPayroll);

prevButton.addEventListener('click', () => {
  state.page--;
  loadPayroll();
});

nextButton.addEventListener('click', () => {
  state.page++;
  loadPayroll();
});

pageSizeSelect.addEventListener('change', () => {
  state.pageSize = Number(pageSizeSelect.value);
  state.page = 1;
  loadPayroll();
});

$('today-label').textContent = new Intl.DateTimeFormat('en-IN', { dateStyle: 'full' }).format(today);

readStateFromUrl();
fillDropdowns();
loadPayroll();

import { api, ApiError } from './api.js';
import { COMPANY } from './config.js';
import { escapeHtml, formatDateTime, formatMoney, periodLabel, rupeesInWords } from './format.js';

const container = document.getElementById('payslip');
const printButton = document.getElementById('print-button');
const backLink = document.getElementById('back-link');

const params = new URLSearchParams(window.location.search);
const runId = Number(params.get('runId'));
const employeeId = Number(params.get('employeeId'));

function renderPayslip(slip) {
  const period = periodLabel(slip.month, slip.year);
  const lossOfPayDays = slip.workingDays - slip.daysPresent;
  const totalDeductions = slip.pfDeduction + slip.professionalTax;
  const payslipNo = `PS/${slip.year}/${String(slip.month).padStart(2, '0')}/${slip.payrollRunId}-${slip.employeeCode}`;

  document.title = `Payslip · ${slip.name} · ${period}`;
  backLink.href = `index.html?month=${slip.month}&year=${slip.year}`;

  container.innerHTML = `
    <article class="slip">
      <header class="slip-head">
        <div class="slip-head__company">${escapeHtml(COMPANY.name)}</div>
        ${COMPANY.address ? `<div class="slip-head__address">${escapeHtml(COMPANY.address)}</div>` : ''}
        <h1 class="slip-head__title">Payslip for the month of ${escapeHtml(period)}</h1>
      </header>

      <table class="slip-table slip-table--details">
        <caption class="sr-only">Employee details</caption>
        <tbody>
          <tr>
            <th scope="row">Employee name</th><td>${escapeHtml(slip.name)}</td>
            <th scope="row">Employee code</th><td>${escapeHtml(slip.employeeCode)}</td>
          </tr>
          <tr>
            <th scope="row">Department</th><td>${escapeHtml(slip.department)}</td>
            <th scope="row">Payslip no.</th><td>${escapeHtml(payslipNo)}</td>
          </tr>
          <tr>
            <th scope="row">Basic salary</th><td>${formatMoney(slip.basicSalary)}</td>
            <th scope="row">Working days</th><td>${slip.workingDays}</td>
          </tr>
          <tr>
            <th scope="row">Days present</th><td>${slip.daysPresent}</td>
            <th scope="row">Loss of pay days</th><td>${lossOfPayDays}</td>
          </tr>
        </tbody>
      </table>

      <table class="slip-table slip-table--pay">
        <caption class="sr-only">Earnings and deductions</caption>
        <thead>
          <tr>
            <th scope="col">Earnings</th><th scope="col" class="num">Amount</th>
            <th scope="col">Deductions</th><th scope="col" class="num">Amount</th>
          </tr>
        </thead>
        <tbody>
          <tr>
            <th scope="row">Basic (earned)</th><td class="num">${formatMoney(slip.grossPay)}</td>
            <th scope="row">Provident fund (12%)</th><td class="num">${formatMoney(slip.pfDeduction)}</td>
          </tr>
          <tr>
            <td></td><td></td>
            <th scope="row">Professional tax</th><td class="num">${formatMoney(slip.professionalTax)}</td>
          </tr>
        </tbody>
        <tfoot>
          <tr>
            <th scope="row">Gross earnings</th><td class="num">${formatMoney(slip.grossPay)}</td>
            <th scope="row">Total deductions</th><td class="num">${formatMoney(totalDeductions)}</td>
          </tr>
        </tfoot>
      </table>

      <div class="slip-net">
        <div class="slip-net__row"><span>Net pay</span><span>${formatMoney(slip.netPay)}</span></div>
        <div class="slip-net__words">Amount in words: ${escapeHtml(rupeesInWords(slip.netPay))}</div>
      </div>

      <footer class="slip-foot">
        <span>This is a computer-generated payslip and does not require a signature.</span>
        <span>Finalised on ${escapeHtml(formatDateTime(slip.finalisedAt))}</span>
      </footer>
    </article>`;

  printButton.disabled = false;
}

function renderError(title, message) {
  container.innerHTML = `
    <div class="panel empty empty--error">
      <p class="empty__title">${escapeHtml(title)}</p>
      <p class="muted">${escapeHtml(message)}</p>
      <a class="btn btn--secondary" href="index.html">Back to payroll</a>
    </div>`;
}

async function loadPayslip() {
  if (!Number.isInteger(runId) || runId < 1 || !Number.isInteger(employeeId) || employeeId < 1) {
    renderError('Payslip not found', 'This link is not complete. Please open the payslip from the payroll page.');
    container.setAttribute('aria-busy', 'false');
    return;
  }

  try {
    const slip = await api.getPayslip(runId, employeeId);
    renderPayslip(slip);
  } catch (err) {
    if (err instanceof ApiError && err.status === 404) {
      renderError('Payslip not found', 'There is no payslip for this employee in this payroll run.');
    } else {
      renderError("Couldn't load the payslip", err instanceof ApiError ? err.userMessage : 'Something went wrong. Please try again.');
    }
  } finally {
    container.setAttribute('aria-busy', 'false');
  }
}

printButton.addEventListener('click', () => window.print());
loadPayslip();

using Microsoft.AspNetCore.Mvc;
using Payroll.Models.Dtos;
using Payroll.Models.Entities;
using Payroll.Services.Interfaces;

namespace Payroll.Api.Controllers;

// Business rule errors (400/409/422) are thrown from the service layer
// and converted to responses in GlobalExceptionHandler.
[ApiController]
[Route("api/payroll")]
public class PayrollController(IPayrollService payrollService, ILogger<PayrollController> logger) : ControllerBase
{
    // POST api/payroll/run   body: { "month": 12, "year": 2026 }
    [HttpPost("run")]
    [ProducesResponseType(typeof(PayrollRunResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RunPayroll([FromBody] RunPayrollRequest request)
    {
        // month and year are already validated by [ApiController] using the attributes on the request
        var result = await payrollService.RunPayrollAsync(request.Month!.Value, request.Year!.Value);

        logger.LogInformation("Payroll run {RunId} done for {Month}/{Year}, {Count} employees",
            result.Run.PayrollRunId, result.Run.Month, result.Run.Year, result.Run.EmployeeCount);

        return CreatedAtAction(nameof(GetPayrollRun), new { month = result.Run.Month, year = result.Run.Year }, result);
    }

    // GET api/payroll/12/2026?page=1&pageSize=50
    [HttpGet("{month:int}/{year:int}")]
    [ProducesResponseType(typeof(PayrollRunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPayrollRun(int month, int year, int page = 1, int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var result = await payrollService.GetPayrollRunAsync(month, year, page, pageSize, cancellationToken);

        if (result == null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Payroll not found",
                detail: $"Payroll has not been run for {month:00}/{year}.");

        return Ok(result);
    }

    // GET api/payroll/1/slip/5
    [HttpGet("{runId:int}/slip/{employeeId:int}")]
    [ProducesResponseType(typeof(Payslip), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPayslip(int runId, int employeeId, CancellationToken cancellationToken)
    {
        var payslip = await payrollService.GetPayslipAsync(runId, employeeId, cancellationToken);

        if (payslip == null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Payslip not found",
                detail: $"No payslip found for employee {employeeId} in payroll run {runId}.");

        return Ok(payslip);
    }

    // GET api/payroll/12/2026/preview  - extra endpoint used by the UI before running payroll
    [HttpGet("{month:int}/{year:int}/preview")]
    [ProducesResponseType(typeof(PayrollPreviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GetPreview(int month, int year, CancellationToken cancellationToken)
    {
        var preview = await payrollService.GetPreviewAsync(month, year, cancellationToken);
        return Ok(preview);
    }
}

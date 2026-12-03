using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Payroll.Models.Exceptions;

namespace Payroll.Api.Middleware;

// Converts exceptions to ProblemDetails responses.
// Unknown errors return a generic 500 so no SQL/stack details reach the client.
public class GlobalExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // client closed the request, nothing to send back
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
            return true;

        var problem = exception switch
        {
            PayrollValidationException => CreateProblem(StatusCodes.Status400BadRequest, "Invalid request", exception.Message),
            PayrollAlreadyExistsException => CreateProblem(StatusCodes.Status409Conflict, "Payroll already run", exception.Message),
            MissingAttendanceException => CreateProblem(StatusCodes.Status422UnprocessableEntity, "Attendance missing", exception.Message),
            NoEmployeesException => CreateProblem(StatusCodes.Status422UnprocessableEntity, "No employees to pay", exception.Message),
            _ => null
        };

        if (problem == null)
        {
            logger.LogError(exception, "Unhandled error on {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
            problem = CreateProblem(StatusCodes.Status500InternalServerError, "Something went wrong",
                "An unexpected error occurred. Please try again.");
        }

        if (exception is MissingAttendanceException { Employees.Count: > 0 } missingAttendance)
            problem.Extensions["employees"] = missingAttendance.Employees;

        httpContext.Response.StatusCode = problem.Status!.Value;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    private static ProblemDetails CreateProblem(int status, string title, string detail) =>
        new() { Status = status, Title = title, Detail = detail };
}

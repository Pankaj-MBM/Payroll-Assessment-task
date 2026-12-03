namespace Payroll.Models.Exceptions;

// Business rule errors. GlobalExceptionHandler in the API maps them to status codes.

public class PayrollValidationException(string message) : Exception(message);

public class PayrollAlreadyExistsException(int month, int year)
    : Exception($"Payroll for {month:00}/{year} has already been run and finalised.");

public class MissingAttendanceException(string message, IReadOnlyList<string> employees) : Exception(message)
{
    public IReadOnlyList<string> Employees { get; } = employees;
}

public class NoEmployeesException(int month, int year)
    : Exception($"No employees were working in {month:00}/{year}.");

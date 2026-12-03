# Payroll Run Module

Assessment submission for the Full Stack Developer (.NET / SQL Server) role.

The idea is simple: HR picks a month, sees what everyone will get paid, and runs the payroll. After that the run is locked. Nobody can edit or delete it, not even from SSMS. Each employee gets a payslip that can be printed or saved as a PDF.

Stack I used:

- ASP.NET Core Web API (.NET 10) with Dapper
- SQL Server LocalDB. All reads and writes go through stored procedures
- Plain HTML / CSS / JS for the frontend (no framework, no npm packages)
- xUnit for tests

## Screenshots

**Preview before running.** The numbers are calculated from attendance, but nothing is saved yet.

![Payroll preview for December, before running](docs/screenshots/01-payroll-preview.png)

**Confirm step.** HR has to confirm once more, because a finalised run can't be undone.

![Confirm payroll run dialog](docs/screenshots/02-confirm-run.png)

**After running.** The run is locked and every row gets a Payslip link.

![Finalised payroll with payslip links](docs/screenshots/03-payroll-finalised.png)

**Payslip.** A4 layout, ready for Print / Save as PDF.

![Payslip for Ravi Sharma](docs/screenshots/04-payslip.png)

**Missing attendance.** One employee has no attendance for November, so the Run button is disabled and the page says who is missing.

![November blocked because of missing attendance](docs/screenshots/05-missing-attendance.png)

**Swagger and mobile view**

<p>
  <img src="docs/screenshots/06-swagger.png" alt="Swagger UI with all five endpoints" width="62%">
  &nbsp;
  <img src="docs/screenshots/07-mobile.png" alt="Payroll page on a phone" width="30%">
</p>

## Folder structure

```
PayrollRun/
├── database/            SQL scripts, run in the order of the file number
├── docs/screenshots/    the images used in this README
├── backend/
│   ├── src/
│   │   ├── Payroll.Api        controllers, global error handler, Program.cs
│   │   ├── Payroll.Services   business rules + validation (PayrollCalculator is here)
│   │   ├── Payroll.Data       repositories, Dapper calls to the stored procedures
│   │   └── Payroll.Models     entities, DTOs, custom exceptions
│   └── tests/Payroll.Tests    unit tests + integration tests
└── frontend/
    ├── server.js        tiny static file server
    └── public/          index.html (payroll page), payslip.html, css, js
```

I kept the same layering as the diagram in the brief: UI → API controller → service → repository → stored procedure → SQL Server. Controllers only deal with HTTP. All the rules live in the service layer.

## 1. Running it locally

You need:
- .NET 10 SDK
- SQL Server LocalDB (it comes with Visual Studio). SQL Express or a normal SQL Server instance works too, you just need to change the connection string.
- Node.js, only to serve the frontend. VS Code Live Server on port 5500 also works.

**API**

```bash
cd backend/src/Payroll.Api
dotnet run
```

It starts on http://localhost:5083. On the first run it creates the `PayrollDb` database and runs the schema, procedures and seed scripts, so you don't have to set anything up by hand. To check it's up, open http://localhost:5083/api/employees, or use Swagger at http://localhost:5083/swagger (only in Development; Visual Studio opens it on F5).

**Frontend** (in another terminal)

```bash
cd frontend
npm start
```

Then open http://localhost:5500.

**Trying it out**

1. The current month is selected by default. What you see first is a preview. Nothing is saved yet.
2. Click **Run payroll** and confirm. The run is saved and the page shows it as Finalised.
3. Click **Payslip** on any row to open the printable payslip.
4. Switch to last month. The Run button is disabled and the page lists who has no attendance. One employee has no attendance last month on purpose (see the seed data below).

**Tests**

```bash
cd backend
dotnet test                                    # everything, needs LocalDB
dotnet test --filter "Category!=Integration"   # unit tests only, no DB needed
```

The integration tests create their own `PayrollDb_Tests` database from the same scripts and drop it when they finish, so they don't touch your data.

## 2. Database setup

The connection string is in `backend/src/Payroll.Api/appsettings.json`:

```
Server=(localdb)\MSSQLLocalDB;Database=PayrollDb;Integrated Security=true;TrustServerCertificate=true;Connect Timeout=30
```

If you use a SQL login instead, it looks like this:

```
Server=localhost;Database=PayrollDb;User Id=<user>;Password=<password>;TrustServerCertificate=true
```

Please don't put the password in appsettings.json. Pass it through the `ConnectionStrings__PayrollDb` environment variable or `dotnet user-secrets` instead.

There are no EF migrations, only plain SQL scripts in `/database`. In Development the API runs them on startup (`Database:InitializeOnStartup` in `appsettings.Development.json`). They are written so they can be run again without breaking anything: they only create or insert what is missing.

To set up the DB manually instead (sqlcmd, or open the files in SSMS):

```bash
sqlcmd -S "(localdb)\MSSQLLocalDB" -i database/00_create_database.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -d PayrollDb -i database/01_schema.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -d PayrollDb -i database/02_stored_procedures.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -d PayrollDb -i database/03_seed.sql
```

A finalised run can't be deleted, which is the whole point. So if you want to start over with clean data, drop the database and start the API again:

```sql
ALTER DATABASE PayrollDb SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
DROP DATABASE PayrollDb;
```

### Tables

- **Departments**: just an id and a unique name.
- **Employees**: unique employee code, FK to department, basic salary (must be > 0), joining date and an optional leaving date.
- **Attendance**: one row per employee per month (unique key on employee + year + month). It has a check that days present is between 0 and working days.
- **PayrollRuns**: one row per month (unique on year + month) with the totals.
- **PayrollRunItems**: one row per employee per run. I also copy the employee's name, code, department and basic salary into this table. That way an old payslip stays the same even if the employee's details change later.

Indexes: on the FK columns, on `Attendance (Year, Month)` because the payroll reads a whole month at once, and a unique key on `PayrollRunItems (PayrollRunId, EmployeeId)` for paging and the payslip lookup.

The "can't edit after finalising" rule is enforced in the database with INSTEAD OF UPDATE / DELETE triggers, not only in the API.

### Seed data

2 departments (Engineering, Finance) and 8 employees, with attendance for this month and last month. I added a few rows on purpose to test edge cases:

| Employee | Why it's there |
|---|---|
| E001 Ravi Sharma | Same numbers as the example in the brief (30,000 basic, 24 of 26 days), so net should be 23,892 |
| E003 Arjun Mehta | 0 days present this month |
| E006 Kavya Reddy | No attendance last month, so last month's run gets blocked |
| E007 Rahul Verma | Left at the end of last month, so he isn't paid this month |
| E008 Ananya Iyer | Joined this month, so she isn't in last month's payroll |

## API

| Method | URL | What it returns |
|---|---|---|
| GET | `/api/employees` | 200, list of employees |
| POST | `/api/payroll/run` body `{ "month": 12, "year": 2026 }` | 201 with the run summary + lines. 400 for a bad or future month, 409 if that month was already run, 422 if attendance is missing |
| GET | `/api/payroll/{month}/{year}?page=1&pageSize=50` | 200 with the run, lines and paging info, 404 if not run yet |
| GET | `/api/payroll/{runId}/slip/{employeeId}` | 200 with the payslip, or 404 |
| GET | `/api/payroll/{month}/{year}/preview` | extra one I added: same calculation, nothing saved. The UI uses it |

Every line has `employeeId, name, basicSalary, workingDays, daysPresent, grossPay, pfDeduction, professionalTax, netPay`, plus `employeeCode` and `department`. Errors come back as ProblemDetails. To try the endpoints you can use Swagger UI (`/swagger`), or `Payroll.Api.http`, which has ready-made requests for VS / Rider / the VS Code REST client.

I did all four bonus items: 409 on a duplicate run, unit tests for the net pay logic, pagination on GET payroll, and the printable payslip.

## 3. Assumptions

Things the brief didn't cover, and what I decided:

- **Rounding**: amounts are rounded to the nearest rupee. The example shows a gross of 27,692 (exact value 27,692.31) and net is calculated from that rounded gross, so I did the same.
- **0 days present**: if you apply the formula as-is, net pay comes to 0 − 3,600 − 200 = −3,800. A negative salary didn't make sense to me, so deductions are capped at the gross (PF first, then PT). Net never goes below 0, and Gross − PF − PT = Net still holds on every row.
- **Missing attendance**: I block the run (422) and list the employees without attendance. Since a run can't be changed later, treating missing attendance as 0 days would mean that person gets 0 for that month permanently. Blocking seemed safer.
- **Finalising**: there's no separate finalise step in the brief, so running the payroll also finalises it. To let HR check the numbers first, I added the preview endpoint.
- **Working days** are stored on each attendance row (per employee, per month), not once for the whole month. This covers someone who joins mid-month. The seed uses 26 for everyone, like the example.
- **Who gets paid**: anyone whose joining and leaving dates overlap that month.
- **Current month** can be run (the seed data is for the current month). Future months can't.
- **Days present** are whole days. No half days.
- **Calculation is in both SQL and C#**: the brief wants `usp_RunPayroll` to calculate and save, so the real calculation happens in SQL inside one transaction. The C# `PayrollCalculator` has the same formula, and the preview and unit tests use it. There's an integration test that runs the procedure and compares every row with the C# result, so the two can't drift apart without a failing test.
- **Two people running the same month at once**: the procedure takes an `UPDLOCK, HOLDLOCK` on that month and there's a unique key on year + month, so only one run is saved and the other gets a 409. There's a test that fires 5 runs in parallel to check this.
- **.NET 10** instead of 6, because .NET 6 is out of support and the brief says 6+.
- **Plain JS instead of jQuery**: the brief allows HTML/JS, and `fetch` covers everything I needed. The frontend runs on its own port, so CORS is enabled for `localhost:5500`.
- No login, since it wasn't part of the task.

## 4. Not done / what I'd add next

- Login and roles (only HR admin should run payroll), and recording who ran it.
- Screens to add employees and enter attendance. Right now that's only possible through SQL. A CSV import for attendance would help a lot too.
- PF and PT settings in a table instead of fixed values. Real PF has a ₹15,000 wage ceiling, and professional tax differs from state to state.
- A proper way to fix mistakes after finalising, like an adjustment or arrears run, instead of editing the old one.
- Excel/CSV export, printing all payslips in one go, and emailing them.
- API-level tests with `WebApplicationFactory`, a CI pipeline, and a Docker Compose file with SQL Server so LocalDB isn't required.
- Half days and leave types.

# 10Pearls Shine Task Management Tool

Cohort 10 - .NET Fullstack assignment for Tabish Khalil.

ASP.NET Core (.NET 10) API and React frontend built with Vite and JavaScript.

Backend: SQL Server, EF Core 10, ASP.NET Core Identity, JWT bearer authentication, and Serilog. Frontend: React, Vite, React Router, and plain CSS. Tests: xUnit and Coverlet.

## Prerequisites

- .NET 10 SDK
- SQL Server Express with the SQLEXPRESS instance running
- Node.js 22.12+ and npm
- Git

## Run locally

Run each application in a separate terminal from the repository root.

### Backend

```sh
cd backend
dotnet run --launch-profile http
```

API: http://localhost:5223

Configure the authentication variables below in the same terminal before starting the backend. Apply the database migration first.

`GET /api/health` returns `{"status":"Healthy"}`.

### Database

The development configuration uses Windows authentication with `localhost\SQLEXPRESS` and database `TaskManagementDb`. Your Windows account needs permission to create and update this database.

Set the authentication environment variables below before running EF commands. From the repository root, restore the EF tool and apply the included migration:

```sh
dotnet tool restore
dotnet ef database update --project backend -- --environment Development
```

After changing models, create and apply a new migration:

```sh
dotnet ef migrations add MigrationName --project backend -- --environment Development
dotnet ef database update --project backend -- --environment Development
```

For other environments, set `ConnectionStrings__DefaultConnection` through an environment variable. Keep credentials out of tracked files. `TrustServerCertificate=True` is for local development only.

Users and tasks have soft-delete filters. Set `IsDeleted` to `true` to hide a record; do not physically delete it. Task user references are optional so deleted users do not hide active tasks, and user-to-task relationships do not cascade deletions.

The unique email index includes soft-deleted accounts and excludes null emails. Check existing non-null normalized emails for duplicates before applying `MakeEmailIndexUnique`. Resolve any conflicts explicitly; the migration does not delete or merge accounts.

### Authentication

In PowerShell, set these variables before running the backend:

```powershell
$env:Admin__UserName = Read-Host 'Admin username'
$env:Admin__Email = Read-Host 'Admin email'
$env:Admin__Password = [System.Net.NetworkCredential]::new('', (Read-Host 'Admin password' -AsSecureString)).Password
$keyBytes = New-Object byte[] 32
$random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$random.GetBytes($keyBytes)
$random.Dispose()
$env:Jwt__SigningKey = [Convert]::ToBase64String($keyBytes)
Remove-Variable keyBytes, random
```

Keep the signing key in a secure environment variable store for reuse between restarts. Changing it invalidates existing tokens. Do not print or commit credentials or tokens.

`Jwt:Issuer`, `Jwt:Audience`, and `Jwt:ExpirationMinutes` are in `backend/appsettings.json`. Override them with `Jwt__Issuer`, `Jwt__Audience`, and `Jwt__ExpirationMinutes` environment variables if needed. Expiration must be 1–1440 minutes. The signing secret must be at least 32 bytes; use a randomly generated value.

Startup creates the `Admin` and `User` roles and the configured admin if missing. Existing admins are reused; their passwords are not reset. A conflicting regular or deleted account stops setup. Identity requires passwords with at least six characters, including uppercase, lowercase, a digit, and a symbol. Use a strong, unique password. Failed logins count toward Identity's default lockout (five attempts, five minutes).

Test registration, login, and profile without displaying the password or token:

```powershell
$baseUrl = 'http://localhost:5223/api/auth'
$username = Read-Host 'Username'
$email = Read-Host 'Email'
$password = [System.Net.NetworkCredential]::new('', (Read-Host 'Password' -AsSecureString)).Password
$registration = @{ userName = $username; email = $email; password = $password } | ConvertTo-Json
Invoke-RestMethod "$baseUrl/register" -Method Post -ContentType 'application/json' -Body $registration
$login = @{ userName = $username; password = $password } | ConvertTo-Json
$session = Invoke-RestMethod "$baseUrl/login" -Method Post -ContentType 'application/json' -Body $login
Invoke-RestMethod "$baseUrl/profile" -Headers @{ Authorization = "Bearer $($session.token)" }
Remove-Variable password, registration, login
```

Admin login uses the same login endpoint with the configured admin username and password. Registration accepts only username, email, and password and always assigns `User`. Invalid requests return 400, duplicate accounts 409, and invalid credentials or unauthenticated profile requests 401. Soft-deleted users cannot log in or use previously issued tokens. Use HTTPS outside local development.

### Tasks API

All task endpoints require a bearer token. Admins manage all active tasks; users manage only tasks assigned to themselves. The creator is taken from the token and cannot be changed.

| Method | Endpoint | Purpose |
| --- | --- | --- |
| GET | `/api/tasks?status=0&priority=2` | List tasks, with optional filters |
| GET | `/api/tasks/{id}` | Task details |
| POST | `/api/tasks` | Create a task |
| PUT | `/api/tasks/{id}` | Replace editable task fields |
| DELETE | `/api/tasks/{id}` | Soft delete a task |
| GET | `/api/users` | Active user IDs and usernames (Admin only) |

Status values: `0` Pending, `1` InProgress, `2` Completed. Priority values: `0` Low, `1` Medium, `2` High. Status defaults to Pending and priority to Low when omitted. List filters also accept enum names.

Title (200 characters) and assigned user ID are required. Description (2000 characters), category (100 characters), and due date are optional. Use an ISO 8601 date, such as `2026-12-31T17:00:00Z`, or `null`. PUT uses the same fields as POST; omitted optional fields are cleared. Creator ID and deletion state are not accepted in requests.

After login, keep `$session` from the authentication example and run:

```powershell
$headers = @{ Authorization = "Bearer $($session.token)" }
$profile = Invoke-RestMethod 'http://localhost:5223/api/auth/profile' -Headers $headers
$body = @{
    title = 'Review project setup'
    status = 0
    priority = 1
    assignedUserId = $profile.id
} | ConvertTo-Json
$task = Invoke-RestMethod 'http://localhost:5223/api/tasks' -Method Post -Headers $headers -ContentType 'application/json' -Body $body
Invoke-RestMethod "http://localhost:5223/api/tasks/$($task.id)" -Headers $headers
Invoke-RestMethod 'http://localhost:5223/api/tasks?status=0&priority=1' -Headers $headers
Invoke-RestMethod "http://localhost:5223/api/tasks/$($task.id)" -Method Put -Headers $headers -ContentType 'application/json' -Body $body
Invoke-RestMethod "http://localhost:5223/api/tasks/$($task.id)" -Method Delete -Headers $headers
Remove-Variable headers, session
```

For admin assignment, get an active user's ID from `/api/users` and use it as `assignedUserId`. Invalid input returns 400, forbidden assignment or user-list access 403, and missing, deleted, or another user's tasks 404. Successful creation returns 201; deletion returns 204. Deleted tasks stay in the database and disappear from normal queries.

### Logging and errors

Serilog writes to the console and `backend/logs/app-YYYYMMDD.log`. Files roll daily; the latest seven files are kept. The backend needs write access to its logs directory. Generated logs are ignored by Git.

Application events use `ILogger` and include account IDs and task IDs. Passwords, tokens, request bodies, and task text are excluded. Unexpected errors are logged once with the exception type and a trace ID; raw exception messages are excluded because they can contain sensitive values. Framework database and authentication diagnostics are suppressed for the same reason.

The built-in exception handler returns a generic HTTP 500 problem response with a trace ID for matching the log entry. Validation and authorization responses (400, 401, 403, and 404) keep their existing behavior.

### Frontend

```sh
cd frontend
cp .env.example .env
npm ci
npm run dev
```

Open http://localhost:5173. In PowerShell, use `Copy-Item .env.example .env` to copy the example configuration.

`VITE_API_URL` in `frontend/.env` is the API base URL, including `/api`. Restart Vite after changing it. Vite variables are public browser configuration; never put secrets in them. Start the backend using the database and authentication instructions above. Development CORS allows only `http://localhost:5173`; use this hostname and port for the frontend.

Sign up at `/signup`, then log in at `/login`. `/profile` shows username, email, and roles from the API. The JWT is stored in `sessionStorage` and restored through the profile endpoint after a page refresh. Logout, token expiration, and a protected request returning 401 clear the session and redirect to login. Backend authorization remains responsible for permissions.

The dashboard shows total, pending, in-progress, and completed counts from the task API. Admins see all active tasks; users see their assigned tasks. Counts reload each time you return to the dashboard, and deleted tasks are excluded. Use **View tasks** or **Create Task** to open task management.

Open `/tasks` to view tasks and filter by status or priority. Use **Create Task**, **View**, or **Edit** to manage a task. Admins can assign active users; regular users create and manage tasks assigned to themselves. Due dates use the date and time stored by the API, without a timezone conversion. Deletion asks for confirmation and uses the backend's soft-delete endpoint.

For production hosting, configure the public API URL before `npm run build` and serve `index.html` for frontend routes such as `/profile`. Use HTTPS and configure any required production origin explicitly; development CORS is disabled outside Development.

If PowerShell blocks `npm`, use `npm.cmd`.

## Tests

The xUnit suite uses real SQL Server databases. Set a separate test connection string in PowerShell:

```powershell
$env:TASKMANAGEMENT_TEST_CONNECTION = 'Server=localhost\SQLEXPRESS;Database=TaskManagementTests;Trusted_Connection=True;TrustServerCertificate=True;'
dotnet test tests/TaskManagement.Tests/TaskManagement.Tests.csproj --configuration Release
```

The database name must be exactly `TaskManagementTests`. Each integration test creates a fresh `TaskManagementTests_<guid>` database, applies the existing migrations, and deletes only that generated database during cleanup. The configured base database is never used directly. The SQL account needs permission to create and drop test databases. Missing or unsafe configuration fails the tests; there is no fallback to the application database. Authentication secrets are generated in memory for the test host. Tests run sequentially because the host temporarily overrides process environment variables and restores them after each test.

Service tests cover queries and persistence. HTTP tests cover validation and permissions enforced by controllers. No EF InMemory provider or mocking library is used. The public partial `Program` declaration exposes the existing entry point to `WebApplicationFactory` without changing application behavior.

To collect backend coverage:

```sh
dotnet test tests/TaskManagement.Tests/TaskManagement.Tests.csproj --configuration Release --collect:"XPlat Code Coverage" --results-directory TestResults
```

The Cobertura XML report is written under `TestResults`. Test results, coverage, logs, and build output are ignored by Git. If a run is interrupted, its generated test database may need manual cleanup; never point tests at the application database.

## Local SonarQube

Use SonarQube **Community Build** with one project key: `task-management`. The local .NET scanner is pinned to 12.1.0 in `dotnet-tools.json`. Analysis is blocked until the server is installed and running; scanner configuration alone does not establish a passing quality gate.

Manual Windows setup (not performed by the project):

1. Install JDK 21, for example by running `winget install --id Microsoft.OpenJDK.21 --exact` yourself. Verify the Java requirements of the Community Build version you download.
2. Download the Community Build ZIP from [SonarSource](https://www.sonarsource.com/products/sonarqube/downloads/). Extract and start it in PowerShell:

```powershell
$env:JAVA_HOME = Read-Host 'Full path to the installed JDK 21 folder'
$env:PATH = "$env:JAVA_HOME\bin;$env:PATH"
java -version
$zip = Read-Host 'Full path to the downloaded SonarQube Community Build ZIP'
$installation = Join-Path $env:LOCALAPPDATA 'SonarQube'
Expand-Archive -LiteralPath $zip -DestinationPath $installation
$server = Get-ChildItem -LiteralPath $installation -Directory -Filter 'sonarqube*' | Select-Object -First 1
& (Join-Path $server.FullName 'bin\windows-x86-64\StartSonar.bat')
```

3. Wait for the server to report that it is operational. Open `http://localhost:9000`, complete first-run sign-in and password change, and create a local project with key `task-management`. Generate a project analysis token under your account's security settings. The bundled database is for local evaluation only; do not connect SonarQube to the application database.
4. In another PowerShell terminal at the repository root, set the dedicated test connection from the Tests section and run:

```powershell
$env:SONAR_TOKEN = [System.Net.NetworkCredential]::new('', (Read-Host 'SonarQube analysis token' -AsSecureString)).Password
dotnet tool restore
& ./scripts/sonar.ps1
Remove-Item Env:SONAR_TOKEN
```

The script runs scanner begin, builds the backend and tests, generates fresh OpenCover coverage using the existing collector, submits analysis, and waits for the quality gate. It enables multi-language scanning from the repository root so frontend JavaScript/JSX is included alongside C#. xUnit code is explicitly classified as test code. Generated outputs, dependencies, migrations, logs, and reports are excluded from source analysis. No handwritten application code is excluded. No frontend coverage is supplied: backend coverage is not overall application coverage.

After a successful upload, verify in SonarQube's **Code** view that `backend` C# and `frontend/src` JavaScript/JSX files appear and that tests are classified correctly. Check scanner output for OpenCover parsing and C# coverage import, then inspect covered backend lines in the UI. Review vulnerabilities, hotspots, bugs, duplication, and maintainability findings, and record the actual quality gate result. Do not weaken the gate or mark findings safe without reviewing them.

Scanner arguments receive the token from the environment; never echo it, paste it into documentation, or commit scanner output. A failed build/test stops submission. Fix that failure and start a fresh run. Scanner output is ignored by Git.

Official guidance: [Windows ZIP installation](https://docs.sonarsource.com/sonarqube-community-build/server-installation/from-zip-file/basic-installation), [host requirements](https://docs.sonarsource.com/sonarqube-community-build/server-installation/server-host-requirements), and [multi-language .NET scanning](https://docs.sonarsource.com/sonarqube-community-build/analyzing-source-code/scanners/dotnet/configuring).

## Build and lint

From the repository root:

```sh
dotnet build backend/TaskManagement.Api.csproj --configuration Release
cd frontend
npm run lint
npm run build
```

# 10Pearls Shine Task Management Tool

Cohort 10 - .NET Fullstack assignment for Tabish Khalil.

ASP.NET Core (.NET 10) API and React frontend built with Vite and JavaScript.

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
Remove-Variable password, registration, login, session
```

Admin login uses the same login endpoint with the configured admin username and password. Registration accepts only username, email, and password and always assigns `User`. Invalid requests return 400, duplicate accounts 409, and invalid credentials or unauthenticated profile requests 401. Soft-deleted users cannot log in or use previously issued tokens. Use HTTPS outside local development.

### Frontend

```sh
cd frontend
npm ci
npm run dev
```

Open the URL printed by Vite, usually http://localhost:5173.

If PowerShell blocks `npm`, use `npm.cmd`.

## Build and lint

From the repository root:

```sh
dotnet build backend/TaskManagement.Api.csproj --configuration Release
cd frontend
npm run lint
npm run build
```

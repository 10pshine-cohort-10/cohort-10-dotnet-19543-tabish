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

`GET /api/health` returns `{"status":"Healthy"}`.

### Database

The development configuration uses Windows authentication with `localhost\SQLEXPRESS` and database `TaskManagementDb`. Your Windows account needs permission to create and update this database.

From the repository root, restore the EF tool and apply the included migration:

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

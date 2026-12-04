$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $repositoryRoot

if ([string]::IsNullOrWhiteSpace($env:SONAR_TOKEN)) {
    throw 'Set SONAR_TOKEN to a local SonarQube project analysis token.'
}
if ([string]::IsNullOrWhiteSpace($env:TASKMANAGEMENT_TEST_CONNECTION)) {
    throw 'Set TASKMANAGEMENT_TEST_CONNECTION to the dedicated test connection described in README.'
}
$serverUrl = 'http://localhost:9000'
$status = Invoke-RestMethod "$serverUrl/api/system/status" -TimeoutSec 10
if ($status.status -ne 'UP') { throw 'Start the local SonarQube Community Build server first.' }

$results = 'TestResults/sonar/' + [Guid]::NewGuid().ToString('N')
$exclusions = '**/node_modules/**,**/bin/**,**/obj/**,**/dist/**,backend/Migrations/**,**/logs/**,TestResults/**,coverage/**,.sonarqube/**,.scannerwork/**'

dotnet tool restore
if ($LASTEXITCODE -ne 0) { throw 'Tool restore failed.' }
dotnet sonarscanner begin /k:task-management-tool /n:'10Pearls Task Management Tool' `
    "/d:sonar.host.url=$serverUrl" "/d:sonar.token=$env:SONAR_TOKEN" `
    "/d:sonar.projectBaseDir=$repositoryRoot" /d:sonar.scanner.scanAll=true `
    '/d:sonar.inclusions=backend/**,frontend/**,tests/**' "/d:sonar.exclusions=$exclusions" `
    '/d:sonar.test.inclusions=tests/**/*.cs' "/d:sonar.test.exclusions=$exclusions" `
    "/d:sonar.cs.opencover.reportsPaths=$results/**/coverage.opencover.xml" `
    /d:sonar.qualitygate.wait=true
if ($LASTEXITCODE -ne 0) { throw 'SonarScanner begin failed.' }

dotnet build tests/TaskManagement.Tests/TaskManagement.Tests.csproj --configuration Release --no-incremental
if ($LASTEXITCODE -ne 0) { throw 'Analysis build failed. Fix the failure before starting a new analysis.' }
dotnet test tests/TaskManagement.Tests/TaskManagement.Tests.csproj --configuration Release --no-build `
    --collect:'XPlat Code Coverage' --results-directory $results `
    -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=opencover
if ($LASTEXITCODE -ne 0) { throw 'Tests or OpenCover collection failed; analysis was not submitted.' }
if (-not (Get-ChildItem -LiteralPath $results -Recurse -Filter coverage.opencover.xml)) {
    throw 'No OpenCover report was generated; analysis was not submitted.'
}

dotnet sonarscanner end "/d:sonar.token=$env:SONAR_TOKEN"
if ($LASTEXITCODE -ne 0) { throw 'Analysis submission or quality gate failed. Check the scanner output and SonarQube UI.' }

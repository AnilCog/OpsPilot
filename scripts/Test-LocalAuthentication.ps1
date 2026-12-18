param([int]$Port = 5088, [ValidateRange(0,10)][int]$LogoutCycles = 0)
# Creates and deletes only its uniquely named development verification database.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/ApiTestHelpers.ps1"
$projectRoot = Split-Path $PSScriptRoot
$database = 'OpsPilot_AuthSmoke_' + [Guid]::NewGuid().ToString('N')
$apiUrl = "http://localhost:$Port"
$dll = Join-Path $projectRoot 'OpsPilot.Api/bin/Debug/net10.0/OpsPilot.Api.dll'
if (-not (Test-Path -LiteralPath $dll)) { throw 'Run dotnet build first.' }
$artifacts = Join-Path $projectRoot '.test-artifacts'
$null = New-Item -ItemType Directory -Force $artifacts
$envNames = @('ConnectionStrings__OpsPilot','Jwt__SigningKey','Bootstrap__Email','Bootstrap__Password','ASPNETCORE_ENVIRONMENT')
$original = @{}; foreach ($name in $envNames) { $original[$name] = [Environment]::GetEnvironmentVariable($name) }
$server = $null
function Start-TestApi {
  $process = Start-Process -FilePath dotnet -ArgumentList @(('"{0}"' -f $dll), "--urls=$apiUrl") -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $artifacts 'api.log') -RedirectStandardError (Join-Path $artifacts 'api-error.log')
  for ($attempt=0; $attempt -lt 60; $attempt++) {
    if ($process.HasExited) { throw 'Verification API exited. See .test-artifacts/api-error.log.' }
    try { if ((Invoke-WebRequest "$apiUrl/health" -TimeoutSec 1).StatusCode -eq 200) { return $process } } catch { }
    Start-Sleep -Milliseconds 250
  }
  Stop-Process -Id $process.Id
  throw 'Verification API did not start.'
}
try {
  $env:ConnectionStrings__OpsPilot = "Server=(localdb)\MSSQLLocalDB;Database=$database;Integrated Security=true;TrustServerCertificate=true"
  $env:Jwt__SigningKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(64))
  $env:Bootstrap__Email = 'smoke-admin@example.test'
  $env:Bootstrap__Password = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(24)) + 'aA1!'
  $env:ASPNETCORE_ENVIRONMENT = 'Development'
  Push-Location $projectRoot
  try {
    dotnet ef database update --project OpsPilot.Api --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Migration failed' }
    dotnet $dll --ProvisionAdmin=true --Logging:LogLevel:Default=Warning
    if ($LASTEXITCODE -ne 0) { throw 'Bootstrap failed' }
  } finally { Pop-Location }
  $password = $env:Bootstrap__Password
  $env:Bootstrap__Password = $null
  $env:Bootstrap__Email = $null
  $server = Start-TestApi
  $admin = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
  Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $admin '/api/auth/login' 'POST' @{email='smoke-admin@example.test';password=$password}) 200
  & "$PSScriptRoot/Test-Api.ps1" -ApiUrl $apiUrl -Session $admin
  $sessions = @{Admin=$admin}
  foreach ($role in @('Project Manager','Developer','Tester')) {
    $email = $role.Replace(' ','').ToLowerInvariant() + '@example.test'
    Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $admin '/api/users' 'POST' @{email=$email;password=$password;role=$role}) 201
    $roleSession = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
    Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $roleSession '/api/auth/login' 'POST' @{email=$email;password=$password}) 200
    Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $roleSession '/api/projects') 200
    Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $roleSession '/api/tasks') 200
    Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $roleSession '/api/users' 'POST' @{email='denied@example.test';password=$password;role='Admin'}) 403
    if ($role -eq 'Project Manager') { & "$PSScriptRoot/Test-Api.ps1" -ApiUrl $apiUrl -Session $roleSession }
    else { Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $roleSession '/api/projects' 'POST' @{name='Denied';ownerName='Test'}) 403 }
    $sessions[$role] = $roleSession
  }
  $taskSmokeResult = & "$PSScriptRoot/Test-TasksApi.ps1" -ApiUrl $apiUrl -Sessions $sessions
  $recordSmokeResult = & "$PSScriptRoot/Test-IssuesRisksApi.ps1" -ApiUrl $apiUrl -Sessions $sessions
  $governanceSmokeResult = & "$PSScriptRoot/Test-GovernanceApi.ps1" -ApiUrl $apiUrl -Sessions $sessions
  $releaseSmokeResult = & "$PSScriptRoot/Test-ReleasesApi.ps1" -ApiUrl $apiUrl -Sessions $sessions
  $dashboardSmokeResult = & "$PSScriptRoot/Test-DashboardApi.ps1" -ApiUrl $apiUrl -Sessions $sessions
  $created = Invoke-OpsPilotTestRequest $apiUrl $admin '/api/projects' 'POST' @{name='Restart verification';ownerName='Smoke test'}
  Assert-OpsPilotStatus $created 201
  $id = ($created.Content | ConvertFrom-Json).id
  Stop-Process -Id $server.Id; $server.WaitForExit(); $server = $null
  $server = Start-TestApi
  $persisted = Invoke-OpsPilotTestRequest $apiUrl $admin "/api/projects/$id"
  Assert-OpsPilotStatus $persisted 200
  if (($persisted.Content | ConvertFrom-Json).name -ne 'Restart verification') { throw 'Persistence failed' }
  $restoredTask = Invoke-OpsPilotTestRequest $apiUrl $sessions['Project Manager'] "/api/tasks/$($taskSmokeResult.TaskId)"
  Assert-OpsPilotStatus $restoredTask 200
  $restoredBody = $restoredTask.Content | ConvertFrom-Json
  if ($restoredBody.status -ne 'Done' -or $restoredBody.assigneeId -ne $taskSmokeResult.AssigneeId -or $restoredBody.testingNotes -ne 'Live verification passed') { throw 'Task persistence failed' }
  $restoredIssue = (Invoke-OpsPilotTestRequest $apiUrl $sessions['Tester'] "/api/issues/$($recordSmokeResult.IssueId)")
  Assert-OpsPilotStatus $restoredIssue 200
  $issueBody = $restoredIssue.Content | ConvertFrom-Json
  if ($issueBody.status -ne 'Closed' -or $issueBody.resolutionNotes -ne 'Fixed and verified live' -or $issueBody.workTaskId -ne $recordSmokeResult.TaskId) { throw 'Issue persistence failed' }
  $restoredRisk = Invoke-OpsPilotTestRequest $apiUrl $sessions['Developer'] "/api/risks/$($recordSmokeResult.RiskId)"
  Assert-OpsPilotStatus $restoredRisk 200
  $riskBody = $restoredRisk.Content | ConvertFrom-Json
  if ($riskBody.status -ne 'Mitigating' -or $riskBody.score -ne 20 -or $riskBody.riskLevel -ne 'Critical' -or $riskBody.ownerId -ne $recordSmokeResult.OwnerId -or $riskBody.mitigationPlan -ne 'Live owner mitigation') { throw 'Risk persistence failed' }
  Write-Host 'PASS: issue closure/history/task link and risk assessment/owner/plans persisted across API restart.'
  $restoredGovernance = Invoke-OpsPilotTestRequest $apiUrl $sessions['Tester'] "/api/governance/reviews/$($governanceSmokeResult.ReviewId)"
  Assert-OpsPilotStatus $restoredGovernance 200
  $governanceBody = $restoredGovernance.Content | ConvertFrom-Json
  $governanceAction = $governanceBody.actions | Where-Object { $_.id -eq $governanceSmokeResult.ActionId }
  if ($governanceBody.status -ne 'Completed' -or $governanceBody.decisions.Count -ne 1 -or $governanceBody.participants.Count -ne 2 -or $governanceAction.status -ne 'Completed' -or $governanceAction.completionDetails -ne 'Evidence verified live' -or $governanceAction.ownerId -ne $governanceSmokeResult.OwnerId -or $governanceAction.workTaskId -ne $governanceSmokeResult.TaskId -or $governanceAction.issueItemId -ne $governanceSmokeResult.IssueId -or $governanceAction.riskItemId -ne $governanceSmokeResult.RiskId) { throw 'Governance persistence failed' }
  $restoredHistory = Invoke-OpsPilotTestRequest $apiUrl $sessions['Tester'] "/api/governance/reviews/$($governanceSmokeResult.ReviewId)/history"
  Assert-OpsPilotStatus $restoredHistory 200
  if (@($restoredHistory.Content | ConvertFrom-Json).Count -ne $governanceSmokeResult.HistoryCount) { throw 'Governance history persistence failed' }
  Write-Host 'PASS: governance review/participants/decision, completed action/owner/links/details and history persisted across API restart.'
  $restoredRelease = Invoke-OpsPilotTestRequest $apiUrl $sessions['Tester'] "/api/releases/$($releaseSmokeResult.ReleaseId)"
  Assert-OpsPilotStatus $restoredRelease 200
  $releaseBody = $restoredRelease.Content | ConvertFrom-Json
  if ($releaseBody.status -ne 'Released' -or $releaseBody.approvalRound -ne 3 -or $releaseBody.approvals.Count -ne $releaseSmokeResult.ApprovalCount -or $releaseBody.actualReleaseDate -ne $releaseSmokeResult.ActualDate -or $releaseBody.tasks[0].id -ne $releaseSmokeResult.TaskId -or $releaseBody.issues[0].id -ne $releaseSmokeResult.IssueId -or $releaseBody.risks[0].id -ne $releaseSmokeResult.RiskId -or $releaseBody.deploymentNotes -ne 'Recorded live deployment evidence') { throw 'Release persistence failed' }
  $restoredReleaseHistory = Invoke-OpsPilotTestRequest $apiUrl $sessions['Tester'] "/api/releases/$($releaseSmokeResult.ReleaseId)/history"
  Assert-OpsPilotStatus $restoredReleaseHistory 200
  if (@($restoredReleaseHistory.Content | ConvertFrom-Json).Count -ne $releaseSmokeResult.HistoryCount) { throw 'Release history persistence failed' }
  Write-Host 'PASS: Released record/date, included work, three approval rounds/six requests with retained outcomes and release history persisted across API restart.'
  $restoredDashboard = Invoke-OpsPilotTestRequest $apiUrl $sessions['Tester'] "/api/dashboard?projectId=$($dashboardSmokeResult.ProjectId)"
  Assert-OpsPilotStatus $restoredDashboard 200
  $dashboardBody = $restoredDashboard.Content | ConvertFrom-Json
  if ($dashboardBody.tasks.total -ne $dashboardSmokeResult.TaskTotal -or $dashboardBody.releases.readiness.unmetChecks -ne $dashboardSmokeResult.UnmetChecks -or $dashboardBody.activity.Count -ne $dashboardSmokeResult.ActivityCount) { throw 'Dashboard persisted-data metrics failed after restart' }
  Write-Host 'PASS: dashboard aggregates/readiness/activity recomputed from persisted records after API restart.'
  $null = Invoke-OpsPilotTestRequest $apiUrl $admin "/api/projects/$id" 'DELETE'
  foreach ($role in @('Project Manager','Developer','Tester')) { Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $sessions[$role] '/api/auth/logout' 'POST') 204 }
  Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $admin '/api/auth/logout' 'POST') 204
  Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $admin '/api/projects') 401
  for ($cycle=1; $cycle -le $LogoutCycles; $cycle++) {
    $repeatSession = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
    $watch = [Diagnostics.Stopwatch]::StartNew()
    Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $repeatSession '/api/auth/login' 'POST' @{email='smoke-admin@example.test';password=$password}) 200
    Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $repeatSession '/api/auth/logout' 'POST') 204
    Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $apiUrl $repeatSession '/api/projects') 401
    $watch.Stop()
    Write-Output "PASS: repeated login/logout/replay denial cycle $cycle ($($watch.ElapsedMilliseconds)ms)."
  }
  Write-Output 'PASS: bootstrap, user provisioning, four-role restrictions, logout, and JWT/session/project/task/membership persistence across API restart.'
}
finally {
  if ($server -and -not $server.HasExited) { Stop-Process -Id $server.Id; $server.WaitForExit() }
  if ($database -notmatch '^OpsPilot_AuthSmoke_[a-f0-9]{32}$') { throw 'Unexpected verification database name' }
  sqlcmd -S '(localdb)\MSSQLLocalDB' -E -b -Q "IF DB_ID(N'$database') IS NOT NULL BEGIN ALTER DATABASE [$database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$database]; END"
  foreach ($name in $envNames) { [Environment]::SetEnvironmentVariable($name, $original[$name]) }
  $password = $null
}









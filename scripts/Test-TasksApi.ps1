param([string]$ApiUrl, [hashtable]$Sessions)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/ApiTestHelpers.ps1"
$admin = $Sessions['Admin']; $manager = $Sessions['Project Manager']; $developer = $Sessions['Developer']; $tester = $Sessions['Tester']
$directory = (Invoke-OpsPilotTestRequest $ApiUrl $admin '/api/users').Content | ConvertFrom-Json
$ids = @{}; foreach ($role in @('Project Manager','Developer','Tester')) { $ids[$role] = ($directory | Where-Object { $_.roles -contains $role } | Select-Object -First 1).id }
function New-TestProject($Name) {
  $result = Invoke-OpsPilotTestRequest $ApiUrl $admin '/api/projects' 'POST' @{name=$Name;ownerName='Smoke test'}
  Assert-OpsPilotStatus $result 201
  ($result.Content | ConvertFrom-Json).id
}
$project = New-TestProject 'Task smoke project'; $other = New-TestProject 'Restricted project'
foreach ($role in @('Project Manager','Developer','Tester')) {
  Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $admin "/api/projects/$project/members/$($ids[$role])" 'PUT' @{canManage=$role -eq 'Project Manager'}) 204
}
$body = @{projectItemId=$project;title='Persistent task';description='Live task workflow';status='To Do';priority='High';assigneeId=$ids['Developer'];dueDate='2026-12-01'}
$created = Invoke-OpsPilotTestRequest $ApiUrl $manager '/api/tasks' 'POST' $body
Assert-OpsPilotStatus $created 201
$task = $created.Content | ConvertFrom-Json; $taskId = $task.id
if ($task.createdByUserId -ne $ids['Project Manager']) { throw 'Creator identity mismatch' }
$body.rowVersion = $task.rowVersion; $body.status = 'In Progress'
$updated = Invoke-OpsPilotTestRequest $ApiUrl $developer "/api/tasks/$taskId" 'PUT' $body
Assert-OpsPilotStatus $updated 200
Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $manager "/api/tasks/$taskId" 'PUT' $body) 409
$body.rowVersion = ($updated.Content | ConvertFrom-Json).rowVersion; $body.status = 'Ready for Test'
$updated = Invoke-OpsPilotTestRequest $ApiUrl $developer "/api/tasks/$taskId" 'PUT' $body; Assert-OpsPilotStatus $updated 200
$body.rowVersion = ($updated.Content | ConvertFrom-Json).rowVersion; $body.status = 'Testing'; $body.testingNotes = 'Live verification passed'
$updated = Invoke-OpsPilotTestRequest $ApiUrl $tester "/api/tasks/$taskId" 'PUT' $body; Assert-OpsPilotStatus $updated 200
$body.rowVersion = ($updated.Content | ConvertFrom-Json).rowVersion; $body.status = 'Done'
$updated = Invoke-OpsPilotTestRequest $ApiUrl $tester "/api/tasks/$taskId" 'PUT' $body; Assert-OpsPilotStatus $updated 200
Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $admin "/api/projects/$project/members/$($ids['Developer'])" 'DELETE') 409
$filtered = Invoke-OpsPilotTestRequest $ApiUrl $manager "/api/tasks?projectId=$project&assigneeId=$($ids['Developer'])&status=Done&priority=High"
Assert-OpsPilotStatus $filtered 200
if (@($filtered.Content | ConvertFrom-Json).Count -ne 1) { throw 'Task filters failed' }
$bad = @{projectItemId=$project;title='Invalid reference';assigneeId='missing-user'}
Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $manager '/api/tasks' 'POST' $bad) 400
$hiddenCreated = Invoke-OpsPilotTestRequest $ApiUrl $admin '/api/tasks' 'POST' @{projectItemId=$other;title='Private task'}
Assert-OpsPilotStatus $hiddenCreated 201
$hiddenId = ($hiddenCreated.Content | ConvertFrom-Json).id
foreach ($role in @('Project Manager','Developer','Tester')) {
  $session = $Sessions[$role]
  foreach ($path in @("/api/projects/$other", "/api/tasks/$hiddenId", "/api/tasks?projectId=$other", "/api/projects/$other/members")) {
    Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $session $path) 404
  }
  Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $session '/api/tasks' 'POST' @{projectItemId=$other;title='Denied'}) 404
}
$archiveCreated = Invoke-OpsPilotTestRequest $ApiUrl $manager '/api/tasks' 'POST' @{projectItemId=$project;title='Archive smoke task'}
Assert-OpsPilotStatus $archiveCreated 201
$toArchive = $archiveCreated.Content | ConvertFrom-Json
Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $manager "/api/tasks/$($toArchive.id)/archive" 'POST' @{rowVersion=$toArchive.rowVersion}) 200
$active = (Invoke-OpsPilotTestRequest $ApiUrl $manager "/api/tasks?projectId=$project").Content | ConvertFrom-Json
if ($active.id -contains $toArchive.id) { throw 'Archived task leaked into active list' }
Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $admin "/api/projects/$project/members/$($ids['Tester'])" 'DELETE') 204
Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $tester "/api/tasks/$taskId") 404
Write-Host 'PASS: membership, task creation/assignment/filters, developer/tester transitions, stale edit, archive and cross-project denial.'
[pscustomobject]@{ProjectId=$project;TaskId=$taskId;AssigneeId=$ids['Developer']}

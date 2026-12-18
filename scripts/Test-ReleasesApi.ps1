param([string]$ApiUrl,[hashtable]$Sessions)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/ApiTestHelpers.ps1"
$admin=$Sessions['Admin'];$pm=$Sessions['Project Manager'];$tester=$Sessions['Tester'];$dev=$Sessions['Developer']
$users=(Invoke-OpsPilotTestRequest $ApiUrl $admin '/api/users').Content|ConvertFrom-Json
$ids=@{};foreach($role in @('Admin','Project Manager','Developer','Tester')){$ids[$role]=($users|Where-Object{$_.roles -contains $role}|Select-Object -First 1).id}
function RelRequest($session,$path,$method='GET',$body=$null,$expected=200){$response=Invoke-OpsPilotTestRequest $ApiUrl $session $path $method $body;Assert-OpsPilotStatus $response $expected;if($response.Content){$response.Content|ConvertFrom-Json}}
$project=RelRequest $admin '/api/projects' 'POST' @{name='Release smoke';ownerName='Live test'} 201
$other=RelRequest $admin '/api/projects' 'POST' @{name='Hidden releases';ownerName='Live test'} 201
foreach($role in @('Project Manager','Developer','Tester')){$null=RelRequest $admin "/api/projects/$($project.id)/members/$($ids[$role])" 'PUT' @{canManage=$role -eq 'Project Manager'} 204}
$task=RelRequest $pm '/api/tasks' 'POST' @{projectItemId=$project.id;title='Release-tested task';testingNotes='Live recorded testing evidence'} 201
foreach($state in @('In Progress','Ready for Test','Testing','Done')){$task.status=$state;$task=RelRequest $admin "/api/tasks/$($task.id)" 'PUT' $task}
$issue=RelRequest $pm '/api/issues' 'POST' @{projectItemId=$project.id;title='Release issue';severity='Critical'} 201
$issue.status='Closed';$issue.resolutionNotes='Verified and closed';$issue=RelRequest $pm "/api/issues/$($issue.id)" 'PUT' $issue
$risk=RelRequest $pm '/api/risks' 'POST' @{projectItemId=$project.id;title='Release critical risk';probability=5;impact=5;ownerId=$ids['Developer']} 201
$risk.status='Accepted';$risk=RelRequest $pm "/api/risks/$($risk.id)" 'PUT' $risk
$today=[DateOnly]::FromDateTime([DateTime]::UtcNow).ToString('yyyy-MM-dd')
$body=@{projectItemId=$project.id;name='Persistent release';version='1.0.0';ownerId=$ids['Developer'];plannedDate=$today;releaseNotes='Release changes';testingEvidence='Human-reviewed recorded evidence';evidenceLinks='https://example.test/test-report';taskIds=@($task.id);issueIds=@($issue.id);riskIds=@($risk.id)}
$release=RelRequest $admin '/api/releases' 'POST' $body 201;$id=$release.id
$body.rowVersion=$release.rowVersion;$body.description='Edited live';$release=RelRequest $pm "/api/releases/$id" 'PUT' $body
if(-not $release.readiness.ready){throw 'Expected ready release'}
$null=RelRequest $dev '/api/releases' 'POST' $body 403
$null=RelRequest $admin '/api/releases' 'POST' $body 409
function Request-ReleaseRound($record){RelRequest $admin "/api/releases/$id/request-approvals" 'POST' @{rowVersion=$record.rowVersion;testerId=$ids['Tester'];managerId=$ids['Project Manager']}}
function Vote-Release($record,$role,$decision='Approved',$expected=200,$session=$null){$vote=$record.approvals|Where-Object{$_.round -eq $record.approvalRound -and $_.slot -eq $role};if(-not $session){$session=$Sessions[$role]};RelRequest $session "/api/releases/$id/approvals/$($vote.id)/decision" 'POST' @{rowVersion=$record.rowVersion;approvalRowVersion=$vote.rowVersion;decision=$decision;comment='Live evidence decision';decidedByUserId='spoofed'} $expected}
$release=Request-ReleaseRound $release
$null=Vote-Release $release 'Tester' 'Approved' 403 $admin
$release=Vote-Release $release 'Tester' 'Rejected'
if($release.status -ne 'Rejected' -or -not ($release.approvals|Where-Object{$_.status -eq 'Withdrawn'})){throw 'Rejected approval did not withdraw remaining request'}
$release=RelRequest $admin "/api/releases/$id/revise" 'POST' @{rowVersion=$release.rowVersion;comment='Remediate and resubmit'}
$release=Request-ReleaseRound $release;$release=Vote-Release $release 'Tester';$null=Vote-Release $release 'Tester' 'Rejected' 409;$release=Vote-Release $release 'Project Manager'
$deployment=@{rowVersion=$release.rowVersion;comment='Recorded live deployment evidence';deploymentReference='https://example.test/deployment/1'}
$null=RelRequest $pm "/api/releases/$id/release" 'POST' $deployment 403
$task.testingNotes='Evidence changed after approval';$task=RelRequest $admin "/api/tasks/$($task.id)" 'PUT' $task
$null=RelRequest $admin "/api/releases/$id/release" 'POST' $deployment 409
$release=RelRequest $admin "/api/releases/$id/revise" 'POST' @{rowVersion=$release.rowVersion;comment='Review changed testing evidence'}
$release=Request-ReleaseRound $release;$release=Vote-Release $release 'Tester';$release=Vote-Release $release 'Project Manager'
$null=RelRequest $admin "/api/projects/$($project.id)/members/$($ids['Tester'])" 'DELETE' $null 409
$blocker=RelRequest $pm '/api/issues' 'POST' @{projectItemId=$project.id;title='Late blocker';severity='High'} 201
$deployment.rowVersion=$release.rowVersion;$null=RelRequest $admin "/api/releases/$id/release" 'POST' $deployment 409
$blocker.status='Closed';$blocker.resolutionNotes='Late blocker verified';$null=RelRequest $pm "/api/issues/$($blocker.id)" 'PUT' $blocker
$release=RelRequest $admin "/api/releases/$id/release" 'POST' $deployment
if($release.status -ne 'Released' -or $release.approvalRound -ne 3 -or -not $release.releasedAtUtc -or $release.actualReleaseDate -ne $today -or $release.approvals.Count -ne 6){throw 'Release final state invalid'}
$list=@(RelRequest $tester "/api/releases?projectId=$($project.id)&status=Released&ownerId=$($ids['Developer'])&plannedFrom=$today&plannedTo=$today&releasedFrom=$today&releasedTo=$today")
if($list.Count -ne 1){throw 'Release filters failed'}
$history=@(RelRequest $tester "/api/releases/$id/history")
if($history.Count -ne 13 -or -not ($history|Where-Object{$_.actorId -eq $ids['Tester']})){throw 'Release history/attribution failed'}
$null=RelRequest $admin "/api/releases/$id/cancel" 'POST' @{rowVersion=$release.rowVersion;comment='Forbidden terminal change'} 409
# A separate Draft release checks logical cancellation and hidden project scope.
$body.version='2.0.0';$cancel=RelRequest $admin '/api/releases' 'POST' $body 201;$cancel=RelRequest $admin "/api/releases/$($cancel.id)/cancel" 'POST' @{rowVersion=$cancel.rowVersion;comment='Scope withdrawn'}
if($cancel.status -ne 'Cancelled'){throw 'Release cancellation failed'}
$null=RelRequest $admin "/api/projects/$($other.id)/members/$($ids['Admin'])" 'PUT' @{canManage=$false} 204
$hidden=RelRequest $admin '/api/releases' 'POST' @{projectItemId=$other.id;name='Private';version='1.0.0';ownerId=$ids['Admin'];plannedDate=$today;taskIds=@();issueIds=@();riskIds=@()} 201
foreach($role in @('Project Manager','Developer','Tester')){foreach($path in @("/api/releases/$($hidden.id)","/api/releases/$($hidden.id)/history","/api/releases?projectId=$($other.id)")){$null=RelRequest $Sessions[$role] $path 'GET' $null 404}}
$anonymous=[Microsoft.PowerShell.Commands.WebRequestSession]::new();$null=RelRequest $anonymous '/api/releases' 'GET' $null 401
$withoutCsrf=Invoke-WebRequest "$ApiUrl/api/releases" -Method POST -WebSession $admin -ContentType 'application/json' -Body '{}' -SkipHttpErrorCheck;Assert-OpsPilotStatus $withoutCsrf 400
Write-Host 'PASS: release CRUD/cancellation, SQL readiness, rejected/resubmitted approval rounds, exact roles/actor separation, immutable decisions, evidence invalidation, final blocker checks, filters, history, membership, CSRF and cross-project denial.'
[pscustomobject]@{ReleaseId=$id;TaskId=$task.id;IssueId=$issue.id;RiskId=$risk.id;HistoryCount=$history.Count;ApprovalCount=$release.approvals.Count;ActualDate=$today}

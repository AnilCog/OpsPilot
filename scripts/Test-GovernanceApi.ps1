param([string]$ApiUrl,[hashtable]$Sessions)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/ApiTestHelpers.ps1"
$admin=$Sessions['Admin'];$manager=$Sessions['Project Manager'];$dev=$Sessions['Developer'];$tester=$Sessions['Tester']
$users=(Invoke-OpsPilotTestRequest $ApiUrl $admin '/api/users').Content|ConvertFrom-Json
$ids=@{};foreach($role in @('Admin','Project Manager','Developer','Tester')){$ids[$role]=($users|Where-Object{$_.roles -contains $role}|Select-Object -First 1).id}
function GovRequest($session,$path,$method='GET',$body=$null,$expected=200){$response=Invoke-OpsPilotTestRequest $ApiUrl $session $path $method $body;Assert-OpsPilotStatus $response $expected;if($response.Content){$response.Content|ConvertFrom-Json}}
$project=GovRequest $admin '/api/projects' 'POST' @{name='Governance smoke';ownerName='Live test'} 201
$other=GovRequest $admin '/api/projects' 'POST' @{name='Hidden governance';ownerName='Live test'} 201
foreach($role in @('Project Manager','Developer','Tester')){$null=GovRequest $admin "/api/projects/$($project.id)/members/$($ids[$role])" 'PUT' @{canManage=$role -eq 'Project Manager'} 204}
$today=[DateOnly]::FromDateTime([DateTime]::UtcNow);$date=$today.ToString('yyyy-MM-dd');$yesterday=$today.AddDays(-1).ToString('yyyy-MM-dd')
$input=@{projectItemId=$project.id;title='Persistent governance review';description='Live verification';ownerId=$ids['Project Manager'];participantIds=@($ids['Developer'],$ids['Tester']);status='Draft';scheduledDate=$yesterday}
$review=GovRequest $manager '/api/governance/reviews' 'POST' $input 201;$id=$review.id
$null=GovRequest $dev '/api/governance/reviews' 'POST' $input 403
$input.rowVersion=$review.rowVersion;$input.status='Scheduled';$review=GovRequest $manager "/api/governance/reviews/$id" 'PUT' $input
$null=GovRequest $manager "/api/governance/reviews/$id" 'PUT' $input 409
$input.rowVersion=$review.rowVersion;$input.status='In Progress';$input.reviewDate=$date;$review=GovRequest $manager "/api/governance/reviews/$id" 'PUT' $input
$task=GovRequest $manager '/api/tasks' 'POST' @{projectItemId=$project.id;title='Governance execution task'} 201
$issue=GovRequest $manager '/api/issues' 'POST' @{projectItemId=$project.id;title='Governance evidence issue'} 201
$risk=GovRequest $manager '/api/risks' 'POST' @{projectItemId=$project.id;title='Governance linked risk';ownerId=$ids['Tester'];probability=2;impact=3} 201
$decision=@{decisionText='Proceed with controls';rationale='Evidence reviewed live';workTaskId=$task.id;issueItemId=$issue.id;riskItemId=$risk.id;reviewRowVersion=$review.rowVersion;decisionMakerId='spoofed'}
$null=GovRequest $tester "/api/governance/reviews/$id/decisions" 'POST' $decision 403
$review=GovRequest $manager "/api/governance/reviews/$id/decisions" 'POST' $decision 201
if($review.decisions[0].decisionMakerId -ne $ids['Project Manager']){throw 'Decision attribution failed'}
$action=@{description='Governance follow-up';ownerId=$ids['Developer'];dueDate=$yesterday;status='Open';workTaskId=$task.id;issueItemId=$issue.id;riskItemId=$risk.id;reviewRowVersion=$review.rowVersion}
$review=GovRequest $manager "/api/governance/reviews/$id/actions" 'POST' $action 201;$actionId=$review.actions[0].id
if(-not $review.actions[0].overdue){throw 'Overdue action flag failed'}
$list=@(GovRequest $manager "/api/governance/reviews?projectId=$($project.id)&status=In%20Progress&actionOwnerId=$($ids['Developer'])&outstandingOnly=true&overdueOnly=true")
if($list.Count -ne 1 -or $list[0].outstandingCount -ne 1){throw 'Governance filters failed'}
$input.rowVersion=$review.rowVersion;$input.status='Completed';$null=GovRequest $manager "/api/governance/reviews/$id" 'PUT' $input 409
$action.rowVersion=$review.actions[0].rowVersion;$action.reviewRowVersion=$review.rowVersion;$action.status='Completed';$action.completionDetails='Evidence verified live'
$null=GovRequest $tester "/api/governance/reviews/$id/actions/$actionId" 'PUT' $action 403
$action.description='Forbidden owner rewrite';$null=GovRequest $dev "/api/governance/reviews/$id/actions/$actionId" 'PUT' $action 403;$action.description='Governance follow-up'
$review=GovRequest $dev "/api/governance/reviews/$id/actions/$actionId" 'PUT' $action
$input.rowVersion=$review.rowVersion;$review=GovRequest $manager "/api/governance/reviews/$id" 'PUT' $input
if($review.status -ne 'Completed' -or $review.permissions.canManage){throw 'Review terminal state failed'}
$history=@(GovRequest $tester "/api/governance/reviews/$id/history")
if($history.Count -ne 7 -or -not ($history|Where-Object{$_.actorId -eq $ids['Developer']})){throw 'Transactional history attribution failed'}
$null=GovRequest $manager "/api/governance/reviews/$id" 'PUT' $input 409
$null=GovRequest $admin "/api/projects/$($other.id)/members/$($ids['Admin'])" 'PUT' @{canManage=$false} 204
$hidden=GovRequest $admin '/api/governance/reviews' 'POST' @{projectItemId=$other.id;title='Private';ownerId=$ids['Admin'];participantIds=@()} 201
foreach($role in @('Project Manager','Developer','Tester')){foreach($path in @("/api/governance/reviews/$($hidden.id)","/api/governance/reviews/$($hidden.id)/history","/api/governance/reviews?projectId=$($other.id)")){$null=GovRequest $Sessions[$role] $path 'GET' $null 404}}
$anonymous=[Microsoft.PowerShell.Commands.WebRequestSession]::new();$null=GovRequest $anonymous "/api/governance/reviews/$id/history" 'GET' $null 401
$withoutCsrf=Invoke-WebRequest "$ApiUrl/api/governance/reviews" -Method POST -WebSession $manager -ContentType 'application/json' -Body '{}' -SkipHttpErrorCheck;Assert-OpsPilotStatus $withoutCsrf 400
$null=GovRequest $manager '/api/governance/reviews' 'POST' @{projectItemId=$project.id;title='Invalid owner';ownerId='missing';participantIds=@()} 400
Write-Host 'PASS: governance review lifecycle, decisions/attribution, linked actions/completion/overdue filters, transactional history, stale/terminal writes, owner restrictions, references, CSRF, anonymous and cross-project denial.'
[pscustomobject]@{ReviewId=$id;ActionId=$actionId;TaskId=$task.id;IssueId=$issue.id;RiskId=$risk.id;OwnerId=$ids['Developer'];HistoryCount=$history.Count}

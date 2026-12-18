param([string]$ApiUrl,[hashtable]$Sessions)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/ApiTestHelpers.ps1"
$admin=$Sessions['Admin']; $manager=$Sessions['Project Manager']; $dev=$Sessions['Developer']; $tester=$Sessions['Tester']
$users=(Invoke-OpsPilotTestRequest $ApiUrl $admin '/api/users').Content|ConvertFrom-Json
$ids=@{}; foreach($role in @('Project Manager','Developer','Tester')){$ids[$role]=($users|Where-Object{$_.roles -contains $role}|Select-Object -First 1).id}
function Request($Session,$Path,$Method='GET',$Body=$null,$Expected=200){$r=Invoke-OpsPilotTestRequest $ApiUrl $Session $Path $Method $Body;Assert-OpsPilotStatus $r $Expected;if($r.Content){$r.Content|ConvertFrom-Json}}
$project=Request $admin '/api/projects' 'POST' @{name='Issues risks smoke';ownerName='Live test'} 201
$other=Request $admin '/api/projects' 'POST' @{name='Hidden issue risk';ownerName='Live test'} 201
foreach($role in @('Project Manager','Developer','Tester')){$null=Request $admin "/api/projects/$($project.id)/members/$($ids[$role])" 'PUT' @{canManage=$role -eq 'Project Manager'} 204}
$task=Request $manager '/api/tasks' 'POST' @{projectItemId=$project.id;title='Linked smoke task'} 201
$issueBody=@{projectItemId=$project.id;workTaskId=$task.id;title='Persistent incident';category='Incident';severity='High';priority='Critical';status='Open';assigneeId=$ids['Developer']}
$issue=Request $manager '/api/issues' 'POST' $issueBody 201
if($issue.reporterId -ne $ids['Project Manager']){throw 'Issue reporter mismatch'}
$issueBody.rowVersion=$issue.rowVersion;$issueBody.status='In Progress'
$issue=Request $dev "/api/issues/$($issue.id)" 'PUT' $issueBody
$null=Request $manager "/api/issues/$($issue.id)" 'PUT' $issueBody 409
$issueBody.rowVersion=$issue.rowVersion;$issueBody.status='Resolved';$issueBody.resolutionNotes='Fixed and verified live'
$issue=Request $dev "/api/issues/$($issue.id)" 'PUT' $issueBody
$filtered=@(Request $manager "/api/issues?projectId=$($project.id)&status=Resolved&severity=High&priority=Critical&assigneeId=$($ids['Developer'])")
if($filtered.Count -ne 1){throw 'Issue filters failed'}
$issueBody.rowVersion=$issue.rowVersion;$issueBody.status='Closed';$closed=Request $tester "/api/issues/$($issue.id)" 'PUT' $issueBody
if(-not $closed.closedAtUtc){throw 'Issue closure timestamp missing'}
$riskBody=@{projectItemId=$project.id;workTaskId=$task.id;title='Persistent risk';probability=4;impact=5;ownerId=$ids['Developer'];status='Open';mitigationPlan='Initial mitigation';contingencyPlan='Failover';reviewDate='2026-12-01'}
$risk=Request $manager '/api/risks' 'POST' $riskBody 201
if($risk.score -ne 20 -or $risk.riskLevel -ne 'Critical'){throw 'Risk scoring failed'}
$riskBody.rowVersion=$risk.rowVersion;$riskBody.status='Mitigating';$riskBody.mitigationPlan='Live owner mitigation'
$risk=Request $dev "/api/risks/$($risk.id)" 'PUT' $riskBody
$riskBody.rowVersion=$risk.rowVersion;$riskBody.probability=5;$null=Request $dev "/api/risks/$($risk.id)" 'PUT' $riskBody 403;$riskBody.probability=4
$filtered=@(Request $manager "/api/risks?projectId=$($project.id)&status=Mitigating&ownerId=$($ids['Developer'])&riskLevel=Critical")
if($filtered.Count -ne 1){throw 'Risk filters failed'}
$null=Request $admin "/api/projects/$($project.id)/members/$($ids['Developer'])" 'DELETE' $null 409
foreach($kind in @('issues','risks')){
 $hidden=@{projectItemId=$other.id;title='Hidden record';ownerId=($users|Where-Object{$_.roles -contains 'Admin'}|Select-Object -First 1).id;probability=1;impact=1}
 # An owner must be a project member even when Admin creates a risk.
 if($kind -eq 'risks'){$null=Request $admin "/api/projects/$($other.id)/members/$($hidden.ownerId)" 'PUT' @{canManage=$false} 204}
 $private=Request $admin "/api/$kind" 'POST' $hidden 201
 foreach($role in @('Project Manager','Developer','Tester')){$null=Request $Sessions[$role] "/api/$kind/$($private.id)" 'GET' $null 404;$null=Request $Sessions[$role] "/api/$kind`?projectId=$($other.id)" 'GET' $null 404}
 $anonymous=[Microsoft.PowerShell.Commands.WebRequestSession]::new();$null=Request $anonymous "/api/$kind" 'GET' $null 401
 $withoutCsrf=Invoke-WebRequest "$ApiUrl/api/$kind" -Method POST -WebSession $manager -ContentType 'application/json' -Body '{}' -SkipHttpErrorCheck;Assert-OpsPilotStatus $withoutCsrf 400
}
$bad=@{projectItemId=$project.id;title='Invalid';ownerId='missing';probability=1;impact=1};$null=Request $manager '/api/risks' 'POST' $bad 400
$bad=@{projectItemId=$project.id;title='Invalid';workTaskId=2147483647};$null=Request $manager '/api/issues' 'POST' $bad 400
Write-Host 'PASS: issues/risks CRUD, filters, scoring, assignment, developer/tester transitions, closure, stale edits, owner restrictions, invalid references, anonymous/CSRF/cross-project denial.'
[pscustomobject]@{IssueId=$issue.id;RiskId=$risk.id;OwnerId=$ids['Developer'];TaskId=$task.id}

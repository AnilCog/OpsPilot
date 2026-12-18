param([string]$ApiUrl,[hashtable]$Sessions)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/ApiTestHelpers.ps1"
$admin=$Sessions['Admin'];$pm=$Sessions['Project Manager'];$tester=$Sessions['Tester']
$users=(Invoke-OpsPilotTestRequest $ApiUrl $admin '/api/users').Content|ConvertFrom-Json
$ids=@{};foreach($role in @('Admin','Project Manager','Developer','Tester')){$ids[$role]=($users|Where-Object{$_.roles -contains $role}|Select-Object -First 1).id}
function DashRequest($session,$path,$method='GET',$body=$null,$expected=200){$r=Invoke-OpsPilotTestRequest $ApiUrl $session $path $method $body;Assert-OpsPilotStatus $r $expected;if($r.Content){$r.Content|ConvertFrom-Json}}
$prefix='Dashboard-'+[Guid]::NewGuid().ToString('N')
$project=DashRequest $admin '/api/projects' 'POST' @{name="$prefix-A";ownerName='Live test'} 201
$archived=DashRequest $admin '/api/projects' 'POST' @{name="$prefix-Archived";ownerName='Live test'} 201
$hidden=DashRequest $admin '/api/projects' 'POST' @{name="$prefix-Hidden";ownerName='Live test'} 201
foreach($p in @($project,$archived)){foreach($role in @('Project Manager','Developer','Tester')){$null=DashRequest $admin "/api/projects/$($p.id)/members/$($ids[$role])" 'PUT' @{canManage=$role -eq 'Project Manager'} 204}}
$today=[DateOnly]::FromDateTime([DateTime]::UtcNow);$date=$today.ToString('yyyy-MM-dd');$yesterday=$today.AddDays(-1).ToString('yyyy-MM-dd');$tomorrow=$today.AddDays(1).ToString('yyyy-MM-dd')
$done=DashRequest $pm '/api/tasks' 'POST' @{projectItemId=$project.id;title='Dashboard Done task';testingNotes='Live recorded tests';dueDate=$yesterday} 201
foreach($state in @('In Progress','Ready for Test','Testing','Done')){$done.status=$state;$done=DashRequest $admin "/api/tasks/$($done.id)" 'PUT' $done}
$null=DashRequest $pm '/api/tasks' 'POST' @{projectItemId=$project.id;title='Dashboard overdue task';dueDate=$yesterday} 201
$null=DashRequest $pm '/api/tasks' 'POST' @{projectItemId=$project.id;title='Dashboard due today';dueDate=$date} 201
$old=DashRequest $pm '/api/tasks' 'POST' @{projectItemId=$project.id;title='Archived task';dueDate=$yesterday} 201
$null=DashRequest $pm "/api/tasks/$($old.id)/archive" 'POST' @{rowVersion=$old.rowVersion}
$null=DashRequest $admin '/api/tasks' 'POST' @{projectItemId=$archived.id;title='Archived parent task';dueDate=$yesterday} 201
$archived.status='Archived';$null=DashRequest $admin "/api/projects/$($archived.id)" 'PUT' $archived
$release=DashRequest $admin '/api/releases' 'POST' @{projectItemId=$project.id;name='Dashboard pending release';version='1.0.0';ownerId=$ids['Developer'];plannedDate=$date;releaseNotes='Notes';testingEvidence='Evidence';evidenceLinks='https://example.test/report';taskIds=@($done.id);issueIds=@();riskIds=@()} 201
$release=DashRequest $admin "/api/releases/$($release.id)/request-approvals" 'POST' @{rowVersion=$release.rowVersion;testerId=$ids['Tester'];managerId=$ids['Project Manager']}
$vote=$release.approvals|Where-Object{$_.slot -eq 'Tester'}
$release=DashRequest $tester "/api/releases/$($release.id)/approvals/$($vote.id)/decision" 'POST' @{rowVersion=$release.rowVersion;approvalRowVersion=$vote.rowVersion;decision='Rejected';comment='Dashboard historical rejection'}
$release=DashRequest $admin "/api/releases/$($release.id)/revise" 'POST' @{rowVersion=$release.rowVersion;comment='New approval round'}
$release=DashRequest $admin "/api/releases/$($release.id)/request-approvals" 'POST' @{rowVersion=$release.rowVersion;testerId=$ids['Tester'];managerId=$ids['Project Manager']}
$null=DashRequest $admin '/api/releases' 'POST' @{projectItemId=$project.id;name='Dashboard Draft';version='2.0.0';ownerId=$ids['Developer'];plannedDate=$tomorrow;taskIds=@();issueIds=@();riskIds=@()} 201
$null=DashRequest $pm '/api/issues' 'POST' @{projectItemId=$project.id;title='Critical blocker';severity='Critical'} 201
$issue=DashRequest $pm '/api/issues' 'POST' @{projectItemId=$project.id;title='Resolved high issue';severity='High'} 201
$issue.status='In Progress';$issue=DashRequest $pm "/api/issues/$($issue.id)" 'PUT' $issue
$issue.status='Resolved';$issue.resolutionNotes='Awaiting closure';$null=DashRequest $pm "/api/issues/$($issue.id)" 'PUT' $issue
$null=DashRequest $pm '/api/risks' 'POST' @{projectItemId=$project.id;title='Critical exposure';probability=5;impact=5;ownerId=$ids['Developer']} 201
$risk=DashRequest $pm '/api/risks' 'POST' @{projectItemId=$project.id;title='Accepted exposure';probability=4;impact=5;ownerId=$ids['Developer']} 201
$risk.status='Accepted';$null=DashRequest $pm "/api/risks/$($risk.id)" 'PUT' $risk
$reviewInput=@{projectItemId=$project.id;title='Dashboard review';ownerId=$ids['Project Manager'];participantIds=@($ids['Tester']);scheduledDate=$date;status='Draft'}
$review=DashRequest $pm '/api/governance/reviews' 'POST' $reviewInput 201
$reviewInput.rowVersion=$review.rowVersion;$reviewInput.status='Scheduled';$review=DashRequest $pm "/api/governance/reviews/$($review.id)" 'PUT' $reviewInput
$null=DashRequest $pm "/api/governance/reviews/$($review.id)/actions" 'POST' @{reviewRowVersion=$review.rowVersion;description='Overdue governance';ownerId=$ids['Tester'];dueDate=$yesterday;status='Open'} 201
# Hidden task and history must not affect visible aggregates/highlights/activity.
$null=DashRequest $admin '/api/tasks' 'POST' @{projectItemId=$hidden.id;title='DashboardHiddenSecretTask';dueDate=$yesterday} 201
$null=DashRequest $admin "/api/projects/$($hidden.id)/members/$($ids['Admin'])" 'PUT' @{canManage=$false} 204
$null=DashRequest $admin '/api/governance/reviews' 'POST' @{projectItemId=$hidden.id;title='DashboardHiddenSecretReview';ownerId=$ids['Admin'];participantIds=@()} 201
function Check-Dashboard($d){
 if($d.tasks.total -ne 3 -or $d.tasks.completed -ne 1 -or $d.tasks.open -ne 2 -or $d.tasks.overdue -ne 1 -or $d.tasks.completionPercent -ne 33.3){throw 'Task metrics failed'}
 if($d.issues.open -ne 2 -or $d.issues.criticalBlockers -ne 1 -or $d.issues.releaseBlockers -ne 2 -or $d.risks.open -ne 2 -or $d.risks.unacceptedCritical -ne 1){throw 'Issue/risk metrics failed'}
 if($d.governance.overdueActions -ne 1 -or $d.governance.upcomingReviews -ne 1 -or $d.releases.upcoming -ne 2 -or $d.releases.pendingApprovals -ne 2 -or $d.releases.rejectedRounds -ne 1 -or $d.releases.readiness.candidates -ne 2 -or $d.releases.readiness.blockedReleases -ne 2 -or $d.releases.readiness.unmetChecks -ne 6){throw 'Governance/release/readiness metrics failed'}
 if(($d|ConvertTo-Json -Depth 20) -match 'DashboardHiddenSecret'){throw 'Hidden data leaked'}
}
$d=DashRequest $tester "/api/dashboard?projectId=$($project.id)";Check-Dashboard $d
if($d.releases.myPendingApprovals -ne 1 -or $d.activity.Count -ne 9){throw 'Pending owner/activity metrics failed'}
foreach($role in @('Project Manager','Developer','Tester')){$all=DashRequest $Sessions[$role] "/api/dashboard?search=$prefix";Check-Dashboard $all;if($all.projects.total -ne 2 -or $all.projects.archived -ne 1){throw 'Authorized project totals failed'};$null=DashRequest $Sessions[$role] "/api/dashboard?projectId=$($hidden.id)" 'GET' $null 404}
$adminView=DashRequest $admin "/api/dashboard?search=$prefix";if($adminView.projects.total -ne 3 -or ($adminView|ConvertTo-Json -Depth 20) -notmatch 'DashboardHiddenSecretReview'){throw 'Admin scoped metrics failed'}
$empty=DashRequest $tester "/api/dashboard?search=$prefix-DoesNotExist";if($empty.projects.total -ne 0 -or $empty.tasks.total -ne 0 -or $null -ne $empty.tasks.completionPercent -or $empty.activity.Count -ne 0){throw 'Empty metrics failed'}
$anonymous=[Microsoft.PowerShell.Commands.WebRequestSession]::new();$null=DashRequest $anonymous '/api/dashboard' 'GET' $null 401
$null=DashRequest $tester '/api/dashboard?windowDays=91' 'GET' $null 400
Write-Host 'PASS: dashboard project/task/issue/risk/governance/release/readiness/approval/activity metrics, UTC due boundary, archived exclusion, empty denominator, four-role scope and hidden-project denial.'
[pscustomobject]@{ProjectId=$project.id;ActivityCount=$d.activity.Count;TaskTotal=$d.tasks.total;UnmetChecks=$d.releases.readiness.unmetChecks}

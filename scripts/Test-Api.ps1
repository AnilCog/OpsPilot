param([string]$ApiUrl = 'http://localhost:5080', [PSCredential]$Credential,
      [Microsoft.PowerShell.Commands.WebRequestSession]$Session)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/ApiTestHelpers.ps1"
$ownSession = $null -eq $Session
if ($ownSession) { $Session = [Microsoft.PowerShell.Commands.WebRequestSession]::new() }
$createdId = $null
try {
  $anonymous = Invoke-WebRequest "$ApiUrl/api/projects" -SkipHttpErrorCheck
  Assert-OpsPilotStatus $anonymous 401
  Assert-OpsPilotStatus (Invoke-WebRequest "$ApiUrl/health") 200
  if ($ownSession) {
    if (-not $Credential) { $Credential = Get-Credential -Message 'Use an Admin or Project Manager account for CRUD verification' }
    $login = Invoke-OpsPilotTestRequest $ApiUrl $Session '/api/auth/login' 'POST' @{ email=$Credential.UserName; password=$Credential.GetNetworkCredential().Password }
    Assert-OpsPilotStatus $login 200
  }
  $body = @{ name='Smoke test project'; ownerName='Integration test'; description='Temporary test record'; status='Planning' }
  $created = Invoke-OpsPilotTestRequest $ApiUrl $Session '/api/projects' 'POST' $body
  Assert-OpsPilotStatus $created 201
  $createdId = ($created.Content | ConvertFrom-Json).id
  if ($created.Headers.Location -notmatch "/api/Projects/$createdId") { throw 'Missing Location header' }
  Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $Session "/api/projects/$createdId") 200
  $updated = Invoke-OpsPilotTestRequest $ApiUrl $Session "/api/projects/$createdId" 'PUT' @{ name='Updated smoke project'; ownerName='Integration test'; status='Archived' }
  Assert-OpsPilotStatus $updated 200
  if (($updated.Content | ConvertFrom-Json).status -ne 'Archived') { throw 'Archive update failed' }
  $list = Invoke-OpsPilotTestRequest $ApiUrl $Session '/api/projects'
  if (($list.Content | ConvertFrom-Json).id -notcontains $createdId) { throw 'Created project missing from list' }
  foreach ($invalid in @(@{name=' ';ownerName='Owner'}, @{name='Name';ownerName='Owner';status='invalid'}, @{name=$null;ownerName='Owner'})) {
    Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $Session '/api/projects' 'POST' $invalid) 400
  }
  Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $Session "/api/projects/$createdId" 'DELETE') 204
  Assert-OpsPilotStatus (Invoke-OpsPilotTestRequest $ApiUrl $Session "/api/projects/$createdId") 404
  $createdId = $null
  Write-Output 'PASS: anonymous denial, health, authenticated CRUD/archive, validation, Location, delete and 404.'
}
finally {
  if ($null -ne $createdId) { $null = Invoke-OpsPilotTestRequest $ApiUrl $Session "/api/projects/$createdId" 'DELETE' }
  if ($ownSession) { $null = Invoke-OpsPilotTestRequest $ApiUrl $Session '/api/auth/logout' 'POST' }
}

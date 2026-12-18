param([int]$Port=5174)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$client=Join-Path $root 'supportpilot-client'
$assets=Join-Path $client 'dist/assets'
$features=@('TasksPage','RecordWorkspace','DashboardPage','GovernancePage','ReleasesPage','ProjectMembers','UserProvisioning','LearningPage')
$chunks=@()
foreach($feature in $features){
 $chunk=@(Get-ChildItem -LiteralPath $assets -Filter "$feature-*.js")
 if($chunk.Count -ne 1){throw "Expected one separate $feature chunk"}
 $chunks+=$chunk[0]
}
$entry=Get-ChildItem -LiteralPath $assets -Filter 'index-*.js'
$entryText=Get-Content -LiteralPath $entry.FullName -Raw
foreach($chunk in $chunks){if(-not $entryText.Contains($chunk.Name)){throw "Entry does not reference $($chunk.Name)"}}
$logs=Join-Path $root '.test-artifacts'
$null=New-Item -ItemType Directory -Force $logs
$node=(Get-Command node).Source
$vite=Join-Path $client 'node_modules/vite/bin/vite.js'
$server=$null
try {
 $server=Start-Process -FilePath $node -ArgumentList @(('"{0}"' -f $vite),'preview','--host','127.0.0.1','--port',"$Port",'--strictPort') -WorkingDirectory $client -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $logs 'preview.log') -RedirectStandardError (Join-Path $logs 'preview-error.log')
 $base="http://127.0.0.1:$Port"
 for($i=0;$i -lt 40;$i++){try{$null=Invoke-WebRequest $base -TimeoutSec 1;break}catch{if($server.HasExited){throw 'Preview exited'};Start-Sleep -Milliseconds 250}}
 foreach($route in @('projects','tasks','issues','risks','governance','releases','dashboard','learning','admin/users')){
  $response=Invoke-WebRequest "$base/$route"
  if($response.StatusCode -ne 200 -or -not $response.Content.Contains('id="root"')){throw "SPA shell failed: $route"}
 }
 foreach($chunk in $chunks){$response=Invoke-WebRequest "$base/assets/$($chunk.Name)";if($response.StatusCode -ne 200 -or $response.Headers['Content-Type'] -notmatch 'javascript'){throw "Chunk HTTP failed: $($chunk.Name)"}}
 Write-Output 'PASS: 9 SPA route shells and 8 separate feature chunks served over HTTP. Static smoke only; no browser walkthrough.'
} finally {if($server -and -not $server.HasExited){Stop-Process -Id $server.Id}}

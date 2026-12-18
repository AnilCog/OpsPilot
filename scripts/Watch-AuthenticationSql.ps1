param(
  [ValidateRange(10,600)][int]$DurationSeconds = 120,
  [ValidatePattern('^[a-zA-Z0-9-]+$')][string]$Label = 'authentication'
)
# Read-only LocalDB diagnostics for disposable OpsPilot test databases only.
# No SQL text, bind values, identities, passwords or JWT/session tokens are exported.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$artifacts = Join-Path $root '.test-artifacts'
$null = New-Item -ItemType Directory -Force $artifacts
$path = Join-Path $artifacts ("sql-$Label-" + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.jsonl')
$connection = [System.Data.SqlClient.SqlConnection]::new('Server=(localdb)\MSSQLLocalDB;Database=master;Integrated Security=true;Application Name=OpsPilotReadOnlyDiagnostics;Connect Timeout=5')
$query = @'
SET NOCOUNT ON;
SELECT SYSUTCDATETIME() AS utc,
 JSON_QUERY((SELECT r.session_id AS sqlSessionId, DB_NAME(r.database_id) AS databaseName,
 r.status, r.command, r.total_elapsed_time AS elapsedMs, r.cpu_time AS cpuMs,
 r.wait_type AS waitType, r.wait_time AS waitMs, r.last_wait_type AS lastWaitType,
 r.blocking_session_id AS blockerSqlSessionId, r.open_transaction_count AS transactions,
 b.status AS blockerStatus, b.open_transaction_count AS blockerTransactions,
 CASE WHEN CHARINDEX('AuthSessions', t.text)>0 THEN 'AuthSessions' ELSE 'Other' END AS queryArea
 FROM sys.dm_exec_requests r
 OUTER APPLY sys.dm_exec_sql_text(r.sql_handle) t
 LEFT JOIN sys.dm_exec_sessions b ON b.session_id=r.blocking_session_id
 WHERE r.session_id<>@@SPID AND (DB_NAME(r.database_id) LIKE 'OpsPilot[_]AuthSmoke[_]%'
 OR DB_NAME(r.database_id) LIKE 'OpsPilot[_]AuthTests[_]%'
 OR DB_NAME(r.database_id) LIKE 'OpsPilot[_]BrowserSmoke[_]%')
 FOR JSON PATH,INCLUDE_NULL_VALUES)) AS requests,
 JSON_QUERY((SELECT SUM(runnable_tasks_count) AS runnableTasks,SUM(pending_disk_io_count) AS pendingDiskIo,
 SUM(active_workers_count) AS activeWorkers,COUNT(*) AS visibleSchedulers
 FROM sys.dm_os_schedulers WHERE status='VISIBLE ONLINE' FOR JSON PATH)) AS schedulers,
 JSON_QUERY((SELECT wait_type AS type,waiting_tasks_count AS count,wait_time_ms AS waitMs
 FROM sys.dm_os_wait_stats WHERE wait_type IN ('LCK_M_X','LCK_M_U','LCK_M_S','WRITELOG','PAGEIOLATCH_SH','THREADPOOL','SOS_SCHEDULER_YIELD')
 FOR JSON PATH)) AS cumulativeInstanceWaits,
 JSON_QUERY((SELECT DB_NAME(v.database_id) AS databaseName,SUM(num_of_reads) AS reads,SUM(num_of_writes) AS writes,
 SUM(io_stall_read_ms) AS readStallMs,SUM(io_stall_write_ms) AS writeStallMs
 FROM sys.dm_io_virtual_file_stats(NULL,NULL) v
 WHERE DB_NAME(v.database_id) LIKE 'OpsPilot[_]AuthSmoke[_]%' OR DB_NAME(v.database_id) LIKE 'OpsPilot[_]AuthTests[_]%'
 GROUP BY v.database_id FOR JSON PATH)) AS testDatabaseIo
 FOR JSON PATH,WITHOUT_ARRAY_WRAPPER;
'@
$writer = [IO.StreamWriter]::new($path,$false,[Text.UTF8Encoding]::new($false))
try {
  $connection.Open()
  $command = $connection.CreateCommand(); $command.CommandText=$query; $command.CommandTimeout=5
  $watch = [Diagnostics.Stopwatch]::StartNew()
  while($watch.Elapsed.TotalSeconds -lt $DurationSeconds) {
    $sampleWatch=[Diagnostics.Stopwatch]::StartNew()
    # FOR JSON may return multiple chunks once concurrent requests enlarge the payload.
    $reader=$command.ExecuteReader();$json=[Text.StringBuilder]::new()
    try { while($reader.Read()){[void]$json.Append($reader.GetString(0))} }
    finally { $reader.Dispose() }
    $data=($json.ToString() | ConvertFrom-Json)
    $processes=@(Get-Process -Name sqlservr,dotnet,node -ErrorAction SilentlyContinue | Group-Object ProcessName | ForEach-Object {
      [ordered]@{name=$_.Name;count=$_.Count;cpuSeconds=($_.Group | Measure-Object CPU -Sum).Sum;workingSetBytes=($_.Group | Measure-Object WorkingSet64 -Sum).Sum}
    })
    $data | Add-Member -NotePropertyName processTotals -NotePropertyValue $processes
    $data | Add-Member -NotePropertyName collectionMs -NotePropertyValue $sampleWatch.ElapsedMilliseconds
    $writer.WriteLine(($data | ConvertTo-Json -Depth 12 -Compress));$writer.Flush()
    Start-Sleep -Milliseconds 250
  }
  Write-Output "Diagnostic capture completed: $path"
} finally { $writer.Dispose();$connection.Dispose() }

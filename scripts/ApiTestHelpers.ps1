# Shared by the live API scripts. Cookies and CSRF tokens stay in process memory.
function Invoke-OpsPilotTestRequest {
  param([string]$ApiUrl, [Microsoft.PowerShell.Commands.WebRequestSession]$Session,
        [string]$Path, [string]$Method = 'GET', [object]$Body)
  $headers = @{}
  if ($Method -notin @('GET','HEAD','OPTIONS')) {
    $csrf = Invoke-RestMethod "$ApiUrl/api/auth/csrf" -WebSession $Session
    $headers['X-CSRF-TOKEN'] = $csrf.token
  }
  $parameters = @{ Uri = "$ApiUrl$Path"; Method = $Method; WebSession = $Session; Headers = $headers; SkipHttpErrorCheck = $true }
  if ($null -ne $Body) { $parameters.ContentType = 'application/json'; $parameters.Body = $Body | ConvertTo-Json }
  Invoke-WebRequest @parameters
}
function Assert-OpsPilotStatus($Response, [int]$Expected) {
  if ($Response.StatusCode -ne $Expected) { throw "Expected HTTP $Expected, received $($Response.StatusCode)." }
}

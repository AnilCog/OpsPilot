param([string]$ConnectionString = $env:ConnectionStrings__OpsPilot)
# Run interactively in your own PowerShell 7 terminal. Stores only local development configuration.
$ErrorActionPreference = 'Stop'
$project = Join-Path (Split-Path $PSScriptRoot) 'OpsPilot.Api'
# Honor the configured server/login instead of silently selecting LocalDB.
if ([string]::IsNullOrWhiteSpace($ConnectionString)) {
  $secretPath = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'Microsoft/UserSecrets/OpsPilot-Local-Development/secrets.json'
  if (Test-Path -LiteralPath $secretPath) {
    $settings = Get-Content -LiteralPath $secretPath -Raw | ConvertFrom-Json
    $ConnectionString = $settings.'ConnectionStrings:OpsPilot'
  }
}
if ([string]::IsNullOrWhiteSpace($ConnectionString)) {
  throw 'Configure ConnectionStrings:OpsPilot in local user-secrets or ConnectionStrings__OpsPilot before setup. See docs/SQL_SERVER_AUTHENTICATION.md.'
}
$credential = Get-Credential -Message 'Choose the first administrator email and a strong password (12+ characters)'
if (-not $credential) { throw 'Administrator credentials were not supplied.' }
$oldConnection = $env:ConnectionStrings__OpsPilot
$oldEmail = $env:Bootstrap__Email
$oldPassword = $env:Bootstrap__Password
$oldEnvironment = $env:ASPNETCORE_ENVIRONMENT
try {
  $env:ConnectionStrings__OpsPilot = $ConnectionString
  $env:Bootstrap__Email = $credential.UserName
  $env:Bootstrap__Password = $credential.GetNetworkCredential().Password
  $env:ASPNETCORE_ENVIRONMENT = 'Development'
  dotnet ef database update --project $project
  if ($LASTEXITCODE -ne 0) { throw 'Migration failed.' }
  dotnet run --project $project --no-launch-profile -- --ProvisionAdmin=true
  if ($LASTEXITCODE -ne 0) { throw 'Administrator provisioning failed. Existing administrators must provision further accounts through the app.' }
  # Piped JSON keeps the random signing key out of command-line arguments and source files.
  @{ 'ConnectionStrings:OpsPilot'=$ConnectionString; 'Jwt:SigningKey'=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(64)) } |
    ConvertTo-Json | dotnet user-secrets set --project $project
  if ($LASTEXITCODE -ne 0) { throw 'Could not store local development configuration.' }
  Write-Output 'Development setup complete. Start the API with dotnet run --project OpsPilot.Api.'
}
finally {
  $env:ConnectionStrings__OpsPilot = $oldConnection
  $env:Bootstrap__Email = $oldEmail
  $env:Bootstrap__Password = $oldPassword
  $env:ASPNETCORE_ENVIRONMENT = $oldEnvironment
  $credential = $null
}


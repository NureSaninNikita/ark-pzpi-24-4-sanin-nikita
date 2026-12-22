$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$userName = Read-Host 'MySQL user [root]'
if (!$userName) { $userName = 'root' }
$password = Read-Host 'MySQL password' -AsSecureString
$credential = [System.Management.Automation.PSCredential]::new($userName, $password)
try {
    $cs = New-Object System.Data.Common.DbConnectionStringBuilder
    $cs.Add('Server', '127.0.0.1')
    $cs.Add('Port', '3306')
    $cs.Add('Database', 'sheltercare_lab3')
    $cs.Add('User ID', $userName)
    $cs.Add('Password', $credential.GetNetworkCredential().Password)
    $env:ConnectionStrings__Shelter = $cs.ConnectionString
    $adminPassword = Read-Host 'Initial ShelterCare admin password (12+ chars; ignored if already initialized)' -AsSecureString
    $env:SHELTER_ADMIN_PASSWORD = [System.Management.Automation.PSCredential]::new('admin', $adminPassword).GetNetworkCredential().Password
    Write-Host 'Open http://127.0.0.1:5080 after the server starts. Ctrl+C to stop.'
    dotnet run --no-launch-profile
} finally {
    Remove-Item Env:SHELTER_ADMIN_PASSWORD -ErrorAction SilentlyContinue
    if ($adminPassword) { $adminPassword.Dispose() }
    Remove-Item Env:ConnectionStrings__Shelter -ErrorAction SilentlyContinue
    if ($cs) { $cs.Clear() }
    $password.Dispose()
}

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
    $cs.Add('Database', 'sheltercare')
    $cs.Add('User ID', $userName)
    $cs.Add('Password', $credential.GetNetworkCredential().Password)
    $env:ConnectionStrings__Shelter = $cs.ConnectionString
    Write-Host 'Open http://127.0.0.1:5080 after the server starts. Ctrl+C to stop.'
    dotnet run --no-launch-profile
} finally {
    Remove-Item Env:ConnectionStrings__Shelter -ErrorAction SilentlyContinue
    if ($cs) { $cs.Clear() }
    $password.Dispose()
}

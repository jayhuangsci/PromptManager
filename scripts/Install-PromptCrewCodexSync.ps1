param(
    [Parameter(Mandatory=$true)][string]$Workspace,
    [string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PromptCrew/personal'),
    [string]$ProjectName,
    [string]$ProjectId,
    [string]$ToolsDirectory
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$workspacePath = (Resolve-Path -LiteralPath $Workspace).Path
if ($workspacePath.Length -gt [IO.Path]::GetPathRoot($workspacePath).Length) { $workspacePath=$workspacePath.TrimEnd([IO.Path]::DirectorySeparatorChar) }
$connection = Join-Path ([IO.Path]::GetFullPath($DataDirectory)) 'connection.json'
if (-not (Test-Path -LiteralPath $connection)) { throw 'Open the updated PromptCrew personal workspace before installing sync.' }
$sha = [Security.Cryptography.SHA256]::Create()
try { $identity = ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($workspacePath.ToUpperInvariant())))).Replace('-','').Substring(0,32) } finally { $sha.Dispose() }
$state = Join-Path $env:LOCALAPPDATA ('PromptCrew/codex-sync/' + $identity)
$installedTools = Join-Path $state ('tools/' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $installedTools -Force | Out-Null
if (-not $ToolsDirectory -and (Test-Path -LiteralPath (Join-Path $repo 'tools/PromptCrew.Tools.exe'))) { $ToolsDirectory = Join-Path $repo 'tools' }
if ($ToolsDirectory) {
    $source = (Resolve-Path -LiteralPath $ToolsDirectory).Path
    if (-not (Test-Path -LiteralPath (Join-Path $source 'PromptCrew.Tools.exe'))) { throw 'ToolsDirectory must contain PromptCrew.Tools.exe.' }
    Copy-Item -Path (Join-Path $source '*') -Destination $installedTools -Recurse -Force
} else {
    dotnet publish (Join-Path $repo 'src/PromptCrew.Tools') -c Release -r win-x64 --self-contained true -p:RuntimeFrameworkVersion=10.0.16 -o $installedTools --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Could not publish the standalone sync tool.' }
}
$arguments = @('codex-setup','--workspace',$workspacePath,'--connection',$connection,'--state-directory',$state)
if ($ProjectName) { $arguments += @('--project-name',$ProjectName) }
if ($ProjectId) { $arguments += @('--project-id',$ProjectId) }
$result = & (Join-Path $installedTools 'PromptCrew.Tools.exe') @arguments
if ($LASTEXITCODE -ne 0) { throw $result }
$setup = $result | ConvertFrom-Json
# Keep this machine's hook paths out of commits without changing other repositories' tracked rules.
$exclude = $null
try { $exclude = & git -C $workspacePath rev-parse --git-path info/exclude 2>$null; if ($LASTEXITCODE -ne 0) { $exclude=$null } } catch { $exclude=$null }
if ($exclude) {
    if (-not [IO.Path]::IsPathRooted($exclude)) { $exclude = Join-Path $workspacePath $exclude }
    $existing = if (Test-Path -LiteralPath $exclude) { [IO.File]::ReadAllText($exclude) } else { '' }
    if ($existing -notmatch '(?m)^/\.codex/hooks\.json\s*$') { [IO.File]::AppendAllText($exclude, "`n/.codex/hooks.json`n", (New-Object Text.UTF8Encoding($false))) }
}
Write-Host 'PromptCrew text sync is installed for:' $workspacePath
Write-Host 'Project:' $setup.projectId '| Employee:' $setup.employeeId
Write-Host 'Binding:' $setup.bindingFile
Write-Host 'Next: in Codex, open Settings > Hooks (or Review hooks) and trust the PromptCrew hook.'
Write-Host 'Then submit a text prompt. In PromptCrew select the Codex project and click Refresh.'
Write-Host ('Check pending transfers: & "' + (Join-Path $installedTools 'PromptCrew.Tools.exe') + '" codex-status --binding "' + $setup.bindingFile + '"')

param([switch]$SelfContained, [ValidateSet('win-x64','win-arm64')][string]$Runtime = 'win-x64',
    [ValidatePattern('^10\.0\.\d+$')][string]$RuntimeFrameworkVersion = '10.0.16')
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$artifacts = Join-Path $repo 'artifacts'
$package = Join-Path $artifacts ('promptcrew-' + $Runtime + '-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $package -Force | Out-Null
$projects = @{ desktop='desktop/PromptCrew.Desktop'; api='src/PromptCrew.Api'; tools='src/PromptCrew.Tools' }
# Self-contained apps must embed a patched runtime, even on a machine with an older SDK runtime.
[string[]]$runtimeArguments = if ($SelfContained) { @("-p:RuntimeFrameworkVersion=$RuntimeFrameworkVersion") } else { @() }
foreach ($part in $projects.Keys) {
    dotnet publish (Join-Path $repo $projects[$part]) -c Release -r $Runtime --self-contained $SelfContained.IsPresent.ToString().ToLowerInvariant() @runtimeArguments -o (Join-Path $package $part) --nologo
    if ($LASTEXITCODE -ne 0) { throw "$part publish failed." }
}
dotnet publish (Join-Path $repo 'desktop/PromptCrew.Launcher') -c Release -r $Runtime --self-contained $SelfContained.IsPresent.ToString().ToLowerInvariant() @runtimeArguments -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o $package --nologo
if ($LASTEXITCODE -ne 0) { throw 'Launcher publish failed.' }
Copy-Item -LiteralPath (Join-Path $package 'PromptCrew.exe') -Destination (Join-Path $package 'PromptCrew-Demo.exe')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Run-PromptCrewPackage.ps1') -Destination (Join-Path $package 'Run.ps1')
Copy-Item -LiteralPath (Join-Path $repo 'skills/promptcrew-journal') -Destination (Join-Path $package 'promptcrew-journal') -Recurse
Copy-Item -LiteralPath (Join-Path $repo 'tools/promptcrew.function.json') -Destination $package
New-Item -ItemType Directory -Path (Join-Path $package 'scripts') -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $repo 'scripts/Install-PromptCrewCodexSync.ps1') -Destination (Join-Path $package 'scripts')
Copy-Item -LiteralPath (Join-Path $repo 'Install-CodexTextSync.cmd') -Destination $package
$runtimeNote = if ($SelfContained) { 'The .NET runtime is included.' } else { 'Install .NET 10 Desktop Runtime and ASP.NET Core 10 Runtime.' }
@"
PromptCrew · AI Employee Prompt Manager
$runtimeNote
Extract the entire ZIP, then double-click:
  PromptCrew-Demo.exe   English game-project demo
  PromptCrew.exe        Personal workspace
Keep the api, desktop, and tools folders beside the executables.
Record a prompt: click + beside an employee, enter the prompt, and save.
Templates: choose RTF, ICIO, CO-STAR, CRISPE, or Few-shot in the prompt editor. Fill fields, preview, insert, then save.
Ctrl+Enter saves; Esc closes the composer and keeps its draft.
Connection settings include testing, cancellation, and timeouts. Remote services require HTTPS.
Personal data: %LOCALAPPDATA%/PromptCrew/personal
English demo: %LOCALAPPDATA%/PromptCrew/demo-en
Previous demo data remains in the original demo folder.
Closing the desktop stops the service started by the launcher. Keep it open for Agent calls.
If the default port is occupied, the launcher selects another port. See connection.json in the data folder.
Agent tool: tools/PromptCrew.Tools.exe invoke request.json
Codex text sync: open PromptCrew.exe, then run Install-CodexTextSync.cmd -Workspace "C:\path\to\your\project".
Review and trust the generated hook in Codex Settings > Hooks. New text prompts are then archived under the Codex employee.
The initial release syncs input text only. Click Refresh to see new records. Reopening PromptCrew retries pending transfers.
Source, API, and Skill setup: https://github.com/jayhuangsci/PromptManager
"@ | Set-Content -LiteralPath (Join-Path $package 'README.txt') -Encoding utf8
$archive = Join-Path $artifacts "PromptCrew-$Runtime.zip"
$release = Join-Path $artifacts "PromptCrew-$Runtime"
$artifactPrefix = [IO.Path]::GetFullPath($artifacts).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
$backup = $release + '-previous-' + [Guid]::NewGuid().ToString('N')
foreach ($target in @($package, $release, $backup)) {
    if (-not [IO.Path]::GetFullPath($target).StartsWith($artifactPrefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Publish target must remain inside artifacts.' }
}
if (Test-Path -LiteralPath $release) { Move-Item -LiteralPath $release -Destination $backup }
Move-Item -LiteralPath $package -Destination $release
$package = $release
Compress-Archive -Path (Join-Path $package '*') -DestinationPath $archive -Force
Write-Host "Package created: $archive"
Write-Host "Double-click: $(Join-Path $package 'PromptCrew-Demo.exe')"

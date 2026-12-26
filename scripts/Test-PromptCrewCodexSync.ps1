param([int]$Port = 5286, [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (-not $NoBuild) { dotnet build (Join-Path $repo 'PromptCrew.slnx') -c Release --nologo; if ($LASTEXITCODE -ne 0) { throw 'Build failed.' } }
$checks = Join-Path $repo ('.local/codex-sync-check-' + [Guid]::NewGuid().ToString('N'))
$workspace = Join-Path $checks 'project space Unicode 文本'
$data = Join-Path $checks 'data'; $state = Join-Path $checks 'state'
New-Item -ItemType Directory -Path $workspace,$data -Force | Out-Null
$tool = Join-Path $repo 'src/PromptCrew.Tools/bin/Release/net10.0/PromptCrew.Tools.exe'
$server = $null
$names = @('PromptCrew__DataDirectory','PromptCrew__DemoMode','PromptCrew__AdminKeyFile','PromptCrew__AdminKey','ASPNETCORE_URLS','ASPNETCORE_ENVIRONMENT')
$saved = @{}; foreach ($name in $names) { $saved[$name] = [Environment]::GetEnvironmentVariable($name,'Process') }
function Start-TestService([int]$ServicePort) {
    if (Get-NetTCPConnection -LocalPort $ServicePort -State Listen -ErrorAction SilentlyContinue) { throw "Test port $ServicePort is occupied." }
    $env:PromptCrew__DataDirectory=$data; $env:PromptCrew__DemoMode='false'; $env:PromptCrew__AdminKeyFile=Join-Path $data 'admin.key'
    Remove-Item Env:PromptCrew__AdminKey -ErrorAction SilentlyContinue
    $env:ASPNETCORE_URLS="http://127.0.0.1:$ServicePort"; $env:ASPNETCORE_ENVIRONMENT='Development'
    $script:server = Start-Process dotnet -ArgumentList @('"'+(Join-Path $repo 'src/PromptCrew.Api/bin/Release/net10.0/PromptCrew.Api.dll')+'"') -WorkingDirectory $repo -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $checks "api-$ServicePort.log") -RedirectStandardError (Join-Path $checks "api-$ServicePort-error.log")
    for ($i=0;$i -lt 100;$i++) {
        try { if ((Invoke-RestMethod "$env:ASPNETCORE_URLS/health" -TimeoutSec 1).product -eq 'PromptCrew') { break } } catch { }
        if ($server.HasExited) { throw 'Test service exited.' }
        Start-Sleep -Milliseconds 100
    }
    @{apiUrl=$env:ASPNETCORE_URLS;keyFile=$env:PromptCrew__AdminKeyFile} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $data 'connection.json') -Encoding utf8
}
function Invoke-Input([hashtable]$Event) {
    $start = [Diagnostics.ProcessStartInfo]::new((Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'))
    $start.UseShellExecute=$false; $start.CreateNoWindow=$true; $start.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $start.RedirectStandardInput=$true; $start.RedirectStandardOutput=$true; $start.RedirectStandardError=$true
    $start.StandardInputEncoding=[Text.UTF8Encoding]::new($false)
    foreach ($argument in @('-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass','-File',(Join-Path $state 'Capture-CodexPrompt.ps1'),'-Binding',(Join-Path $state 'binding.json'))) { $start.ArgumentList.Add($argument) }
    $process=[Diagnostics.Process]::Start($start)
    try {
        $process.StandardInput.Write(($Event | ConvertTo-Json -Depth 8 -Compress)); $process.StandardInput.Close()
        $stdout=$process.StandardOutput.ReadToEnd(); $stderr=$process.StandardError.ReadToEnd(); $process.WaitForExit()
        if ($process.ExitCode -ne 0 -or $stdout.Length -ne 0) { throw 'The hook must exit successfully without adding model context.' }
    } finally { $process.Dispose() }
}
function Rounds {
    $binding=Get-Content (Join-Path $state 'binding.json') -Raw | ConvertFrom-Json
    $key=[IO.File]::ReadAllText($binding.keyFile).Trim()
    return (Invoke-RestMethod "$env:ASPNETCORE_URLS/api/projects/$($binding.projectId)/rounds?take=200" -Headers @{'X-Api-Key'=$key}).items
}
try {
    Start-TestService $Port
    $setupRaw=& $tool codex-setup --workspace $workspace --connection (Join-Path $data 'connection.json') --state-directory $state
    if ($LASTEXITCODE -ne 0) { throw $setupRaw }
    $event=@{hook_event_name='UserPromptSubmit';session_id='live-session';turn_id='first';cwd=$workspace;prompt=('同步测试 · Preserve this exact input.'+[Environment]::NewLine+'中文和 C# ```code```');model='codex-test';transcript_path='This-file-must-not-be-read.jsonl'}
    Invoke-Input $event; Invoke-Input $event
    $rows=@(Rounds); if ($rows.Count -ne 1 -or $rows[0].input -cne $event.prompt -or $rows[0].source -ne 'Codex' -or $rows[0].status -ne 'PendingOutput') { throw 'Unicode input or idempotency verification failed.' }
    $first=$rows[0].id
    $event.turn_id='second'; $event.prompt='Second input in the same Codex conversation.'; Invoke-Input $event
    $rows=@(Rounds); if ($rows.Count -ne 2 -or @($rows | Where-Object parentRoundId -eq $first).Count -ne 1) { throw 'Conversation parent verification failed.' }
    $event.session_id='another-session'; $event.turn_id='third'; Invoke-Input $event
    if (@((Rounds).chainId | Select-Object -Unique).Count -ne 2) { throw 'Conversation separation failed.' }
    $event.cwd=$workspace+'-different'; Invoke-Input $event; $event.cwd=$workspace
    if (@(Rounds).Count -ne 3) { throw 'Another project was incorrectly captured.' }
    Stop-Process -Id $server.Id; $server.WaitForExit(); $server=$null
    $event.turn_id='offline'; $event.prompt='Keep this text while PromptCrew is closed.'; Invoke-Input $event
    if (@(Get-ChildItem (Join-Path $state 'queue/pending') -Filter '*.json').Count -ne 1) { throw 'Offline input was not retained.' }
    Start-TestService ($Port+1)
    $flushed=& $tool codex-flush --binding (Join-Path $state 'binding.json') | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or $flushed.pending -ne 0 -or @(Rounds).Count -ne 4) { throw 'Recovery on a changed service port failed.' }
    $binding=Get-Content (Join-Path $state 'binding.json') -Raw | ConvertFrom-Json
    $originalKey=[IO.File]::ReadAllText($binding.keyFile)
    try {
        [IO.File]::WriteAllText($binding.keyFile, 'invalid-key-for-authentication-test-1234567890')
        $event.turn_id='auth-retry'; Invoke-Input $event
        if (@(Get-ChildItem (Join-Path $state 'queue/pending') -Filter '*.json').Count -ne 1) { throw 'Authentication failure discarded the queued input.' }
    } finally { [IO.File]::WriteAllText($binding.keyFile,$originalKey) }
    $flushed=& $tool codex-flush --binding (Join-Path $state 'binding.json') | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or $flushed.pending -ne 0 -or @(Rounds).Count -ne 5) { throw 'Authentication recovery failed.' }
    @{ok=$true;records=5;unicode=$true;duplicateCallback=$true;parentLinks=$true;projectFiltering=$true;offlineRecovery=$true;changedPort=$true;authenticationRecovery=$true;windowsPowerShell='5.1';artifacts=$checks} | ConvertTo-Json
} finally {
    if ($server -and -not $server.HasExited) { Stop-Process -Id $server.Id }
    foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name,$saved[$name],'Process') }
}

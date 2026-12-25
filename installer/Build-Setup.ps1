param(
    [Parameter(Mandatory=$true)][string]$AppPath,
    [Parameter(Mandatory=$true)][string]$OutputPath,
    [Parameter(Mandatory=$true)][string]$IconPath
)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$app = (Get-Item -LiteralPath $AppPath).FullName
$icon = (Get-Item -LiteralPath $IconPath).FullName
$target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
if ($target -eq $app -or $target -eq $icon -or [IO.Path]::GetExtension($target) -ne '.exe') { throw 'Invalid setup output path' }
$null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('SeerPinBuild-' + [Guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($scratch)
$helper = Join-Path $scratch 'Uninstall.exe'
$hashes = Join-Path $scratch 'hashes.txt'
$log = Join-Path ([IO.Path]::GetTempPath()) ('SeerPinSelfCheck-' + [Guid]::NewGuid().ToString('N') + '.log')
$manifest = Join-Path $PSScriptRoot 'asInvoker.manifest'
$flags = @('/nologo','/utf8output','/optimize+','/codepage:65001','/langversion:5','/warnaserror+','/platform:x64','/target:winexe',"/win32icon:$icon","/win32manifest:$manifest")
$files = @((Join-Path $PSScriptRoot 'Package.cs'), (Join-Path $PSScriptRoot 'Setup.cs'))
try {
    & $compiler @flags /define:UNINSTALL "/out:$helper" @files
    if ($LASTEXITCODE -ne 0) { throw 'Uninstaller compilation failed' }
    $checksums = (Get-FileHash -LiteralPath $app -Algorithm SHA256).Hash + "`n" + (Get-FileHash -LiteralPath $helper -Algorithm SHA256).Hash
    [IO.File]::WriteAllText($hashes, $checksums, [Text.Encoding]::ASCII)
    & $compiler @flags "/out:$target" "/resource:$app,app.bin" "/resource:$helper,remove.bin" "/resource:$hashes,hashes.txt" @files
    if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed' }
    # Exercise the actual embedded files. This switch never creates Windows uninstall entries.
    $check = Start-Process -FilePath $target -ArgumentList "--self-check `"$log`"" -WindowStyle Hidden -PassThru -Wait
    if ($check.ExitCode -ne 0) {
        $detail = if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Raw } else { '(no diagnostic log)' }
        throw "Setup self-check failed ($($check.ExitCode)): $detail"
    }
    Write-Output "Setup self-check passed. $target"
}
finally {
    foreach ($temporary in @($helper,$hashes,$log)) {
        if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) }
    }
    if ([IO.Directory]::Exists($scratch)) { [IO.Directory]::Delete($scratch,$false) }
}

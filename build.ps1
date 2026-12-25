param([switch]$Test,[switch]$Package,[switch]$Preview,[string]$BpImage)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $flags = @('/nologo','/utf8output','/optimize+','/unsafe','/codepage:65001','/langversion:5','/warnaserror+','/platform:x64')
    if (!(Test-Path -LiteralPath 'build')) { New-Item -ItemType Directory -Path 'build' | Out-Null }
    if (!(Test-Path -LiteralPath 'dist')) { New-Item -ItemType Directory -Path 'dist' | Out-Null }
    & $compiler @flags /main:MakeIcon /out:build\MakeIcon.exe src\*.cs tests\MakeIcon.cs
    if ($LASTEXITCODE -ne 0) { throw 'Icon build failed' }
    & .\build\MakeIcon.exe
    if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed' }
    $app = 'dist\巅峰阵容钉.exe'
    & $compiler @flags /target:winexe /win32icon:build\app.ico "/out:$app" src\*.cs
    if ($LASTEXITCODE -ne 0) { throw 'Build failed. Close the running app before rebuilding.' }
    if ($Test -or $Package -or $BpImage) {
        & $compiler @flags /main:SeerPin.Checks /out:build\Checks.exe src\*.cs tests\*Checks.cs
        if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }
        & .\build\Checks.exe
        if ($LASTEXITCODE -ne 0) { throw 'Checks failed' }
        if ($BpImage) {
            & .\build\Checks.exe $BpImage
            if ($LASTEXITCODE -ne 0) { throw 'Screenshot checks failed' }
        }
    }
    if ($Preview) {
        & $compiler @flags /main:SeerPin.PinForm /out:build\Preview.exe src\*.cs tests\Preview.cs
        if ($LASTEXITCODE -ne 0) { throw 'Preview compilation failed' }
        & .\build\Preview.exe
        if ($LASTEXITCODE -ne 0) { throw 'Preview failed' }
    }
    if ($Package) {
        $version = (Get-Item -LiteralPath $app).VersionInfo.FileVersion -replace '\.0$',''
        $setup = "dist\SeerPin-Setup-v$version.exe"
        & .\installer\Build-Setup.ps1 -AppPath $app -OutputPath $setup -IconPath 'build\app.ico'
        $digest = (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLowerInvariant()
        $name = Split-Path -Leaf $setup
        "$digest  $name" | Set-Content -LiteralPath "$setup.sha256" -Encoding ASCII
    }
}
finally { Pop-Location }

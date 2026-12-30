# Windows 8.0, 8.1, 10 и 11 x64. Ключ -WithWin7 добавляет Windows 7 x64 (7600).
param(
    [string]$Out = (Join-Path $PSScriptRoot '..\gotovo'),
    [string]$Work = (Join-Path $env:TEMP 'dvadtsatka-sborka'),
    [switch]$WithWin7,
    [string]$Zig = 'zig.exe'
)
$ErrorActionPreference = 'Stop'
$pets = Join-Path $PSScriptRoot '..\Dvadtsatka\Dvadtsatka.csproj'
$seven = (Resolve-Path "$PSScriptRoot\..\Win7").Path
New-Item -ItemType Directory -Force $Out, $Work | Out-Null
$Out = (Resolve-Path $Out).Path
$Work = (New-Item -ItemType Directory -Path (Join-Path $Work ([guid]::NewGuid().ToString('N')))).FullName
function Invoke-BuildStep($what) { & $what; if ($LASTEXITCODE) { throw "Шаг не удался, код $LASTEXITCODE" } }
function Write-CommandFile([string]$Path, [string]$Template) {
    $text = $Template -replace "\r?\n", "`r`n"
    if ($WithWin7) {
        # cmd.exe in Windows 7 has problems reading UTF-8 batch files.
        $text = $text.Replace('chcp 65001', 'chcp 866')
        $encoding = [Text.Encoding]::GetEncoding(866)
    } else { $encoding = [Text.UTF8Encoding]::new($false) }
    [IO.File]::WriteAllText($Path, $text, $encoding)
}
function New-PetInstaller([string]$Stub, [string]$Source, [string]$Tag, [string[]]$Options) {
    $id = "$version$Tag"
    $name = "Ustanovka_pitomcev_$($id)_x64.exe"
    $file = Join-Path $Out $name
    $log = "$Work\pack-$id.txt"
    $arguments = @('--pack', ('"' + $Source + '"'), ('"' + "$Work\$name" + '"'), '--log', ('"' + $log + '"')) + $Options
    $p = Start-Process $Stub -WindowStyle Hidden -ArgumentList $arguments -Wait -PassThru
    if ($p.ExitCode) { throw (Get-Content $log -Raw) }
    Move-Item -LiteralPath "$Work\$name" -Destination $file -Force
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    "$hash  $name" | Set-Content -LiteralPath "$file.sha256" -Encoding ASCII
    $template = [IO.File]::ReadAllText("$PSScriptRoot\Proverit.cmd.in")
    Write-CommandFile "$Out\Proverit_$id.cmd" $template.Replace('@VERSION@', $id).Replace('@HASH@', $hash)
    '{0}  {1:0} МБ  {2}' -f $file, ((Get-Item $file).Length / 1MB), $hash
}

$shaderOptions = @()
if ($WithWin7) {
    $Zig = (Get-Command $Zig -CommandType Application).Source
    $shaderOptions = @("-p:PetShaders=$Work\shaders.bin")
    Invoke-BuildStep {
        dotnet build "$seven\Pets\Pets7.csproj" -c Release --artifacts-path "$Work\obj-pets7" @shaderOptions -o "$Work\app7" -v q -nologo
    }
    # Include the CLR 2 assemblies only. Do not copy SDK documentation, tool
    # DLLs or machine-specific build outputs to an offline user's computer.
    $null = New-Item -ItemType Directory "$Work\win7"
    foreach ($entry in 'Assets','Dvadtsatka.exe','Dvadtsatka.exe.config','Theraot.Core.dll','Newtonsoft.Json.dll','SharpDX.dll','SharpDX.DXGI.dll','SharpDX.Direct3D11.dll','THIRD-PARTY.md') {
        Copy-Item -LiteralPath "$Work\app7\$entry" -Destination "$Work\win7" -Recurse
    }
    Invoke-BuildStep {
        dotnet build "$seven\Setup\Setup7.csproj" -c Release --artifacts-path "$Work\obj-setup7" -o "$Work\stub7" -v q -nologo
    }
}
foreach ($target in 'modern', 'win8') {
    $legacy = $target -eq 'win8'
    $payload = Join-Path $Work $target
    Invoke-BuildStep {
        dotnet publish $pets -c Release "-p:Win8=$legacy" @shaderOptions --artifacts-path "$Work\obj-$target" -r win-x64 --self-contained true -p:DebugType=none -o $payload -v q -nologo
    }
    Copy-Item -LiteralPath "$PSScriptRoot\..\THIRD-PARTY.md" -Destination $payload
}
foreach ($dll in 'ucrtbase.dll', 'api-ms-win-crt-runtime-l1-1-0.dll', 'd3dcompiler_47.dll') {
    if (!(Test-Path -LiteralPath "$Work\win8\$dll")) { throw "Нет $dll в сборке Windows 8" }
}
Invoke-BuildStep { dotnet build "$PSScriptRoot\Ustanovshchik.csproj" -c Release --artifacts-path "$Work\obj-setup" -o "$Work\stub" -v q -nologo }
$version = (Get-Item "$Work\modern\Dvadtsatka.exe").VersionInfo.ProductVersion
$options = @('--win8', ('"' + "$Work\win8" + '"'))
if ($WithWin7) {
    & "$seven\Bootstrap\build.ps1" -Zig $Zig -Folder "$Work\loader" -Setup7 "$Work\stub7\Ustanovshchik.exe" -Setup8 "$Work\stub\Ustanovshchik.exe"
    $options += @('--win7', ('"' + "$Work\win7" + '"'), '--bootstrap', ('"' + "$Work\loader\bootstrap.exe" + '"'))
    New-PetInstaller "$Work\stub7\Ustanovshchik.exe" "$Work\win7" '_Win7' @()
}
New-PetInstaller "$Work\stub\Ustanovshchik.exe" "$Work\modern" '' $options
Write-CommandFile "$Out\Proverit_grafiku_$version.cmd" ([IO.File]::ReadAllText("$PSScriptRoot\Proverit_grafiku.cmd"))

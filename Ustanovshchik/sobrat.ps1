# Собирает установщик питомцев одним файлом:  pwsh -File sobrat.ps1 [-Out папка]
# Нужен .NET SDK 10. Готовый установщик работает на Windows 10 и 11 без установки .NET.
param([string]$Out = (Join-Path $PSScriptRoot '..\gotovo'), [string]$Work = (Join-Path $env:TEMP 'dvadtsatka-sborka'))
$ErrorActionPreference = 'Stop'; $pets = Join-Path $PSScriptRoot '..\Dvadtsatka'; New-Item -ItemType Directory -Force $Out, $Work | Out-Null; $Out = (Resolve-Path $Out).Path
function Run($what) { & $what; if ($LASTEXITCODE) { throw "Шаг не удался: код $LASTEXITCODE" } }
if (Test-Path "$Work\payload") { Remove-Item "$Work\payload" -Recurse -Force }
Run { dotnet publish "$pets\Dvadtsatka.csproj" -c Release -r win-x64 --self-contained true -p:DebugType=none -o "$Work\payload" -v q -nologo }
Run { dotnet build "$PSScriptRoot\Ustanovshchik.csproj" -c Release -o "$Work\stub" -v q -nologo }
$file = Join-Path $Out 'Ustanovka_pitomcev.exe'; $p = Start-Process "$Work\stub\Ustanovshchik.exe" -ArgumentList '--pack', "`"$Work\payload`"", "`"$file`"", '--log', "`"$Work\pack.txt`"" -Wait -PassThru; if ($p.ExitCode) { throw (Get-Content "$Work\pack.txt" -Raw) }
'{0}  {1:0} МБ' -f $file, ((Get-Item $file).Length / 1MB)

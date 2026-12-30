param(
    [Parameter(Mandatory)][string]$Zig,
    [Parameter(Mandatory)][string]$Folder,
    [Parameter(Mandatory)][string]$Setup7,
    [Parameter(Mandatory)][string]$Setup8
)
$ErrorActionPreference = 'Stop'
$Zig = (Get-Command $Zig -CommandType Application).Source
$includes = Join-Path (Split-Path -Parent $Zig) 'lib\libc\include\any-windows-any'
$Folder = (New-Item -ItemType Directory -Force -Path $Folder).FullName
Copy-Item -LiteralPath "$PSScriptRoot\main.c","$PSScriptRoot\setup.rc","$PSScriptRoot\..\Setup\app.manifest","$PSScriptRoot\..\..\Ustanovshchik\Assets\icon.ico" -Destination $Folder
Copy-Item -LiteralPath $Setup7 -Destination "$Folder\setup7.exe"
Copy-Item -LiteralPath $Setup8 -Destination "$Folder\setup8.exe"

# Keep the loader's imports limited to the Win7 RTM system libraries.
$exports = @{
    kernel32 = 'CloseHandle CreateDirectoryW CreateFileW CreateProcessW DeleteFileW ExitProcess FindResourceW GetCommandLineW GetExitCodeProcess GetModuleFileNameW GetTempPathW GetVersionExW LoadResource LocalFree LockResource RemoveDirectoryW SizeofResource WaitForSingleObject WriteFile lstrcatW lstrcmpW lstrcpyW lstrlenW'
    ole32 = 'CoCreateGuid StringFromGUID2'
    shell32 = 'CommandLineToArgvW'
    user32 = 'MessageBoxW'
}
Push-Location -LiteralPath $Folder
try {
    foreach ($dll in $exports.Keys) {
        @("LIBRARY $dll.dll", 'EXPORTS') + ($exports[$dll] -split ' ') | Set-Content -LiteralPath "$dll.def" -Encoding ASCII
        & $Zig dlltool -m i386:x86-64 -d "$dll.def" -l "$dll.lib"
        if ($LASTEXITCODE) { throw "Cannot prepare import library $dll" }
    }
    & $Zig rc /fo bootstrap.res setup.rc
    if ($LASTEXITCODE) { throw 'Cannot build setup resources' }
    & $Zig cc -target x86_64-windows.win7-gnu -Os -Werror -Wno-deprecated-declarations -isystem $includes -ffreestanding -c main.c -o main.obj
    if ($LASTEXITCODE) { throw 'Cannot compile the native loader' }
    & $Zig lld-link /nodefaultlib /machine:x64 /opt:ref /dynamicbase /nxcompat /entry:WinMainCRTStartup '/subsystem:windows,6.01' /out:bootstrap.exe main.obj bootstrap.res kernel32.lib user32.lib shell32.lib ole32.lib
    if ($LASTEXITCODE) { throw 'Cannot link the native loader' }
}
finally { Pop-Location }

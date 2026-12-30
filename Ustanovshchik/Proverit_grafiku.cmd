@echo off
setlocal
chcp 65001 >nul
set "PET_HOME="
for /f "tokens=2,*" %%A in ('reg.exe query "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Dvadtsatka" /v InstallLocation 2^>nul') do if "%%A"=="REG_SZ" set "PET_HOME=%%B"
if not defined PET_HOME set "PET_HOME=%LOCALAPPDATA%\Programs\Dvadtsatka"
if not exist "%PET_HOME%\Dvadtsatka.exe" goto missing
set "PET_REPORT=%LOCALAPPDATA%\Dvadtsatka\Graphics-%RANDOM%-%RANDOM%"
echo Проверяю графику питомцев. Проверка может занять несколько минут.
echo Программа сохранит отчёт на этом ПК. Подключение к интернету не требуется.
start "" /wait "%PET_HOME%\Dvadtsatka.exe" --feast "%PET_REPORT%" graphics
if errorlevel 1 goto failed
if not exist "%PET_REPORT%\tree.png" goto failed
if not exist "%PET_REPORT%\navigator-snow.png" goto missing
echo OK. Проверка графики пройдена.
echo Сравните снег и ёлку на снимках snow.png и tree.png с тем, что видите в приложении.
echo На снимке navigator-snow.png должны быть видны все три питомца.
set "RC=0"
goto report
:failed
echo Во время проверки произошла ошибка. Подробности смотрите в отчёте.
set "RC=1"
:report
echo Папка с отчётом и снимками
echo "%PET_REPORT%"
if /i not "%~1"=="--no-pause" if exist "%PET_REPORT%\" start "" explorer.exe "%PET_REPORT%"
goto finish
:missing
echo Установите версию 1.6.6 или новее и повторите проверку.
set "RC=2"
:finish
if /i not "%~1"=="--no-pause" pause
exit /b %RC%

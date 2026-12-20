REM Install the bundle's prerequisites from its own declarations (src\Vixen.DeployBundle\*.wxs),
REM verified by size, SHA-512 and Microsoft signature before each one runs.
powershell -NoProfile -ExecutionPolicy Bypass -File C:\Dev\Vixen\Build\Verify-InstallerPrerequisites.ps1 -Install -DownloadDir C:\users\WDAGUtilityAccount\Downloads\prerequisites
if errorlevel 1 echo PREREQUISITE INSTALL FAILED - see output above & pause

REM Launch App install panel
appwiz.cpl

REM open output folder
explorer "c:\Dev\Vixen"
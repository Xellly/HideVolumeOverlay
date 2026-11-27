@echo off
rem Stops HideVolumeOverlay, removes it from Windows startup and restores the volume overlay.
"%~dp0HideVolumeOverlay.exe" -uninstall
echo HideVolumeOverlay has been uninstalled. You can now delete this folder.
pause

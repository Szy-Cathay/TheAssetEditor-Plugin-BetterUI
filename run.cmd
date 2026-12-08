@echo off
rem Builds AssetEditor and the plugin, then starts AssetEditor with the plugin loaded.
setlocal
cd /d "%~dp0"

dotnet build TheAssetEditor\AssetEditor\AssetEditor.csproj -v quiet -clp:ErrorsOnly || exit /b 1
dotnet build HelloEditor.sln -v quiet -clp:ErrorsOnly || exit /b 1

set "ASSETEDITOR_PLUGIN_PATHS=%~dp0DevPlugins"
start "" "TheAssetEditor\AssetEditor\bin\Debug\net10.0-windows\AssetEditor.exe"

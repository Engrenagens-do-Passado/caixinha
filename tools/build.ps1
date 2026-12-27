# Builds the Caixinha project for WebGPU and writes the comparison page next to the build.
#
# Run tools\blender\export_versions.py (Blender) and tools\scene-writer (dotnet run) first when the
# glb files or the scene change. This script only builds and writes caixinha.html.
$ErrorActionPreference = 'Stop'

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$Output = 'C:/dev/helworks/builds/caixinha/webgpu'
$Cache = 'C:/dev/helworks/builds/caixinha/cache'

& powershell.exe -NoProfile -ExecutionPolicy Bypass -File 'C:/dev/helworks/helengine/scripts/build-platform.ps1' `
    -Project (Join-Path $ProjectRoot 'project.heproj') -Platform webgpu -Output $Output -BuildProfile release -CacheRoot $Cache
if ($LASTEXITCODE -ne 0) { throw "WebGPU build failed with exit code $LASTEXITCODE." }

& python (Join-Path $PSScriptRoot 'page/write_page.py') $Output
if ($LASTEXITCODE -ne 0) { throw "Writing caixinha.html failed with exit code $LASTEXITCODE." }

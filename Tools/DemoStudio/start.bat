@echo off
rem AiOn Demo Studio launcher: starts the server once (minimized) and opens the browser.
rem Running it again only opens the browser, because the server is already up.
cd /d "%~dp0"
set "URL=http://localhost:5190"
powershell -NoProfile -ExecutionPolicy Bypass -Command "try { Invoke-WebRequest -UseBasicParsing -TimeoutSec 2 http://127.0.0.1:5190/api/ping | Out-Null; exit 0 } catch { exit 1 }"
if errorlevel 1 (
  start "AiOn Demo Studio server - close this window to stop the studio" /min cmd /c "node server.mjs"
  powershell -NoProfile -ExecutionPolicy Bypass -Command "for ($i = 0; $i -lt 60; $i++) { try { Invoke-WebRequest -UseBasicParsing -TimeoutSec 2 http://127.0.0.1:5190/api/ping | Out-Null; break } catch { Start-Sleep -Milliseconds 250 } }"
)
start "" "%URL%"

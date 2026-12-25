@echo off
rem Run with file watching but without hot reload (rebuild + restart on change).
rem Start this one first, then the Blazor apps, so the shared project is not built twice at the same moment.
cd /d "%~dp0"
dotnet watch --no-hot-reload run

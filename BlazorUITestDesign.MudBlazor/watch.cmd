@echo off
rem Run with file watching but without hot reload (rebuild + restart on change).
cd /d "%~dp0"
dotnet watch --no-hot-reload run

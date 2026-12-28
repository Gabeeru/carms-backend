@echo off
rem CARMS database CLI wrapper — forwards all args to the CLI project.
rem Usage: carms db migrate | seed | reset [--yes] | drop [--yes] | admin <email> <password> [name]
dotnet run --project "%~dp0CARMS.Cli" -- %*

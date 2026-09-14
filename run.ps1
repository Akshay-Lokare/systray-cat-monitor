# Stops any running instance, then builds and launches Cat Task Runner.
Stop-Process -Name CatTaskRunner -Force -ErrorAction SilentlyContinue
dotnet run

# Stops any running instance, then builds and launches MeowMeter.
Stop-Process -Name MeowMeter -Force -ErrorAction SilentlyContinue
Stop-Process -Name CatTaskRunner -Force -ErrorAction SilentlyContinue
dotnet run

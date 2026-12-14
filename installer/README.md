# Установщик C# — первый срез

Это читающие команды `info` и `verify` на .NET 10. Они не скачивают пакеты и не меняют игру. `START.cmd` по-прежнему запускает PowerShell. Номер сборки в `app/version.json` этот проект не меняет: версия самого установщика — 0.1.0.

Запуск из корня репозитория, SDK 10:

```powershell
$env:PATH = "$env:LOCALAPPDATA\dotnet-10;$env:PATH"
dotnet run --project installer/src/CEGA.Cli -- info --root .
dotnet test installer/CEGA.Company.sln
```

`verify` в исходном дереве сообщает, что манифеста релиза нет. Он появляется в собранном архиве. Полная установка, параллельная загрузка и замена PowerShell — следующие срезы, не этот.

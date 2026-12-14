# Development & Testing Guide

## Prerequisites

- Windows OS
- .NET Framework 4.8 Targeting Pack
- .NET SDK (tested with `11.0.101`) or Visual Studio 2022+
- `x64` platform target, C# `7.3` (`LangVersion 7.3`)

## Building

```powershell
dotnet build ScanSharp.sln
```

## Running Tests

```powershell
dotnet test ScanSharp.sln --no-build
```

The test suite uses **xUnit 2.4.2** (`ScanSharp.Tests`).

## Project Conventions

- Keep `LangVersion` at `7.3` and target `net48` (`x64`) across all projects.
- Place rule definitions in `resources/` (`rules.json`, `sql-rules.json`, `sp2016-se-rules.json`) and ensure they are copied to output.
- Do not commit build outputs (`bin/`, `obj/`, `dist/`), `.scansharp.cache`, `setup.inf`, `setup.rpt`, or generated `.xlsx`/`.pdf` artifacts.

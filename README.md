# Netick Networked Lint

A Roslyn-based analyzer that detects **writes to fields/properties** inside Netick simulation entrypoints and warns when those members are **missing `[Networked]`**. 

This tool is primarily used to detect writes to some member variables/properties involved in `NetworkFixedUpdate` (and the logic reachable from its call chain), in order to avoid low-level errors caused by forgetting to write `[Networked]` during processes such as resim / rollback.

Example: [Example_ArenaShooter.md](./Example_ArenaShooter.md)

>[!IMPORTANT]  
>Currently, it has not been fully tested, and the output results are for reference only; please conduct manual review based on actual operational performance and the official Netick documentation.  
You can submit the Markdown report to LLM for secondary analysis (such as categorization, identifying the most likely risk points, and providing repair suggestions), but ultimately, the code and running results shall prevail.    
Reference document: https://netick.net/docs/2/articles/networked-state.html


## Features

- Finds writes during simulation entrypoints and flags missing `[Networked]`.
- Optional audit mode to review existing `[Networked]` usage.
- Optional call tracing across classes (best-effort virtual/interface dispatch).

## Requirements

- .NET SDK 8.0

## Run

Run from your **Unity project root** (the folder that contains `Assets`) so relative paths match.

```powershell
# basic (defaults are: --explain on, --trace-calls on, --strict on)
 dotnet run --project .\NetickNetworkedLintRoslyn.csproj -- --paths "Assets/ThirdParty/;Assets/Scripts"

# ignore suppressions (force mode)
 dotnet run --project .\NetickNetworkedLintRoslyn.csproj -- --paths "Assets/ThirdParty/;Assets/Scripts" --trace-calls --force

# color output
 dotnet run --project .\NetickNetworkedLintRoslyn.csproj -- --paths "Assets/ThirdParty/;Assets/Scripts" --trace-calls --color always

# export markdown
 dotnet run --project .\NetickNetworkedLintRoslyn.csproj -- --paths "Assets/ThirdParty/;Assets/Scripts" --markdown "./netick_lint_report.md"

# export markdown + include all [Networked] members inventory
 dotnet run --project .\NetickNetworkedLintRoslyn.csproj -- --paths "Assets/ThirdParty/;Assets/Scripts" --markdown "./netick_lint_report.md" --dump-networked
```

## Build

```powershell
.\publish_win_x64.ps1
```

This produces a self-contained single-file executable under `./publish/win-x64/`.

```powershell
NetickNetworkedLintRoslyn.exe --root D:\Unity\Projects\ProjectV\ProjectV_Next\Assets --force --markdown D:\Report_ProjectV.md
```

## Suppressions

Add `// netick-lint:ignore` on the same line (or immediately above) a write you want to suppress.
You can also put it on a member declaration to suppress all warnings for that member.

Force mode:
- Use `--force` to ignore suppressions and show everything.
- `--force` also enables an extra heuristic audit pass which may flag possibly-unnecessary `[Networked]` members.

## Entrypoints

By default, the tool uses `NetworkFixedUpdate` as the simulation/resimulation entrypoint.

Explicit-interface tick methods (e.g. `IEarlyUpdate.OnUpdate`) are discovered automatically
when they are called from the `NetworkFixedUpdate` call chain (best-effort interface dispatch).

You can still override/add entrypoints manually:

```powershell
# Add custom entrypoints
dotnet run --project .\NetickNetworkedLintRoslyn.csproj -- --paths "Scripts" --trace-calls --entrypoints "NetworkFixedUpdate;NetworkUpdate;IMyTick.OnTick"
```

param(
  [string]$Paths = "Scripts",
  [switch]$Explain,
  [switch]$Brief,
  [switch]$TraceCalls,
  [int]$MaxDepth = 3,
  [switch]$Strict,
  [switch]$FailOnWarn,
  [switch]$Force,
  [ValidateSet('auto','always','never')][string]$Color = 'auto',
  [string]$Markdown = "",
  [switch]$DumpNetworked,
  [string]$Entrypoints = "",
  [switch]$NoInterfaceEntrypoints
)

$proj = Join-Path $PSScriptRoot "NetickNetworkedLintRoslyn.csproj"
$args = @(
  "--paths", $Paths,
  "--max-depth", "$MaxDepth"
)

if ($Explain) { $args += "--explain" }
if ($Brief) { $args += "--brief" }
if ($TraceCalls) { $args += "--trace-calls" }
if ($Strict) { $args += "--strict" }
if ($FailOnWarn) { $args += "--fail-on-warn" }
if ($Force) { $args += "--force" }
$args += @("--color", $Color)

if (-not [string]::IsNullOrWhiteSpace($Markdown)) {
  $args += @("--markdown", $Markdown)
}

if ($DumpNetworked) {
  $args += "--dump-networked"
}

if (-not [string]::IsNullOrWhiteSpace($Entrypoints)) {
  $args += @("--entrypoints", $Entrypoints)
}
if ($NoInterfaceEntrypoints) { $args += "--no-interface-entrypoints" }

# Run from your Unity project root (the folder that contains Assets) so relative paths match.
dotnet run --project $proj -- @args

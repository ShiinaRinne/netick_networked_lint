param(
  [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
  [string]$OutDir = "",
  [switch]$Trim
)

$proj = Join-Path $PSScriptRoot "NetickNetworkedLintRoslyn.csproj"

if ([string]::IsNullOrWhiteSpace($OutDir)) {
  $OutDir = Join-Path $PSScriptRoot "publish\win-x64"
}

$props = @(
  "/p:PublishSingleFile=true",
  "/p:IncludeNativeLibrariesForSelfExtract=true"
)

if ($Trim) {
  # Trimming can break Roslyn reflection paths in some environments; keep it opt-in.
  $props += "/p:PublishTrimmed=true"
}

dotnet publish $proj -c $Configuration -r win-x64 --self-contained true -o $OutDir @props

Write-Host "\nPublished to: $OutDir"
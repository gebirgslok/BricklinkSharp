[CmdletBinding()]
param(
	[Parameter(Mandatory=$True)]
	[string]$PackagesDirectory,
	[Parameter(Mandatory=$True)]
	[string]$Version,
	[Parameter(Mandatory=$True)]
	[string[]]$PackageIds
)

$ErrorActionPreference = "Stop"

foreach ($PackageId in $PackageIds)
{
    $Path = Join-Path $PackagesDirectory "$PackageId.$Version.nupkg"

    if (-not (Test-Path -Path $Path))
    {
        throw "Expected package '$Path' was not found."
    }

    Write-Host "Found $Path"
}

param([Parameter(Mandatory)][string]$Project, [switch]$DryRun)
$ErrorActionPreference = 'Stop'
$options = @()
if ($DryRun) { $options += '--dry-run' }
python "$PSScriptRoot/publish_itch.py" $Project @options
exit $LASTEXITCODE

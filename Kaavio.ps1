$ErrorActionPreference = 'Stop'

$source = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Kaavio.cs') -Raw -Encoding UTF8
Add-Type -TypeDefinition $source -ReferencedAssemblies 'System.Windows.Forms', 'System.Drawing'
[Kaavioeditori.Program]::Main()

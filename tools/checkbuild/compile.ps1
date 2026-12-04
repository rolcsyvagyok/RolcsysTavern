param([string]$src, [string]$extra = "", [string]$out = "/tmp/claude-0/out.dll", [switch]$exe)
$p = "/tmp/claude-0/pwsh"; $WarningPreference="SilentlyContinue"
Add-Type -IgnoreWarnings -Path $PSScriptRoot/Compiler.cs -ReferencedAssemblies "$p/Microsoft.CodeAnalysis.dll","$p/Microsoft.CodeAnalysis.CSharp.dll","System.Collections.Immutable","System.Collections","System.Linq","System.Runtime","System.IO.FileSystem"
$e = [Compiler]::Run($src, "/tmp/claude-0/pwshwin", $extra, $out, $exe.IsPresent)
"errors: " + $e.Count
$e

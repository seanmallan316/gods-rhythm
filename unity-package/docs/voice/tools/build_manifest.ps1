# Builds docs/voice/lines.json from lines_data.ps1: computes every key with the same code as VoiceLines.Key
# (compiled from VoiceLines.cs) and an independent PowerShell FNV-1a, and checks every line still exists in the code.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\lines_data.ps1"

# --- C# reference: the same code as VoiceLines.Key (Unity types removed), compiled here to cross-check.
$vl = Get-Content -Raw (Join-Path $R 'Runtime\Game\Audio\VoiceLines.cs')
function Extract($name) {
    $i = $vl.IndexOf($name); if ($i -lt 0) { throw "missing $name" }
    $start = $vl.LastIndexOf("public static", $i); if ($vl.LastIndexOf("private static", $i) -gt $start) { $start = $vl.LastIndexOf("private static", $i) }
    $brace = $vl.IndexOf('{', $i); $depth = 0
    for ($k = $brace; $k -lt $vl.Length; $k++) { if ($vl[$k] -eq '{') { $depth++ } elseif ($vl[$k] -eq '}') { $depth--; if ($depth -eq 0) { break } } }
    return $vl.Substring($start, $k - $start + 1)
}
$parts = @('bool HasButtonToken', 'string Normalise', 'bool IsRichTag', 'string Slug', 'uint Fnv1a', 'string Key') | ForEach-Object { Extract ($_ + [char]40) }
$cs = "using System.Text;`npublic static class VLRef {`n    private static readonly StringBuilder Sb = new StringBuilder(256);`n" + ($parts -join "`n") + "`n}`n"
Add-Type -TypeDefinition $cs -Language CSharp

# --- PowerShell implementation (independent).
function Normalise-Text([string]$s) {
    $s = [regex]::Replace($s, '(?i)</?(b|i|size|color|material|quad)(=[^>]*| [^>]*)?>', '')
    $s = [regex]::Replace($s, '\s+', ' ')
    return $s.Trim()
}
function Slug-Of([string]$s) {
    $s = [regex]::Replace($s.ToLowerInvariant(), '[^a-z0-9]+', '_').Trim('_')
    if ($s -eq '') { 'anon' } else { $s }
}
function Fnv([string]$s) {
    [uint64]$h = 2166136261
    foreach ($b in [Text.Encoding]::UTF8.GetBytes($s)) { $h = (($h -bxor $b) * 16777619) % 4294967296 }
    return ('{0:x8}' -f $h)
}

$out = New-Object System.Collections.ArrayList
$problems = @()
$srcCache = @{}
foreach ($l in $lines) {
    $key = (Slug-Of $l.speaker) + '_' + (Fnv (Normalise-Text $l.text))
    $ref = [VLRef]::Key($l.speaker, $l.text)
    if ($ref -ne $key) { $problems += "KEY MISMATCH: $($l.speaker) | $($l.text) | ps=$key cs=$ref" }
    if ($l.text -match '\{') { $problems += "TOKEN LINE: $($l.text)" }
    if ($l.src) {
        if (-not $srcCache.ContainsKey($l.src)) { $srcCache[$l.src] = Get-Content -Raw $l.src }
        $lit = $l.text.Replace('"', '\"')
        if ($srcCache[$l.src].IndexOf($lit) -lt 0) { $problems += "NOT IN SOURCE ($([IO.Path]::GetFileName($l.src))): $($l.text)" }
    }
    $null = $out.Add([ordered]@{
        speaker = $l.speaker; text = $l.text; key = $key; direction = $l.direction; tagged = $l.tagged
        tier = $l.tier; context = $l.context; chars = $l.tagged.Length
    })
}
$dupes = $out | Group-Object { $_.key } | Where-Object Count -gt 1
foreach ($d in $dupes) { $problems += "DUPLICATE KEY $($d.Name)" }

$json = ConvertTo-Json -InputObject @($out) -Depth 4
$json = $json.Replace('\u0027', "'").Replace('\u0026', '&').Replace('\u003c', '<').Replace('\u003e', '>')
$dir = Join-Path $R 'docs\voice'
New-Item -ItemType Directory -Force $dir | Out-Null
[IO.File]::WriteAllText("$dir\lines.json", $json, (New-Object Text.UTF8Encoding($false)))

"Problems: $($problems.Count)"; $problems
"Total lines: $($out.Count)  tagged chars: $(($out | ForEach-Object { $_.chars } | Measure-Object -Sum).Sum)  plain chars: $(($out | % { $_.text.Length } | Measure-Object -Sum).Sum)"
foreach ($t in 1..3) { $s = $out | Where-Object { $_.tier -eq $t }; "Tier $t : $(@($s).Count) lines, $(($s | ForEach-Object { $_.chars } | Measure-Object -Sum).Sum) chars" }
$out | Group-Object { $_.speaker } | % { "{0,-22} {1,3} lines {2,6} chars" -f $_.Name, $_.Count, (($_.Group | ForEach-Object { $_.chars } | Measure-Object -Sum).Sum) }
# Sanity checks of the C# reference
"Ref checks: " + [VLRef]::Key('Pip', '...') + '|' + [VLRef]::Key('Pip', 'Press {attack} now') + '|' + [VLRef]::Normalise("  <b>Hi</b>`n  there <color=#ff0000>you</color> ") + '|' + [VLRef]::Slug('Captain Isolde Brine')


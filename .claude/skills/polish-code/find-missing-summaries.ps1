# Lists C# methods and constructors without an XML summary (or inheritdoc). Exit code 1 if there are any.
param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Paths = @('Assets/_Project'))

$modifiers = 'public|private|protected|internal|static|override|virtual|abstract|sealed|async|extern|unsafe|new|partial|readonly'
$method = "^\s*(?:\[[^\]]*\]\s*)*(?:(?:$modifiers)\s+)+(?:[\w\.<>\[\],\?\(\) ]+\s+)?(?<name>\w+)\s*(?:<[^>]+>)?\s*\("
$missing = 0
$total = 0
foreach ($file in Get-ChildItem -Path $Paths -Recurse -Filter *.cs -File) {
    $lines = [IO.File]::ReadAllLines($file.FullName)
    for ($i = 0; $i -lt $lines.Length; $i++) {
        $match = [regex]::Match($lines[$i], $method)
        $beforeParameters = ($lines[$i] -split '\(')[0]
        if (-not $match.Success -or $beforeParameters -match '^\s*new\s|=|\b(class|struct|interface|enum|delegate|event|record)\b') { continue }
        $total++
        $above = $i - 1
        while ($above -ge 0 -and $lines[$above] -match '^\s*(\[|#)') { $above-- }
        $documented = $false
        while ($above -ge 0 -and $lines[$above] -match '^\s*///') {
            if ($lines[$above] -match '<summary>|<inheritdoc') { $documented = $true }
            $above--
        }
        if (-not $documented) {
            $missing++
            '{0}:{1}: {2}' -f $file.FullName.Replace("$PWD\", ""), ($i + 1), $match.Groups['name'].Value
        }
    }
}
"$missing of $total methods have no summary."
if ($missing -gt 0) { exit 1 }
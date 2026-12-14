param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'bin'))

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler)) {
    throw '找不到 .NET Framework C# 编译器，请安装 .NET Framework 4.5 或更高版本。'
}
[void][IO.Directory]::CreateDirectory($OutputDirectory)
$output = Join-Path ([IO.Path]::GetFullPath($OutputDirectory)) 'Live VAP Packager V2.2.exe'
$source = Join-Path $PSScriptRoot 'BatchPackager.cs'
$icon = Join-Path $PSScriptRoot 'Asher.ico'
$pinyin = Join-Path $PSScriptRoot 'pinyin-syllables.txt'
$license = Join-Path $PSScriptRoot 'pypinyin-LICENSE.txt'

& $compiler /nologo /target:winexe "/out:$output" "/win32icon:$icon" "/resource:$pinyin,pinyin-data" "/resource:$license,pypinyin-LICENSE" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll $source
if ($LASTEXITCODE -ne 0) { throw "编译失败，退出代码 $LASTEXITCODE。" }
Write-Output "编译完成：$output"

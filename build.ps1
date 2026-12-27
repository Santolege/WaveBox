param([switch]$Test, [string]$ToolsPath)
$ErrorActionPreference = 'Stop'
if ($ToolsPath) { $ToolsPath = (Resolve-Path -LiteralPath $ToolsPath).Path }
Push-Location $PSScriptRoot
try {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $sdk = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\UnionMetadata'
    $winmd = Get-ChildItem $sdk -Directory | Where-Object Name -like '10.*' |
        Sort-Object { [version]$_.Name } -Descending |
        ForEach-Object { Join-Path $_.FullName 'Windows.winmd' } |
        Where-Object { Test-Path $_ } | Select-Object -First 1
    if (!$winmd) { throw 'Windows SDK (Windows.winmd) required' }
    New-Item -ItemType Directory -Path build -Force | Out-Null
    if ($ToolsPath) {
        $ff = Join-Path $ToolsPath 'ffmpeg.exe'
        if ((Get-FileHash -LiteralPath $ff -Algorithm SHA256).Hash -ne 'ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07') {
            throw 'Expected the tools folder from the WaveBox 1.7.0 release'
        }
        New-Item -ItemType Directory -Force -Path build\tools | Out-Null
        foreach ($name in 'ffmpeg.exe','FFmpeg-LICENSE.txt','FFmpeg-BUILD.txt') {
            Copy-Item -LiteralPath (Join-Path $ToolsPath $name) -Destination build\tools
        }
    }
    $exe = 'build\tools\ffmpeg.exe'
    if (!(Test-Path $exe)) { throw 'Provide the FFmpeg build inputs with -ToolsPath (see README).' }
    if ((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -ne 'ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07') {
        throw 'Incorrect FFmpeg binary'
    }
    $inputFile = [IO.File]::OpenRead((Resolve-Path $exe).Path)
    try {
        $outFile = [IO.File]::Create((Join-Path $PSScriptRoot 'build\ffmpeg.gz'))
        try {
            $gzip = [IO.Compression.GZipStream]::new($outFile, [IO.Compression.CompressionLevel]::Optimal)
            try { $inputFile.CopyTo($gzip) } finally { $gzip.Dispose() }
        } finally { $outFile.Dispose() }
    } finally { $inputFile.Dispose() }
    $opts = @('/nologo','/codepage:65001','/platform:x64','/optimize+',"/r:$winmd",
        '/r:System.Runtime.dll','/r:System.Runtime.WindowsRuntime.dll',
        '/r:System.Runtime.InteropServices.WindowsRuntime.dll','/resource:LICENSE,LICENSE',
        '/resource:build\ffmpeg.gz,ffmpeg.gz','/resource:build\tools\FFmpeg-LICENSE.txt,FFmpeg-LICENSE.txt',
        '/resource:build\tools\FFmpeg-BUILD.txt,FFmpeg-BUILD.txt')
    & $csc @opts /target:winexe /out:build\WaveBox.exe src\*.cs
    if ($LASTEXITCODE) { throw 'Build failed' }
    if ($Test) {
        foreach ($case in 'Split','Encode') {
            & $csc @opts /nowarn:0649 "/out:build\$case.exe" src\Sound.cs src\Encoder.cs src\BundledFFmpeg.cs "tests\$case.cs"
            if ($LASTEXITCODE) { throw "Cannot compile $case" }
            & ".\build\$case.exe"
            if ($LASTEXITCODE) { throw "$case failed" }
        }
    }
} finally { Pop-Location }

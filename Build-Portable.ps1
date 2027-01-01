param([string]$Blood, [string]$Zig)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = $PSScriptRoot
function Resolve-NexusTool([string]$given, [string]$name, [string]$relative){
    if ($given) { return (Resolve-Path -LiteralPath $given).Path }
    return (Get-Command -Name $name -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
}
$Blood = Resolve-NexusTool $Blood 'blood.exe' 'toolchain\bin\blood.exe'
$Zig = Resolve-NexusTool $Zig 'zig.exe' 'zig-x86_64-windows-0.17.1\zig.exe'
function Confirm-NexusExit([string]$step){ if ($LASTEXITCODE -ne 0) {throw "$step failed (exit $LASTEXITCODE)"} }
if ((& $Blood --version) -notmatch '0\.0\.28\b') {throw 'Expected Blood 0.0.28'}
if ((& $Zig version) -ne '0.17.1') {throw 'Expected Zig 0.17.1'}
$build = Join-Path $root '.portable'
$ir = Join-Path $build ([Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($build) | Out-Null
$env:BLOOD_OFFLINE='1'
$env:BLOOD_DB=Join-Path ([IO.Path]::GetTempPath()) ('NexusBlood-'+[Guid]::NewGuid().ToString('N'))
$env:ZIG_GLOBAL_CACHE_DIR=Join-Path $build 'zig-global'
$env:ZIG_LOCAL_CACHE_DIR=Join-Path $build 'zig-cache'
Push-Location -LiteralPath (Join-Path $root 'blood')
try {
    & $Blood check
    Confirm-NexusExit 'Blood check'
    & $Blood lint
    Confirm-NexusExit 'Blood lint'
    & $Blood test --engine vm
    Confirm-NexusExit 'Blood VM'
    & $Blood build nexus.main --emit ir -o $ir
    Confirm-NexusExit 'LLVM IR'
} finally {Pop-Location}
Push-Location -LiteralPath $ir
try {
    $parts=@((Get-ChildItem -LiteralPath $ir -Filter '*.ll' -File | Sort-Object Name).Name)
    if($parts.Count -eq 0){throw 'Empty IR'}
    & $Zig cc -target x86_64-windows-gnu -O3 -mcpu=x86_64_v3 -Wno-override-module -ffp-contract=off -ffunction-sections -fdata-sections '-Wl,--stack,8388608' -o NexusRoute.exe @parts -lkernel32 -lapi-ms-win-core-synch-l1-2-0 -lbcrypt -lws2_32
    Confirm-NexusExit 'Native link'
    $candidate=Join-Path $ir 'NexusRoute.exe'
    & (Join-Path $root 'Check.exe') --parity $candidate
    Confirm-NexusExit 'Route parity'
    $dest=Join-Path $root 'NexusRoute.exe'
    $sha=(Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash
    [IO.File]::Copy($candidate,$dest,$true)
    [IO.File]::WriteAllText(($dest+'.sha256'),$sha)
    Write-Output "Ready: $dest"
} finally {Pop-Location}

#Requires -Version 7.3
[CmdletBinding()]
param([switch]$VerifyOnly, [string]$TokenFile)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repo = 'tnakeli/OpenSkiTime-print'
$expected = '1D3DB65248381C9A41DC006392ECBA30CA21A8B8'
$toolHash = '4EE5389A74DDBEB67E18FE8C8B963734CA13DE7B24BEFFBE430C3F427ECC5E40'
Push-Location $PSScriptRoot
try {
    $version = ([xml](Get-Content MT1Print.csproj -Raw)).Project.PropertyGroup.Version
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected X.Y.Z' }
    $tag = "v$version"
    $sha = git rev-parse HEAD
    if (git status --porcelain) { throw 'Start with a clean checkout.' }
    $remoteTag = gh api "repos/$repo/git/ref/tags/$tag" --jq .object.sha
    $master = gh api "repos/$repo/commits/master" --jq .sha
    if ($sha -ne $remoteTag -or $sha -ne $master) { throw 'HEAD, master and the lightweight release tag must match.' }

    $runs = (gh api "repos/$repo/actions/workflows/windows.yml/runs?event=push&head_sha=$sha" | ConvertFrom-Json).workflow_runs
    $run = $runs | Where-Object head_branch -CEQ $tag | Select-Object -First 1
    if (!$run -or $run.conclusion -ne 'success') { throw "Wait for a successful Windows build of $tag." }
    $artifacts = (gh api "repos/$repo/actions/runs/$($run.id)/artifacts" | ConvertFrom-Json).artifacts
    $artifact = $artifacts | Where-Object { $_.name -eq 'windows-unsigned' -and !$_.expired }
    if (@($artifact).Count -ne 1 -or $artifact.digest -notmatch '^sha256:[0-9a-f]{64}$') { throw 'Expected one verified build artifact.' }
    $dir = "artifacts/release-$version"
    New-Item -ItemType Directory -Force $dir | Out-Null
    $zip = "$dir/build.zip"
    $exe = "$dir/MT1Print.exe"
    Invoke-WebRequest "https://api.github.com/repos/$repo/actions/artifacts/$($artifact.id)/zip" -Headers @{Authorization = "Bearer $(gh auth token)"} -OutFile $zip
    if ("sha256:$((Get-FileHash $zip).Hash)" -ne $artifact.digest) { throw 'Build digest mismatch' }
    $bundle = [IO.Compression.ZipFile]::OpenRead((Resolve-Path $zip))
    try {
        if ($bundle.Entries.Count -ne 1 -or $bundle.Entries[0].FullName -cne 'MT1Print.exe') { throw 'Unexpected build contents' }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($bundle.Entries[0], (Join-Path $PWD $exe), $true)
    } finally { $bundle.Dispose() }
    if ((Get-AuthenticodeSignature $exe).Status -ne 'NotSigned') { throw 'Expected unsigned binary' }
    Write-Host "Verified $tag at $sha from $($run.html_url)"
    if ($VerifyOnly) { return }

    $toolZip = "$dir/ssign.zip"
    Invoke-WebRequest https://github.com/Le-Syl21/ssign/releases/download/v0.1.7/ssign-windows-x86_64.zip -OutFile $toolZip
    if ((Get-FileHash $toolZip).Hash -ne $toolHash) { throw 'ssign digest mismatch' }
    Expand-Archive $toolZip "$dir/tool" -Force
    if (!$env:CERTUM_EMAIL) { $env:CERTUM_EMAIL = gh variable get CERTUM_EMAIL -R tnakeli/OpenSkiTime --env code-signing }
    if (!$env:CERTUM_EMAIL) { throw 'Set CERTUM_EMAIL' }
    try {
        $env:CERTUM_TOKEN = if ($TokenFile) { (Get-Content -LiteralPath $TokenFile -Raw).Trim() } else { Read-Host "SimplySign code for $tag" -MaskInput }
        if ($env:CERTUM_TOKEN -notmatch '^[0-9]{6}$') { throw 'Expected six digits' }
        & "$dir/tool/ssign.exe" -n 'OpenSkiTime MT1 Print' -u "https://github.com/$repo" $exe
    } finally { Remove-Item Env:CERTUM_TOKEN -ErrorAction SilentlyContinue }
    $signature = Get-AuthenticodeSignature $exe
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ne $expected -or !$signature.TimeStamperCertificate) {
        throw 'Invalid signature, wrong certificate or missing timestamp'
    }
    $name = "MT1Print-$version-win-x64.zip"
    Compress-Archive -Path $exe,README.md,LICENSE -DestinationPath "$dir/$name" -Force
    "$((Get-FileHash "$dir/$name").Hash)  $name" | Set-Content "$dir/SHA256SUMS.txt" -Encoding ascii
    gh release create $tag "$dir/$name" "$dir/SHA256SUMS.txt" -R $repo --verify-tag --title "MT1 Print $version" --notes "Signed portable Windows x64 build. Extract the ZIP and open MT1Print.exe. See the README for USB transfer and printing instructions." --generate-notes
}
finally { Pop-Location }

#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $version = ([xml](Get-Content MT1Print.csproj -Raw)).Project.PropertyGroup.Version
    if ($env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -cne "v$version") {
        throw "The tag must match the project version v$version."
    }
    dotnet run --project tests -c Release
    if ($LASTEXITCODE) { throw 'Checks failed' }
    dotnet publish MT1Print.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o artifacts/app
    if ($LASTEXITCODE) { throw 'Publish failed' }
}
finally { Pop-Location }

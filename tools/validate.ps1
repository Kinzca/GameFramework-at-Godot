param(
    [Parameter(Mandatory = $false)]
    [string]$GodotBin = $env:GODOT_BIN,

    [switch]$IncludePrivateEvidence
)

$ErrorActionPreference = "Stop"
$repositoryRoot = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($GodotBin)) {
    throw "请通过 -GodotBin 或 GODOT_BIN 指定 Godot 4.7 .NET 可执行文件。"
}

Push-Location $repositoryRoot
try {
    & dotnet restore "GameFramework-at-Godot.sln"
    if ($LASTEXITCODE -ne 0) { throw "dotnet restore 失败。" }

    & dotnet build "GameFramework-at-Godot.sln" --no-restore
    if ($LASTEXITCODE -ne 0) { throw "dotnet build 失败。" }

    $testArguments = @(
        "run",
        "--project",
        "tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj",
        "--no-build"
    )
    if ($IncludePrivateEvidence) {
        $testArguments += @("--", "--include-private-evidence")
    }

    & dotnet @testArguments
    if ($LASTEXITCODE -ne 0) { throw "公开测试失败。" }

    & dotnet run `
        --project "src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj" `
        --no-build `
        -- `
        "." `
        "core-validate" `
        "--godot-bin" `
        $GodotBin
    if ($LASTEXITCODE -ne 0) { throw "Core Validation 失败。" }
}
finally {
    Pop-Location
}

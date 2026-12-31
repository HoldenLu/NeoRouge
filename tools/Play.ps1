# 桌面快捷方式使用系统自带的 Windows PowerShell 5.1。
param([switch]$NoDialog)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$log = Join-Path $root '.local\launch.log'
try {
    [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
    Set-Location -LiteralPath $root
    . "$PSScriptRoot\Env.ps1"
    $dotnet = Join-Path $env:DOTNET_ROOT 'dotnet.exe'
    $client = $godot.Replace('_console.exe', '.exe')
    foreach ($file in @($dotnet, $godot, $client)) {
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) {
            throw "缺少本地运行工具 $file"
        }
    }

    # 构建失败时直接停止，禁止回退到旧 DLL。
    $revision = 'local'
    if ((Test-Path .git) -and (Get-Command git.exe -ErrorAction SilentlyContinue)) {
        $revision = git.exe rev-parse --short HEAD
        if (git.exe status --porcelain -- src) { $revision += '+local' }
    }
    $env:NEO_REVISION = $revision
    "Neo $revision $(Get-Date -Format o)" | Set-Content -LiteralPath $log -Encoding UTF8
    & $dotnet build src/Neo.Game/Neo.Game.csproj --no-incremental --nologo |
        Out-File -LiteralPath $log -Encoding UTF8 -Append
    if ($LASTEXITCODE -ne 0) { throw '游戏编译失败' }

    $importLog = Join-Path $root '.local\import.log'
    & $godot --headless --path src/Neo.Game --import --log-file $importLog |
        Out-File -LiteralPath $log -Encoding UTF8 -Append
    if ($LASTEXITCODE -ne 0 -or (Select-String -LiteralPath $importLog -Pattern '^(SCRIPT )?ERROR:' -Quiet)) {
        throw "资源导入失败，请查看 $importLog"
    }

    $gameLog = Join-Path $root '.local\Neo.log'
    Start-Process -FilePath $client -WorkingDirectory "$root\src\Neo.Game" -WindowStyle Normal -ArgumentList @(
        '--path', '.', '--log-file', ('"' + $gameLog + '"')
    )
} catch {
    $message = "Neo 启动失败。$($_.Exception.Message)  构建日志 $log"
    if ($NoDialog) { throw $message }
    (New-Object -ComObject WScript.Shell).Popup($message, 0, 'Neo', 16) | Out-Null
    exit 1
}

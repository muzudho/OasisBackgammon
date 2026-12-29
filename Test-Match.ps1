# 通常のロビー設定には触れずに登録、プロトコル検査、リーグ対局を再現する。
param([string]$PackagePath = (Join-Path $PSScriptRoot 'artifacts/package'))
$ErrorActionPreference = 'Stop'
$package = [IO.Path]::GetFullPath($PackagePath)
$exe = Join-Path $package 'OasisBackgammon.exe'
$engine = Join-Path $package 'engines/Felt/KifuwarabeBackgammonFelt.dll'
$root = Join-Path $PSScriptRoot ("artifacts/check-" + [guid]::NewGuid().ToString('N'))
$previous = $env:GAMEOASIS_DATA_DIRECTORY
$env:GAMEOASIS_DATA_DIRECTORY = $root

function Invoke-Room([string[]]$Arguments) {
    $process = Start-Process -FilePath $exe -ArgumentList $Arguments -PassThru -NoNewWindow
    if (!$process.WaitForExit(90000)) {
        $process.Kill($true)
        throw 'プレイルームが時間切れです。'
    }
    if ($process.ExitCode -ne 0) { throw "起動失敗 $Arguments" }
}

try {
    Invoke-Room @('--register-package')
    Invoke-Room @('--register-package')
    $apps = Get-Content "$root/local-applications.local.json" -Raw | ConvertFrom-Json
    $players = (Get-Content "$root/Players/player-list.json" -Raw | ConvertFrom-Json).players
    if (@($apps).Count -ne 1 -or $players.Count -ne 2) { throw '登録件数が違います。' }
    Invoke-Room @('--test-ui', ('"' + $root + '"'))
    if (!(Test-Path "$root/ui-game/*/record.json")) { throw '練習棋譜がありません。' }
    Write-Output 'GUI match OK'
    $uiRecord = Get-ChildItem "$root/ui-game/*/record.json" | Select-Object -First 1
    dotnet $engine --verify-record $uiRecord.FullName
    if ($LASTEXITCODE) { throw "GUI replay" }
    $check = Join-Path $root 'check.json'
    @{
        schemaVersion = 1
        protocol = "backgammon-gtp-v1"
        launch = @{ executable = $engine; directory = (Split-Path $engine); arguments = "" }
    } | ConvertTo-Json -Depth 5 | Set-Content $check -Encoding utf8
    Invoke-Room @('--game-oasis-check-engine-protocol', ('"' + $check + '"'))
    if (!(Get-Content "$check.result" -Raw | ConvertFrom-Json).confirmed) { throw 'プロトコル確認失敗' }

    $entries = foreach ($player in $players) {
        $player.engineOptionOverrides.Seed = "73"
        @{
            name = $player.displayName
            entryId = $player.id
            executable = $engine
            workingDirectory = (Split-Path $engine)
            arguments = ""
            options = $player.engineOptionOverrides
        }
    }
    foreach ($index in 0,1) {
        $path = Join-Path $root "match-$index.json"
        @{
            schemaVersion = 1
            parentProcessId = $PID
            first = $entries[$index]
            second = $entries[1 - $index]
            recordDirectory = "$path.game"
            progressPath = "$path.progress"
        } | ConvertTo-Json -Depth 6 | Set-Content $path -Encoding utf8
        Invoke-Room @('--game-oasis-league-match', ('"' + $path + '"'))
        $result = Get-Content "$path.result" -Raw | ConvertFrom-Json
        if ($null -eq $result.outcome -or $result.error) { throw "対局失敗 $($result.error)" }
        $record = Get-Content $result.recordPath -Raw | ConvertFrom-Json
        dotnet $engine --verify-record $result.recordPath
        if ($LASTEXITCODE) { throw "League replay" }
        $progress = Get-Content "$path.progress" -Raw | ConvertFrom-Json
        if ($record.moves.Count -ne $progress.moveNumber -or $record.first.entryId -ne $entries[$index].entryId) {
            throw '棋譜と進捗または対局者が一致しません。'
        }
        if ($record.reason -ne "bear-off" -or $record.result -notin "first-win","second-win") { throw "通常の終局ではありません。" }
        $opening = $record.moves[0]
        if ($opening.die1 -eq $opening.die2 -or ($opening.side -eq "first") -ne ($opening.die1 -gt $opening.die2)) {
            throw "開始手番不一致"
        }
        Write-Output "$($record.moves.Count)手 $($record.result) $($record.reason)"
    }
}
finally {
    $env:GAMEOASIS_DATA_DIRECTORY = $previous
}

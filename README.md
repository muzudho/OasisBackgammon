# OasisBackgammon

ゲームオアシスのバックギャモン対局室。C#、Windows Forms、.NET 10 Desktop Runtime を使います。配布版の OasisBackgammon.exe から同梱のきふわらべバックギャモンフェルトと遊べます。

## 初めての一局

青があなたです。単独起動はランダムに動く「フェルト 入門」が相手です。「フェルト 標準」を選んでから「新しい対局」を押すと、形や残り距離を考える相手に挑戦できます。サイコロは自動です。初回は各自１個を振り、大きい目の人が両方の目を使って先に動きます。同じ目なら振り直します。

1. 迷ったら「動かし方の例を見る」を押すと、動かせる駒を１つ選んでくれます。自分で選ぶときは緑の輪の青い駒をクリックし、黄色い行き先をクリックします。上段は24から左に13まで、下段は12から右に1まで進みます。
2. 例えば３と１なら、８から５へ、次に６から５へ動かせます。１枚で３と１を続けて動かすこともできます。使える出目を使い切ると「手を確定」が押せます。ゾロ目は同じ目を４回使えます。
3. 相手が２枚以上いる場所には止まれません。相手１枚ならその駒を中央のバーへ送れます。自分の駒がバーにあるときは、そこから戻すのが先です。
4. 残った駒が全部１〜６に入ったら、右の「上がり」へ出せます。先に15枚を上げた方が勝ち。１局勝負でダブリングと倍点は使いません。1000ターン上限の引き分けは別に記録します。

[ルールの参考資料](https://www.bkgm.com/rules.html)。練習棋譜は %LOCALAPPDATA%/OasisBackgammon/LocalMatch/Records/ 配下の record.json です。first は青、second は琥珀。各ターンに手番・サイコロ２個・移動手順を記録します。25 はバー、0 は上がり、pass は動けない番です。

## ソースからビルド・登録

Windows、.NET 10 SDK、PowerShell 7 を使用。隣に [KifuwarabeBackgammonFelt](https://github.com/muzudho/KifuwarabeBackgammonFelt) と [KifuwarabeGo2026](https://github.com/muzudho/KifuwarabeGo2026) を置きます。

```powershell
./Build.ps1
./Test-Match.ps1
./artifacts/package/OasisBackgammon.exe
```

ゲームオアシスの配布先を固定してから一度実行します。

```powershell
Start-Process ./artifacts/package/OasisBackgammon.exe -ArgumentList '--register-package' -Wait -PassThru
```

起動中のロビーには次の起動時に反映されます。終了コード0でローカルマッチ、エンジン、フェルト標準・ランダムの対局者を登録。ローカルリーグで Backgammon と２名を選択できます。local-app.json でゲームオアシス v5 以降の外部アプリ起動、プロトコル検査、リーグ進捗、結果、棋譜フォルダー通知に対応します。サイコロは対局室が振り、両者に同じ出目を渡します。命令の詳細はエンジンの README を参照してください。

MIT License。ゲームオアシス接続部の出典は THIRD-PARTY-NOTICES.md を参照してください。

# TrayPerfmon

Windows のシステムパフォーマンスを、タスクトレイのアイコンで監視するツールです。

## ダウンロード

最新版は [GitHub Releases](https://github.com/mik14a/TrayPerfmon/releases) にあります。

- インストーラー: `TrayPerfmon.msi`
- ポータブル版: `TrayPerfmon.7z`（展開して `TrayPerfmon.exe` を起動）
- 現行タグ: [v0.1.0](https://github.com/mik14a/TrayPerfmon/releases/tag/v0.1.0)

## 必要条件

- Windows 10 以降
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)

## 操作

- プラグインアイコンにホバー: 対象と現在値（通知と同じ文面）
- 左クリック: 設定（設定 UI があるプラグインのみ）
- 右クリック: 通知（`BalloonTipText` があるプラグイン。MemoryMeter など設定なしのプラグインもこちら）

## 標準プラグイン

### CpuGraph

CPU 使用率をグラフ表示します。

- マルチコア対応
- 使用率に応じて色が変化（緑→シアン→マゼンタ）

### CpuGrid

CPU 使用率をヒートマップ格子で表示します。

- 1セル = 1物理コア（既定。`GridMode` を `Logical` にすると論理 CPU 単位）
- コア数に応じて格子を自動レイアウト（例: 16コア → 4×4）
- 使用率に応じて色が連続的に変化（緑→シアン→マゼンタ）
- 跳ねたコアは色がすぐ落ちず、短い残光として残る
- 左クリックで物理コア / 論理 CPU の格子単位を選択
- 右クリックで平均使用率と最大使用率のコアを通知表示

### MemoryMeter

メモリ使用状況を表示します。

- コミットメモリと物理メモリの使用率を円グラフで表示
- コミットは緑→シアン→マゼンタ、物理使用はオレンジ→黄→青で、使用率に応じて色が変化

### DiskQueueMonitor

ディスクキュー長を監視します。

- 読み取り / 書き込みキュー長をグラフ表示
- 読み取りは緑→シアン→マゼンタ、書き込みはオレンジ→黄→青で、キュー長に応じて色が変化
- 左クリックで監視対象の物理ディスクを選択（`_Total` または `0 C:` など）
- 右クリックで現在のキュー長を通知表示

### GpuMemory

GPU 専用 VRAM 使用率を表示します。

- `GPU Adapter Memory` の Dedicated Usage を監視（AMD / NVIDIA / Intel など）
- 使用率の履歴を、アイコン幅ぶん 1px 幅の棒で左から右へ流して表示する
- 使用率に応じて色が変化（緑→シアン→マゼンタ）
- 左クリックで監視対象 GPU を選択（設定は perf counter 用 `InstanceName` を保存）
- 右クリックで使用率・使用量を通知表示

### NetworkMeter

ネットワーク送受信レートを表示します。

- `Network Interface` の Bytes Received/sec / Bytes Sent/sec を監視
- 受信（上段） / 送信（下段）を左から右へ伸びるメーターで表示（対数スケール）
- 各段は上下の細い帯と真ん中の太い帯に分かれ、比は 1:4:1。細い帯は太い帯より速く追従する。真ん中の隙間は 1px
- 受信は緑→シアン→マゼンタ、送信はオレンジ→黄→青で、メーターの長さに応じて色が変化
- 左クリックで監視対象のネットワークインターフェイスを選択
- 右クリックで現在の受信 / 送信レートを通知表示

### GpuUsage

GPU エンジン使用率を表示します。

- `GPU Engine` の Utilization Percentage を監視
- 左クリックで GPU とエンジン種別（3D / Copy / Encode など、Task Manager 相当）を選択
- 該当 engtype の複数インスタンス値を合算して表示
- 外側の細い枠は、針の位置まで使用率の色になる
- 使用率に応じて色が変化（緑→シアン→マゼンタ）
- 右クリックで使用率を通知表示

## ビルド

必要なもの:

- Visual Studio 2026（MSBuild）
- WiX Toolset v3.11 以降
- .NET 10 SDK
- 7za（PATH 上）

```console
git clone --recursive https://github.com/mik14a/TrayPerfmon.git
cd TrayPerfmon
build.bat
```

`build.bat` は Release ビルドのあと、リポジトリ直下に `TrayPerfmon.msi` とポータブル版の `TrayPerfmon.7z` を作ります。

## ライセンス

MIT License

CalenderFramer Desktop (C# パッケージ版)
==========================================

HTML 単一ファイル版 CalenderFramer v2.0 を C# (.NET 8 LTS / Avalonia UI 11 / SkiaSharp) で
再構築するダウンロード式デスクトップアプリケーションです。

ターゲット環境:
  - OS: Windows x64
  - ランタイム: .NET 8 LTS (配布パッケージは Self-Contained 予定)
  - UI / 描画: Avalonia UI 11.3.24 + SkiaSharp 2.88.9 + CommunityToolkit.Mvvm 8.4.0

ソリューション構成 (4層単方向依存):
  - src/CalenderFramer.Core           純粋ドメイン・定数・プリセット・モデル・祝日/カレンダー計算 (外部依存ゼロ)
  - src/CalenderFramer.Application    状態管理・履歴・ユースケース (UI / Skia 非依存)
  - src/CalenderFramer.Infrastructure SkiaSharp 描画・同梱フォント・EXIF・ZIP・ローカル永続化
  - src/CalenderFramer.Desktop        Avalonia UI 層
  - tests/*.Tests                     xUnit 自動テスト (Core / Application / Infrastructure)

同梱フォント・ライセンス:
  - SIL Open Font License 1.1 の静的 TrueType フォント (.ttf) 5 スタイル・計 14 ファイルを同梱しています。
    - ゴシック体: Noto Sans JP (Regular / Medium / Bold)
    - 明朝体: Noto Serif JP (Regular / Medium / Bold)
    - 丸ゴシック体: M PLUS Rounded 1c (Regular / Medium / Bold)
    - 欧文セリフ調: Lora (Regular / Medium / Bold) + Noto Serif JP フォールバック
    - 等幅・数字強調: BIZ UDGothic (Regular / Bold)
  - 各ライセンス文書およびサードパーティ表記は Assets/Licenses/ (配布時 licenses/) に格納されています。

ビルド & テスト手順:
  dotnet build CalenderFramer.sln -c Release
  dotnet test CalenderFramer.sln -c Release --no-build

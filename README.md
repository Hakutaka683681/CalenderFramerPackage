# CalenderFramer Desktop

HTML 単一ファイル版 `CalenderFramer v2.0` を **C# (.NET 8 LTS / Avalonia UI 11 / SkiaSharp)** で再構築する、ダウンロード式パッケージ版デスクトップアプリケーションです。

## 主な特徴

- **単一描画パイプライン**: ライブプレビュー（`SKCanvas`）と JPG / PNG / PDF 出力を `SkiaSharp` ベースで統一。
- **日本語フォント同梱（OFL 1.1）**: 静的 `.ttf` フォント 5 スタイル・14 ファイルをパッケージ同梱し、PC 環境差異ゼロ・PDF 文字欠落ゼロを保証。
- **HTML `v2.0` 機能・設定 JSON 双方向互換**: 12 用紙サイズ（塗りたし `+3mm` 対応）、3 方式（1ヶ月×12 / 2ヶ月×6 / 3ヶ月×4）、4 方向配置×フチ有無、1〜4 枠コラージュ、キャプション、日本の祝日自動判定、任意開始月（年またぎ自動繰上げ）、表紙 3 スタイル、設定 JSON（`schemaVersion: 2`）の双方向互換を引き継ぎ。
- **配布形態**: リリース用 `win-x64` Single-File ポータブル ZIP（解凍直下に実行ファイル・`README.txt`・`CHANGELOG.txt`・`Assets/Fonts/`・`licenses/` のみを配置し、`.dll` 散乱を解消）。

## 技術スタック

- **ランタイム / 言語**: `.NET 8 LTS` / `C# 12`
- **UI**: `Avalonia 11.3.24`（`Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Skia`, `Avalonia.Fonts.Inter`）
- **描画 / PDF**: `SkiaSharp 2.88.9` / `SkiaSharp.NativeAssets.Win32 2.88.9`
- **MVVM / DI**: `CommunityToolkit.Mvvm 8.4.0` / `Microsoft.Extensions.DependencyInjection 8.0.1`
- **テスト**: `xUnit 2.9.2` / `FluentAssertions 6.12.2` / `Docnet.Core 2.6.0`

## アーキテクチャ（4 層単方向依存）

```text
src/
├── CalenderFramer.Core           # 純粋ドメイン・定数・モデル・祝日/カレンダー・レイアウト幾何・品質検査（外部依存ゼロ）
├── CalenderFramer.Application    # 状態管理・履歴・ユースケース（UI / Skia 非依存）
├── CalenderFramer.Infrastructure # SkiaSharp 描画・同梱フォント・EXIF・ZIP・ローカル永続化
└── CalenderFramer.Desktop        # Avalonia UI 層

tests/
├── CalenderFramer.Core.Tests
├── CalenderFramer.Application.Tests
└── CalenderFramer.Infrastructure.Tests
```

## 同梱フォント（SIL Open Font License 1.1）

| スタイル | フォント | ウェイト |
| --- | --- | --- |
| ゴシック体 | Noto Sans JP | Regular / Medium / Bold |
| 明朝体 | Noto Serif JP | Regular / Medium / Bold |
| 丸ゴシック体 | M PLUS Rounded 1c | Regular / Medium / Bold |
| 欧文セリフ調 | Lora（日本語フォールバック: Noto Serif JP） | Regular / Medium / Bold |
| 等幅・数字強調 | BIZ UDGothic | Regular / Bold |

各フォントのライセンス文書およびサードパーティ表記は `Assets/Licenses/`（配布パッケージ内 `licenses/`）に格納されています。

## ビルド・テスト・パッケージ発行

```powershell
# Release ビルド（警告をエラーとして扱う）
dotnet build CalenderFramer.sln -c Release

# 全単体テスト実行
dotnet test CalenderFramer.sln -c Release --no-build

# win-x64 ポータブルパッケージ発行（README.txt / CHANGELOG.txt 自動同梱）
dotnet publish src/CalenderFramer.Desktop/CalenderFramer.Desktop.csproj -c Release -r win-x64 --self-contained true -o publish/CalenderFramer
```

## 開発ロードマップ

| バージョン | 内容 |
| --- | --- |
| `v0.1` | 4 層ソリューション構築、静的 `.ttf` フォント同梱、定数・モデル、`Units` / `HexColor`、祝日・カレンダー・表記エンジン |
| `v0.2` | `LayoutEngine`、`CoverLayoutCalculator`、`PrintGuidesCalculator`、`PhotoTransformMath`、`SlotAccessor`、`QualityChecker` |
| `v0.3` | `CalendarStore`、`HistoryManager`、`AutoAssignService`、設定 JSON `v2` 双方向互換シリアライザ |
| `v0.4`〜`v0.8` | Skia 統合描画・ダークテーマ 3 ペイン UI・4 タブインスペクタ・EXIF・PDF/JPG/PNG/ZIP 出力・永続化・テンプレート管理（GitHub Releases Pre-release 公開） |
| `v0.9` | HTML `v2.0` 全 14 セクションパリティ回帰網・リソースリーク修正・実 PDF 目視/ラスタ検証・`win-x64` 試験パッケージ確認（機能引き継ぎ完了） |
| `v1.0` | リファクタリング専用枠（機能追加なし・UI 折返し/テーマ統一・スレッド安全自動保存・Single-File 化・安定版リリース） |
| `v1.1` | パッケージ版中核拡張（`PKG-01` 次回起動完全セッション復元/再リンク/`.bak` 保護、`PKG-02` 3 階層粒度別リセット、`PKG-05` 出力先記憶、`PKG-17` 環境設定基礎、`PKG-18` Inno Setup スクリプト） |
| `v1.2`〜 | 作業効率・印刷強化（`.cfproj` プロジェクトファイル、フォルダ一括読込、直接印刷、並列書出、俯瞰一覧 ほか） |

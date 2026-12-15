<p><img src="docs/assets/launchdeck.svg" width="70" height="70" alt="LaunchDeck"></p>

# LaunchDeck

Windows のゲームとランチャーを、一つのコンパクトなライブラリから起動できます。ゲームアイコンを見ながら名前や起動元で検索し、Steam の更新状況やゲーム別のスクショ・録画も確認できます。

**[Windows インストーラーをダウンロード](https://github.com/khrtz/LaunchDeck/releases/latest/download/LaunchDeck-Setup-win-x64.exe)** · [公式サイト](https://khrtz.github.io/LaunchDeck/) · [リリース一覧](https://github.com/khrtz/LaunchDeck/releases)

![LaunchDeck のサンプルライブラリ。ゲームアイコン、検索欄、選択したゲームの詳細と起動ボタン。](docs/assets/library.png)

## インストール

Windows 10 22H2 または Windows 11 の x64 環境向けです。.NET Desktop Runtime は同梱しています。

1. [最新リリース](https://github.com/khrtz/LaunchDeck/releases/latest)の Assets から `LaunchDeck-Setup-win-x64.exe` をダウンロードします。
2. インストーラーを開き、画面に沿ってセットアップします。管理者権限は不要です。
3. スタートメニューから LaunchDeck を起動します。デスクトップの「ゲーム」「ランチャー」フォルダーを読み込みます。初めて使う場合は「＋ 追加」からショートカットや実行ファイルを選べます。

展開して使いたい場合は [ポータブル版 ZIP](https://github.com/khrtz/LaunchDeck/releases/latest/download/LaunchDeck-Portable-win-x64.zip) を選び、ZIP 全体を展開して `LaunchDeck.exe` を開きます。両方のファイルのハッシュは [SHA256SUMS.txt](https://github.com/khrtz/LaunchDeck/releases/latest/download/SHA256SUMS.txt) で確認できます。インストーラーとアプリはコード署名されていません。

## 主な機能

| 機能 | 操作 |
| --- | --- |
| ゲームとランチャー | デスクトップから `.lnk`、`.url`、`.exe` を読み込み。「＋ 追加」から別の場所にある項目も登録 |
| ライブラリ管理 | お気に入り、最近の起動、非表示と復元、手動登録の解除 |
| Steam の更新 | ローカルのマニフェストから更新中、一時停止、更新ありなどを表示。空き容量不足は残り作業量と空き容量から推定 |
| スクショ・録画 | Steam のスクショを自動検出。ゲーム詳細の「＋」で別の保存先を登録 |
| 今日の一本 | 遊ぶ候補を一つ選ぶ。Steam のローカル情報ですぐ遊べると判定したゲームを優先 |

`Ctrl+K` で検索、`Enter` で選択中の項目を起動、`F5` でライブラリを再読み込みします。Steam の更新状況は15秒ごとにローカル情報を読み直します。更新の確認やダウンロード操作は Steam 側で行います。

## 設定と更新

お気に入り、非表示、登録先、起動履歴は `%LOCALAPPDATA%\LaunchDeck\library.json` に保存します。アプリの更新は最新のインストーラーを実行してください。アンインストールは Windows の「インストールされているアプリ」から行えます。設定ファイルと元のゲーム・ショートカットはアプリのインストール先とは別です。

## 開発

Windows と .NET 10 SDK が必要です。パッケージの作成には Inno Setup 7 を使います。

```powershell
dotnet build -c Release
.\scripts\package.ps1 -InnoCompiler 'C:\path\to\ISCC.exe'
```

配布ファイルは `.artifacts/` に生成されます。UI とテーマは `MainWindow.xaml` と `Views/`、一覧と選択の状態は `ViewModels/`、Steam や Windows シェルとの連携は `Services/`、Web サイトは `docs/` にあります。

不具合や機能の提案は [GitHub Issues](https://github.com/khrtz/LaunchDeck/issues) へ。

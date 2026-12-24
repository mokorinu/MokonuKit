# MokonuKit

[もこぬストア](https://mokonu.booth.pm/) の Unity エディター拡張です。

## [Re-reki](./Re-reki) 0.1.1

Unity 2022.3 の **Tools → もこぬキット → Re-reki** からインポート履歴を開けます。
アセット名やフォルダ名で検索し、行をクリックすると Project ウィンドウでそのフォルダが開きます。

初期表示は UnityPackage と VCC です。UPM、ファイル追加、既存フォルダも組み合わせて表示できます。
「※」が付いた日時はフォルダの作成日時からの推定です。

### VCC での導入

1. [MokonuKit の配布ページ](https://mokorinu.github.io/MokonuKit/) で **MokonuKit を VCC に追加** を押します。
2. VCC で登録内容を確認し、**I Understand, Add Repository** を押します。
3. 対象のプロジェクトの **Manage Project** で `MokonuKit` を検索し、**MokonuKit - Re-reki** の「＋」を押します。

手動で登録する場合は **Settings → Packages → Add Repository** に次の URL を貼り付けてください。

```text
https://mokorinu.github.io/MokonuKit/index.json
```

### 旧版からの移行

パッケージ ID は `mokonu.re-reki` です。以前の **Re-reki** を導入済みの場合も、一度だけ **MokonuKit - Re-reki** を「＋」で追加してください。以降は通常の更新ボタンが使えます。

追加すると旧 ID のパッケージや、Assets 版の `Assets/MokonuKit/Re-reki` が削除されます。独自の変更は先に退避してください。履歴は `UserSettings/MokonuKit/Re-reki.asset` に残ります。

### 開発用のローカル導入

VCC の [User Packages](https://vcc.docs.vrchat.com/vpm/packages/#user-packages) の設定で、[package.json](./Re-reki/package.json) が入っている **Re-reki** フォルダを追加します。
対象プロジェクトの **Manage Project** で **MokonuKit - Re-reki** をインストールしてください。

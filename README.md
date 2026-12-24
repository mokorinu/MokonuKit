# MokonuKit

[もこぬストア](https://mokonu.booth.pm/) の Unity エディター拡張です。

## [Re-reki](./Re-reki) 0.1.0

Unity 2022.3 の **Tools → もこぬキット → Re-reki** からインポート履歴を開けます。
アセット名やフォルダ名で検索し、行をクリックすると Project ウィンドウでそのフォルダが開きます。

初期表示は UnityPackage と VCC です。UPM、ファイル追加、既存フォルダも組み合わせて表示できます。
「※」が付いた日時はフォルダの作成日時からの推定です。

### VCC でのローカル導入

VCC の [User Packages](https://vcc.docs.vrchat.com/vpm/packages/#user-packages) の設定で、[package.json](./Re-reki/package.json) が入っている **Re-reki** フォルダを追加します。
対象プロジェクトの **Manage Project** で **Re-reki** をインストールしてください。

Assets 版から移行すると、VPM が旧フォルダ `Assets/MokonuKit/Re-reki` を削除します。
独自の変更は事前に退避してください。履歴はプロジェクトの `UserSettings/MokonuKit/Re-reki.asset` に保存されます。

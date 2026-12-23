# Slinger Mega Barrel Bomb (SlingerMegaBarrel) 1.0.0

Shoots a Mega Barrel Bomb with your slinger: press Delete to load it, aim and shoot, and it blows up where the shot hits.

## What it does

- Your aimed slinger shot carries a Mega Barrel Bomb and blows up where it hits, with the same blast as one you place.
- Each shot uses one Mega Barrel Bomb from your pouch and one piece of slinger ammo. The settings can take the bombs from the item box or make them free.
- With any weapon: aim and shoot. With the Sword & Shield in slinger burst mode, an aimed shot is a normal shot while a bomb is loaded.
- Shots that would blow up closer than 5 m to you stay normal and use no bomb.

## Requirements

- Monster Hunter: World: Iceborne (PC / Steam), game version 15.23 (build 421810).
- SharpPluginLoader 2.0.0 (https://github.com/Fexty12573/SharpPluginLoader) and the .NET 8 runtime. With another version of SharpPluginLoader some features may switch themselves off.

## Installation

1. Install SharpPluginLoader 2.0.0 first.
2. Extract the zip into the game folder (the folder that contains `MonsterHunterWorld.exe`), so that `nativePC\plugins\CSharp\SlingerMegaBarrel\SlingerMegaBarrel.dll` exists.
3. The config file `nativePC\plugins\CSharp\SlingerMegaBarrel\SlingerMegaBarrel.json` is created on the first start. Edit it while the game is closed.

## Usage

- `Delete`: loads and unloads the bomb. Then aim and shoot as usual; while it is loaded, every aimed shot carries a bomb.
- The bomb is unloaded when you go back to town.
- `F5`: opens the settings menu. You can load and unload there too.

## Settings

| Setting | Default | Description |
|---|---|---|
| `Name` | `"SlingerMegaBarrel"` | Config name used by SharpPluginLoader. Do not change. |
| `Version` | `"1"` | Config format field of SharpPluginLoader, not the mod version. Leave it as it is. |
| `Enabled` | `true` | Switches the mod on or off. |
| `Key` | `"Delete"` | Loads and unloads the bomb. `Delete`, `Insert`, `Home`, `End`, `PageUp`, `PageDown`, `Pause`, `F1` to `F12`, `NumPad0` to `NumPad9`, a letter or a digit, with `Ctrl+`, `Shift+` or `Alt+` in front if you like. `""`: no key. |
| `Cost` | `0` | `0`: from the item pouch. `1`: from the pouch, then from the item box. `2`: nothing is used up. |
| `MinDistance` | `5` | A shot that would blow up closer to you than this stays normal, `0` to `15` metres. The blast hurts you within about 4.5 m. |
| `ShowText` | `true` | Text while you aim with the bomb loaded, and short messages. |
| `Language` | `"en"` | Language of the settings screen, `"en"` or `"ja"`. Follows the language of the F5 menu. The short texts over the game are always in English. |
| `WriteLog` | `false` | `true` writes a log to `nativePC\plugins\CSharp\SlingerMegaBarrel\logs\`. `false`: no log file or folder is created. |

## Settings menu (F5)

- Press `F5` in the game to open the settings menu. It is built into this mod, so there is nothing else to download.
- The menu lists all SharpPluginLoader mods you have installed. Most mods by LoneWolfYamamoto can be switched on and off and set up there while you play.
- With several of these mods installed, there is still only one menu.
- The menu starts in English and can be switched to Japanese. The language also applies to the settings screens of the mods. Its key (`MenuKey`), its language and the values you change are kept in `nativePC\plugins\CSharp\ModMenuSettings\ModMenuSettings.json`. Mods with a settings screen of their own keep their settings in their own json file.
- A value you changed in the menu is used again at the next start, even if you edit the mod's config file. To change it, use the menu again, or delete `ModMenuSettings.json` while the game is closed.

## Multiplayer

- It works in multiplayer too and gives you an advantage. Other hunters see your slinger shot, but not the barrel.

## Known issues

- The slinger needs ammo. With an empty slinger there is no shot, and the text on the screen says so.
- These carry no barrel: slinger bursts that are part of an attack, the Lance's shot from behind its shield, clutch claw shots, and shots while riding, climbing or in the air.
- At most 3 barrels fly at once, at least 0.4 seconds apart. Faster shots are normal ones.
- The barrel may be seen at your feet for a moment after the shot.

## Works well with

- **SlingerAutoLoad** (loads slinger ammo from the ground by itself): your slinger does not run empty.
- **MultiplyingMegaBarrels** (a blown Mega Barrel Bomb calls the next one): a barrel you shoot with the slinger starts the chain, just like a placed one.

## Compatibility

- MultiplyingMegaBarrels: use 1.2.1 or later. With older versions a barrel you shoot starts no chain. The next barrels fly in around the place you hit, so shoot from farther than 5 m. No chain starts from a blast more than about 7 m above the ground.
- SnsBurstFirst: works together, no setting is needed.

## Uninstallation

Close the game and delete the folder `nativePC\plugins\CSharp\SlingerMegaBarrel`. When you have removed all mods by LoneWolfYamamoto, you can delete the folder `ModMenuSettings` too.

## Disclaimer

- This is an unofficial mod. It is not affiliated with Capcom or Nexus Mods. Monster Hunter is a trademark of Capcom Co., Ltd.
- The mod reads and writes values in the game's memory while the game runs. Back up your save data and use it at your own risk.
- The software is provided "as is", without warranty of any kind (see `LICENSE`). The author is not responsible for any damage resulting from its use.

## Credits

- SharpPluginLoader by Fexty (MIT License): https://github.com/Fexty12573/SharpPluginLoader

## Building from source

1. Install the .NET 8 SDK.
2. Copy `SharpPluginLoader.Core.dll` from `<game>\nativePC\plugins\CSharp\Loader\` into a folder named `ref` next to `SlingerMegaBarrel.csproj` (or pass the folder with `-p:SplRefDir=<folder>/`).
3. Run `dotnet build -c Release`. The plugin is written to `bin\Release\net8.0\SlingerMegaBarrel.dll`.

## License

MIT License, Copyright (c) 2026 LoneWolfYamamoto. See `LICENSE` (`LICENSE.txt` in the zip).

Source: https://github.com/LoneWolfYamamoto/SlingerMegaBarrel

## 日本語

**スリンガーで大タル爆弾G**

スリンガーで大タル爆弾G を撃ち出します。Delete キーで装填し、狙って撃つと、当たった所で爆発します。

### 概要

- 狙って撃ったスリンガーの弾が大タル爆弾G を運び、当たった所で爆発します。爆発は、置いた大タル爆弾G と同じです。
- 1 発ごとに、ポーチの大タル爆弾G とスリンガーの弾を 1 つずつ使います。設定で、アイテムボックスから使うことも、減らないようにすることもできます。
- どの武器でも、狙って撃てば使えます。片手剣は、強化撃ちのままでも、装填している間は普通の弾になって大タル爆弾G が飛びます。
- 自分から 5 m 以内で爆発する弾は、普通の弾のままです。大タル爆弾G は減りません。

### 使い方

- `Delete`：大タル爆弾G を装填します。もう一度押すと外れます。あとはいつもどおり狙って撃ちます。装填している間は、狙って撃つ弾がすべて大タル爆弾G を運びます。
- 拠点に戻ると、装填は外れます。
- `F5`：設定メニューを開きます。装填の切り替えもできます。

### 主な設定

- `Key`（初期値 `Delete`）：装填するキー。`""` でキーなしになります。
- `Cost`（初期値 `0`）：`0` はポーチから、`1` はポーチになければアイテムボックスから、`2` は減りません。
- `MinDistance`（初期値 `5`）：爆発させる最短の距離。0〜15 m で決めます。約 4.5 m 以内の爆発は、自分も巻き込まれます。
- `ShowText`（初期値 `true`）：狙っている間、残りの数を画面に出します。

全設定は上の英語の Settings の表にあります。

### マルチプレイ

- マルチプレイでも動き、有利になります。ほかの人には、スリンガーの弾は見えますが、タルは見えません。

### 注意点

- スリンガーの弾が要ります。弾がないと撃てず、画面の文字でも知らせます。
- 次の弾は普通のままです：攻撃の途中で出る強化撃ち、ランスのガードしながらの射撃、クラッチクローの弾、乗っているとき・登っているとき・空中での弾。
- 同時に飛ぶのは 3 個まで、間は 0.4 秒以上です。それより速く撃った弾は普通の弾になります。
- 撃った直後に、足元にタルが一瞬見えることがあります。

### おすすめの組み合わせ

- SlingerAutoLoad（落ちているスリンガーの弾を自動で拾う MOD）：スリンガーの弾切れを防げます。
- MultiplyingMegaBarrels（大タル爆弾G が次々に飛んでくる MOD）：撃った大タル爆弾G からも、置いたときと同じように連鎖が始まります。

### 他の MOD との併用

- MultiplyingMegaBarrels：1.2.1 以降を使ってください。古い版では、撃った大タル爆弾G から連鎖しません。当たった所のまわりに次のタルが飛んでくるので、5 m より離れて撃ってください。地面から約 7 m より上で爆発したときは連鎖しません。
- SnsBurstFirst：一緒に使えます。設定は要りません。

### クレジット

- SharpPluginLoader（Fexty、MIT License）：https://github.com/Fexty12573/SharpPluginLoader

### 必要なもの

- Monster Hunter: World: Iceborne（PC / Steam）ver. 15.23（build 421810）
- SharpPluginLoader 2.0.0（https://github.com/Fexty12573/SharpPluginLoader）と .NET 8 ランタイム。ほかの版では一部の機能が止まることがあります。

### 導入

- SharpPluginLoader 2.0.0 を先に導入します。
- zip をゲームフォルダ（`MonsterHunterWorld.exe` のある場所）に展開し、`nativePC\plugins\CSharp\SlingerMegaBarrel\SlingerMegaBarrel.dll` の位置に置かれるようにします。
- 設定ファイル `nativePC\plugins\CSharp\SlingerMegaBarrel\SlingerMegaBarrel.json` は初回起動時に作られます。編集はゲームを閉じてから行ってください。

### 設定メニュー（F5）

- ゲーム中に `F5` を押すと、設定メニューが開きます。この MOD に入っているので、ほかに導入するものはありません。
- メニューには、導入している SharpPluginLoader の MOD がすべて並びます。LoneWolfYamamoto の MOD は、ほとんどがゲーム中にオン/オフと設定を変えられます。
- この作者の MOD を複数入れていても、メニューは 1 つだけです。
- 初めは英語で、画面の上で日本語に切り替えられます。各 MOD の設定画面も同じ言語になります。メニューのキー（`MenuKey`）、言語、変えた値は `nativePC\plugins\CSharp\ModMenuSettings\ModMenuSettings.json` に残ります。自分の設定画面を持つ MOD の設定は、その MOD の json に残ります。
- メニューで変えた値は、MOD の設定ファイルを書き換えても、次の起動でまた使われます。変えるときはメニューで変え直すか、ゲームを閉じて `ModMenuSettings.json` を削除してください。

### 削除

- ゲームを閉じて `nativePC\plugins\CSharp\SlingerMegaBarrel` フォルダを削除します。
- この作者の MOD をすべて削除したら、`ModMenuSettings` フォルダも削除できます。

### 注意

- 非公式の MOD です。Capcom および Nexus Mods とは関係ありません。Monster Hunter は株式会社カプコンの商標です。
- ゲームの実行中にメモリ上の値を読み書きします。セーブデータのバックアップを取り、自己責任でお使いください。
- 無保証です。使用によって生じた損害について、作者は責任を負いません。

### ライセンス

- MIT License（Copyright (c) 2026 LoneWolfYamamoto）。ソース：https://github.com/LoneWolfYamamoto/SlingerMegaBarrel

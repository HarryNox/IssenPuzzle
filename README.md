# 線引きパズル × バトル（試作）

`Docs/spec_v0_6.png` / `Docs/spec_v0_6.html` の仕様をもとに作った、**タイトル → 難易度選択 → バトル → リザルト** まで通しで遊べる試作です。
見た目の素材は入っていません。`Assets/Settings/Skin.asset` のスロットに画像を入れると、その画像で表示されます。
スロットが空の間は、遊ぶのに必要な最小限だけを表示します（下の「スロットが空のときの表示」）。

![バトル画面（線を引いている最中）](Docs/screenshots/battle_drawing_line.png)

## 開き方

1. Unity **6000.5.6f1** を用意する（2D / Built-in レンダーパイプライン。追加パッケージは uGUI と Test Framework のみ）。
2. Unity Hub の「Add」→ このフォルダ（`LineBattlePuzzle`）を選ぶ。
3. `Assets/Scenes/Main.unity` を開いて Play。Game ビューは **1920x1080（16:9）** にすると仕様どおりの見た目になります（他の比率でも 1920x1080 の枠が中央に収まります）。

## 操作（PC・マウス）

| 操作 | 結果 |
| --- | --- |
| 盤面上で左ボタンを押す | そこが線の始点 |
| 押したまま動かす | 始点から今の位置まで直線を表示し、消えるマスを光らせて予告 |
| 離す | 離した所が終点。帯が重なったマスのブロックが色に関係なく消える |

- 線は 1 ターン 1 本・長さ無制限・角度自由（吸着しない）。太さはマスの 1/3。
- **盤面の外で離した** → 盤面の端で線を切る。
- **押してすぐ離した** → 始点の 1 マスだけ消える。
- 盤面の外で押した場合は何も起きません。

## ゲームの流れ

1. 自分の手番：線を 1 本引く → 消える → 上のブロックが落下し、上から補充（盤面は常に満タン）→ 縦か横に同色 3 つ以上並んだら消える（L 字・T 字などつながった同色はまとめて）→ 止まるまで繰り返す。
2. 自機が敵を攻撃する演出。ダメージ = （線で消した数 ＋ 連鎖で消した数）× 連鎖倍率。
3. 敵の手番：「あと○」が 1 減り、0 になったら攻撃して数字が元に戻る。
4. 敵 3 体（雑魚A → 雑魚B → ボス）を倒すとクリア、自機 HP が 0 で負け。自機 HP は敵が変わっても回復しません。

### 仕様に書かれていない所の解釈（違っていたら教えてください）

| 項目 | この試作での扱い |
| --- | --- |
| 連鎖の数え方 | 「落下後に同色 3 つ以上がそろって消えた回数」を連鎖数とする。線で消しただけ（0 連鎖）と 1 連鎖は ×1.0、2 連鎖 ×1.5、3 連鎖 ×2.0 … |
| 同時に複数の組がそろった | 同じ回に消えたものは 1 連鎖として数える |
| ダメージの端数 | 切り捨て（例：7 個 × 1.5 = 10） |
| 線の帯の形 | 始点〜終点の線分の両側に 1/6 マスずつ広げた長方形（端は平ら）。マスと**面積をもって**重なれば消える（辺や角に触れているだけでは消えない）。45° の線がマスの角を通ると、角の両隣のマスにも帯がかかる |
| 押してすぐ離した | 始点と終点の距離が 0.1 マス以下なら「押してすぐ」とみなす（`GameConfig` で変更可） |
| 敵を倒したターン | 敵の手番は無し。次の敵が「あと（その敵の間隔）」で出てくる |
| 補充で 3 つ並びを作らない | 補充ブロックは置いた瞬間に 3 つ並ぶ色を避けて選ぶ。落ちてきた既存ブロック同士の並びは連鎖として消える。4 色で四方を塞がれて避けようがない稀なケースだけは並びを許し、その並びも連鎖として消える |

## 調整できる数値 — `Assets/Settings/GameConfig.asset`

Inspector で編集するとそのまま反映されます（コードの変更は不要）。

| 項目 | 初期値 | 内容 |
| --- | --- | --- |
| `playerMaxHp` | 100 | 自機の HP |
| `enemies[0..2]` | 雑魚A 40/10/3、雑魚B 70/15/2、ボス 150/25/3 | 出現順に 名前・HP・攻撃力・攻撃間隔（ターン） |
| `lineThickness` | 0.3333 | 線の太さ（マス単位） |
| `tapThreshold` | 0.1 | 「押してすぐ離した」とみなす距離（マス単位） |
| `chainBaseMultiplier` / `chainStepMultiplier` | 1.0 / 0.5 | 連鎖倍率（1 連鎖の倍率 / 1 連鎖ごとの加算） |
| `easyColorCount` / `normalColorCount` / `hardColorCount` | 4 / 5 / 6 | 難易度ごとの色数（赤・青・黄・緑・紫・水色の先頭から使う） |
| `clearTime` ほか | 0.25 秒など | 演出の時間 |
| `randomSeed` | 0 | 0 なら毎回ちがう盤面。0 以外にすると毎回同じ盤面 |

## 素材の差し替え手順 — `Assets/Settings/Skin.asset`

見た目の画像（Sprite）の参照は **すべて `Skin.asset` 1 か所** に集まっています。初期状態ではすべて空です。

1. 作った PNG を `Assets/` の下（例：`Assets/Art/`）に置く。
2. その PNG を選び、Inspector で **Texture Type を `Sprite (2D and UI)`**、Sprite Mode を **Single** にして Apply。
3. `Assets/Settings/Skin.asset` を選び、入れたいスロットに PNG をドラッグする。
4. Play すると、その画像で表示される。

### スロットが空のときの表示

こちらで背景色・配色・飾り・ゲーム名などの見た目は付けていません。

| 部分 | スロットが空のとき |
| --- | --- |
| 背景（タイトル・難易度選択・リザルト／バトルゾーン／パズルゾーン）・盤面の枠 | 何も描かない（カメラの背景は Unity の既定のまま） |
| タイトルロゴ | 何も描かない |
| ボタン | Unity 標準 UI のボタン（文字はボタン名） |
| リザルト文字 | Unity 標準の Text で「CLEAR」「GAME OVER」 |
| ブロック | 6 色の単色の四角（色の区別がルールなので） |
| 自機・敵 | 白い四角（位置がわかるだけ。状態による変化なし） |
| HP バー | 枠は描かず、中身を灰色の単色で伸び縮み＋数値 |
| 「あと○」の札 | 札は描かず、数字の文字だけ |
| 消去予告 / 線 | 薄い黄色の単色の四角 / 黒の単色の帯 |
| 消える瞬間・攻撃の弾・ヒットのエフェクト | 何も描かない（動きと時間はそのまま） |
| 文字（敵の名前・連鎖数・ダメージなど） | Unity 標準の Text（OS の標準フォント） |

### スロット一覧

| スロット | 目安サイズ | 備考 |
| --- | --- | --- |
| `blocks[0..5]` | 128x128 | 赤・青・黄・緑・紫・水色の順 |
| `player.idle / attack / damaged` | 512x512 | 待機／攻撃／被ダメージ（attack・damaged が空なら idle を使う） |
| `enemies[0..2].idle / attack / damaged / defeated` | 512x512（ボス 768x768） | 雑魚A・雑魚B・ボスの順 |
| `battleBackground` | 480x1080 | 左のバトルゾーン |
| `puzzleBackground` / `boardFrame` | 1440x1080 / 940x940 | パズルゾーン背景 / 7x7 の枠 |
| `titleBackground` | 1920x1080 | タイトル・難易度選択・リザルトの背景 |
| `hpBarFrame` / `hpBarFillPlayer` / `hpBarFillEnemy` | 400x40 | 中身は横に伸び縮みする |
| `countPlate` | 160x64 | 「あと○」の札（数字は文字で表示） |
| `previewFrame` | 128x128 | 消えるマスに重ねる予告枠 |
| `line` | 64x32 | 引いている線（横に伸ばす） |
| `clearEffect` / `attackProjectile` / `attackHit` | 256x256 | 消える瞬間／攻撃の弾／ヒット |
| `buttonNormal` / `buttonPressed` | 400x120 | 全ボタン共通。入れるとその画像に文字（ボタン名）を重ねる。`pressed` は押下時 |
| `startButton` 〜 `titleButton` | 400x120 | ボタン個別の画像。`normal` を入れると**文字なしで**その画像だけを表示。`pressed` は押下時 |
| `titleLogo` | 1200x400 | タイトルのロゴ |
| `resultClear` / `resultGameOver` | 1000x300 | 入れると「CLEAR」「GAME OVER」の文字の代わりに表示 |
| `font` | — | 空なら OS の標準フォント（ヒラギノ／游ゴシック等） |

設定アセットやシーンを消してしまった場合は、メニュー **LineBattle → 設定アセットとシーンを作成（足りない物だけ）** で作り直せます（既にあるファイルは上書きしません。作り直した `Skin.asset` は空です）。

## フォルダ構成

```
Assets/
  Scripts/Core/     ルール（純C#・Unity 非依存）：盤面、線の判定、落下・補充、連鎖、ダメージ、バトル
  Scripts/Game/     画面と演出（MonoBehaviour / uGUI）、GameConfig・SkinConfig の定義
  Scripts/Editor/   設定アセット・シーンを作るエディタ用スクリプト
  Settings/         GameConfig.asset（数値）、Skin.asset（素材）
  Scenes/Main.unity 起動シーン（カメラと GameRoot だけ。画面はコードで組み立てる）
  Tests/EditMode/   ルールのテスト
  Tests/PlayMode/   画面を動かすテスト（線を引く操作の模擬、遷移、スクリーンショット）
Docs/
  spec_v0_6.*       仕様
  screenshots/      実際の画面のキャプチャ
```

## テストの実行

Unity エディタの **Window → General → Test Runner** から EditMode / PlayMode を実行できます。コマンドラインでは：

```sh
UNITY=/Applications/Unity/Hub/Editor/6000.5.6f1/Unity.app/Contents/MacOS/Unity
"$UNITY" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults TestResults/editmode.xml
# PlayMode。LBP_SCREENSHOT_DIR を付けると、画面のキャプチャをそのフォルダに保存する
LBP_SCREENSHOT_DIR="$PWD/Docs/screenshots" "$UNITY" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults TestResults/playmode.xml
```

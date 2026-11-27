# 一閃パズル（試作）

線を引いてブロックを斬る、線引きパズル × バトルです。

`Docs/spec_v0_6.png` / `Docs/spec_v0_6.html` の仕様をもとに作った試作です。モードは 2 つあります。

- **スコアアタック（本命）**：敵は出さず、決められた本数の線でスコアを稼ぐ。ハイスコアは難易度ごとに保存。
- **バトル**：敵 6 体（ちょうちん → しずく → ひとだま → かべくん → おに → うらおに）と順に戦う。

**タイトル（スコアアタック／バトル／クレジット／設定）→ 難易度選択 → キャラ選択 →「チュートリアルをプレイする？」→（チュートリアル →）各モード → リザルト** まで通しで遊べます。
プレイ中は **一時停止**（画面右上の「ポーズ」か **P** キー）。**Esc** はタイトル画面でゲームを終了し（サークル共通の `GameQuitHandler`）、プレイ中は「タイトル画面に戻りますか？」を出します。
見た目の素材は、すべてドット絵が入っています（タイトルロゴ・ブロック・自機のキャラ・敵・カーソル・UI・背景・アプリアイコンと、日本語のドットフォント）。`Assets/Settings/Skin.asset` のスロットに別の画像を入れると、その画像で表示されます。
スロットが空の間は、遊ぶのに必要な最小限だけを表示します（下の「スロットが空のときの表示」）。

![スコアアタック（線を引いている最中）](Docs/screenshots/score_attack_drawing_line.png)

| タイトル | チュートリアルの確認 | チュートリアル（連鎖のステップ） |
| --- | --- | --- |
| ![](Docs/screenshots/title.png) | ![](Docs/screenshots/tutorial_confirm.png) | ![](Docs/screenshots/tutorial/sakura_score_attack_step3.png) |
| **スコアアタックのリザルト** | **クレジット** | **設定** |
| ![](Docs/screenshots/score_attack_result_stats.png) | ![](Docs/screenshots/credits.png) | ![](Docs/screenshots/settings.png) |
| **一時停止** | **難易度選択（ハイスコア）** | **4:3 の画面（1600x1200）** |
| ![](Docs/screenshots/pause.png) | ![](Docs/screenshots/difficulty_select_high_scores.png) | ![](Docs/screenshots/resolutions/1600x1200_battle.png) |

| キャラ選択 | バトル（ワカバ） | リザルト（サクラ） |
| --- | --- | --- |
| ![](Docs/screenshots/characters/character_select.png) | ![](Docs/screenshots/characters/wakaba_battle_attack.png) | ![](Docs/screenshots/characters/sakura_battle_result_clear.png) |

ほかの画面は `Docs/screenshots/` にあります（バトル、チュートリアルの各ステップ、ハイスコア表示中のスコアアタック、一時停止からの設定など）。解像度・縦横比ちがいは `Docs/screenshots/resolutions/`。

## 開き方

1. Unity **6000.5.6f1** を用意する（2D / Built-in レンダーパイプライン。追加パッケージは uGUI と Test Framework のみ）。
2. Unity Hub の「Add」→ このフォルダ（`LineBattlePuzzle`）を選ぶ。
3. `Assets/Scenes/Main.unity` を開いて Play。Game ビューは **1920x1080（16:9）** にすると仕様どおりの見た目になります（他の比率でも 1920x1080 の枠が中央に収まり、余る所には背景の端の色が伸びます）。

## 操作（キーボード）

| キー | 結果 |
| --- | --- |
| **Esc** | 画面ごとに次のとおり（下の「Esc の動き」） |
| **P** | プレイ中（スコアアタック・バトル・チュートリアル）に一時停止／再開。画面右上の「ポーズ」ボタンでも同じ |

### Esc の動き

| 画面 | Esc |
| --- | --- |
| タイトル | ゲームを終了（エディタでは Play を止める）。画面の右下に「ESCでゲーム終了」 |
| プレイ中（スコアアタック・バトル・チュートリアル） | 「タイトル画面に戻りますか？」を出す。**はい** → タイトル（そのプレイのスコアは記録しない）、**いいえ** か **もう一度 Esc** → そのまま続き |
| 一時停止 | 一時停止の上に同じ確認を出す。いいえ・もう一度 Esc で一時停止に戻る |
| 一時停止から開いた設定 | 一時停止に戻る（「戻る」と同じ） |
| 難易度選択・クレジット・設定・リザルト | タイトルへ（「戻る」「タイトルへ」と同じ） |
| キャラ選択 | 難易度選択へ（「戻る」と同じ） |
| チュートリアルをプレイする？ | キャラ選択へ（キャラが 1 人以下なら難易度選択へ） |

- 確認を出している間は、一時停止と同じく演出の途中でもその場で時間ごと止まり（`Time.timeScale = 0`）、引いている途中の線は取り消します。盤面は暗くして見せたままです。確認中は P・「ポーズ」では一時停止しません。
- 確認のパネルは `Skin.asset` の `tutorialConfirmPanel`、ボタンは共通のボタン画像（`buttonNormal` / `buttonPressed`）に文字です。
- 終了はサークル共通の `Assets/Scripts/Common/GameQuitHandler.cs`（中身は配布されたまま）の `QuitGame` を呼びます。Esc を画面ごとに振り分けるため、ゲームの間は `GameQuitHandler.SetIsEnabled(false)` で GameQuitHandler 自身の Esc での終了を止めています。ゲーム側のコードから呼べるように、`Common/` に asmdef（`LineBattle.Common`）を置いています。

| プレイ中の確認 | 一時停止からの確認 |
| --- | --- |
| ![](Docs/screenshots/return_title_confirm.png) | ![](Docs/screenshots/return_title_confirm_from_pause.png) |

## 起動時のロゴ（スプラッシュ）

ビルドの起動時に、Unity のロゴと一緒にソフトメディア研究会のロゴ（`Assets/Splash/SofumeLogo_BlackTextAlpha_1920x1080.png`。黒い文字＋透過）を 2 秒出します（Player Settings → Splash Image の Logos。Draw Mode は Unity Logo Below）。
黒い文字が読めるように、背景は明るい色（#F5F3EE）、Unity のロゴは Dark on Light にしています。

![サークルのロゴと背景色の合成（Unity のロゴは実際のスプラッシュで下に出る）](Docs/screenshots/splash_logo_preview.png)

- `Docs/screenshots/splash_logo_preview.png` は、ロゴの画像を背景色に重ねただけのプレビューです（実際のスプラッシュはビルドしたアプリでだけ出ます）。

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

## 画面の流れ

| 画面 | ボタン |
| --- | --- |
| タイトル | スコアアタック／バトル（→ 難易度選択）、クレジット、設定 |
| 難易度選択 | かんたん／ふつう／むずかしい（→ キャラ選択）、戻る。スコアアタックの時は各ボタンの右にその難易度のハイスコア |
| キャラ選択 | キャラの画像か名前で選ぶ、決定（→ チュートリアルの確認）、戻る（→ 難易度選択）。キャラが 1 人以下なら出ません |
| チュートリアルの確認 | 「チュートリアルをプレイする？」**する**（→ チュートリアル → 本編）／**しない**（→ 本編）。モードを始める時は**毎回**出ます（リトライも含む） |
| チュートリアル | 次へ（説明のステップ）、スキップ（すぐ本編へ） |
| リザルト | リトライ（同じモード・難易度・キャラで、確認から）、タイトルへ |
| プレイ中（両モード・チュートリアル） | ポーズ（右上。P キーでも） |
| 一時停止 | 再開、リトライ（確認から）、設定（「戻る」で一時停止に戻る）、タイトルへ |
| クレジット・設定 | 戻る |

## キャラ選択

- 難易度を選んだ後に、使うキャラを選びます。**決定**すると端末に保存され（`LineBattle.Settings.Character`＝一覧の何番目か）、次からはそのキャラが初めに選ばれています（決定せずに戻ると保存しません）。リトライではキャラを聞き直しません。
- 選んだキャラは、両モード（チュートリアルも）の左のゾーンとリザルトに出ます。強さなどの違いはありません。

| 場面 | ポーズ |
| --- | --- |
| ふだん | 待機 |
| 自機の攻撃（バトル）／スコアが入る時（スコアアタック） | 攻撃 |
| 敵の攻撃を受けた時（バトル） | 被ダメージ |
| リザルト：バトルのクリア・スコアアタックの終了 | クリア |
| リザルト：バトルのゲームオーバー | ゲームオーバー |

### キャラを増やす・差し替える — `Assets/Settings/Skin.asset` の `characters`

1. 画像を `Assets/Art/Characters/○○/` に置く（自動でドット絵向けの設定になります）。**全ポーズとボールを同じ大きさのキャンバス**で描く（今の 2 人は 112x96）。
2. `characters` に 1 行足し（または書き換え）、`displayName`（名前）と `idle` / `attack` / `damaged` / `clear` / `gameOver` / `ball` に入れる。減らす時は行を消す。並べた順に画面に出ます（先頭が既定）。

- `idle` 以外のポーズが空なら `idle` を使います。`ball` は任意（キャラの後ろに同じ倍率で重ねる。空なら描かない）。
- 表示は 340x300（1920x1080 の画面で）に収まる**最大の整数倍**（112x96 なら 3 倍の 336x288）。それより大きい画像は比率を保って縮めます。
- 保存されていた番号が一覧より大きい時は先頭のキャラになります。並べ替えると、保存済みの人の選択は「同じ番号のキャラ」になります。

- 名前は `displayName` に入れた文字が、キャラ選択とバトルの自機の下に出ます（バトルで空なら「自機」）。ワカバの画像のフォルダ名は `konoha` のままです（名前を変える前の名前。表示には出ません）。

## スコアアタック（ハイスコアを狙うモード）

- 敵は出ません。決められた本数（初期値 20 本、`GameConfig.scoreAttackTurns`）の線を引き終わるまでに、スコアを稼ぎます。
- 1 本ごとのスコア = バトルのダメージと同じ式 **（線で消した数 ＋ 連鎖で消した数）× 連鎖倍率**。線・消去・落下・連鎖のルールはバトルと同じです。
- 左のゾーンに **残りの本数・今のスコア・ハイスコア**（未記録なら「ハイスコア ―」）を表示します。
- 引き終わるとリザルトに「スコア ○」、**ハイスコア更新**（または今のハイスコア）、**最大連鎖**と**消したブロックの数**を出します（バトルのリザルトにも最大連鎖と消した数を出します）。
- ハイスコアは**難易度ごとに**端末に保存され（PlayerPrefs）、次にプレイする時と、**難易度選択の画面**（スコアアタックを選んだ時）に表示されます。
- むずかしいを一度なくす前に保存された記録（`HighScore.Hard`）は、そのまま むずかしい のハイスコアとして表示・比較します（かんたん・ふつうの記録と同じく、補充のルールを変える前の点も消しません）。
- 残りが `GameConfig.fewTurnsWarning`（初期値 3）本以下になると「残りわずか」の SE を鳴らします。BGM は `GameConfig.finaleBgmTurns`（初期値 5）本以下で終盤の曲に変わります。

## 一時停止

- プレイ中（スコアアタック・バトル・チュートリアル）に、画面右上の「ポーズ」か **P** キーで止まります。消える・落ちる・攻撃の演出の途中でも、その場で時間ごと止まります（`Time.timeScale = 0`）。
- 止まっている間は盤面を隠し（透明にするだけで、プレイの状態はそのまま）、「再開」「リトライ」「設定」「タイトルへ」を出します。もう一度 P でも再開します。
- 「設定」は一時停止したまま開き、「戻る」で一時停止に戻ります。「リトライ」は同じモード・難易度で「チュートリアルをプレイする？」から始め直します。
- 背景・パネル・ボタンの画像は `Skin.asset` の `pauseBackground` / `pausePanel` / `pause○○Button`（空なら描かない／Unity 標準のボタン）。

## 演出の動き（素材なしでも動く範囲）

| 場面 | 動きとタイミング |
| --- | --- |
| 消える（線） | 引いた線にそって始点→終点へドット調の太刀筋が走り（`slashTime`）、通ったブロックから線の向きで2つに割れ、白い火花ドットが散る。割れた2つはずれながら消え、`clearEffect` の画像（空なら描かない）が広がる（`clearTime`）。下の「斬る演出」 |
| 消える（連鎖・押してすぐ離した時） | 消えるブロックごとに斜めの一閃（右上がり／右下がりを交互）で同じように割れる（`cutTime` → `clearTime`） |
| 落下・補充 | 落ちるブロックは元の高さから、補充は盤面の上から落ちてくる（`fallTime`）。連鎖ごとにくり返し、間に `chainPause` |
| 連鎖数・獲得 | 盤面の中央に「○連鎖！」→ 最後に「○個 × 倍率」。スコアアタックは左に「+○」、バトルはダメージ「-○」 |
| 自機の攻撃 | 自機が攻撃の画像に、弾が敵へ飛び、ヒット・敵が揺れて HP が減る（`playerAttackTime`） |
| 被ダメージ | 敵が攻撃の画像になって自機の方へ出て、自機が揺れて HP が減る（`enemyAttackTime`） |
| 敵撃破 | 敵が撃破の画像になって消え、次の敵が出る（`enemyChangeTime`） |

- 演出の間は線を受け付けません（押しても何も起きない）。演出が終わった時の盤面・スコア・HP は、ロジックの結果と同じです（テストで確認）。

## 斬る演出 — `Assets/Resources/SlashEffect.asset`

ブロックを消す時は「斬る」演出です。素材が無くても、コードで描いたドット調の仮の太刀筋・火花で斬ったことが分かります。

![斬る演出のコマ送り（上2段：線で斬る 6 コマ／下段：連鎖の一閃 3 コマ）](Docs/screenshots/slash/contact_sheet.png)

- **ドット調**：太刀筋・火花は低解像度のテクスチャ（1 ドット = `dotSize` px。ゲームの 4 倍表示に合わせて 4）に描き、ポイントフィルタで拡大します（にじみません）。割れたブロックのずれも 1 ドットきざみ、消え方も 4 段階です。
- **割れ方**：斬った線でブロックを2つに切り抜き（線がマスの端をかすめた時は割れ目も端寄り）、線の向きにそって反対へずれ（`splitSlide`）、線から離れ（`splitGap`）、後半で消えます。時間は `GameConfig` の `clearTime`。
- **時間の目安**：線 1 本の消去で `slashTime` 0.12 秒 + `clearTime` 0.25 秒 ≒ 0.37 秒（ブロックは太刀筋が通った瞬間から割れ始めるので、端のブロックほど少し遅れる）。その後の落下・連鎖は今までどおり。
- **音**：今までの消去の SE（`lineClear` / `chain`）の鳴らし所のまま（斬撃用に新しい SE は増やしていません）。
- コマ送りのキャプチャは `Docs/screenshots/slash/`（`line_1〜6.png` が線で斬る途中、`chain_1〜3.png` が連鎖の一閃、`contact_sheet.png` が並べた 1 枚）。

### 画像の差し替え

1. 作った PNG を `Assets/` の下に置き、Texture Type を `Sprite (2D and UI)`、**Filter Mode を `Point (no filter)`**、Compression を `None` にして Apply（ドットがにじまないように）。
2. `Assets/Resources/SlashEffect.asset` を選び、スロットにドラッグする。複数入れると上から順にコマ送りします。

| スロット | 置き方 | 空のとき |
| --- | --- | --- |
| `slashFrames` | 線の始点→終点いっぱいに横に伸ばして置き（太さ `slashSpriteThickness` px）、太刀筋の時間でコマを送る。横長の絵（左→右へ斬る向き）で描く | ドットの太刀筋（先頭が太く白、尻尾は細く水色） |
| `cutFrames` | 連鎖の一閃。1 マスを斜めに横切る長さ（約 1.2 マス）・太さ `cutSpriteThickness` px | `slashFrames` を使う。それも空ならドットの一閃 |
| `sparkFrames` | 斬った所に `sparkSpriteSize` px 四方で置き、`sparkLife` 秒でコマを送る | 白→黄色の火花ドットが斬った線の左右に散る |

### 調整できる数値

| 項目 | 初期値 | 内容 |
| --- | --- | --- |
| `slashTime` | 0.12 | 線の太刀筋が始点から終点まで走る秒数 |
| `slashTrail` | 0.4 | 太刀筋の尻尾が先頭を追いかける遅れ（`slashTime` に対する割合） |
| `cutTime` | 0.08 | 連鎖の一閃が 1 マスを走る秒数（真ん中を通った時に割れる） |
| `sparkLife` | 0.22 | 火花が消えるまでの秒数 |
| `sparksPerCut` / `sparkSpeed` | 6 / 30〜75 | 1 マスごとの火花の数 / 速さ（ドット/秒） |
| `dotSize` | 4 | 1 ドットの大きさ（px） |
| `slashHalfWidth` | 3.5 | 太刀筋の先頭の太さの半分（ドット） |
| `slashCoreColor` / `slashEdgeColor` / `sparkColor` / `sparkFadeColor` | 白 / 薄い水色 / 白 / 薄い黄色 | 仮演出の色 |
| `splitSlide` / `splitGap` | 28 / 12 | 割れた2つのずれ（px） |

`SlashEffect.asset` を消してしまった場合は、Project ウィンドウで `Assets/Resources` を右クリック → **Create → LineBattle → Slash Effect Config** で作り直せます（名前は `SlashEffect`。無い間は上の初期値で動きます）。

## チュートリアル

「する」を選ぶと、そのモードの画面で、決まった盤面を実際に操作しながら進みます。

1. 線を 1 本引く（練習用の盤面。どんな線でもよい）
2. 消えた後に落ちて補充されることの説明 →「次へ」
3. 光っているマスを押してすぐ離す（必ず 2 連鎖以上になる盤面。ほかの線は受け付けない）
4. そのモードの目的の説明 →「はじめる」で本編へ

選んだキャラが画面の左上に出て、その右の**ドット調の吹き出し**で案内します（両モード共通）。

| バトル（ワカバ） | スコアアタック（サクラ） |
| --- | --- |
| ![](Docs/screenshots/tutorial/wakaba_battle_step4.png) | ![](Docs/screenshots/tutorial/sakura_score_attack_step1.png) |

- 左上のキャラは、ふだん左のゾーンに出ている自機そのものです（チュートリアルの間だけ左上に 2 倍の大きさで出し、攻撃・被ダメージのポーズもそのまま動きます）。左のゾーンのほかの表示（敵・HP・残りの本数など）はその下に並べます。
- 吹き出しは 1 ドット = 4px のドット絵で、文章の量に合わせて下へ伸びます（312px まで。それでも収まらない時は文字を小さくします）。句読点や閉じカッコが行の頭に来ないように改行します。
- 差し替え：`Skin.asset` の `tutorialBubble`（枠。9 スライスなので Sprite Editor で Border を付ける）と `tutorialBubbleTail`（左向きのしっぽ。右端の 1 ドットが枠の縁に重なる）。どちらも画像の 1 ドットを 4px で表示します。空ならコードで描いたドット調の吹き出し（白地に黒い縁）。

どこでも「スキップ」で本編へ進めます。チュートリアル中のスコアは記録せず、バトルの勝ち負けもつきません。
案内文と進め方は **`Assets/Settings/Tutorial.asset`** で書き換えられます（モードごとに `steps` の `message` と `action`。`action` は Next = 次へで進む / DrawLine = 線を引くと進む / TapForChain = 連鎖の盤面で光っているマスを押すと進む）。

## クレジット

**`Assets/Settings/Credits.asset`** の `Text` に書いた文章がそのまま表示されます（複数行可。長いと画面内でスクロール）。Inspector で書き換えると、次にクレジットを開いた時に反映されます。初期値は書き換え場所の案内 1 行だけです。

## 設定

| 項目 | 内容 | 初期値 |
| --- | --- | --- |
| BGM | スライダー（0〜100） | 80（`GameConfig.defaultBgmVolume`） |
| SE | スライダー（0〜100） | 80（`GameConfig.defaultSeVolume`） |
| ゲーム内カーソルの適用 | ON / OFF | **ON** |
| カーソルの種類 | 刀 / 矢印（`Skin.asset` の `cursorStyles` の順） | **矢印** |
| カーソルの色 | 白 / 赤 / 水色 / 黄 の色見本（`GameConfig.asset` の `cursorColors` の順） | **白** |
| カーソルの大きさ | スライダー（2 倍〜7 倍、1 倍刻み。右に今の倍率を表示。範囲は `GameConfig.asset` の `cursorMinPixelScale` / `cursorMaxPixelScale`） | **7 倍**（最大） |
| フルスクリーン | ON（画面の解像度のままのボーダーレス全画面）／ OFF（16:9 のウィンドウ。画面に収まる 1920x1080 / 1600x900 / 1280x720 / 960x540） | **ON**（展示用ランチャーからの起動を想定） |

- 変えるとすぐ端末に保存され（PlayerPrefs、キーは `LineBattle.Settings.*`）、次に起動しても残ります。
- 音量は BGM 用・SE 用の AudioSource に掛かります。音源は **`Assets/Settings/Sound.asset`** のスロットに入れると鳴ります（下の「音の鳴らし所」）。今は BGM 6 曲と SE 18 種が入っています（チュートリアルとクレジットの BGM は空）。
- フルスクリーンの切り替えはすぐ反映され、次に起動した時もその表示で始まります（エディタでは Game ビューを変えません）。ウィンドウは大きさを変えられ、どの大きさ・比率でも 1920x1080 の枠が中央に収まります（余る所には背景の端の色が伸びます）。

## ゲーム内カーソル（ソフトウェアカーソル）

設定の「ゲーム内カーソルの適用」が ON の時、OS のカーソルを隠して、設定で選んだ**種類**のカーソルを**画面の最前面**（すべての UI より前）に**マウスの位置**で描きます。全画面（タイトル・プレイ中・一時停止など）で有効です。

![設定画面（刀・赤）](Docs/screenshots/settings_cursor_katana_red.png)

| 刀・白 | 刀・黄 | 矢印・赤 | 矢印・水色 |
| --- | --- | --- | --- |
| ![](Docs/screenshots/cursor_play_katana_white.png) | ![](Docs/screenshots/cursor_play_katana_yellow.png) | ![](Docs/screenshots/cursor_play_arrow_red.png) | ![](Docs/screenshots/cursor_play_arrow_cyan.png) |

| 2 倍（最小） | 3 倍 | 4 倍 | 5 倍 | 6 倍 | 7 倍（最大・既定） |
| --- | --- | --- | --- | --- | --- |
| ![](Docs/screenshots/cursor_size/play_arrow_x2.png) | ![](Docs/screenshots/cursor_size/play_arrow_x3.png) | ![](Docs/screenshots/cursor_size/play_arrow_x4.png) | ![](Docs/screenshots/cursor_size/play_arrow_x5.png) | ![](Docs/screenshots/cursor_size/play_arrow_x6.png) | ![](Docs/screenshots/cursor_size/play_arrow_x7.png) |

刀の各倍率は `Docs/screenshots/cursor_size/play_katana_x*.png`、盤面の隅のマスを指したところは `play_arrow_x7_corner.png`、設定画面のスライダー（最大・最小）は `settings_arrow_x7.png` / `settings_arrow_x2.png`。

カーソルは **2 層**です。下に**塗り（fill）**、上に**縁取り（outline）**を同じ大きさで重ね、設定で選んだ色を**塗りにだけ**掛けます（縁取りは画像そのままの色）。

### 種類 — `Assets/Settings/Skin.asset` の `cursorStyles`

一覧の 1 つが 1 種類で、並べた順に設定画面に出ます（**2 番目が既定**＝矢印。種類が 1 つだけならそれ）。同梱は次の 2 種類です（画像は `Assets/Art/Cursor/`）。

| 種類 | fill / outline | 画像の大きさ | 2 倍の時の表示の大きさ（`size`） | クリック位置（`hotspot`） |
| --- | --- | --- | --- | --- |
| 刀 | `cursor_katana_fill.png` / `cursor_katana_outline.png` | 20x20 | 40x40（2 倍） | 0,0（左上） |
| 矢印（既定） | `cursor_arrow_fill.png` / `cursor_arrow_outline.png` | 16x16 | 32x32（2 倍） | 0,0（左上） |

| 項目 | 内容 |
| --- | --- |
| `displayName` | 設定画面に出す名前 |
| `fill` | 塗り。**白で描く**（白 × 選んだ色 = 選んだ色。灰色で描けば暗めの色になる） |
| `outline` | 縁取り（色を変えない部分）。塗りの上に描く |
| `fillPressed` / `outlinePressed` | マウスのボタンを押している間の画像（空ならふだんの画像のまま。色は同じ） |
| `hotspot` | クリック位置。画像の**左上からのピクセル**（例：矢印の先が左上なら 0,0、32x32 の十字の中心なら 16,16） |
| `size` | 「カーソルの大きさ」が 2 倍の時の、1920x1080 の画面での表示の大きさ。ドット絵なら画像の 2 倍にする。0,0 なら 2 倍の時に画像そのままの大きさ |

`cursorScalesWithScreen`（種類の一覧の下）は、ON（初期値）：画面の解像度に合わせて拡大縮小（ゲームの画面と同じ倍率）、OFF：常に同じピクセル数（どちらも「カーソルの大きさ」は効く）。

### 大きさ — `Assets/Settings/GameConfig.asset` の `cursorMinPixelScale` / `cursorMaxPixelScale`

設定画面のスライダーで、1 ドットを何ピクセルで描くか（倍率）を **1 倍刻み**で選びます（整数なのでドットがにじまない）。範囲は 2 倍（以前の標準）〜 7 倍で、**既定は最大の 7 倍**です。動かすとすぐ反映され、右に今の倍率（例「7倍」）が出ます。種類・色と組み合わせて使え、どの大きさでもクリック位置（切っ先・矢印の先）はマウスの位置のままです（大きくしても線の始点はずれません）。

| 倍率 | 刀（20x20） | 矢印（16x16） |
| --- | --- | --- |
| 2（最小） | 40x40 | 32x32 |
| 3 | 60x60 | 48x48 |
| 4 | 80x80 | 64x64 |
| 5 | 100x100 | 80x80 |
| 6 | 120x120 | 96x96 |
| **7（最大・既定）** | 140x140 | 112x112 |

- 表は 1920x1080 での大きさです（盤面の 1 マスは約 134px。7 倍の矢印の見えている部分は 77x112 で、1 マスに収まる大きさ）。描く大きさは `size` × 倍率 ÷ 2 です。
- 画面の端では、先端をマウスの位置に置いたまま、画面からはみ出した所が切れるだけです（ずらしたり縮めたりしない）。
- 範囲を変えると、スライダーの両端も変わります。保存値が範囲より大きい・小さい時は範囲の端、0 以下・型が違う時は既定（最大）になります。最小を最大より大きくすると最小だけになります。
- 以前の版の選択肢（小・標準・大・特大）が保存されている PC では、それぞれ 1・2・3・4 倍に読み替えます（小は範囲の最小の 2 倍になる）。壊れた値なら既定です。スライダーを動かすと新しいキー（`LineBattle.Settings.CursorScale`）に保存し、以前のキー（`CursorSize`）は消します。

### 2 層のカーソルの作り方

1. **塗り**と**縁取り**を**別のファイル**にする（例 `cursor_xxx_fill.png` / `cursor_xxx_outline.png`）。
2. 2 枚は**同じ大きさ**のキャンバスで、**同じ位置**に描く（重ねると 1 つのカーソルになるように）。クリック位置も同じ 1 つ（`hotspot`）。
3. 塗りは**白**で描く（色を変えたい部分だけ）。色を変えない部分（縁・刃など）は縁取りの方に描く。
4. Unity に入れたら Inspector で **Texture Type = Sprite (2D and UI)**、ドット絵なら **Filter Mode = Point (no filter)**、**Compression = None**。
5. `Skin.asset` の `cursorStyles` に 1 行足して（または既存の行を書き換えて）`fill` / `outline` に入れ、`hotspot` と `size` を合わせる。

- 塗りが空で縁取りだけなら、その 1 枚をカーソル全体として**色を掛けずに**描きます（1 枚絵のカーソル）。縁取りが空で塗りだけなら、塗りだけを色付きで描きます。
- 設定を OFF にする、または選んだ種類の `fill` も `outline` も空なら、OS のカーソルのままです。
- 色の候補は **`GameConfig.asset` の `cursorColors`**（初期値 白 (245,245,245)・赤 (233,72,63)・水色 (79,208,232)・黄 (247,220,110)。先頭が既定）。増やす・減らすと設定画面の色見本の数も変わります。保存されていた番号が候補より多くなった時は先頭の色になります。
- 種類・色・大きさ・ON/OFF の切り替えはすぐ反映され、保存されて次に起動しても残ります（`LineBattle.Settings.CursorStyle` / `CursorColor` / `CursorScale` / `UseGameCursor`）。
- 設定画面の色見本は Unity 標準のトグル（枠に候補の色を掛けた四角＋選んでいる物にチェック）。画像は `Skin.asset` の `cursorColorSwatch` / `cursorColorCheckmark` で差し替えられます（候補の色を掛けるので白で描く）。
- カーソルの画像はクリックを奪いません（ボタンや盤面はカーソルの下にあっても押せます）。
- コードからは `GameRoot.GameCursor`（`IsApplied` = 使っている、`ShowingPressed` = 押下中の画像、`Style` = 選んでいる種類、`FillColor` = 塗りの色、`SizeFactor` = 大きさの倍率（2 倍の時が 1）、`Image` / `FillImage` = 縁取り／塗りの層）で状態を読めます。

## 音の鳴らし所 — `Assets/Settings/Sound.asset`

すべて空でも動きます（空のスロットは鳴らさない）。AudioClip をドラッグするだけで、その瞬間に鳴ります。
今入っているのは BGM 6 曲（`Assets/Audio/BGM/`）と SE 18 種（`Assets/Audio/SE/`）です（チュートリアルとクレジットの BGM は空）。

| 曲 | ファイル | 割り当て |
| --- | --- | --- |
| B（跳ねるシャッフル） | `BGM_Title_B_Shuffle.wav` | `titleBgm` |
| A（王道ポップ） | `BGM_Play_A_Pop.wav` | `battleBgm`・`scoreAttackBgm` |
| C（疾走アルペジオ） | `BGM_Finale_C_Drive.wav` | `battleBossBgm`・`scoreAttackFinaleBgm` |
| リザルト・クリア（E メジャー・140 BPM・27.4 秒） | `BGM_Result_Clear.wav` | `resultClearBgm` |
| リザルト・ゲームオーバー（G メジャー・96 BPM・30.0 秒） | `BGM_Result_GameOver.wav` | `resultGameOverBgm` |
| リザルト・スコアアタック（C メジャー・112 BPM・25.7 秒） | `BGM_Result_Score.wav` | `scoreResultBgm`・`resultBgm` |

| BGM（ループ） | 流れる場面 |
| --- | --- |
| `titleBgm` | タイトル・難易度選択・キャラ選択・チュートリアルの確認・設定（`creditsBgm` が空ならクレジットも） |
| `scoreAttackBgm` / `battleBgm` | 各モードのプレイ中（`tutorialBgm` が空なら、そのモードのチュートリアルも） |
| `battleBossBgm` | バトルで最後の敵（`enemies` の一覧の最後＝ラスボス）が出てから（空なら `battleBgm` のまま）。敵が 1 体だけなら最初から |
| `scoreAttackFinaleBgm` | スコアアタックで残りが `GameConfig.finaleBgmTurns`（初期値 5）本以下になってから（空なら `scoreAttackBgm` のまま）。線の本数が初めからそれ以下なら最初から |
| `tutorialBgm` | チュートリアル（終盤の BGM には切り替わりません） |
| `creditsBgm` | クレジット |
| `resultBgm` | リザルト（下の 3 つが空の時の代わり） |
| `scoreResultBgm` / `resultClearBgm` / `resultGameOverBgm` | スコアアタックのリザルト／バトルのクリア／ゲームオーバー |

- 一時停止中も BGM は流したままです。同じ曲が続く画面の移動では、頭から鳴り直しません。リトライすると確認の画面で `titleBgm`、始まると通常の BGM に戻ります。
- 曲から曲への切り替えはクロスフェードです（`Sound.asset` の `bgmFadeTime`、初期値 0.5 秒。0 ですぐ切り替え）。フェード中も一時停止中も BGM の音量設定が効きます。音が無い所から始まる時と、無音になる時（リザルトの BGM が空）はフェードしません。
- 曲は 16bit の WAV を置き、ビルドでは Vorbis（Quality 100、サンプルレートそのまま）に圧縮します。**Decompress On Load** で読み込むので、ループの継ぎ目はサンプル単位でつながります（長さが WAV と同じことと継ぎ目をテストで確認）。差し替える時も Inspector で同じ設定にしてください（MP3 は先頭に無音が入るので使わない）。
- リザルトの 3 曲は、A / B / C と同じ音源（矩形波 2 系統・4bit 三角波・LFSR ノイズ）で合成したオリジナルです。`python3 Tools/make_result_bgm.py`（numpy・scipy）で作り直せます（何度作っても同じ WAV）。`--export フォルダ` で、日本語名の WAV と GarageBand などで開ける MIDI を書き出します。SE（クリア・ゲームオーバー・最後の線・ハイスコア更新）がリザルトの頭で鳴るので、1 小節目は主旋律を休ませて静かにし、SE とぶつかりにくい和音（クリアとスコアアタックは SE と同じ A、ゲームオーバーは Em）で始めています。音量は A / B / C より 1 dB 下（-17 LUFS）です。
- `python3 Tools/check_result_bgm.py [書き出したフォルダ]` で、長さ・継ぎ目・音量・SE と重ねた時のピーク・曲どうしの違い・MIDI の音符数と長さを測ります。

| SE | 鳴る瞬間 |
| --- | --- |
| `buttonSe` | ボタンを押した時 |
| `lineStartSe` | 盤面を押して線を引き始めた時 |
| `lineClearSe` / `chainSe` | 線でブロックが消えた時／連鎖で消えた時（1 連鎖ごと） |
| `pauseSe` / `resumeSe` | 一時停止した時／再開した時 |
| `playerAttackSe` / `enemyHitSe` | 自機が攻撃した時（弾が出る）／攻撃が敵に当たった時 |
| `enemyAttackSe` / `playerDamagedSe` | 敵が攻撃した時／自機がダメージを受けた時 |
| `hpLowSe` | 自機の HP が `GameConfig.lowHpRatio`（初期値 3 割）以下に下がった時（下がった瞬間に 1 回） |
| `enemyDefeatedSe` | 敵を倒した時 |
| `clearSe` / `gameOverSe` | バトルのクリア／ゲームオーバーが決まった時（リザルトへ移る直前） |
| `scoreGainSe` | スコアアタックでスコアが入った時 |
| `turnsLowSe` | スコアアタックで残りが `GameConfig.fewTurnsWarning`（初期値 3）本以下になった時（その線ごと） |
| `scoreFinishSe` | スコアアタックで最後の線を引き終えた時 |
| `newRecordSe` | リザルトでハイスコアを更新した時 |

### SE 18 種 — `Assets/Audio/SE/`

どれも BGM と同じ NES 風の音源（矩形波・4bit 三角波・LFSR ノイズ）で合成したオリジナルです（44.1kHz / 16bit / モノラル）。ファイル名はスロット名と同じです（`lineClearSe` → `SE_LineClear.wav`）。

| スロット | 音 |
| --- | --- |
| `buttonSe` / `lineStartSe` | 短い 2 音の「ピッ」／刀の鯉口を切る「チャッ」 |
| `pauseSe` / `resumeSe` | 下がる 3 音／上がる 3 音 |
| `lineClearSe` / `chainSe` | 斬る「シュッ」＋「キン」／きらっとした速いアルペジオ |
| `playerAttackSe` / `enemyHitSe` | 高い所から落ちる「ピュン」／低い「ボコッ」 |
| `enemyAttackSe` / `playerDamagedSe` | 揺れてせり上がる「ヒュ〜ドロ」／低く割れた「ガガッ」 |
| `enemyDefeatedSe` / `hpLowSe` | 下りてから震えて消える「シュワ〜ン」／警告の「ピピッ・ピピッ」 |
| `clearSe` / `gameOverSe` | A メジャーのファンファーレ／ロ短調で下りて沈む |
| `scoreGainSe` / `turnsLowSe` | 鈴のような「チャリッ」／拍子木の「カッ・カン」 |
| `scoreFinishSe` / `newRecordSe` | 太鼓と A の和音「ドン・ドドン」／高い音域を駆け上がるきらめき（同時に鳴るので音域と調をそろえてある） |

- 作り直すには `python3 Tools/make_se.py`（numpy・scipy）。`--preview フォルダ` で、番号＋日本語名の試聴用の WAV と全部を並べた 1 本を作ります。音の大きさは `TABLE` の「100ms 窓の最大ラウドネス」と「ピークの上限」で決めます（Unity がモノラルの音を左右それぞれ 0.707 倍で出すことを見込んだ値）。
- `python3 Tools/check_se.py [画像.png]` で、長さ・ピーク・頭と末尾・BGM に対する抜け・同時に鳴った時のピークを測ります。よく鳴る 7 音は BGM（-16 LUFS）と同じか少し下にそろえ、起こりうる重なりを BGM 80 / SE 80 でどの位置に重ねても 1.0（クリップ）を超えません。
- 読み込みは Decompress On Load・PCM（短いので圧縮しない）。差し替える時も同じ設定にしてください。

## バトルの流れ

1. 自分の手番：線を 1 本引く → 消える → 上のブロックが落下し、上から補充（盤面は常に満タン）→ 縦か横に同色 3 つ以上並んだら消える（L 字・T 字などつながった同色はまとめて）→ 止まるまで繰り返す。
2. 自機が敵を攻撃する演出。ダメージ = （線で消した数 ＋ 連鎖で消した数）× 連鎖倍率。
3. 敵の手番：「あと○」が 1 減り、0 になったら攻撃して数字が元に戻る。
4. 敵 6 体（ちょうちん → しずく → ひとだま → かべくん → おに → うらおに）を倒すとクリア、自機 HP が 0 で負け。自機 HP は敵が変わっても回復しません。

### 敵 6 体 — `GameConfig.asset` の `enemies`（強さ）と `Skin.asset` の `enemies`（画像）

![敵 6 体（横：登場順、縦：待機・攻撃・被弾・撃破）](Docs/screenshots/enemies/contact_sheet.png)

| 順 | 名前 | HP | 攻撃力 | 攻撃間隔 | 画像（`Assets/Art/Enemies/`） |
| --- | --- | --- | --- | --- | --- |
| 1 | ちょうちん | 20 | 3 | 3 | `chochin/` 80x80 |
| 2 | しずく | 25 | 4 | 3 | `shizuku/` 80x80 |
| 3 | ひとだま | 32 | 5 | 3 | `hitodama/` 80x80 |
| 4 | かべくん | 42 | 6 | 3 | `kabekun/` 120x120 |
| 5 | おに | 55 | 7 | 3 | `oni/` 120x120 |
| 6 | うらおに（ボス） | 80 | 9 | 3 | `uraoni/` 120x120 |

- 2 つの一覧は**同じ番号どうし**が組です。順番を変える・増やす・減らす時は両方を同じように変えてください。一番下の敵がボス（倒すとクリア）です。体数を変えたら `Tutorial.asset` の「敵6体を倒すと」の文も書き換えてください。
- 画像は待機 `idle` / 攻撃 `attack` / 被弾 `damaged` / 撃破 `defeated` の 4 ポーズ。4 枚とも同じ大きさのキャンバスで描きます（今の絵は 64x64 ＋ 余白 8px、96x96 ＋ 余白 12px）。空のポーズは待機を使います。
- 表示は `Skin.asset` の `enemyPixelScale`（初期値 3 倍＝自機と同じドットの大きさ）。360x360 に収まらない時は、収まる整数倍まで下げます（等倍でも収まらない画像は比率を保って縮めます）。
- 強さは、かんたん・ふつうは子どもや初めての人が適当に線を引いてもだいたいクリアできる「ちょっと簡単すぎる」くらいに合わせています。**むずかしい**は 6 色で、敵の HP を ×1.6・攻撃力を ×2（`GameConfig` の `hardEnemyHpRate` / `hardEnemyAttackRate`。四捨五入）にした「少しむずかしめ」です：適当に線を引くと半分くらいはボスのうらおにで負けますが、考えて線を引けばほぼ勝てます。
- `python3 Tools/balance_sim.py`（.NET SDK）で、ルールのコード（`Assets/Scripts/Core`）と `GameConfig.asset` の数値のまま自動で遊ばせて測れます（難易度ごとに 1000 戦、上手な遊び方は 200 戦。自機 HP 100）：

| 遊び方 | かんたん（4 色） | ふつう（5 色） | むずかしい（6 色・敵 HP ×1.6・攻撃力 ×2） |
| --- | --- | --- | --- |
| 盤面を見ずに端から端へ適当に線を引く | 勝率 100%・14.5 本・残り HP 91 | 勝率 100%・18.9 本・残り HP 83 | 勝率 55.1%・30.2 本・残り HP 18（負けは全部うらおに） |
| 盤面を見ずに 0.5〜3 マスの短い線を引く | 勝率 100%・26.8 本・残り HP 66 | 勝率 97.4%・39.2 本・残り HP 39 | 勝率 0%（かべくん 39%・おに 58% で負け） |
| 端から端への線を 20 本考えて一番ダメージが大きい線を引く | 9.3 本・残り HP 99 | 11.7 本・残り HP 96 | 勝率 100%・19.8 本・残り HP 62 |

| むずかしいの敵 | ちょうちん | しずく | ひとだま | かべくん | おに | うらおに |
| --- | --- | --- | --- | --- | --- | --- |
| HP / 攻撃力（攻撃間隔は 3 のまま） | 32 / 6 | 40 / 8 | 51 / 10 | 67 / 12 | 88 / 14 | 128 / 18 |

| 敵を倒すまでの本数（端から端へ適当に） | ちょうちん | しずく | ひとだま | かべくん | おに | うらおに |
| --- | --- | --- | --- | --- | --- | --- |
| かんたん | 1.7 | 1.9 | 2.2 | 2.4 | 2.8 | 3.6 |
| ふつう | 1.9 | 2.3 | 2.6 | 3.1 | 3.8 | 5.1 |
| むずかしい | 3.0 | 3.5 | 4.3 | 5.5 | 6.9 | 8.5 |
| むずかしい（上手な遊び方） | 1.9 | 2.3 | 2.7 | 3.3 | 4.1 | 5.6 |

- 端から端へ適当に引いた時、連鎖が 1 回も起きない線は かんたん 29%・ふつう 42%・むずかしい 53%、1 本あたりの連鎖数の平均は 1.73・1.02・0.68（一番長かったのは 19 連鎖・13 連鎖・7 連鎖）。スコアアタック 20 本のスコアの平均は かんたん 742・ふつう 395・むずかしい 294（上手な遊び方なら 1537・731・519）。スコアアタックは敵が出ないので、むずかしいでも色数だけが違います。

### 仕様に書かれていない所の解釈（違っていたら教えてください）

| 項目 | この試作での扱い |
| --- | --- |
| 連鎖の数え方 | 「落下後に同色 3 つ以上がそろって消えた回数」を連鎖数とする。線で消しただけ（0 連鎖）と 1 連鎖は ×1.0、2 連鎖 ×1.5、3 連鎖 ×2.0 … |
| 同時に複数の組がそろった | 同じ回に消えたものは 1 連鎖として数える |
| ダメージの端数 | 切り捨て（例：7 個 × 1.5 = 10） |
| 線の帯の形 | 始点〜終点の線分の両側に 1/6 マスずつ広げた長方形（端は平ら）。マスと**面積をもって**重なれば消える（辺や角に触れているだけでは消えない）。45° の線がマスの角を通ると、角の両隣のマスにも帯がかかる |
| 押してすぐ離した | 始点と終点の距離が 0.1 マス以下なら「押してすぐ」とみなす（`GameConfig` で変更可） |
| 敵を倒したターン | 敵の手番は無し。次の敵が「あと（その敵の間隔）」で出てくる |
| 初期盤面と補充 | 初期盤面は 3 つ並ばないように色を選ぶ。補充ブロックは各マス全色から同じ確率でランダムに選び、3 つ並ぶのも避けない（仕様の仮決め「補充で 3 つ並んだ状態は作らない」から変更）。補充で並んだブロックも、落ちてきた既存ブロック同士の並びと同じく連鎖として消える |
| ハイスコアの初回 | 記録が無い時は、どのスコアでも「ハイスコア更新」 |
| ハイスコアの同点 | 更新しない（上回った時だけ更新） |
| チュートリアル中 | スコアは記録しない。バトルのチュートリアルで勝ち負けが決まってもリザルトへは行かない |

## 調整できる数値 — `Assets/Settings/GameConfig.asset`

Inspector で編集するとそのまま反映されます（コードの変更は不要）。

| 項目 | 初期値 | 内容 |
| --- | --- | --- |
| `playerMaxHp` | 100 | 自機の HP |
| `enemies[0..5]` | ちょうちん 20/3/3、しずく 25/4/3、ひとだま 32/5/3、かべくん 42/6/3、おに 55/7/3、うらおに 80/9/3 | 出現順に 名前・HP・攻撃力・攻撃間隔（ターン） |
| `lineThickness` | 0.3333 | 線の太さ（マス単位） |
| `tapThreshold` | 0.1 | 「押してすぐ離した」とみなす距離（マス単位） |
| `chainBaseMultiplier` / `chainStepMultiplier` | 1.0 / 0.5 | 連鎖倍率（1 連鎖の倍率 / 1 連鎖ごとの加算） |
| `easyColorCount` / `normalColorCount` / `hardColorCount` | 4 / 5 / 6 | 難易度ごとの色数（赤・青・黄・緑・紫・水色の先頭から使う） |
| `hardEnemyHpRate` / `hardEnemyAttackRate` | 1.6 / 2 | むずかしいのバトルだけ、`enemies` の HP・攻撃力に掛ける倍率（四捨五入。HP は 1 以上）。かんたん・ふつうは `enemies` のまま |
| `clearTime` ほか | 0.25 秒など | 演出の時間 |
| `randomSeed` | 0 | 0 なら毎回ちがう盤面。0 以外にすると毎回同じ盤面 |
| `scoreAttackTurns` | 20 | スコアアタックで引ける線の本数 |
| `fewTurnsWarning` | 3 | スコアアタックで「残りわずか」の SE を鳴らす本数（0 で鳴らさない） |
| `finaleBgmTurns` | 5 | スコアアタックで BGM を `scoreAttackFinaleBgm` に切り替える残りの本数（0 で切り替えない） |
| `lowHpRatio` | 0.3 | 自機の HP がこの割合以下に下がったら SE を鳴らす（0 で鳴らさない） |
| `defaultBgmVolume` / `defaultSeVolume` | 0.8 / 0.8 | 設定画面の音量の初期値（まだ一度も変えていない時） |

## 素材の差し替え手順 — `Assets/Settings/Skin.asset`

見た目の画像（Sprite）の参照は **すべて `Skin.asset` 1 か所** に集まっています。今入っているのはブロック 6 色（`Assets/Art/Blocks/`）・自機のキャラ 2 人（`Assets/Art/Characters/`）・敵 6 体（`Assets/Art/Enemies/`）・カーソル（`Assets/Art/Cursor/`）・UI（`Assets/Art/UI/`）・背景（`Assets/Art/Backgrounds/`）・タイトルロゴ（`Assets/Art/UI/Logo/`）で、空のスロットはありません。

1. 作った PNG を **`Assets/Art/` の下**（サブフォルダでもよい。例：`Assets/Art/Blocks/`）に置く。
2. 読み込みの設定は**自動でドット絵向けになります**（下の「Art/ の画像の自動設定」）。`Assets/Art/` の外に置いた時だけ、Inspector で Texture Type を `Sprite (2D and UI)`、Sprite Mode を Single にして Apply。
3. `Assets/Settings/Skin.asset` を選び、入れたいスロットに PNG をドラッグする。
4. Play すると、その画像で表示される。

### Art/ の画像の自動設定（ドット絵向け）

![ブロック 6 色（左から 赤・青・黄・緑・紫・水色・赤）](Docs/screenshots/score_attack_block_skin.png)

`Assets/Art/` の下に**新しく置いた PNG**（.meta がまだ無い物）には、読み込む時に次の設定が自動でかかります（`Assets/Scripts/Editor/PixelArtImporter.cs`）。

| 項目 | 値 |
| --- | --- |
| Texture Type / Sprite Mode | Sprite (2D and UI) / Single |
| Filter Mode | Point (no filter)（拡大してもドットがにじまない） |
| Compression | None（色が変わらない） |
| Generate Mip Maps | OFF |
| Alpha Is Transparency | ON（透明部分はそのまま透明） |
| Mesh Type | Full Rect |

- 一度読み込んだ後に Inspector で変えた設定は、そのまま残ります（自動で上書きしません）。
- 自動設定を入れる前から置いてあった画像や、設定を戻したい画像は、メニュー **LineBattle → Art の画像にドット絵の設定をかける** で、`Assets/Art/` の下の PNG のうち上の設定になっていない物にまとめてかけ直せます（Console に変えたファイルが出ます）。
- 画像そのもの（ピクセル・大きさ）は変えません。ブロックは 256x256 の絵を 128x128 のマスに縮めて表示しています（32x32 のドット絵を 8 倍で書き出した物なので、1920x1080 の画面では 1 ドット = 4 px でそろって表示されます。1280x720 など倍率が割り切れない画面では、にじみはしませんが 1 ドットの幅が 1 px ほど不ぞろいになることがあります）。
- .meta を git から取り込んだ時など、エディタに「ファイルが外で変わった」旨の確認（Reload）が出たら **Reload** を選んでください。

### UI のドット絵 — `Assets/Art/UI/`

![UI の素材一覧](Docs/screenshots/ui/contact_sheet.png)

- **1 ドット = 画面の 4px**（1920x1080）。縁は墨色、地は生成り（ボタン・吹き出し）か藍（パネル・札）で、明るい背景でも暗い背景でも見えるように縁取りを付けています。アルファは 0 か 255 だけ（にじみなし）。
- 4px でない物：

| 画像 | 1 ドット | 理由 |
| --- | --- | --- |
| ボタンの文字 | 3px（48px の字） | 4px だと一番長い「スコアアタック」が 400px に入らない（枠は 4px） |
| `Board/board_frame` | 2px | マスの間隔 134px・間 6px が 4 で割り切れない |
| `Hud/hp_bar_frame` | 2px | 見える縁が 4px しかなく、墨と金の 2 本を入れるため |
| `Controls/scrollbar_○○` | 3px | 幅 30px が 4 で割り切れない |
| `Cursor/` | 2〜7px（設定の倍率） | 今までのカーソルと同じ |
| `Panels/tutorial_bubble(_tail)` | 画像は 1px | ゲームが 4 倍にして出す |

- 高さ 90px のボタンと 150px の「ハイスコア更新」は、4 で割り切れない分だけ上下に 1px の透明の余白があります。
- 伸び縮みする画像は **9 スライス**です（Sprite Editor で Border を付けた画像は自動で 9 スライス、付けない画像はそのまま伸ばします）：`buttonNormal` / `buttonPressed`、`hpBarFrame`、スライダーの溝と中身、スクロールバー、吹き出し。HP バーの中身・線は横にどこでも同じ絵なので、そのまま伸ばします。
- `resultPanel` は、下の 60px を透明にして「リトライ」ボタンと重ならないようにしています。
- クレジットの文章は、`creditsPanel` が入っている時はパネルの縁から 56px 内側に出します。
- 文字入りのボタンの文言は、ゲーム内のボタン名と同じです（文言を変える時は画像も描き直す。個別の画像を外すと `buttonNormal` ＋文字になります）。
- 描いたスクリプト（Python / Pillow）は `~/Desktop/UI素材/scripts/` にあります（`make_ui.py` で全部描き、`install.py` でこのフォルダに入れる）。

**ドットフォント**：`Assets/Art/UI/Font/DotGothic16-Regular.ttf`（[DotGothic16](https://github.com/google/fonts/tree/main/ofl/dotgothic16)、SIL Open Font License 1.1。`OFL.txt` を同梱）。1 文字 16 ドットなので、`Skin.asset` の `fontDotSize`（16）の倍数に文字の大きさを丸めて表示します（40 → 48、36 → 32 など。`fontDotSize` を 0 にするか `font` を空にすると元の大きさ）。読み込みは Hinted Raster（にじまない）です。白い文字には `fontOutlineColor`（墨色）で 1 ドットの縁を付けています（背景が明るくても読めるように。透明にすると付けない）。ボタン・吹き出しの黒い文字とクレジットの文章には付きません。

**アプリアイコン**：`Assets/Art/UI/Icon/app_icon.png`（1024x1024、1 ドット = 16px）。Project Settings → Player の Default Icon に設定しています。

| ボタン | 一時停止 | バトル |
| --- | --- | --- |
| ![](Docs/screenshots/ui/difficulty_score_attack.png) | ![](Docs/screenshots/ui/pause.png) | ![](Docs/screenshots/ui/battle_effects.png) |
| **クレジット（長い文章）** | **ゲームオーバー** | **ハイスコア更新** |
| ![](Docs/screenshots/ui/credits_long_middle.png) | ![](Docs/screenshots/ui/result_game_over.png) | ![](Docs/screenshots/ui/result_new_record.png) |

### 背景のドット絵 — `Assets/Art/Backgrounds/`

![背景 9 枚](Docs/screenshots/backgrounds/contact_sheet.png)

| スロット | 画像 | 絵 |
| --- | --- | --- |
| `titleBackground` | `title_background.png` | 夜空と月、遠い山なみ（月はロゴ・パネルにかからない右上） |
| `puzzleBackground` | `puzzle_background.png` | 道場の板壁。左端の柱が左のゾーンとの境目 |
| `scoreZoneBackground` / `battleBackground` | `score_zone_background.png` / `battle_background.png` | 夜の竹／夜の山なみ（足元の高さは同じ） |
| `characterSelectBackground` | `character_select_background.png` | 左右に開いた障子 |
| `tutorialConfirmBackground` | `tutorial_confirm_background.png` | 道場の柱と床 |
| `creditsBackground` | `credits_background.png` | 夜空と霞 |
| `settingsBackground` | `settings_background.png` | 足元だけ青海波 |
| `pauseBackground` | `pause_background.png` | 大きな円 1 つ（一時停止中は盤面を隠すので不透明） |

- **1 ドット = 画面の 4px**（UI と同じ）、1 枚 3〜6 色の藍と木の色。文字の後ろは平らで、白い文字とのコントラスト比は 4.5 以上です。
- 16:9 でない画面で余る所には、画像の端の 1 列の色がそのまま外へ伸びます（`UIFactory.CreateBackground`。画像の Wrap Mode が Clamp の時）。端の近くには細かい物を置かないときれいに伸びます。
- `python3 Tools/make_backgrounds.py`（Pillow）で作り直せます（何度作っても同じ画像）。`python3 Tools/check_backgrounds.py`（Pillow・numpy）で、大きさ・ドットの大きさ・色数・割り当て・コントラスト比を測ります。

### タイトルロゴ — `Assets/Art/UI/Logo/`

![タイトル](Docs/screenshots/title.png)

- `title_logo.png`（1200x400、透過）。**1 ドット = 画面の 4px**（UI・背景と同じ）で、300x100 のドットで描いています。アルファは 0 か 255 だけ、色は 8 色（墨の縁・影、「一閃」の生成りと金、「パズル」の朱 2 色、斬撃の白と水色）。
- 文字はフォントを貼らずに線で描き起こしています。「一閃」を斬撃の光が斜めに走り、線より上の側が少しずれます。1280x720 の画面でも 1 ドット = 2.7px で、縁取りで読めます。
- タイトルでは中心 (960, 760) に等倍で出ます。背景の右上の月とは 168px 離れています（16:9 でない画面でも、1920x1080 の枠ごと縮むので同じ）。
- `python3 Tools/make_title_logo.py`（Pillow）で作り直せます（何度作っても同じ画像）。`--preview 確認画像.png` で、タイトルの背景に重ねた等倍・1280x720・拡大を並べた 1 枚も書き出します。`python3 Tools/check_title_logo.py`（Pillow・numpy）で、大きさ・ドットの大きさ・アルファ・色数・割り当て・月との間を測ります。

### スロットが空のときの表示

今は空のスロットはありません。画像を外した時は次の表示になります。

| 部分 | スロットが空のとき |
| --- | --- |
| 背景（タイトル・難易度選択・キャラ選択・リザルト・確認・クレジット・設定／バトルゾーン／スコアアタックの左ゾーン／パズルゾーン）・盤面の枠・パネル | 何も描かない（カメラの背景は Unity の既定のまま） |
| タイトルロゴ | 何も描かない |
| ボタン | Unity 標準 UI のボタン（文字はボタン名） |
| リザルト文字 | Unity 標準の Text で「CLEAR」「GAME OVER」、スコアアタックは「スコア ○」「ハイスコア更新」／「ハイスコア ○」 |
| 設定のスライダー・トグル、クレジットのスクロールバー | Unity 標準 UI（GameObject → UI → Slider / Toggle / Scroll View）の見た目。Scroll View 標準の薄い白の下地は描かない |
| マウスカーソル | 同梱の刀・矢印（`cursorStyles`）。`cursorStyles` の画像を外すと OS のカーソル |
| 一時停止の背景・パネル、リザルトのパネル、難易度選択のハイスコアの札 | 何も描かない（文字とボタンだけ） |
| ブロック | 6 色の単色の四角（色の区別がルールなので）。今は 6 色とも絵が入っています |
| 自機・敵 | 白い四角（位置がわかるだけ。状態による変化なし）。自機・敵は今はすべて絵が入っています。スコアアタックの左のゾーン・キャラ選択・リザルトでは、空のキャラは描かない |
| HP バー | 枠は描かず、中身を灰色の単色で伸び縮み＋数値 |
| 「あと○」の札 | 札は描かず、数字の文字だけ |
| 消去予告 / 線 | 薄い黄色の単色の四角 / 黒の単色の帯 |
| 消える瞬間・攻撃の弾・ヒットのエフェクト | 何も描かない（動きと時間はそのまま）。斬る演出の太刀筋・火花は `SlashEffect.asset` 側（上の「斬る演出」） |
| 文字（敵の名前・連鎖数・ダメージなど） | Unity 標準の Text（OS の標準フォント） |

### スロット一覧

| スロット | 目安サイズ | 備考 |
| --- | --- | --- |
| `blocks[0..5]` | 128x128（今の絵は 256x256） | 赤・青・黄・緑・紫・水色の順。入っているのは `Assets/Art/Blocks/` の `Red_Block` / `Blue_Block` / `Yellow_Block` / `Green_Block` / `Paple_Block`（紫）/ `Water_Block`（水色） |
| `characters[]`（`displayName` / `idle` / `attack` / `damaged` / `clear` / `gameOver` / `ball`） | 112x96 | 自機のキャラの一覧（上の「キャラ選択」）。以前の `player` の 3 スロットはここに移した |
| `enemies[0..5].idle / attack / damaged / defeated`、`enemyPixelScale` | 80x80 / 120x120 | ちょうちん・しずく・ひとだま・かべくん・おに・うらおにの順（上の「敵 6 体」） |
| `battleBackground` | 480x1080 | 左のバトルゾーン |
| `puzzleBackground` / `boardFrame` | 1440x1080 / 940x940 | パズルゾーン背景 / 7x7 の枠 |
| `titleBackground` | 1920x1080 | タイトル・難易度選択・リザルトの背景 |
| `scoreZoneBackground` | 480x1080 | スコアアタックの左のゾーン |
| `characterSelectBackground` / `tutorialConfirmBackground` / `creditsBackground` / `settingsBackground` | 1920x1080 | キャラ選択・確認・クレジット・設定の背景 |
| `tutorialConfirmPanel` / `creditsPanel` | 1200x600 / 1400x700 | 確認の文字とボタンの後ろ／クレジットの文章の後ろ |
| `tutorialBubble` / `tutorialBubbleTail` | 12x12 / 6x9 など（1 ドット = 4px） | チュートリアルの吹き出しの枠（9 スライス）／しっぽ。空ならコードで描いたドット調（上の「チュートリアル」）。以前の `tutorialMessagePanel`（盤面の上の帯）は無くなりました |
| `hpBarFrame` / `hpBarFillPlayer` / `hpBarFillEnemy` | 400x40 | 中身は横に伸び縮みする。枠はチュートリアルで 220x40 でも使う（Border を付けると 9 スライス） |
| `countPlate` | 160x64 | 「あと○」の札（数字は文字で表示） |
| `previewFrame` | 128x128 | 消えるマスに重ねる予告枠 |
| `line` | 64x32 | 引いている線（横に伸ばす） |
| `clearEffect` / `attackProjectile` / `attackHit` | 256x256 / 80x80 / 256x256 | 消える瞬間（128px で出て広がる）／攻撃の弾（80px で出る）／ヒット（256px の 0.6〜1.2 倍） |
| `buttonNormal` / `buttonPressed` | 400x120 | 全ボタン共通。入れるとその画像に文字（ボタン名）を重ねる。`pressed` は押下時 |
| `startButton` 〜 `titleButton`、`characterDecideButton`（キャラ選択の「決定」）、`scoreAttackButton` / `battleButton` / `creditsButton` / `settingsButton` / `backButton` / `tutorialYesButton` / `tutorialNoButton` | 400x120（タイトルの 4 つは 400x100） | ボタン個別の画像。`normal` を入れると**文字なしで**その画像だけを表示。`pressed` は押下時（`startButton` は今は使っていません） |
| `tutorialNextButton` / `tutorialStartButton` / `tutorialSkipButton` | 220x90 | チュートリアルの「次へ」／最後のステップの「はじめる」（空なら「次へ」の画像のまま）／「スキップ」 |
| `sliderBackground` / `sliderFill` / `sliderHandle`、`toggleBackground` / `toggleCheckmark`、`scrollbarBackground` / `scrollbarHandle` | 600x40 ほか | 設定のスライダー・トグル、クレジットのスクロールバー。空なら Unity 標準 |
| `titleLogo` | 1200x400 | タイトルのロゴ（入っているのは `Assets/Art/UI/Logo/title_logo.png`） |
| `resultClear` / `resultGameOver` | 1000x300 | 入れると「CLEAR」「GAME OVER」の文字の代わりに表示 |
| `resultNewRecord` | 1000x150 | 入れると「ハイスコア更新」の文字の代わりに表示 |
| `cursorStyles[]`（`fill` / `outline` / `fillPressed` / `outlinePressed` / `hotspot` / `size`）、`cursorScalesWithScreen` | 16x16〜64x64 など | ゲーム内カーソルの種類（上の「ゲーム内カーソル」）。設定が ON の時だけ使う。初期値は同梱の刀・矢印 |
| `cursorColorSwatch` / `cursorColorCheckmark` | 56x56 | 設定画面の「カーソルの色」の色見本／選んでいる印。空なら Unity 標準（Background / Checkmark） |
| `pauseButton` | 220x90 | プレイ中の右上の「ポーズ」 |
| `pauseBackground` / `pausePanel` | 1920x1080 / 700x760 | 一時停止中の背景／ボタンの後ろ |
| `pauseResumeButton` / `pauseRetryButton` / `pauseSettingsButton` / `pauseTitleButton` | 400x120 | 一時停止の「再開」「リトライ」「設定」「タイトルへ」 |
| `resultPanel` | 1200x560 | リザルトの文字（スコア・最大連鎖など）の後ろ |
| `highScorePlate` | 360x80 | 難易度選択のハイスコア表示の後ろ（1 行ごと） |
| `font` / `fontDotSize` | — | 空なら OS の標準フォント（ヒラギノ／游ゴシック等）。`fontDotSize` はドットフォントの 1 文字のドット数（上の「ドットフォント」） |

音源は `Assets/Settings/Sound.asset` に同じ手順で AudioClip をドラッグします。

設定アセットやシーンを消してしまった場合は、メニュー **LineBattle → 設定アセットとシーンを作成（足りない物だけ）** で作り直せます（既にあるファイルは上書きしません。作り直した `Skin.asset` / `Sound.asset` は空（カーソルの種類は名前と大きさだけで画像は空）、`Credits.asset` / `Tutorial.asset` は初期の文章です）。

## フォルダ構成

```
Assets/
  Scripts/Core/     ルール（純C#・Unity 非依存）：盤面、線の判定、落下・補充、連鎖、ダメージ、バトル、
                    スコアアタック・ハイスコアの判定、チュートリアルの盤面と進み具合
  Scripts/Game/     画面と演出（MonoBehaviour / uGUI）。PuzzleScreen（盤面の表示と入力）を BattleScreen と
                    ScoreAttackScreen が使う。設定・ハイスコアの保存（SaveData）、音（SoundPlayer）、カーソル（GameCursor）、
                    GameConfig・SkinConfig・SoundConfig・CreditsConfig・TutorialConfig の定義
  Scripts/Common/   サークル共通の GameQuitHandler（終了。配布されたままの中身）と、ゲーム側から呼ぶための asmdef
  Scripts/Editor/   設定アセット・シーンを作るエディタ用スクリプト、ビルド（BuildScript）、Art/ の画像のドット絵向け読み込み設定（PixelArtImporter）
  Settings/         GameConfig.asset（数値）、Skin.asset（画像）、Sound.asset（音）、Credits.asset（クレジットの文章）、
                    Tutorial.asset（チュートリアルの案内文）
  Art/Blocks/       ブロック 6 色の画像（Skin.asset の blocks）
  Art/Characters/   自機のキャラの画像（キャラごとのフォルダに 5 ポーズ＋ボール。Skin.asset の characters）
  Art/Enemies/      敵の画像（敵ごとのフォルダに 4 ポーズ。Skin.asset の enemies）
  Art/Cursor/       ゲーム内カーソルの画像（刀・矢印の塗り／縁取り）
  Art/Backgrounds/  背景のドット絵 9 枚（Skin.asset の ○○Background。Tools/make_backgrounds.py で描く）
  Art/UI/           UI のドット絵（タイトルロゴ・盤面・HP バー・パネル・ボタン・スライダーなど・リザルトの文字・押している間のカーソル・アプリアイコン）とドットフォント
  Audio/BGM/        BGM 6 曲（Sound.asset の BGM。リザルトの 3 曲は Tools/make_result_bgm.py で合成）
  Audio/SE/         SE 18 種（Sound.asset の SE。Tools/make_se.py で合成）
  Resources/        SlashEffect.asset（斬る演出の画像スロット・時間・ドットの大きさ）
  Splash/           起動時のロゴ（ソフトメディア研究会）
  Scenes/Main.unity 起動シーン（カメラと GameRoot だけ。画面はコードで組み立てる）
  Tests/EditMode/   ルールのテスト
  Tests/PlayMode/   画面を動かすテスト（線を引く操作の模擬、遷移、Esc、チュートリアル、ハイスコア、設定の保存、BGM の切り替え、SE、スクリーンショット）
Tools/
  make_se.py        SE 18 種を合成するスクリプト（check_se.py は長さ・音量・同時発音などの測定）
  make_backgrounds.py  背景 9 枚を描くスクリプト（check_backgrounds.py は大きさ・色数・コントラスト比などの測定）
  make_title_logo.py  タイトルロゴを描くスクリプト（check_title_logo.py はドットの大きさ・色数・透過・月との間などの測定）
  make_result_bgm.py  リザルトの BGM 3 曲を合成するスクリプト（check_result_bgm.py は長さ・継ぎ目・音量などの測定）
  balance_sim.py    敵の強さの測定（Core のコードで自動で遊ばせて勝率・本数・連鎖数を出す。balance_sim/Program.cs が本体）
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

解像度違いのキャプチャ（1280x720・1920x1080・2560x1440・1600x1200・2560x1080）は `Docs/screenshots/resolutions/` に保存されます（16:9 の枠が画面に収まり、はみ出さないこともテストで確かめています）。

PlayMode テストは PlayerPrefs の代わりにメモリ上の保存先を使うので、遊んで保存したハイスコアや設定は消えません（EditMode の PlayerPrefs のテストは専用のキーを使い、最後に消します）。PlayMode テストの間は音をスピーカーに出しません（`AudioListener.volume` を 0 にする）。
エディタでこのプロジェクトを開いたままコマンドラインで実行するとロックで失敗するので、その時はエディタの Test Runner を使うか、フォルダをコピーして実行してください。

## ビルド（Windows / Mac）

メニュー **LineBattle → ビルド → Windows (x64) / Mac / Windows と Mac**。成果物はプロジェクト直下の **`Build/`**（git には入れません）。

```sh
"$UNITY" -batchmode -quit -projectPath . -buildTarget Win64 -executeMethod LineBattle.EditorTools.BuildScript.BuildWindows   # Build/Windows/LineBattlePuzzle.exe
"$UNITY" -batchmode -quit -projectPath . -buildTarget OSXUniversal -executeMethod LineBattle.EditorTools.BuildScript.BuildMac   # Build/Mac/LineBattlePuzzle.app
```

- シーンは `Assets/Scenes/Main.unity` だけ。製品名（ウィンドウ・メニューバー・Dock に出る名前）は **一閃パズル**、会社名は `LineBattlePuzzle` のままです。書き出すファイル名は英数字の `LineBattlePuzzle.exe` / `LineBattlePuzzle.app` のままにしています（zip で配る時などに日本語のファイル名が化けないように）。
- 保存データ（ハイスコア・設定。PlayerPrefs）の置き場所：Mac のビルドはバンドル ID（`com.LineBattlePuzzle.LineBattlePuzzle` に固定）で決まるので、製品名を変える前の物がそのまま読めます。Windows のビルドはレジストリの `HKCU\Software\LineBattlePuzzle\一閃パズル` になり、製品名を変える前の `…\LineBattlePuzzle\LineBattlePuzzle` の値は引き継ぎません。エディタは `~/Library/Preferences/unity.LineBattlePuzzle.一閃パズル.plist`（Mac）です。
- 起動時に Unity とソフトメディア研究会のロゴが出ます。起動はフルスクリーン（設定で切り替え）。タイトル画面で Esc を押すと終了します。
- 起動確認用に、引数 `-lbp-smoke` を付けて起動すると、タイトル → スコアアタックで 1 本引く → 一時停止 → 再開 → タイトル と自動で進めて終了します（ふだんの起動には影響しません）。
  例：`Build/Mac/LineBattlePuzzle.app/Contents/MacOS/一閃パズル -batchmode -nographics -lbp-smoke -logFile smoke.log`

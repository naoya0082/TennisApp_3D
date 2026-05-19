# TennisApp 3D — v2 Design Document

**Special Moves & Retention Enhancement**

- Branch: `feature/special-moves-v2`
- Status: Draft (実装前)
- Target experience: 初代マリオテニス × テニスの王子様（ツイストサーブ / ブーメランスネイク）
- Constraint: **バックエンド不可。`PlayerPrefs` のみで完結。**

---

## 0. 背景と目的

### 現状の要約
- 操作はスワイプ + 振動するパワーバー。ショット種別は実質「通常打 / パワーサーブ」の2種のみ。
- モードは `Game scene`（ラリー）と `Bonus.unity`（的当て）の2系統。
- 進行は `PlayerPrefs` 上の `Match` / `Tournament` / `Diamonds` / `Bonus max` / `Player` / `Unlocked{i}` / `Audio` / `Haptic`。
- ファイヤーボール（`PowerupBall` → `Ball.Flames()`）が唯一の「ハデ要素」。

### 課題
- ショットがほぼ単調で、上達カーブが浅い。
- セッション間に戻る理由（デイリー / 連続ログイン / コレクション）が無い。
- キャラクターの個性が見た目だけで、ゲームプレイに差が出ない。

### 目標体験
- 「ためる → 出す → 決まる」の必殺技ループ。
- キャラ毎にシグネチャームーブがあり、装備＝戦略選択になる。
- 1日1回必ず触りたくなるデイリー導線。
- バックエンド無しで成立（`PlayerPrefs` + 日付シードで擬似的に「全員同じ問題」を実現）。

---

## 1. 現状アーキテクチャ要約（実装時の前提）

### 入力フロー
- 開始: [Player.cs:252](Assets/Tennis%20Mobile/Scripts/Player.cs) `Input.GetMouseButtonDown(0)` → `startPos = currentPos`, `startTime = Time.time`。
- 継続中: `Vector3.Distance(startPos, currentPos) > dragDistance` で [Player.cs:306 `Hit()`](Assets/Tennis%20Mobile/Scripts/Player.cs) を呼ぶ。
- タイムアウト: `Time.time - startTime > maxDragTime` で `ResetShot()`。
- 方向決定: [Player.cs:342](Assets/Tennis%20Mobile/Scripts/Player.cs) `float difference = currentPos.x - startPos.x;` の **横成分のみ** で行き先 `xPos` を決定。
- サーブ威力: `indicatorFill.fillAmount` を `lastFillAmount` に保存し [Player.cs:388](Assets/Tennis%20Mobile/Scripts/Player.cs) で `barForce = force * 0.8f + (force * lastFillAmount * 0.3f)` に反映。

### ボール物理
- [Ball.cs](Assets/Tennis%20Mobile/Scripts/Ball.cs) は `Rigidbody` を持ち、`Player.Hit()` / `Opponent.HitBall()` が `rb.velocity = direction * force + Vector3.up * upForce` で初速を与えるのみ。**飛行中の曲げ・回転は存在しない**。
- 着地時 [Ball.cs:44 `OnCollisionEnter`](Assets/Tennis%20Mobile/Scripts/Ball.cs) でアウト判定。`flames.activeSelf` ならファイヤーボール処理。

### スコア / 試合進行
- [GameManager.cs:164 `CourtTriggered`](Assets/Tennis%20Mobile/Scripts/GameManager.cs) でコート / ネット判定 → `WinPoint()` / `LosePoint()`。
- `pointsToWin`（既定 3）到達で `Done(wonMatch)` → `Dance scene` 遷移。
- ボーナス時は `bonusDiamonds >= 3 + Bonus max` で `BonusDone()` → 広告 → タイトル戻り。

### 経済 / 進行
- `Diamonds`: パワーサーブ成功（`fillAmount > 0.95f`）で +1、Bonus クリアで `+bonusDiamonds`。
- `Match` / `Tournament`: 試合進行で加算（別ファイル）。
- `Bonus max`: クリアごとに +1（最大 `maxBonusTargets - 3`）。
- キャラ解放: [PlayerShop.cs:137 `Unlock()`](Assets/Tennis%20Mobile/Scripts/PlayerShop.cs) が `Unlocked{i}` を 1 に。

### 既存の拡張フック（v2 で利用する場所）
| フック | 場所 | v2 での用途 |
| --- | --- | --- |
| `Animator.SetTrigger("Hit right"/"Serve"/"Power serve")` | [Player.cs:308,384](Assets/Tennis%20Mobile/Scripts/Player.cs) | 必殺技モーション分岐 |
| `Animator.SetTrigger("Grow")` | [Ball.cs:96](Assets/Tennis%20Mobile/Scripts/Ball.cs) | トレイル / オーラ汎用化 |
| `Player.ComboDone(Ball)` | [Player.cs:416](Assets/Tennis%20Mobile/Scripts/Player.cs) | テンションゲージ加算ポイント |
| `CameraMovement.Shake(dur, amount)` | [CameraMovement.cs:46](Assets/Tennis%20Mobile/Scripts/CameraMovement.cs) | **既存**。必殺発動時に強度プリセットで呼ぶだけ |
| `PowerupBall.OnTriggerEnter` | [PowerupBall.cs:19](Assets/Tennis%20Mobile/Scripts/PowerupBall.cs) | 必殺アイテム化（ファイヤーボール以外）に流用 |
| `Opponent.justHit` / `OnTriggerEnter` | [Opponent.cs:118,171](Assets/Tennis%20Mobile/Scripts/Opponent.cs) | 一時的に AI ミス率を上げる干渉点 |

---

## 2. コア追加: 必殺技システム（Section A）

### 2.1 `ShotType` enum

新規ファイル: `Assets/Tennis Mobile/Scripts/Shots/ShotType.cs`

```csharp
public enum ShotType {
    Normal,
    TwistServe,
    BoomerangSnake,
    Hammer,
    DropShot,
    Illusion
}
```

`ShotDefinition` ScriptableObject（または静的辞書）で `ShotType` ↔ `power / curveCurve / vfxPrefab / animTrigger / sfx` を 1 箇所にまとめる（`Assets/Tennis Mobile/Scripts/Shots/ShotDatabase.cs`）。

### 2.2 入力ジェスチャー判定

[Player.cs:248 `Shoot()`](Assets/Tennis%20Mobile/Scripts/Player.cs) の連続ドラッグ中サンプリングを拡張。`Hit()` 呼び出し前に `GestureRecognizer.Detect(path)` を挟む。

| 入力 | 判定 | 出力 ShotType |
| --- | --- | --- |
| 横スワイプ（既存） | `|dx| > dragDistance` かつ `|dy| < dx * 0.5` | Normal |
| ↑ 長スワイプ | `dy > dragDistance * 1.5` | Hammer（スマッシュ寄り） |
| ↓ スワイプ | `dy < -dragDistance` | DropShot |
| Z 字（折返し） | サンプル列に符号反転 2 回 | TwistServe（サーブ時のみ有効） |
| 円弧 / 弧 | 開始 / 中点 / 終点の3点で外積符号が一致 | BoomerangSnake |
| ダブルタップ後の横スワイプ | `lastTapDelta < 0.3s` | Illusion |

実装は新規 `Assets/Tennis Mobile/Scripts/Shots/GestureRecognizer.cs`。`Player.Shoot` 内 `Input.GetMouseButton(0)` ループで `recognizer.Sample(currentPos)` を呼び、`GetMouseButtonUp` または `dragDistance` 超過時に `recognizer.Resolve()` で `ShotType` を確定。

### 2.3 `BallTrajectoryModifier`

新規 `Assets/Tennis Mobile/Scripts/Shots/BallTrajectoryModifier.cs`（`MonoBehaviour`）。`Ball` プレハブに **無効状態で常駐**。`Player.Hit` で必殺技確定時に `Enable(ShotType, hitOrigin, targetPos)` で起動。

- `Update()` 内で `Rigidbody.AddForce(curve, ForceMode.Acceleration)` を `ShotType` 毎の関数で計算。
  - `TwistServe`: 飛行中はほぼ直線、バウンド検知（`OnCollisionEnter Ground` を Ball から委譲）後に横加速 `Vector3.right * sideCurve * Mathf.Sign(targetX)`。
  - `BoomerangSnake`: ネット支柱 `Vector3 pivot` を中心に `transform.RotateAround(pivot, Vector3.up, omega * dt)` を上書き（`isKinematic` トグルではなく `velocity` の方向のみ補正）。
  - `Hammer`: `upForce` を 0 寄せ、`force` を 1.3 倍 → 直線的で速い。AI ミス率 +20%（後述）。
  - `DropShot`: 中盤までに `velocity.y` を `-2` 強制、ネット直後着地。
  - `Illusion`: `MeshRenderer.enabled` を `0.08s on / 0.06s off` で点滅。AI 判定確率を一時的に下げる。

着地 or 相手ヒットで自動 `Disable()`。

### 2.4 5 技 詳細仕様

| 技名 | 入力 | 物理パラメータ | 演出 | 既存メソッド改変点 |
| --- | --- | --- | --- | --- |
| **ツイストサーブ** | サーブ中に Z 字 | `upForce *= 1.8`、バウンド後に横加速 `4f` | アニメ `Power serve` 流用 + Ball トレイル紫 | [Player.ServeAnim](Assets/Tennis%20Mobile/Scripts/Player.cs) に `if shotType==TwistServe` 分岐 |
| **ブーメランスネイク** | ラリー中に円弧 | ネット支柱中心の `RotateAround`、`force *= 0.85` | Ball トレイル緑 + 残像 | [Player.Hit](Assets/Tennis%20Mobile/Scripts/Player.cs) 末尾で `trajectoryMod.Enable(BoomerangSnake)` |
| **ザ・ハンマー** | ↑ 長スワイプ | `force *= 1.3`、`upForce *= 0.4` | カメラ `Shake(0.18, 0.8)` + ヒットストップ 0.06s | `Opponent.justHit` を 0.3s 延長して返球確率減 |
| **ドロップショット** | ↓ スワイプ | バウンド前に `velocity.y = -2`、`force *= 0.55` | Ball トレイル青、ネット手前に着地マーカー表示 | 着地マーカーは `RangeCircle` プレハブを流用 |
| **イリュージョン** | ダブルタップ + 横 | 通常物理、ただし `MeshRenderer` 点滅 | 残像 GameObject を 0.1s ごとに `Instantiate` & `Destroy` | [Opponent.OnTriggerEnter](Assets/Tennis%20Mobile/Scripts/Opponent.cs) に `Random.value < illusionMissBoost` で `return` |

### 2.5 テンションゲージ

既存の `Player.indicatorFill`（サーブ用パワーバー）を **「サーブ時はパワーバー / ラリー時はテンションゲージ」** の二役に転用。

- 蓄積: ラリー継続 1 ヒット +0.07、`ComboDone()` 呼ばれた瞬間 +0.20、ターゲット命中 +0.15。
- 減衰: ミス時 -0.30、必殺発動で 0 にリセット。
- 上限到達中（`>= 1.0`）のみ必殺技ジェスチャーを受理。それ以下は強制的に `Normal` にフォールバック。
- 発動演出: `cameraMovement.Zoom(true)` → 黒帯（既存 `startPanel` 流用案、または新規 `SpecialMoveHUD`） → 技名テロップ（uGUI Text 1 枚 + Animator `Play` トリガー）→ ヒットストップ。

実装ポイント: [Player.cs:127 `Update()`](Assets/Tennis%20Mobile/Scripts/Player.cs) で `showBar` を `true` にする条件を「サーブ準備中」「テンション MAX 中」のどちらかに拡張。

---

## 3. キャラ × シグネチャームーブ（Section B）

### 3.1 キャラ別固有技マップ（初期案）

| キャラ Index | サーブ技 | ラリー技 |
| --- | --- | --- |
| 0（既定 unity-chan!） | Normal | Hammer |
| 1（query-chan） | TwistServe | BoomerangSnake |
| 2（AcquireChan） | Hammer | Illusion |
| 3（SkeletonWarrior） | TwistServe | Hammer |
| 4（HONETi） | Normal | DropShot |

実データは `Assets/Tennis Mobile/Scripts/Shots/CharacterSignatureMap.cs`（`[Serializable]` 配列）。

### 3.2 PlayerPrefs キー設計

| キー | 型 | 意味 |
| --- | --- | --- |
| `Unlocked_Move_{ShotType}` | int (0/1) | 技書購入済みフラグ |
| `EquippedServe` | int | 装備中サーブ技の `ShotType` 値 |
| `EquippedRally` | int | 装備中ラリー技の `ShotType` 値 |
| `Mastery_{ShotType}` | int | 累積使用回数（Lv 換算用） |

### 3.3 `PlayerShop.cs` 拡張案

[PlayerShop.cs:137 `Unlock()`](Assets/Tennis%20Mobile/Scripts/PlayerShop.cs) と同じパターンで、

- 新タブ「Moves」を `Player shop` シーンに追加。
- 各技書アイコンを並べ、未購入は半透明 + 価格 + `Unlock` ボタン。
- 購入時 `PlayerPrefs.SetInt($"Unlocked_Move_{shotType}", 1)` + diamonds 減算。
- 装備変更: アイコンタップで `EquippedServe` / `EquippedRally` に書き込み（サーブ専用技 / ラリー専用技 / 両用は `ShotDatabase` のフラグで判定）。

### 3.4 装備 UI モック（テキスト）

```
[ MOVES ]                Diamonds: 1,234
+--------+--------+--------+--------+
| Twist  | Boome  | Hammer | Drop   |
| Serve  | rang   |        | Shot   |
| OWNED  | 500💎  | OWNED  | 300💎  |
| [EQUIP]| [BUY]  | EQUIP'D| [BUY]  |
+--------+--------+--------+--------+

Equipped Serve : Twist Serve
Equipped Rally : Hammer
```

---

## 4. モード追加（Section C）

### 4.1 ターゲット9（マリオテニス）

- 既存 `Bonus.unity` を複製して `Target9.unity` を新規作成。
- 9 枚の的を 3×3 グリッドで配置（既存 `Target` プレハブを `Opponent` 子から外して独立化、`Target.Hit()` を流用）。
- `GameManager.bonus = true` のまま、`bonusDiamonds` をスコアとして使用。9 / 9 で `BonusDone()`。
- 各的にスコアを持たせる場合は `Target.cs` に `public int point;` を追加し `AddBonus` に渡す。

### 4.2 ラリー耐久

- 新規シーン `Rally.unity`。`GameManager.playerServeOnly = true` + `pointsToWin = 99999`。
- カウンタ: 自分の有効返球ごとに `PlayerPrefs.GetInt("RallyBest")` を更新。
- ミス時に「あなたのベスト: N 回」表示 → タイトル戻り。
- 端末内 TOP10 は `PlayerPrefs` に `RallyTop_{0..9}` で並べる。

### 4.3 デイリーチャレンジ（リピート率本命）

- シード: `int seed = int.Parse(DateTime.UtcNow.ToString("yyyyMMdd"))`。
- 同一日内は端末をまたいでも同じ条件が出る（バックエンド無しで擬似的にグローバル共通）。
- 条件例（シード mod で分岐）:
  - 「Twist Serve を 3 回決めて勝利」
  - 「ラリー 15 往復継続」
  - 「ターゲット9 を 60 秒以内」
- 達成判定: 試合中に `DailyChallengeTracker.Report(eventType)` を呼ぶ静的サービスを `Player.Hit()` / `Target.Hit()` / `GameManager.WinPoint()` から発火。
- 報酬: ダイヤ +N + 技書 1 冊（マスタリーが低い技を優先付与）。
- 重複防止: `PlayerPrefs.GetString("LastDailyDate")` と当日比較。`DailyStreak` も加算。

新規ファイル: `Assets/Tennis Mobile/Scripts/Daily/DailyChallengeTracker.cs`。

### 4.4 ストーリーモード

- 既存トーナメントを「章」に再解釈。1 章 = 5 試合。
- 章ボスは固定キャラ + 固有必殺技。撃破で技書ドロップ（`Unlocked_Move_*` を 1 に）。
- データは `Assets/Tennis Mobile/Resources/Story/Chapter_{n}.asset` に ScriptableObject で持つ。
- 進行は既存 `PlayerPrefs.GetInt("Tournament")` を流用、章クリアで `+1`。

---

## 5. メタ進行ループ（Section D）

### 5.1 連続ログインボーナス

- 起動時に `LastLoginDate` を `yyyyMMdd` で比較。
  - 同日 → 何もしない。
  - 翌日 → `LoginStreak +1`、報酬テーブルから付与（1〜7 日でループ、7 日目は技書）。
  - それ以上空く → `LoginStreak = 1`。
- UI はタイトル画面に 7 マスの横並びパネルを追加。

新規: `Assets/Tennis Mobile/Scripts/Meta/LoginBonus.cs`（タイトルシーンに常駐）。

### 5.2 技マスタリー

- 必殺成立時に `PlayerPrefs.SetInt($"Mastery_{shotType}", val+1)`。
- レベル換算: `Lv = floor(sqrt(val))`。
- 効果: `ShotDatabase` の基本パラメータを `1 + 0.05 * Lv` 倍（カーブ量や速度）。発動可否は変えない（公平性）。
- 表示: ショップ「Moves」タブに `★ Lv 3` 表示。

### 5.3 ライバル成績

- 試合終了時 [GameManager.Done](Assets/Tennis%20Mobile/Scripts/GameManager.cs) で対戦相手キャラ ID を取得し、
  - 勝ち: `Rival_{id}_Win +1`
  - 負け: `Rival_{id}_Lose +1`
- マッチング: [VisitorSpawner.cs](Assets/Tennis%20Mobile/Scripts/VisitorSpawner.cs) の選出ロジックに「過去対戦数 + 直近 N 試合の相手は除外」の重みを足す。
- マッチ前画面に「対 ◯◯ 通算 3 勝 1 敗」を表示（既存 `matchLabel` を流用）。

### 5.4 静止画シェア

- 必殺技ヒット直後に `RenderTexture` で 1 枚キャプチャ → `Texture2D` → PNG。
- 技名 + スコア + キャラ名のテキストを `Graphics.Blit` で焼き込み。
- 共有はネイティブの `Application.OpenURL` ではなく [Unity NativeShare](https://github.com/yasirkula/UnityNativeShare) 等の無料プラグイン推奨（バックエンド不要）。
- iOS 想定なので `NSPhotoLibraryAddUsageDescription` を `Info.plist` に追加（プロジェクト設定）。

---

## 6. ジューシー化（Section E）

### 6.1 ヒットストップ

新規 `Assets/Tennis Mobile/Scripts/Effects/HitStop.cs`:

```csharp
public static IEnumerator Run(float seconds){
    float prev = Time.timeScale;
    Time.timeScale = 0f;
    yield return new WaitForSecondsRealtime(seconds);
    Time.timeScale = prev;
}
```

必殺技確定 / ファイヤーボール命中時に `0.05–0.08s` 呼ぶ。

### 6.2 カメラシェイク強度プリセット

既存 [CameraMovement.Shake](Assets/Tennis%20Mobile/Scripts/CameraMovement.cs) は流用。`ShakePreset.Light/Medium/Heavy/Special` を `ShotDatabase` に持たせて `StartCoroutine(cameraMovement.Shake(preset.dur, preset.amp))` で呼び分け。

### 6.3 技ごとのトレイル色

[Ball.cs:92 `Flames()`](Assets/Tennis%20Mobile/Scripts/Ball.cs) を一般化。

- `Ball.SetVisualMode(ShotType type)` を追加。
- `flameMat` のように `ShotType → Material` の辞書を `Ball` に持たせ、`SetMaterial` + `flames` (パーティクル) のカラーを差し替え。
- `Grow` トリガーは流用、技ごとに `growScale` を変えて見た目に差。

### 6.4 Animator "Special" trigger

- 各キャラ Animator に `Special` トリガー / `SpecialType (int)` パラメータを追加。
- アニメは既存の `Power serve` / `Hit right` をリミックスで足りる。
- 各キャラ Animator は `Assets/Tennis Mobile/Character animators/` 配下。

---

## 7. PlayerPrefs キー一覧（v2 で新規）

| キー | 型 | 既定 | 説明 |
| --- | --- | --- | --- |
| `Unlocked_Move_{ShotType}` | int | 0 | 技書購入済 |
| `EquippedServe` | int | 0 (Normal) | 装備サーブ技 |
| `EquippedRally` | int | 0 (Normal) | 装備ラリー技 |
| `Mastery_{ShotType}` | int | 0 | 累積使用回数 |
| `LastDailyDate` | string | "" | 最終デイリー受領日 yyyyMMdd |
| `DailySeed` | int | 0 | その日のシード値 |
| `DailyStreak` | int | 0 | 連続デイリー達成日数 |
| `LastLoginDate` | string | "" | 最終起動日 yyyyMMdd |
| `LoginStreak` | int | 0 | 連続ログイン日数 |
| `Rival_{id}_Win` | int | 0 | 対 ID 通算勝ち |
| `Rival_{id}_Lose` | int | 0 | 対 ID 通算負け |
| `RallyBest` | int | 0 | ラリー耐久ベスト |
| `RallyTop_{0..9}` | int | 0 | ラリー耐久 TOP10 |
| `Chapter` | int | 0 | ストーリー章進行 |

既存キーは変更しない（`Match`, `Tournament`, `Diamonds`, `Bonus max`, `Player`, `Unlocked{i}`, `Audio`, `Haptic`）。

---

## 8. ロードマップ

### Phase 1 — MVP（推定 3〜5 日）

**ゴール**: 必殺技がアプリ内で「打てて、決まって、気持ちいい」状態。

- 修正対象
  - `Assets/Tennis Mobile/Scripts/Player.cs` (`Shoot`, `Hit`, `ServeAnim`)
  - `Assets/Tennis Mobile/Scripts/Ball.cs` (`SetVisualMode` 追加、`Flames()` 一般化)
  - `Assets/Tennis Mobile/Scripts/Opponent.cs` (`OnTriggerEnter` にミス確率上書きフック)
- 新規追加
  - `Scripts/Shots/ShotType.cs`
  - `Scripts/Shots/ShotDatabase.cs`
  - `Scripts/Shots/GestureRecognizer.cs`
  - `Scripts/Shots/BallTrajectoryModifier.cs`
  - `Scripts/Effects/HitStop.cs`
  - `Scripts/UI/SpecialMoveHUD.cs`（技名テロップ）
- 受け入れ条件
  - ↑ ↓ 円 Z の 4 ジェスチャーで 4 技が打ち分けられる。
  - テンションゲージ MAX 時のみ必殺成立、それ以下は通常打にフォールバック。
  - 必殺ヒット時に `0.05–0.08s` のヒットストップ + カメラシェイク。

### Phase 2 — キャラ別必殺技 & 技書ショップ（推定 3〜4 日）

- 修正対象
  - `Assets/Tennis Mobile/Scripts/PlayerShop.cs` (Moves タブ追加)
  - `Player.cs` 起動時 `EquippedServe` / `EquippedRally` を読み込んで `ShotDatabase` と紐付け
- 新規追加
  - `Scripts/Shots/CharacterSignatureMap.cs`
  - `Scenes/Player shop.unity` に Moves パネル
- 受け入れ条件
  - ショップで技書購入 → 装備変更 → ゲームに戻ると装備が反映。
  - キャラ毎の初期装備が `CharacterSignatureMap` の通り。

### Phase 3 — デイリー & 連続ログイン（推定 3〜5 日、**リピート率本命**）

- 修正対象
  - `Scenes/Menu.unity`（連続ログイン UI、デイリー導線ボタン）
  - `GameManager.cs` で勝利時 `DailyChallengeTracker.Report` を呼ぶ
- 新規追加
  - `Scripts/Daily/DailyChallengeTracker.cs`
  - `Scripts/Meta/LoginBonus.cs`
- 受け入れ条件
  - 日付シードでその日のチャレンジが決まる（端末を再起動しても同条件）。
  - 達成で報酬付与 → `LastDailyDate` 更新で同日重複不可。
  - 連続ログイン 1〜7 日まで段階的に報酬。途切れたら 1 にリセット。

### Phase 4 — ストーリー章 & ライバル成績（推定 5〜7 日）

- 修正対象
  - `GameManager.Done` で `Rival_{id}_*` 加算
  - `VisitorSpawner` のマッチング重み調整
  - `Menu.cs` に章選択 UI
- 新規追加
  - `Resources/Story/Chapter_*.asset` (ScriptableObject)
  - `Scripts/Meta/RivalRecord.cs`
- 受け入れ条件
  - 章クリアで技書ドロップ → 自動で `Unlocked_Move_*` 反映。
  - マッチ前にライバル成績が表示される。

---

## 9. 非対応 / 将来検討

- **オンライン対戦**: バックエンド必須のため範囲外。
- **ガチャ / 課金**: 収益化方針未定。ダイヤ二重通貨は導入しない。
- **リプレイ動画書き出し**: iOS で GIF 化が重い。Phase 3 では静止画シェアのみ。
- **キャラ追加**: モデル新規制作はスコープ外。既存 5 体の組み合わせで成立する設計に留める。

---

## 10. 用語集

| 用語 | 意味 |
| --- | --- |
| ShotType | 必殺技を含む打ち方を識別する enum |
| ShotDatabase | ShotType ごとの物理 / 演出 / アニメ定義を集約する SO |
| BallTrajectoryModifier | 飛行中ボールの軌道を `ShotType` 別に書き換えるコンポーネント |
| テンションゲージ | 既存パワーバーを再利用した必殺技ゲージ |
| シグネチャームーブ | 各キャラに紐づく初期装備の必殺技 |
| マスタリー | 各 ShotType 使用回数 → レベル → パラメータ倍率 |
| デイリーシード | `yyyyMMdd` から生成する当日固有のチャレンジ識別子 |
| ライバル成績 | キャラ ID 別の通算勝敗を `PlayerPrefs` に蓄積したもの |

---

## Appendix A: 既存スクリプトの拡張点まとめ

| ファイル | 行 | 改変方針 |
| --- | --- | --- |
| `Assets/Tennis Mobile/Scripts/Player.cs` | 248-380 | `Shoot` 中に `GestureRecognizer` を組み込み、`Hit` 末尾で `trajectoryMod.Enable(...)` |
| `Assets/Tennis Mobile/Scripts/Ball.cs` | 92-97 | `Flames()` を `SetVisualMode(ShotType)` に一般化、`flameMat` を辞書化 |
| `Assets/Tennis Mobile/Scripts/Opponent.cs` | 118-144 | `OnTriggerEnter` 冒頭に「現飛行ボールが Illusion なら確率で `return`」 |
| `Assets/Tennis Mobile/Scripts/GameManager.cs` | 128, 204 | `Done` で `Rival_*` 加算、`WinPoint` で `DailyChallengeTracker.Report` |
| `Assets/Tennis Mobile/Scripts/PlayerShop.cs` | 56-99, 137 | Moves タブ UI、`Unlock_Move_*` 系の解放処理 |
| `Assets/Tennis Mobile/Scripts/CameraMovement.cs` | 46-61 | 触らず流用 |
| `Assets/Tennis Mobile/Scripts/PowerupBall.cs` | 19-30 | 種別を増やす（必殺チャージアイテム等） |

## Appendix B: 検証チェックリスト（実装後）

- [ ] 4 ジェスチャーが iOS 実機 (touch) で誤検出 < 5% で判定される
- [ ] ファイヤーボールと必殺技が同時発火しても破綻しない
- [ ] テンションゲージ満タンでアプリ強制終了 → 再開時に状態が正しい（`PlayerPrefs` 同期）
- [ ] デイリーチャレンジが日付変更後に切り替わる（端末時計変更テスト）
- [ ] 連続ログインを 2 日跨いだ後の表示
- [ ] ストーリー章ボス撃破で技書が確実に解放される
- [ ] 必殺技の演出中にポーズ → 復帰しても破綻しない（`Time.timeScale` 復元）

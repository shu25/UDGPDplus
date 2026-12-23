# 仮想MIDIドライバ自作の調査と方式決定

「ドライバーも作っちゃえ」への回答。結論から言うと、**自作カーネル
ドライバは作った（実験コードとして同梱）が、配布の本線にはしない**。
署名の壁が費用・手続きとも個人開発の現実を超えるためで、本線は
ドライバ不要のWindows MIDI Servicesループバック＋既存経路の
フォールバックにする。

## 方式比較

| 方式 | VRChat（WinMM midiIn）から見えるか | 同梱・配布 | 状態 |
| --- | --- | --- | --- |
| (a) 自作KMDF/WDMカーネルドライバ（PortCls MIDI miniport） | 見える設計（WDMAud経由でKSフィルタが列挙される） | 署名が壁（下記） | 実験コード同梱 `driver/`。未コンパイル・未検証 |
| (b) Windows MIDI Services Basic Loopback | 見える。Microsoft公式に「既存WinMM/WinRT MIDI 1.0アプリが変更なしで使える」と明記 | OS標準機能。同梱不要 | ヘルパー実装 `src/UdgpdLoopbackHelper/`。要Win11 25H2+、プレビューSDK依存 |
| (b') Windows MIDI Services Virtual Device | MIDI 1.0ポート公開は任意で動的ポート番号に課題 | OS標準 | 不採用（Basic Loopbackの方が単純で確実） |
| (c) UMDF（ユーザーモードドライバ） | 見えない。PortCls/ACXはカーネルモードで、UMDFだけでWinMM MIDIデバイスとして列挙させる現実的経路は確認できなかった | — | 不採用 |
| teVirtualMIDI（従来実装） | 見える | ドライバ同梱はライセンス上要許諾 | フォールバックとして維持 |

補足:

- (a) の公式サンプル事情: MicrosoftのWindows driver samplesには
  SysVAD（WaveRT）等はあるが、仮想MIDI miniportの現行サンプルは
  確認できなかった。DMus miniport（`IMiniportDMus` + `IMXF`）と
  MIDI miniport（`IMiniportMidi` + `IMiniportMidiStream`）の2系統があり、
  生バイト列を扱う後者の方が本用途には単純。`driver/UdgpdVMidi.cpp` は
  公式ドキュメントのインターフェース仕様から自前実装した
  （サンプルコードのコピーはしていない）。
- (b) の制約: Windows 11 25H2以降。2026年12月時点ではAPI/ABIは
  Preview 15で固定され、開発者は `Windows.Devices.Midi2`
  `0.99.107-preview.15` を使うよう案内されている。パッケージは
  nuget.orgには無く、microsoft/MIDIのGitHubリリース資産から取得する。
  ループバック作成ツールの正式リリースは2027年予定と案内されている。
  つまり「対応OSなら動くはずだが、まだプレビュー期」という位置づけ。

## 署名・配布の現実

- **テスト署名**: `bcdedit -set TESTSIGNING ON`＋再起動が必要。
  Secure Boot有効時は無効化が必要で、BitLocker回復キーを求められる
  場合がある。テストモードでは任意の証明書で署名されたドライバが
  ロードされ得るためセキュリティが低下する。一般ユーザーに
  要求できる手順ではない。
- **アテステーション署名**: Hardware Developer Program登録＋
  EVコード署名証明書が必須。EV証明書は年額およそ$349〜$1,272
  （2026年12月時点の二次情報、トークン/HSM/クラウド署名は別途）。
  アテステーション署名ドライバはWindows Updateへ一般公開されず
  テストシナリオ向け。一般配布はWHQL/WHCPの領域。
- 結論: 個人開発で「自作ドライバを同梱して誰でもそのまま使える」
  形は現実的でない。ドライバは実験・学習用とし、実用経路は
  OS標準機能と既存ドライバ利用で組む。

## 実装した経路選択（本体）

`MidiOutput.OpenVirtualPort()` が次の順で試す。どれも失敗したら
従来どおり手動選択へフォールバックする。

1. **既存のWinMM出力 `UDGPD`** — 自作ドライバ、保存済みBasic
   Loopback、ユーザーが作ったloopMIDIポートのいずれでもよい。
   入力側をVRChatが開く。
2. **ループバックヘルパー** — 本体exeの隣に
   `UdgpdLoopbackHelper.exe` があれば起動し、Basic Loopback
   エンドポイント `UDGPD` を作らせてWinMM出力として開く。
   ヘルパーは本体終了時にstdinクローズで終了し、エンドポイントを
   削除する。
3. **teVirtualMIDI** — 従来実装。プロセス所有ポートを作成。

機器再検索では開いている経路を維持し、VRChatが開いたままの
デバイスを切らない。

## 検証状況

- 本体（経路選択＋ヘルパー起動部）: このVMで `dotnet build`
  （EnableWindowsTargeting）成功、0エラー。
- ヘルパー本体: 公式APIリファレンスに基づいて記述したが、
  `Windows.Devices.Midi2` パッケージがnuget.orgに無くこのVMでは
  コンパイル未検証。初回ビルドが検証ステップになる
  （`src/UdgpdLoopbackHelper/Program.cs` 冒頭に手順）。
- カーネルドライバ: WDKが無いため未コンパイル。VMでの
  テスト署名ロード確認が最初の検証になる（`driver/README.md`）。
- 実機（VRChatが `UDGPD` を認識しUDroneが反応するか）は
  全経路とも未検証。

## 田中の確認手順（実機）

1. まず現行経路（teVirtualMIDI）でVRChat認識を確認するのが最速。
   loopMIDIインストーラでドライバだけ入れ、UDGPD+→VRChat
   （`--midi=UDGPD`）の順に起動。
2. Windows 11 25H2環境なら、ヘルパーをビルドして本体exeの隣に置き、
   loopMIDIなしで `UDGPD` が出るか確認。
3. 自作ドライバはVMでテスト署名インストール→列挙確認まで。
   メインPCへの投入はVM確認後、BitLocker回復キーを控えた上で。

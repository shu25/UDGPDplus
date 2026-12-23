# UDrone / Unity側のMIDI受信設定

送信アプリの操作は [README](README.md) を参照してください。

このフォルダーにはUDroneUnity本体のシーン・受信スクリプトがないため、固有のInspector項目名やファイヤー等の実装状況は未確認です。以下は公式UDrone・VRChat SDKの手順と、現行UDGPD＋の送信コードに基づく説明です。独自のMIDI入力機構を使うUDroneUnityの場合は、同じポートと下記の信号仕様をその受信機構に合わせてください。

## 1. VRChatのUDroneで使う

loopMIDIに `UDGPD` ポートを作り、UDGPD＋の出力も同じポートにします。VRChatの起動オプションに `--midi=UDGPD` を追加し、loopMIDIを先に起動してからVRChatを起動します。

ワールド内は `Control Setting` → `Control Type` を `MIDI` にします。入力モードの設定は[UDrone公式手順](https://kurotori4423.github.io/udrone-doc/docs/forPilot/useController/)に記載されています。

すでにMIDI対応のUDroneが設置されたワールドで遊ぶだけなら、利用者がUnityでスクリプトを追加する必要はありません。

## 2. Unityで受信する（VRChat SDK使用時）

1. UDroneを導入済みのワールドプロジェクトを開きます。
2. 既存の `VRC Midi Listener` を確認します。未設置で受信を新規実装する場合はGameObjectへ追加します。
3. `Behaviour` にMIDIイベントを処理するUdonBehaviourを指定します。任意のUDroneコンポーネントを指定するだけでは受信処理にはなりません。
4. `Active Events` のControl Change・Note Onを有効にします。カスタムの解除も扱う場合はNote Offも有効にします。
5. loopMIDIを起動し、UnityのVRChat SDKのMIDIデバイス選択で `UDGPD` を指定します。メニュー表示は使用SDKのものに従ってください。
6. UDGPD＋で同じポートを選び、Play中の受信イベントと値を確認します。
7. 実際のVRChatクライアントでも確認します。Editorのポート選択とクライアントの起動オプションは別設定です。

Active Eventsは初期状態では無効です。`VRCMidiHandler` はSDKが自動生成するので手動追加しません。根拠：[VRChat公式 Realtime MIDI](https://creators.vrchat.com/worlds/udon/midi/realtime-midi/)。

## 3. チャンネル番号

アプリの表示は **1～16**、Udonイベントの `channel` は **0～15** です。画面のチャンネル4はコードでは `channel == 3` です。定義：[VRChat公式 MIDIイベント](https://creators.vrchat.com/worlds/udon/midi/)。

以下の対応表は送信側の `MidiOutput.cs`、`MainForm.cs`、`AppSettings.cs` から整理した仕様です。

## 4. 操縦軸の受信

| 用途 | 標準送信チャンネル | Udonのchannel | MIDIステータス |
| --- | ---: | ---: | --- |
| Yaw | 1 | 0 | B0 |
| Throttle | 2 | 1 | B1 |
| Roll | 3 | 2 | B2 |
| Pitch | 4 | 3 | B3 |

送信側で軸のチャンネルを変更した場合は受信側も合わせます。現行版の操縦軸送信はこの4軸です。

`MidiControlChange` で届きますが、通常の「固定CC番号＋7bit値」と異なり、2つのデータを組み合わせて14bit値に戻します。

```csharp
// MidiControlChangeのnumberとvalueを使用する復元式
int raw14 = (number << 7) | value;          // 0～16383
float normalized = raw14 / 8191.5f - 1f;  // 約-1～+1
```

例：`B0 40 00` はYawの中央付近（8192）です。numberを固定CC番号として絞り込むと、スティック位置によって取りこぼします。既存UDroneに変換処理がある場合は二重変換しないでください。0～1のスロットルが必要なら `raw14 / 16383f` など受信先の期待値へ変換します。

## 5. 固定4機能の受信

| 機能 | 送信チャンネル | Udonのchannel | 押下の3バイト | 解除の3バイト |
| --- | ---: | ---: | --- | --- |
| リセット | 1 | 0 | 90 01 00 | 90 00 00 |
| タイムアタックリセット | 3 | 2 | 92 01 00 | 92 00 00 |
| フリップ | 2 | 1 | 91 01 00 | 91 00 00 |
| ファイヤー | 4 | 3 | 93 01 00 | 93 00 00 |

バイト列は16進数です。旧ドライバー互換の **Note On、velocity 0** を使用し、**Note番号1が押下、0が解除**です。

固定機能に `velocity > 0` という受信条件を付けると反応しません。カスタムNoteと区別するため、押下は `number == 1` で判定し、単に「0以外」としないでください。

両リセットを同じボタンに割り当てた場合は、1回の押下でチャンネル1と3の信号を送ります。受信側でも両チャンネルを別々の処理へ接続します。時間を戻す等の具体的な動作は受信側で実装します。

ファイヤーはチャンネル4です。独自受信処理が以前の別チャンネルを見ている場合は合わせてください。標準UDroneや個別ワールドで全機能が利用できることまでは確認していません。

## 6. カスタム１・２の受信

| 状態 | イベント | Note番号 | velocity |
| --- | --- | --- | ---: |
| ON | MidiNoteOn | 指定したNote | 127 |
| OFF | MidiNoteOff | 同じNote | 0 |

新規設定ではカスタム１がチャンネル1・Note 64、カスタム２がチャンネル1・Note 65です。初期状態では両方無効なので使用時に有効にします。保存済み設定を引き継いだ場合は値が異なることがあります。

受信側はチャンネルとNoteの組み合わせを判定し、希望の機能へ接続します。固定機能と重なるチャンネルのNote 0・1を避けると識別しやすくなります。

「押している間」OFFでは最初の入力でNote On、次の入力でNote Offです。押すたびに処理したい場合はONのまま使い、受信側でNote Onを処理します。

## 7. リセットパルスと付属コード

旧版の「VRC HB」はリセット解除と同じ `90 00 00` を毎ポーリング送っていたため廃止しました。現行版はリセット／タイムアタックリセットの押下時にONを1回、その約80ms後にOFFを1回だけ送ります。物理ボタンを保持してもリセットONを再送しません。

[参考資料.txt](参考資料.txt) に原文を収録した旧 `VRCPortMidi.cs` は `VRC.SDKBase.Midi.VRCPortMidiInput` というSDK側の低レベル入力実装で、UDroneの操作スクリプトではありません。ポート名の部分一致検索、Note On／Note Off／Control Changeの転送、チャンネルの0始まりへの変換が確認できます。

通常の設定でこのファイルをAssetsへ追加したり、SDKの同名ファイルを上書きしたりする必要はありません。標準SDKのListenerとUdonイベントから設定してください。

## 8. 受信テスト

1. 送信側のRaw・B表示が動くことを確認。
2. loopMIDIで選んだポートのデータ量が増えることを確認。
3. 受信側のControl Changeのチャンネルと値を確認。
4. 固定機能が正しいチャンネル・Note 1・velocity 0で届くことを確認。
5. カスタムを有効にし、Note OnとNote Offを確認。
6. 受信値をUDroneの操作へ接続して、両リセットの同時動作等を確認。

送信側のビルドと割り当てロジックは検証済みですが、この文書の追加時点ではUDroneUnityでの受信・飛行テストは未実施です。

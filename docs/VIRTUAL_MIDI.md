# loopMIDI不要化の設計（仮想MIDIポート内蔵）

## 結論

UDGPD+は起動時に自分の仮想MIDIポート `UDGPD` を自動作成するようになった
（設定 `AutoCreateVirtualMidiPort`、既定ON）。VRChat側は従来どおり起動オプション
`--midi=UDGPD` でこのポートを開く。loopMIDIアプリを起動したり、ポートを手で
作ったりする必要はない。

ただし、仮想ポートを作るための**ドライバ自体は同梱していない**。理由は
ライセンスで、以下に調査結果と代替をまとめる。

## なぜドライバを同梱できないか

仮想MIDIポートはカーネルドライバが必要で、Windows標準には（従来）存在しない。
事実上の標準はTobias Erichsen氏の teVirtualMIDI ドライバ（loopMIDI / rtpMIDI
付属）だが、SDKのライセンスは「SDKの全部・一部の配布禁止」「リンクする
ソフトウェアは作者の事前承諾なしに配布不可」とされている
（SDK同梱文書・作者サイトの記載に基づく二次情報で確認。商用アプリが
同梱している例は個別ライセンス契約によるもの）。

したがって、ドライババイナリ（.sys / teVirtualMIDI.dll）をこのリポジトリや
配布物に入れることはしない。同梱したい場合は作者への許諾申請が前提になる。

## 現在の方式（実装済み）

- `VirtualMidiPort.cs` が teVirtualMIDI の公開DLLインターフェース
  （`virtualMIDICreatePortEx2` / `virtualMIDISendData` /
  `virtualMIDIClosePort`）をP/Invokeし、プロセス所有のポート `UDGPD` を作る。
  送信はWinMM経由ではなくドライバへ直接渡すため、VRChat側には通常の
  MIDI入力デバイスとして見える。
- ドライバが入っていない環境では作成に失敗し、従来どおり手動で選んだ
  MIDI出力デバイス（loopMIDIのポート等）へフォールバックする。
- ポートは機器再検索でも作り直さない（VRChatが開いたまま切れないため）。
  アプリ終了時にポートも消える。

ユーザーの初回作業は「ドライバを一度だけ入れる」ことだけになる。入手経路は
公式配布のloopMIDIインストーラ（ドライバも一緒に入る）で、管理者権限が要る。
インストール後はloopMIDIアプリ自体を起動する必要はない。
`winget install TobiasErichsen.loopMIDI` でも入る。

## 代替案の比較

| 方式 | 同梱可否 | ユーザー作業 | 備考 |
| --- | --- | --- | --- |
| teVirtualMIDI（現行実装） | ドライバ同梱は要許諾 | ドライバを一度インストール | loopMIDIアプリ不要化は達成。Windows 7〜11 |
| Windows MIDI Services 仮想デバイス | OS標準（同梱不要） | なし（対応OSなら） | 下記参照。将来の本命 |
| Windows MIDI Services ループバック | OS標準 | MIDI Settingsで一度作成 | 作成済みポートは従来どおり出力先に選べる |
| OSC | 不要 | — | 不採用。VRChatのOSCはアバターパラメータ／クライアント入力用で、ワールド（Udon/UDrone）へは届かない |
| その他ドライバ（Bome、loopbe1、MIDI Yoke等） | 商用／再配布条件不明／署名なし | インストール | 再配布可能なものは確認できなかった |

## Windows MIDI Services について

Windows 11の新MIDIスタック（Windows MIDI Services）は、アプリが仮想
エンドポイントを作るAPI（Windows.Devices.Midi2）と、MIDI 1.0 APIからも
見えるループバックエンドポイントを持つ。2026年から順次Windowsへ組み込まれ、
ループバック作成ツールは2027年リリース予定とMicrosoftが案内している
（プレビューは aka.ms/midireleases）。

これが一般に使えるようになれば、ドライバの別途インストールなしに
UDGPD+単体で完結できる。ただし現時点では:

- 対応OS・更新状況に依存し、全ユーザー環境で使えるとは限らない
- 仮想エンドポイントをVRChatがMIDIデバイスとして開けるかは実機未検証
  （MIDI 1.0ポートとして見える設計だが、VRChat側の列挙は未確認）

ため、今回は実装せず、次期対応として記録する。対応する場合は
Midi2 APIで仮想デバイスを作成し、失敗時は現行方式へフォールバックする
二段構えがよい。

## VRChat側の仕様（確認済み）

- ワールドのMIDI受信は VRC Midi Listener 経由で、ローカルのMIDI入力
  デバイスを1つ開く。複数ある場合は起動オプション `--midi=<名前の一部>`
  （部分一致・大文字小文字無視）で指定する。
- デバイスはVRChat起動前に存在している必要がある。UDGPD+を先に起動して
  仮想ポートを作ってからVRChatを起動する順序は従来どおり。
- OSCはアバターパラメータとクライアント入力（移動・ジャンプ等）用で、
  UdonワールドのMIDIイベントの代替にはならない。

## 未検証

- 実機で仮想ポート `UDGPD` がVRChatに認識され、UDroneが反応するか
  （ドライバ導入済みWindowsでの確認が必要）
- Windows MIDI Services環境でteVirtualMIDIポートが従来どおり見えるか
  （新スタックでloopMIDI系ポートが不安定になる報告がある）

## 追記（2026-12-23）: 自作ドライバと経路選択

「ドライバーも作っちゃえ」を受けて、自作PortCls MIDI miniport
（実験コード `driver/`）とWindows MIDI Services Basic Loopback
ヘルパー（`src/UdgpdLoopbackHelper/`）を実装し、本体は
既存 `UDGPD` 出力 → ループバックヘルパー → teVirtualMIDI →
手動選択の順でフォールバックするようになった。方式比較・署名の
現実・検証状況は [DRIVER.md](DRIVER.md) に集約した。

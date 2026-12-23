# UdgpdVMidi — 自作仮想MIDIドライバ（実験）

UDGPD+専用の仮想MIDIループバックドライバ。PortClsのMIDI miniport
（`IMiniportMidi` / `IMiniportMidiStream`）を公式ドキュメントの
インターフェース仕様に基づいて自前実装したもので、既存ドライバの
コードは使っていない。`UDGPD` という名前のMIDIフィルタを1つ作り、
midiOutで書かれたバイト列をドライバ内のリングバッファ経由で
midiIn側へ返す。VRChatは従来どおり `--midi=UDGPD` で開く。

## 状態（重要）

**未コンパイル・未ロードの実験コード。** 開発VMにはWDKが無く、
ビルドも実機確認もまだ行っていない。カーネルドライバは不具合があると
BSODになる。**普段使いのPCへ直接入れないこと。** まずVM
（Hyper-V / VMware等）でテスト署名モードにして動作確認し、
midiIn/midiOut列挙と送受信が通ってから実機を検討する。

## ビルド

必要なもの（Windows上）:

- Visual Studio 2022 + Windows Driver Kit（WDK）。SDKとWDKの
  ビルド番号を揃えること。またはEnterprise WDK（EWDK）の
  コマンドライン環境。
- このフォルダで:

```bat
msbuild UdgpdVMidi.vcxproj /p:Configuration=Release /p:Platform=x64
```

成果物は `UdgpdVMidi.sys` + `UdgpdVMidi.inf`（+署名で `.cat`）。
初回ビルドではヘッダのマクロ名（`STATIC_KSDATAFORMAT_TYPE_MUSIC` 等）や
`IPort::Init` の引数など、WDKバージョン差で調整が要る可能性がある。

## テスト署名でのインストール（VM推奨）

自己署名ドライバは通常モードではロードされない。正規の開発手順である
テスト署名モードを使う:

1. **BitLocker回復キーを控える。** Secure Bootやブート設定の変更で
   回復キーを求められる場合がある。Microsoftアカウント／印刷物で
   キーを確認できる状態にしてから進める。
2. Secure Bootを無効化する（UEFI設定）。テスト署名モードは
   Secure Boot有効だと有効化できない。
3. 管理者コマンドプロンプトで:

```bat
bcdedit -set TESTSIGNING ON
```

4. 再起動する。デスクトップ右下に「テストモード」の表示が出る。
   **この状態では任意の証明書で署名されたドライバがロードされ得る**
   ため、セキュリティは低下する。常用PCで常用する状態ではない。
5. テスト証明書を作ってパッケージに署名する（WDKのsigntool /
   makecert、またはVSのドライバ署名設定で「テスト署名」）。
6. ルート列挙デバイスを作成してインストールする。devcon
   （WDK付属）がある場合:

```bat
devcon install UdgpdVMidi.inf ROOT\UDGPDVMIDI
```

7. デバイスマネージャーに「UDGPD Virtual MIDI」が出ること、
   MIDIデバイス一覧（midiIn/midiOut両方）に `UDGPD` が出ることを確認。
8. UDGPD+を起動（既存の `UDGPD` 出力を自動で使う経路に入る）→
   VRChatを `--midi=UDGPD` で起動 → UDroneが反応するか確認。

アンインストール:

```bat
devcon remove ROOT\UDGPDVMIDI
pnputil /delete-driver <oemXX.inf> /uninstall /force
bcdedit -set TESTSIGNING OFF
```

（再起動後、Secure Bootを戻す。）

## 配布する場合の現実

- テスト署名のままでは一般ユーザーに配れない（各自がSecure Boot無効化＋
  テストモード化をする必要があり、セキュリティ低下も伴う）。
- Microsoftのアテステーション署名を使うと通常モードでロードできるが、
  Hardware Developer Program登録にEVコード署名証明書が必須
  （年額およそ$349〜$1,272＋トークン/HSM費用、2026年12月時点の二次情報。
  購入前に公式ストアで要再確認）。アテステーション署名ドライバは
  Windows Updateへ一般公開されず、テストシナリオ向けとされている。
  一般配布はWHQL/WHCP側の話になる。
- つまり個人開発で「ドライバ同梱・誰でもそのまま使える」形は、
  費用と手続きの面で現実的ではない。現実解は
  [docs/DRIVER.md](../docs/DRIVER.md) の経路選択
  （Windows MIDI Servicesループバック → teVirtualMIDI → 手動）を
  本線とし、このドライバは実験・学習用と位置づける。

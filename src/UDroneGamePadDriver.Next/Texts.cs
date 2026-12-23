using System.Collections.Generic;

namespace UDroneGamePadDriver.Next;

internal static class Texts
{
	private static readonly Dictionary<string, Dictionary<string, string>> Data = new()
	{
		["ja"] = new()
		{
			["Reset"] = "リセット", ["TimeAttackReset"] = "タイムアタックリセット", ["FlipOver"] = "フリップ", ["Fire"] = "ファイヤー",
			["Custom1"] = "カスタム１", ["Custom2"] = "カスタム２", ["AxisRange"] = "軸の範囲",
			["AssignmentHint"] = "「自動検出」を押してから、割り当てたいボタンを押すかスイッチ軸を動かしてください。軸は現在位置を中心に範囲を自動設定します。",
			["Learn"] = "自動検出", ["Learning"] = "検出中…", ["CancelLearn"] = "キャンセル", ["StatusLearning"] = "入力待機中：ボタンを押すか、割り当てたい軸を大きく動かしてください（Escでキャンセル）",
			["StatusLearnedButton"] = "ボタン B{0} を割り当てました", ["StatusLearnedAxis"] = "Axis {0} の {1}～{2}% を割り当てました",
			["AppTitle"] = "UDGPD＋", ["Device"] = "入力デバイス", ["Refresh"] = "機器を再検索", ["MidiOut"] = "MIDI 出力",
			["MidiChannel"] = "チャンネル", ["Language"] = "言語", ["Mode"] = "Mode", ["ApplyPreset"] = "モードを適用",
			["AxisMonitor"] = "入力 / 軸設定", ["AxisMapping"] = "軸割り当て", ["Buttons"] = "ボタン割り当て", ["Calibration"] = "キャリブレーション",
			["StartCal"] = "記録開始", ["StopCal"] = "記録停止", ["CenterNow"] = "中央を記録", ["Save"] = "設定保存",
			["Enabled"] = "有効", ["Target"] = "用途", ["SourceAxis"] = "入力軸", ["MidiCc"] = "MIDI CC", ["Invert"] = "反転",
			["Min"] = "最小", ["Center"] = "中央", ["Max"] = "最大", ["Button"] = "ボタン", ["Input"] = "入力", ["Axis"] = "軸",
			["RangeMin"] = "最小%", ["RangeMax"] = "最大%", ["Active"] = "反応", ["Note"] = "Note", ["Momentary"] = "押している間",
			["DeadZone"] = "デッドゾーン", ["Smoothing"] = "平滑化", ["StatusReady"] = "準備完了", ["StatusSaved"] = "設定を保存しました",
			["StatusMidiOff"] = "MIDI 出力 OFF", ["StatusNoInput"] = "入力デバイス未接続",
			["StatusNoMidi"] = "MIDI 出力なし。仮想ポート用ドライバ（loopMIDI付属）導入後は内蔵ポートが自動作成されます", ["Preview"] = "送信", ["Raw"] = "Raw",
			["Normalized"] = "正規化", ["MidiEnabled"] = "MIDI ON", ["VirtualPort"] = "内蔵仮想ポート", ["Heartbeat"] = "VRC HB",
			["SleepAxisOutput"] = "待機中は軸MIDI送信を休止", ["IdleDelay"] = "スリープ待機", ["Seconds"] = "秒", ["IdleThreshold"] = "ノイズしきい値", ["StatusAxisSleeping"] = "軸MIDI送信 スリープ中"
			,["DeveloperMode"] = "開発者モード", ["CloseDeveloperMode"] = "開発者モード終了",
			["DeveloperHint"] = "任意のボタン・軸をMIDIへ直接送信します。AxisValueは軸の連続値、AxisRangeは指定範囲のON/OFFです。",
			["Name"] = "名前", ["AddMapping"] = "割り当て追加", ["RemoveMapping"] = "選択行を削除",
			["EasyAxisSetup"] = "かんたん軸設定", ["EasyAxisHint"] = "中央に戻してから開始してください",
			["EasyAxisCancelled"] = "かんたん軸設定を中止しました", ["EasyAxisComplete"] = "4軸の割り当てと方向を保存しました",
			["EasyAxisDetected"] = "{0}: Axis {1}（{2}）を検出。スティックを元の位置へ戻してください",
			["PromptYaw"] = "Yawを右へ倒してください", ["PromptThrottle"] = "Throttleを上へ動かしてください",
			["PromptRoll"] = "Rollを右へ倒してください", ["PromptPitch"] = "Pitchを前へ倒してください",
			["Yaw"] = "Yaw", ["Throttle"] = "Throttle", ["Roll"] = "Roll", ["Pitch"] = "Pitch",
			["Normal"] = "正方向", ["Inverted"] = "反転"
			,["TestSignal"] = "テスト", ["SendTest"] = "押して送信", ["StatusTestSending"] = "テスト信号を送信中"
		},
		["en"] = new()
		{
			["Reset"] = "Reset", ["TimeAttackReset"] = "Time Attack Reset", ["FlipOver"] = "Flip", ["Fire"] = "Fire",
			["Custom1"] = "Custom 1", ["Custom2"] = "Custom 2", ["AxisRange"] = "Axis range",
			["AssignmentHint"] = "Press Learn, then press the desired button or move a switch axis. Axis range is created around its current position.",
			["Learn"] = "Learn", ["Learning"] = "Listening…", ["CancelLearn"] = "Cancel", ["StatusLearning"] = "Waiting for input: press a button or move the desired axis (Esc to cancel)",
			["StatusLearnedButton"] = "Assigned button B{0}", ["StatusLearnedAxis"] = "Assigned Axis {0}, {1}–{2}%",
			["AppTitle"] = "UDGPD＋", ["Device"] = "Input Device", ["Refresh"] = "Rescan Devices", ["MidiOut"] = "MIDI Output",
			["MidiChannel"] = "Channel", ["Language"] = "Language", ["Mode"] = "Mode", ["ApplyPreset"] = "Apply Mode Preset",
			["AxisMonitor"] = "Input / Axis Setup", ["AxisMapping"] = "Axis Mapping", ["Buttons"] = "Button Mapping", ["Calibration"] = "Calibration",
			["StartCal"] = "Start Capture", ["StopCal"] = "Stop Capture", ["CenterNow"] = "Capture Center", ["Save"] = "Save Settings",
			["Enabled"] = "Enabled", ["Target"] = "Target", ["SourceAxis"] = "Input Axis", ["MidiCc"] = "MIDI CC", ["Invert"] = "Invert",
			["Min"] = "Min", ["Center"] = "Center", ["Max"] = "Max", ["Button"] = "Button", ["Input"] = "Input", ["Axis"] = "Axis",
			["RangeMin"] = "Min%", ["RangeMax"] = "Max%", ["Active"] = "Active", ["Note"] = "Note", ["Momentary"] = "Momentary",
			["DeadZone"] = "Dead Zone", ["Smoothing"] = "Smoothing", ["StatusReady"] = "Ready", ["StatusSaved"] = "Settings saved",
			["StatusMidiOff"] = "MIDI output OFF", ["StatusNoInput"] = "No input device connected",
			["StatusNoMidi"] = "No MIDI output. Install the virtual-port driver (bundled with loopMIDI) for the built-in port", ["Preview"] = "Output", ["Raw"] = "Raw",
			["Normalized"] = "Normalized", ["MidiEnabled"] = "MIDI ON", ["VirtualPort"] = "built-in virtual port", ["Heartbeat"] = "VRC HB",
			["SleepAxisOutput"] = "Pause axis MIDI while idle", ["IdleDelay"] = "Sleep delay", ["Seconds"] = "sec", ["IdleThreshold"] = "Noise threshold", ["StatusAxisSleeping"] = "Axis MIDI sleeping"
			,["DeveloperMode"] = "Developer Mode", ["CloseDeveloperMode"] = "Close Developer Mode",
			["DeveloperHint"] = "Route any button or axis directly to MIDI. AxisValue sends continuous values; AxisRange sends on/off.",
			["Name"] = "Name", ["AddMapping"] = "Add Mapping", ["RemoveMapping"] = "Remove Selected",
			["EasyAxisSetup"] = "Easy Axis Setup", ["EasyAxisHint"] = "Center all sticks before starting",
			["EasyAxisCancelled"] = "Easy axis setup cancelled", ["EasyAxisComplete"] = "Saved four axis assignments and directions",
			["EasyAxisDetected"] = "{0}: detected Axis {1} ({2}). Return the stick to its starting position",
			["PromptYaw"] = "Move Yaw right", ["PromptThrottle"] = "Move Throttle up",
			["PromptRoll"] = "Move Roll right", ["PromptPitch"] = "Move Pitch forward",
			["Yaw"] = "Yaw", ["Throttle"] = "Throttle", ["Roll"] = "Roll", ["Pitch"] = "Pitch",
			["Normal"] = "normal", ["Inverted"] = "inverted"
			,["TestSignal"] = "Test", ["SendTest"] = "Hold to Send", ["StatusTestSending"] = "Sending test signal"
		}
	};

	public static string Get(string language, string key)
	{
		if (Data.TryGetValue(language, out var languageData) && languageData.TryGetValue(key, out var value)) return value;
		return Data["en"].TryGetValue(key, out var fallback) ? fallback : key;
	}
}

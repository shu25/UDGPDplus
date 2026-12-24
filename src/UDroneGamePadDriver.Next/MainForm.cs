using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace UDroneGamePadDriver.Next;

public sealed class MainForm : Form
{
	private readonly AppSettings settings = AppSettings.Load();

	private readonly JoystickReader joystick = new JoystickReader();

	private readonly MidiOutput midi = new MidiOutput();

	private readonly Timer pollTimer = new Timer();

	private readonly AxisMeterControl[] rawBars = new AxisMeterControl[8];

	private readonly Label[] rawLabels = new Label[8];

	private readonly Label[] buttonIndicators = new Label[32];

	private readonly bool[] previousActionInputs = new bool[32];

	private readonly bool[] toggledButtons = new bool[32];

	private readonly ButtonBinding?[] activeOutputs = new ButtonBinding[32];

	private readonly ActionInputGate actionInputGate = new ActionInputGate();

	private readonly long[] pendingPulseReleaseMs = new long[32];

	private readonly double[] smoothedValues = new double[8];

	private readonly double[] normalizedValues = new double[8];

	private readonly Stopwatch clock = Stopwatch.StartNew();

	private readonly AxisIdlePolicy axisIdlePolicy = new AxisIdlePolicy();

	private JoystickDeviceInfo? selectedDevice;

	private int missingInputTicks;

	private long lastUiUpdateMs;

	private string lastStatusText = "";

	private long statusHoldUntilMs;

	private ComboBox deviceCombo;

	private ComboBox midiCombo;

	private ComboBox languageCombo;

	private ComboBox modeCombo;

	private CheckBox midiOutputCheck;

	private TrackBar deadZoneSlider;

	private TrackBar smoothingSlider;

	private CheckBox sleepAxisOutputCheck;

	private NumericUpDown axisIdleThresholdInput;

	private NumericUpDown axisIdleDelayInput;

	private DataGridView axisGrid;

	private DataGridView buttonGrid;

	private DataGridView calibrationGrid;

	private TabControl mainTabs;

	private TabPage developerTab;

	private DataGridView developerGrid;

	private readonly Dictionary<MidiMapping, bool> previousAdvancedInputs = new();

	private readonly Dictionary<MidiMapping, int> previousAdvancedValues = new();

	private Label statusLabel;

	private Button captureButton;

	private StickPreviewControl stickPreview;

	private bool isCapturingCalibration;

	private bool isUpdatingUi;

	private bool isDropDownOpen;

	private ButtonBinding? manualTestOutput;

	private int manualTestRow = -1;

	private Button axisWizardButton;

	private Label axisWizardLabel;

	private int axisWizardStep = -1;

	private bool axisWizardWaitingForNeutral;

	private int axisWizardAssignedAxis = -1;

	private JoystickState? axisWizardBaseline;

	private static readonly AxisTarget[] AxisWizardTargets = { AxisTarget.Yaw, AxisTarget.Throttle, AxisTarget.Roll, AxisTarget.Pitch };

	private int learningButtonRow = -1;

	private JoystickState? learningStartState;

	public MainForm()
	{
		Text = T("AppTitle");
		MinimumSize = new Size(1120, 760);
		base.Size = new Size(1240, 820);
		base.StartPosition = FormStartPosition.CenterScreen;
		BackColor = Color.White;
		ForeColor = Color.Black;
		Font = new Font("Segoe UI", 9f);
		base.Icon = BuildIcon();
		KeyPreview = true;
		KeyDown += delegate(object? _, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Escape && learningButtonRow >= 0)
			{
				StopLearning();
				e.Handled = true;
			}
		};
		BuildUi();
		RefreshDevices();
		RefreshMidiDevices();
		LoadSettingsToUi();
		NativeMethods.timeBeginPeriod(1u);
		pollTimer.Interval = Math.Clamp(settings.PollIntervalMs, 10, 100);
		pollTimer.Tick += delegate
		{
			Poll();
		};
		pollTimer.Start();
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		CommitEdits();
		pollTimer.Stop();
		ReleaseActions();
		settings.Save();
		NativeMethods.timeEndPeriod(1u);
		midi.Dispose();
		joystick.Dispose();
		base.OnFormClosing(e);
	}

	private void BuildUi()
	{
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 1,
			RowCount = 3,
			Padding = new Padding(12)
		};
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 88f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
		base.Controls.Add(tableLayoutPanel);
		tableLayoutPanel.Controls.Add(BuildHeader(), 0, 0);
		mainTabs = new TabControl
		{
			Dock = DockStyle.Fill
		};
		mainTabs.TabPages.Add(BuildInputTab());
		mainTabs.TabPages.Add(BuildCalibrationTab());
		mainTabs.TabPages.Add(BuildButtonTab());
		developerTab = BuildDeveloperTab();
		tableLayoutPanel.Controls.Add(mainTabs, 0, 1);
		statusLabel = new Label
		{
			Dock = DockStyle.Fill,
			TextAlign = ContentAlignment.MiddleLeft,
			Text = T("StatusReady"),
			BorderStyle = BorderStyle.FixedSingle,
			Padding = new Padding(8, 0, 0, 0)
		};
		tableLayoutPanel.Controls.Add(statusLabel, 0, 2);
	}

	private Control BuildHeader()
	{
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 10,
			RowCount = 2
		};
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90f));
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90f));
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60f));
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110f));
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90f));
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90f));
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90f));
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
		deviceCombo = new ComboBox
		{
			Dock = DockStyle.Fill,
			DropDownStyle = ComboBoxStyle.DropDownList
		};
		midiCombo = new ComboBox
		{
			Dock = DockStyle.Fill,
			DropDownStyle = ComboBoxStyle.DropDownList
		};
		languageCombo = new ComboBox
		{
			Dock = DockStyle.Fill,
			DropDownStyle = ComboBoxStyle.DropDownList
		};
		languageCombo.Items.AddRange(new object[2] { "日本語", "English" });
		WatchDropDown(deviceCombo);
		WatchDropDown(midiCombo);
		WatchDropDown(languageCombo);
		languageCombo.SelectedIndexChanged += delegate
		{
			if (!isUpdatingUi)
			{
				settings.Language = ((languageCombo.SelectedIndex == 1) ? "en" : "ja");
				ApplyLanguage();
			}
		};
		midiOutputCheck = new CheckBox
		{
			Dock = DockStyle.Fill,
			Text = T("MidiEnabled"),
			Checked = settings.MidiOutputEnabled,
			TextAlign = ContentAlignment.MiddleLeft
		};
		midiOutputCheck.CheckedChanged += delegate
		{
			ReleaseActions();
			settings.MidiOutputEnabled = midiOutputCheck.Checked;
		};
		Button button = CreateButton(T("Refresh"));
		button.Click += delegate
		{
			RefreshDevices();
			RefreshMidiDevices();
		};
		Button button2 = CreateButton(T("Save"));
		button2.Click += delegate
		{
			SaveSettingsNow();
		};
		Button developerButton = CreateButton(T("DeveloperMode"));
		developerButton.Click += delegate
		{
			ToggleDeveloperMode(developerButton);
		};
		tableLayoutPanel.Controls.Add(CreateLabel(T("Device")), 0, 0);
		tableLayoutPanel.Controls.Add(deviceCombo, 1, 0);
		tableLayoutPanel.Controls.Add(CreateLabel(T("MidiOut")), 2, 0);
		tableLayoutPanel.Controls.Add(midiCombo, 3, 0);
		tableLayoutPanel.Controls.Add(CreateLabel(T("Language")), 4, 0);
		tableLayoutPanel.Controls.Add(languageCombo, 5, 0);
		tableLayoutPanel.Controls.Add(midiOutputCheck, 6, 0);
		tableLayoutPanel.Controls.Add(button2, 9, 0);
		modeCombo = new ComboBox
		{
			Dock = DockStyle.Fill,
			DropDownStyle = ComboBoxStyle.DropDownList
		};
		modeCombo.Items.AddRange(new object[4] { "Mode 1", "Mode 2", "Mode 3", "Mode 4" });
		WatchDropDown(modeCombo);
		Button button3 = CreateButton(T("ApplyPreset"));
		button3.Click += delegate
		{
			settings.ApplyPreset($"mode{modeCombo.SelectedIndex + 1}");
			BindAxisGrid();
			BindCalibrationGrid();
		};
		deadZoneSlider = BuildSlider(0, 25, settings.DeadZonePercent);
		smoothingSlider = BuildSlider(0, 95, settings.SmoothingPercent);
		deadZoneSlider.ValueChanged += delegate
		{
			settings.DeadZonePercent = deadZoneSlider.Value;
		};
		smoothingSlider.ValueChanged += delegate
		{
			settings.SmoothingPercent = smoothingSlider.Value;
		};
		tableLayoutPanel.Controls.Add(CreateLabel(T("Mode")), 0, 1);
		tableLayoutPanel.Controls.Add(modeCombo, 1, 1);
		tableLayoutPanel.Controls.Add(button3, 2, 1);
		tableLayoutPanel.Controls.Add(button, 3, 1);
		tableLayoutPanel.Controls.Add(CreateLabel(T("DeadZone")), 4, 1);
		tableLayoutPanel.Controls.Add(deadZoneSlider, 5, 1);
		tableLayoutPanel.Controls.Add(CreateLabel(T("Smoothing")), 6, 1);
		tableLayoutPanel.Controls.Add(smoothingSlider, 7, 1);
		tableLayoutPanel.Controls.Add(developerButton, 9, 1);
		midiCombo.SelectedIndexChanged += delegate
		{
			if (midiCombo.SelectedItem is MidiDeviceInfo midiDeviceInfo)
			{
				settings.MidiDeviceId = midiDeviceInfo.Id;
				ReleaseActions();
				midi.Open(midiDeviceInfo.Id);
			}
		};
		deviceCombo.SelectedIndexChanged += delegate
		{
			if (deviceCombo.SelectedItem is JoystickDeviceInfo joystickDeviceInfo)
			{
				selectedDevice = joystickDeviceInfo;
				ReleaseActions();
				settings.DeviceKind = joystickDeviceInfo.Kind;
				settings.DeviceId = joystickDeviceInfo.Id;
			}
		};
		return tableLayoutPanel;
	}

	private TabPage BuildInputTab()
	{
		TabPage tabPage = new TabPage(T("AxisMonitor"));
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 2,
			RowCount = 3,
			Padding = new Padding(10)
		};
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46f));
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 270f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		tabPage.Controls.Add(tableLayoutPanel);
		FlowLayoutPanel idleOptions = new FlowLayoutPanel
		{
			Dock = DockStyle.Fill,
			FlowDirection = FlowDirection.LeftToRight,
			WrapContents = false
		};
		sleepAxisOutputCheck = new CheckBox
		{
			AutoSize = true,
			Text = T("SleepAxisOutput"),
			Checked = settings.SleepAxisOutputWhenIdle,
			Margin = new Padding(3, 8, 12, 0)
		};
		axisIdleThresholdInput = new NumericUpDown
		{
			Minimum = 0,
			Maximum = 10,
			Value = settings.AxisIdleThresholdPercent,
			Width = 50,
			Margin = new Padding(3, 5, 3, 0)
		};
		axisIdleDelayInput = new NumericUpDown
		{
			Minimum = 0.1m,
			Maximum = 60m,
			DecimalPlaces = 1,
			Increment = 0.1m,
			Value = settings.AxisIdleDelayMs / 1000m,
			Width = 65,
			Margin = new Padding(3, 5, 3, 0)
		};
		sleepAxisOutputCheck.CheckedChanged += delegate
		{
			settings.SleepAxisOutputWhenIdle = sleepAxisOutputCheck.Checked;
			axisIdleThresholdInput.Enabled = sleepAxisOutputCheck.Checked;
			axisIdleDelayInput.Enabled = sleepAxisOutputCheck.Checked;
			axisIdlePolicy.Reset();
		};
		axisIdleThresholdInput.ValueChanged += delegate
		{
			settings.AxisIdleThresholdPercent = (int)axisIdleThresholdInput.Value;
			axisIdlePolicy.Reset();
		};
		axisIdleDelayInput.ValueChanged += delegate
		{
			settings.AxisIdleDelayMs = (int)Math.Round(axisIdleDelayInput.Value * 1000m);
			axisIdlePolicy.Reset();
		};
		axisIdleThresholdInput.Enabled = sleepAxisOutputCheck.Checked;
		axisIdleDelayInput.Enabled = sleepAxisOutputCheck.Checked;
		idleOptions.Controls.Add(sleepAxisOutputCheck);
		idleOptions.Controls.Add(CreateLabel(T("IdleDelay")));
		idleOptions.Controls.Add(axisIdleDelayInput);
		idleOptions.Controls.Add(CreateLabel(T("Seconds")));
		idleOptions.Controls.Add(CreateLabel(T("IdleThreshold")));
		idleOptions.Controls.Add(axisIdleThresholdInput);
		idleOptions.Controls.Add(CreateLabel("%"));
		tableLayoutPanel.SetColumnSpan(idleOptions, 2);
		tableLayoutPanel.Controls.Add(idleOptions, 0, 0);
		stickPreview = new StickPreviewControl
		{
			Dock = DockStyle.Fill
		};
		tableLayoutPanel.Controls.Add(stickPreview, 0, 1);
		GroupBox groupBox = CreateGroup(T("Raw"));
		TableLayoutPanel tableLayoutPanel2 = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 3,
			RowCount = 8
		};
		tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70f));
		tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80f));
		for (int i = 0; i < 8; i++)
		{
			tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Percent, 12.5f));
			rawBars[i] = new AxisMeterControl
			{
				Dock = DockStyle.Fill
			};
			rawLabels[i] = CreateLabel("0");
			tableLayoutPanel2.Controls.Add(CreateLabel($"Axis {i}"), 0, i);
			tableLayoutPanel2.Controls.Add(rawBars[i], 1, i);
			tableLayoutPanel2.Controls.Add(rawLabels[i], 2, i);
		}
		groupBox.Controls.Add(tableLayoutPanel2);
		tableLayoutPanel.Controls.Add(groupBox, 1, 1);
		axisGrid = BuildAxisGrid();
		GroupBox groupBox2 = CreateGroup(T("AxisMapping"));
		groupBox2.Controls.Add(axisGrid);
		tableLayoutPanel.SetColumnSpan(groupBox2, 2);
		tableLayoutPanel.Controls.Add(groupBox2, 0, 2);
		BindAxisGrid();
		return tabPage;
	}

	private DataGridView BuildAxisGrid()
	{
		DataGridView grid = BuildGrid();
		grid.Columns.Add(new DataGridViewCheckBoxColumn
		{
			DataPropertyName = "Enabled",
			HeaderText = T("Enabled"),
			Width = 60
		});
		grid.Columns.Add(new DataGridViewTextBoxColumn
		{
			DataPropertyName = "Target",
			HeaderText = T("Target"),
			ReadOnly = true,
			Width = 110
		});
		grid.Columns.Add(new DataGridViewComboBoxColumn
		{
			DataPropertyName = "SourceAxis",
			HeaderText = T("SourceAxis"),
			DataSource = Enumerable.Range(0, 8).ToList(),
			Width = 90
		});
		grid.Columns.Add(new DataGridViewTextBoxColumn
		{
			DataPropertyName = "MidiChannel",
			HeaderText = T("MidiChannel"),
			Width = 90
		});
		grid.Columns.Add(new DataGridViewCheckBoxColumn
		{
			DataPropertyName = "Invert",
			HeaderText = T("Invert"),
			Width = 70
		});
		grid.Columns.Add(new DataGridViewTextBoxColumn
		{
			Name = "Preview",
			HeaderText = T("Preview"),
			ReadOnly = true,
			Width = 80
		});
		grid.CurrentCellDirtyStateChanged += delegate
		{
			if (grid.IsCurrentCellDirty)
			{
				grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
			}
		};
		return grid;
	}

	private TabPage BuildCalibrationTab()
	{
		TabPage tabPage = new TabPage(T("Calibration"));
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			RowCount = 2,
			Padding = new Padding(10)
		};
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		tabPage.Controls.Add(tableLayoutPanel);
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Fill,
			FlowDirection = FlowDirection.LeftToRight
		};
		captureButton = CreateButton(T("StartCal"));
		captureButton.Click += delegate
		{
			ToggleCalibrationCapture();
		};
		Button button = CreateButton(T("CenterNow"));
		button.Click += delegate
		{
			CaptureCenter();
		};
		Button button2 = CreateButton(T("Save"));
		button2.Click += delegate
		{
			CommitEdits();
			settings.Save();
		};
		axisWizardButton = CreateButton(T("EasyAxisSetup"));
		axisWizardButton.Click += delegate { ToggleAxisWizard(); };
		axisWizardLabel = new Label
		{
			AutoSize = true,
			Margin = new Padding(12, 8, 0, 0),
			ForeColor = Color.DarkBlue,
			Text = T("EasyAxisHint")
		};
		flowLayoutPanel.Controls.Add(axisWizardButton);
		flowLayoutPanel.Controls.Add(captureButton);
		flowLayoutPanel.Controls.Add(button);
		flowLayoutPanel.Controls.Add(button2);
		flowLayoutPanel.Controls.Add(axisWizardLabel);
		tableLayoutPanel.Controls.Add(flowLayoutPanel, 0, 0);
		calibrationGrid = BuildGrid();
		calibrationGrid.Columns.Add(new DataGridViewTextBoxColumn
		{
			DataPropertyName = "Target",
			HeaderText = T("Target"),
			ReadOnly = true,
			Width = 120
		});
		calibrationGrid.Columns.Add(new DataGridViewTextBoxColumn
		{
			DataPropertyName = "Min",
			HeaderText = T("Min"),
			Width = 110
		});
		calibrationGrid.Columns.Add(new DataGridViewTextBoxColumn
		{
			DataPropertyName = "Center",
			HeaderText = T("Center"),
			Width = 110
		});
		calibrationGrid.Columns.Add(new DataGridViewTextBoxColumn
		{
			DataPropertyName = "Max",
			HeaderText = T("Max"),
			Width = 110
		});
		tableLayoutPanel.Controls.Add(calibrationGrid, 0, 1);
		BindCalibrationGrid();
		return tabPage;
	}

	private TabPage BuildButtonTab()
	{
		TabPage tabPage = new TabPage(T("Buttons"));
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 1,
			RowCount = 3,
			Padding = new Padding(10)
		};
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 145f));
		tabPage.Controls.Add(tableLayoutPanel);
		tableLayoutPanel.Controls.Add(CreateLabel(T("AssignmentHint")), 0, 0);
		buttonGrid = BuildGrid();
		buttonGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
		buttonGrid.RowTemplate.Height = 42;
		buttonGrid.Columns.Add(new DataGridViewTextBoxColumn
		{
			Name = "ActionName",
			HeaderText = T("Target"),
			ReadOnly = true,
			Frozen = true,
			Width = 190
		});
		buttonGrid.Columns.Add(new DataGridViewButtonColumn
		{
			Name = "Learn",
			HeaderText = T("Learn"),
			Text = T("Learn"),
			UseColumnTextForButtonValue = true,
			Width = 90
		});
		buttonGrid.Columns.Add(new DataGridViewCheckBoxColumn
		{
			DataPropertyName = "Enabled",
			HeaderText = T("Enabled"),
			Width = 70
		});
		buttonGrid.Columns.Add(new DataGridViewCheckBoxColumn
		{
			Name = "InputButton",
			HeaderText = T("Button"),
			ReadOnly = true,
			Width = 70
		});
		buttonGrid.Columns.Add(new DataGridViewCheckBoxColumn
		{
			Name = "InputAxisRange",
			HeaderText = T("AxisRange"),
			ReadOnly = true,
			Width = 85
		});
		buttonGrid.Columns.Add(new DataGridViewComboBoxColumn
		{
			DataPropertyName = "Button",
			HeaderText = T("Button"),
			DataSource = Enumerable.Range(0, 32).ToList(),
			Width = 80
		});
		buttonGrid.Columns.Add(new DataGridViewComboBoxColumn
		{
			DataPropertyName = "Axis",
			HeaderText = T("Axis"),
			DataSource = Enumerable.Range(0, 8).ToList(),
			Width = 70
		});
		buttonGrid.Columns.Add(new DataGridViewTextBoxColumn
		{
			DataPropertyName = "RangeMinPercent",
			HeaderText = T("RangeMin"),
			Width = 70
		});
		buttonGrid.Columns.Add(new DataGridViewTextBoxColumn
		{
			DataPropertyName = "RangeMaxPercent",
			HeaderText = T("RangeMax"),
			Width = 70
		});
		buttonGrid.Columns.Add(new DataGridViewTextBoxColumn
		{
			DataPropertyName = "MidiChannel",
			HeaderText = T("MidiChannel"),
			Width = 80
		});
		buttonGrid.Columns.Add(new DataGridViewTextBoxColumn
		{
			DataPropertyName = "Note",
			HeaderText = T("Note"),
			Width = 80
		});
		buttonGrid.Columns.Add(new DataGridViewCheckBoxColumn
		{
			DataPropertyName = "Momentary",
			HeaderText = T("Momentary"),
			Width = 120
		});
		buttonGrid.Columns.Add(new DataGridViewTextBoxColumn
		{
			Name = "Active",
			HeaderText = T("Active"),
			ReadOnly = true,
			Width = 70
		});
		buttonGrid.Columns.Add(new DataGridViewButtonColumn
		{
			Name = "TestSignal",
			HeaderText = T("TestSignal"),
			Text = T("SendTest"),
			UseColumnTextForButtonValue = true,
			Width = 90
		});
		buttonGrid.CurrentCellDirtyStateChanged += delegate
		{
			if (buttonGrid.IsCurrentCellDirty)
			{
				buttonGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
			}
		};
		buttonGrid.CellContentClick += delegate(object? _, DataGridViewCellEventArgs e)
		{
			if (e.RowIndex < 0 || e.ColumnIndex < 0)
				return;

			string columnName = buttonGrid.Columns[e.ColumnIndex].Name;
			if (columnName == "Learn")
			{
				StartLearning(e.RowIndex);
			}
			else if (columnName == "InputButton" || columnName == "InputAxisRange")
			{
				CommitEdits();
				settings.Buttons[e.RowIndex].InputKind = columnName == "InputButton"
					? ActionInputKind.Button
					: ActionInputKind.AxisRange;
				ReleaseActions();
				buttonGrid.InvalidateRow(e.RowIndex);
			}
		};
		buttonGrid.CellMouseDown += delegate(object? _, DataGridViewCellMouseEventArgs e)
		{
			if (e.RowIndex >= 0 && buttonGrid.Columns[e.ColumnIndex].Name == "TestSignal")
				BeginManualTest(e.RowIndex);
		};
		buttonGrid.CellMouseUp += delegate(object? _, DataGridViewCellMouseEventArgs e)
		{
			if (manualTestRow >= 0) EndManualTest();
		};
		buttonGrid.MouseLeave += delegate { EndManualTest(); };
		buttonGrid.CellValueChanged += delegate(object? _, DataGridViewCellEventArgs e)
		{
			if (e.RowIndex >= 0 && e.ColumnIndex > 1 && !(buttonGrid.Columns[e.ColumnIndex].Name == "Active"))
			{
				ReleaseActions();
				buttonGrid.InvalidateRow(e.RowIndex);
			}
		};
		buttonGrid.CellFormatting += delegate(object? _, DataGridViewCellFormattingEventArgs e)
		{
			if (e.RowIndex >= 0)
			{
				if (buttonGrid.Columns[e.ColumnIndex].Name == "ActionName")
				{
					e.Value = T((new string[6] { "Reset", "TimeAttackReset", "FlipOver", "Fire", "Custom1", "Custom2" })[e.RowIndex]);
					e.FormattingApplied = true;
				}
				ButtonBinding buttonBinding = settings.Buttons[e.RowIndex];
				string columnName = buttonGrid.Columns[e.ColumnIndex].Name;
				if (columnName == "InputButton" || columnName == "InputAxisRange")
				{
					e.Value = columnName == "InputButton"
						? buttonBinding.InputKind == ActionInputKind.Button
						: buttonBinding.InputKind == ActionInputKind.AxisRange;
					e.FormattingApplied = true;
					return;
				}
				string dataPropertyName = buttonGrid.Columns[e.ColumnIndex].DataPropertyName;
				bool flag = dataPropertyName == "Button" && buttonBinding.InputKind != ActionInputKind.Button;
				if (!flag)
				{
					bool flag2;
					switch (dataPropertyName)
					{
					case "Axis":
					case "RangeMinPercent":
					case "RangeMaxPercent":
						flag2 = true;
						break;
					default:
						flag2 = false;
						break;
					}
					flag = flag2 && buttonBinding.InputKind != ActionInputKind.AxisRange;
				}
				bool flag3 = flag;
				if (!flag3)
				{
					bool flag2 = ((dataPropertyName == "Note" || dataPropertyName == "MidiChannel") ? true : false);
					flag3 = flag2 && buttonBinding.Action != ButtonAction.CustomNote;
				}
				if (!flag3 && dataPropertyName == "Momentary" && (buttonBinding.Action is ButtonAction.Reset or ButtonAction.TimeAttackReset))
					flag3 = true;
				bool flag4 = flag3;
				buttonGrid.Rows[e.RowIndex].Cells[e.ColumnIndex].ReadOnly = buttonGrid.Columns[e.ColumnIndex].Name == "ActionName" || flag4 || buttonGrid.Columns[e.ColumnIndex].ReadOnly;
				if (flag4)
				{
					e.CellStyle.ForeColor = Color.Gray;
				}
			}
		};
		tableLayoutPanel.Controls.Add(buttonGrid, 0, 1);
		GroupBox groupBox = CreateGroup(T("Buttons"));
		TableLayoutPanel tableLayoutPanel2 = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 8,
			RowCount = 4
		};
		for (int num = 0; num < 4; num++)
		{
			tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
		}
		for (int num2 = 0; num2 < 8; num2++)
		{
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12.5f));
		}
		for (int num3 = 0; num3 < 32; num3++)
		{
			buttonIndicators[num3] = new Label
			{
				Dock = DockStyle.Fill,
				Text = $"B{num3}",
				TextAlign = ContentAlignment.MiddleCenter,
				BorderStyle = BorderStyle.FixedSingle,
				Margin = new Padding(3),
				BackColor = Color.White,
				ForeColor = Color.Black
			};
			tableLayoutPanel2.Controls.Add(buttonIndicators[num3], num3 % 8, num3 / 8);
		}
		groupBox.Controls.Add(tableLayoutPanel2);
		tableLayoutPanel.Controls.Add(groupBox, 0, 2);
		BindButtonGrid();
		return tabPage;
	}

	private TabPage BuildDeveloperTab()
	{
		TabPage page = new TabPage(T("DeveloperMode"));
		TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, Padding = new Padding(10) };
		layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));
		page.Controls.Add(layout);
		layout.Controls.Add(CreateLabel(T("DeveloperHint")), 0, 0);

		developerGrid = BuildGrid();
		developerGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
		developerGrid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = "Enabled", HeaderText = T("Enabled"), Width = 55 });
		developerGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Name", HeaderText = T("Name"), Width = 120 });
		developerGrid.Columns.Add(new DataGridViewComboBoxColumn { DataPropertyName = "InputKind", HeaderText = T("Input"), DataSource = Enum.GetValues<ActionInputKind>(), Width = 100 });
		developerGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Button", HeaderText = T("Button"), Width = 60 });
		developerGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Axis", HeaderText = T("Axis"), Width = 50 });
		developerGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "RangeMinPercent", HeaderText = T("RangeMin"), Width = 60 });
		developerGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "RangeMaxPercent", HeaderText = T("RangeMax"), Width = 60 });
		developerGrid.Columns.Add(new DataGridViewComboBoxColumn { DataPropertyName = "MessageKind", HeaderText = "MIDI", DataSource = Enum.GetValues<MidiMessageKind>(), Width = 125 });
		developerGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "MidiChannel", HeaderText = T("MidiChannel"), Width = 70 });
		developerGrid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Number", HeaderText = "Note/CC", Width = 70 });
		layout.Controls.Add(developerGrid, 0, 1);

		FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
		Button add = CreateButton(T("AddMapping"));
		add.Click += delegate
		{
			CommitEdits();
			settings.AdvancedMidiMappings.Add(new MidiMapping { Name = $"Mapping {settings.AdvancedMidiMappings.Count + 1}" });
			BindDeveloperGrid();
		};
		Button remove = CreateButton(T("RemoveMapping"));
		remove.Click += delegate
		{
			if (developerGrid.CurrentRow?.DataBoundItem is MidiMapping mapping)
			{
				settings.AdvancedMidiMappings.Remove(mapping);
				BindDeveloperGrid();
			}
		};
		buttons.Controls.Add(add);
		buttons.Controls.Add(remove);
		layout.Controls.Add(buttons, 0, 2);
		BindDeveloperGrid();
		return page;
	}

	private void ToggleDeveloperMode(Button button)
	{
		if (mainTabs.TabPages.Contains(developerTab))
		{
			mainTabs.TabPages.Remove(developerTab);
			button.Text = T("DeveloperMode");
		}
		else
		{
			mainTabs.TabPages.Add(developerTab);
			mainTabs.SelectedTab = developerTab;
			button.Text = T("CloseDeveloperMode");
		}
	}

	private void BindDeveloperGrid()
	{
		if (developerGrid == null) return;
		developerGrid.DataSource = null;
		developerGrid.DataSource = settings.AdvancedMidiMappings;
	}

	private void Poll()
	{
		ReleaseDuePulses();
		bool flag = ShouldUpdateUi();
		bool updateInputUi = flag && mainTabs.SelectedIndex == 0;
		bool updateCalibrationUi = flag && mainTabs.SelectedIndex == 1;
		bool updateButtonUi = flag && mainTabs.SelectedIndex == 2;
		JoystickState joystickState = joystick.Read(selectedDevice);
		if (joystickState == null)
		{
			ReleaseActions();
			missingInputTicks++;
			if (missingInputTicks > 120 && !isDropDownOpen)
			{
				RefreshDevices();
				joystickState = joystick.Read(selectedDevice);
				missingInputTicks = 0;
				if (joystickState != null)
				{
					goto IL_007a;
				}
			}
			SetStatus(T("StatusNoInput"));
			return;
		}
		goto IL_007a;
		IL_007a:
		missingInputTicks = 0;
		bool sendAxes = axisIdlePolicy.ShouldSend(joystickState.Axes, clock.ElapsedMilliseconds,
			settings.SleepAxisOutputWhenIdle, settings.AxisIdleThresholdPercent, settings.AxisIdleDelayMs);
		HandleLearning(joystickState);
		HandleAxisWizard(joystickState);
		if (updateInputUi)
		{
			for (int i = 0; i < 8; i++)
			{
				int rawValue = joystickState.Axes[i];
				rawBars[i].RawValue = rawValue;
				rawLabels[i].Text = rawValue.ToString();
			}
		}
		if (isCapturingCalibration)
		{
			foreach (AxisBinding axis in settings.Axes)
			{
				int sourceAxis = axis.SourceAxis;
				if ((sourceAxis >= 0 && sourceAxis < 8) || 1 == 0)
				{
					int val = joystickState.Axes[axis.SourceAxis];
					axis.Min = Math.Min(axis.Min, val);
					axis.Max = Math.Max(axis.Max, val);
				}
			}
			if (updateCalibrationUi)
			{
				calibrationGrid.Refresh();
			}
		}
		for (int j = 0; j < settings.Axes.Count; j++)
		{
			AxisBinding axisBinding = settings.Axes[j];
			int num = ConvertAxis(joystickState, axisBinding, j);
			if (sendAxes && settings.MidiOutputEnabled && axisBinding.Enabled && j < 4)
			{
				midi.SendLegacyAxisValue(axisBinding.MidiChannel, num);
			}
			if (updateInputUi && axisGrid.Rows.Count > j)
			{
				axisGrid.Rows[j].Cells["Preview"].Value = $"{num >> 7:X2} {num & 0x7F:X2}";
			}
		}
		if (updateInputUi)
		{
			stickPreview.SetValues(GetNormalized(AxisTarget.Roll), GetNormalized(AxisTarget.Pitch), GetNormalized(AxisTarget.Yaw), GetNormalized(AxisTarget.Throttle));
		}
		if (updateButtonUi)
		{
			for (int k = 0; k < 32; k++)
			{
				bool flag2 = joystickState.IsButtonDown(k);
				buttonIndicators[k].BackColor = (flag2 ? Color.Black : Color.White);
				buttonIndicators[k].ForeColor = (flag2 ? Color.White : Color.Black);
			}
		}
		bool[] rawActionInputs = new bool[settings.Buttons.Count];
		for (int l = 0; l < settings.Buttons.Count; l++)
			rawActionInputs[l] = settings.Buttons[l].Enabled && IsActionInputActive(settings.Buttons[l], joystickState);

		bool[] allowedActionInputs = actionInputGate.Apply(rawActionInputs);

		for (int l = 0; l < settings.Buttons.Count; l++)
		{
			ButtonBinding buttonBinding = settings.Buttons[l];
			bool flag3 = allowedActionInputs[l];
			if (updateButtonUi && buttonGrid.Rows.Count > l && l != manualTestRow)
			{
				buttonGrid.Rows[l].Cells["Active"].Value = (flag3 ? "ON" : "");
				buttonGrid.Rows[l].Cells["Active"].Style.BackColor = (flag3 ? Color.Black : Color.White);
				buttonGrid.Rows[l].Cells["Active"].Style.ForeColor = (flag3 ? Color.White : Color.Black);
			}
			if (!settings.MidiOutputEnabled || !midi.IsOpen || l >= previousActionInputs.Length || flag3 == previousActionInputs[l])
			{
				continue;
			}
			previousActionInputs[l] = flag3;
			if (buttonBinding.Enabled && settings.MidiOutputEnabled)
			{
				if (ResetPulsePolicy.IsPulseAction(buttonBinding.Action))
				{
					if (flag3) StartResetPulse(l, buttonBinding);
					continue;
				}
				if (buttonBinding.Momentary)
				{
					SendButtonAction(buttonBinding, flag3);
					activeOutputs[l] = (flag3 ? Snapshot(buttonBinding) : null);
				}
				else if (flag3)
				{
					toggledButtons[l] = !toggledButtons[l];
					SendButtonAction(buttonBinding, toggledButtons[l]);
					activeOutputs[l] = (toggledButtons[l] ? Snapshot(buttonBinding) : null);
				}
			}
		}
		ProcessAdvancedMappings(joystickState);
		if (learningButtonRow >= 0)
			SetStatus(T("StatusLearning"));
		else if (clock.ElapsedMilliseconds >= statusHoldUntilMs)
			SetStatus((!settings.MidiOutputEnabled) ? T("StatusMidiOff") : (midi.IsOpen ? T(axisIdlePolicy.IsSleeping ? "StatusAxisSleeping" : "StatusReady") : T("StatusNoMidi")));
	}

	private void StartResetPulse(int rowIndex, ButtonBinding binding)
	{
		SendButtonAction(binding, down: true);
		activeOutputs[rowIndex] = Snapshot(binding);
		pendingPulseReleaseMs[rowIndex] = clock.ElapsedMilliseconds + ResetPulsePolicy.ReleaseDelayMs;
	}

	private void ReleaseDuePulses()
	{
		long now = clock.ElapsedMilliseconds;
		for (int i = 0; i < pendingPulseReleaseMs.Length; i++)
		{
			if (pendingPulseReleaseMs[i] <= 0 || now < pendingPulseReleaseMs[i]) continue;
			if (activeOutputs[i] != null) SendButtonAction(activeOutputs[i]!, down: false);
			activeOutputs[i] = null;
			if (i == manualTestRow) manualTestOutput = null;
			pendingPulseReleaseMs[i] = 0;
		}
	}

	private void ProcessAdvancedMappings(JoystickState state)
	{
		foreach (MidiMapping mapping in settings.AdvancedMidiMappings)
		{
			if (!mapping.Enabled || !settings.MidiOutputEnabled || !midi.IsOpen) continue;
			int axis = Math.Clamp(mapping.Axis, 0, 7);
			if (mapping.InputKind == ActionInputKind.AxisValue)
			{
				int raw = state.Axes[axis];
				int value = mapping.MessageKind == MidiMessageKind.Legacy14BitAxis ? raw / 4 : (int)Math.Round(raw / 65535.0 * 127.0);
				if (previousAdvancedValues.TryGetValue(mapping, out int previous) && previous == value) continue;
				previousAdvancedValues[mapping] = value;
				if (mapping.MessageKind == MidiMessageKind.Legacy14BitAxis) midi.SendLegacyAxisValue(mapping.MidiChannel, value);
				else if (mapping.MessageKind == MidiMessageKind.ControlChange) midi.SendControlChange(mapping.MidiChannel, mapping.Number, value);
				else midi.SendNote(mapping.MidiChannel, mapping.Number, value >= 64);
				continue;
			}

			bool active = mapping.InputKind == ActionInputKind.Button
				? state.IsButtonDown(Math.Clamp(mapping.Button, 0, 31))
				: IsAxisInRange(state.Axes[axis], mapping.RangeMinPercent, mapping.RangeMaxPercent);
			if (previousAdvancedInputs.TryGetValue(mapping, out bool previousActive) && previousActive == active) continue;
			previousAdvancedInputs[mapping] = active;
			if (mapping.MessageKind == MidiMessageKind.ControlChange) midi.SendControlChange(mapping.MidiChannel, mapping.Number, active ? 127 : 0);
			else midi.SendNote(mapping.MidiChannel, mapping.Number, active);
		}
	}

	private void BeginManualTest(int rowIndex)
	{
		if (manualTestRow == rowIndex) return;
		EndManualTest();
		CommitEdits();
		if (!settings.MidiOutputEnabled || !midi.IsOpen)
		{
			SetStatus(midi.IsOpen ? T("StatusMidiOff") : T("StatusNoMidi"));
			return;
		}
		if (rowIndex < 0 || rowIndex >= settings.Buttons.Count) return;
		manualTestOutput = Snapshot(settings.Buttons[rowIndex]);
		manualTestRow = rowIndex;
		if (ResetPulsePolicy.IsPulseAction(manualTestOutput.Action))
			StartResetPulse(rowIndex, manualTestOutput);
		else
			SendButtonAction(manualTestOutput, down: true);
		buttonGrid.Rows[rowIndex].Cells["Active"].Value = "TEST";
		buttonGrid.Rows[rowIndex].Cells["Active"].Style.BackColor = Color.DarkOrange;
		buttonGrid.Rows[rowIndex].Cells["Active"].Style.ForeColor = Color.White;
		SetStatus(T("StatusTestSending"));
	}

	private void EndManualTest()
	{
		int oldRow = manualTestRow;
		bool pulsePending = oldRow >= 0 && oldRow < pendingPulseReleaseMs.Length && pendingPulseReleaseMs[oldRow] > 0;
		if (manualTestOutput != null && !pulsePending) SendButtonAction(manualTestOutput, down: false);
		manualTestOutput = null;
		manualTestRow = -1;
		if (buttonGrid != null && oldRow >= 0 && oldRow < buttonGrid.Rows.Count)
		{
			buttonGrid.Rows[oldRow].Cells["Active"].Value = "";
			buttonGrid.Rows[oldRow].Cells["Active"].Style.BackColor = Color.White;
			buttonGrid.Rows[oldRow].Cells["Active"].Style.ForeColor = Color.Black;
		}
	}

	private static bool IsAxisInRange(int raw, int first, int second)
	{
		double percent = raw / 65535.0 * 100.0;
		return percent >= Math.Min(first, second) && percent <= Math.Max(first, second);
	}

	private void ToggleAxisWizard()
	{
		if (axisWizardStep >= 0)
		{
			StopAxisWizard(T("EasyAxisCancelled"));
			return;
		}
		JoystickState? state = joystick.Read(selectedDevice);
		if (state == null)
		{
			axisWizardLabel.Text = T("StatusNoInput");
			return;
		}
		axisWizardStep = 0;
		axisWizardWaitingForNeutral = false;
		axisWizardBaseline = state;
		axisWizardButton.Text = T("CancelLearn");
		ShowAxisWizardPrompt();
	}

	private void HandleAxisWizard(JoystickState state)
	{
		if (axisWizardStep < 0 || axisWizardBaseline == null) return;

		if (axisWizardWaitingForNeutral)
		{
			if (axisWizardAssignedAxis >= 0 && Math.Abs(state.Axes[axisWizardAssignedAxis] - axisWizardBaseline.Axes[axisWizardAssignedAxis]) <= 4000)
			{
				axisWizardStep++;
				if (axisWizardStep >= AxisWizardTargets.Length)
				{
					BindAxisGrid();
					BindCalibrationGrid();
					settings.Save();
					StopAxisWizard(T("EasyAxisComplete"));
					return;
				}
				axisWizardBaseline = state;
				axisWizardWaitingForNeutral = false;
				ShowAxisWizardPrompt();
			}
			return;
		}

		int bestAxis = -1;
		int signedDelta = 0;
		for (int axis = 0; axis < Math.Min(8, state.Axes.Length); axis++)
		{
			int delta = state.Axes[axis] - axisWizardBaseline.Axes[axis];
			if (Math.Abs(delta) > Math.Abs(signedDelta))
			{
				bestAxis = axis;
				signedDelta = delta;
			}
		}
		if (bestAxis < 0 || Math.Abs(signedDelta) < 10000) return;

		AxisTarget target = AxisWizardTargets[axisWizardStep];
		AxisBinding? binding = settings.Axes.FirstOrDefault(axis => axis.Target == target);
		if (binding == null) return;
		binding.SourceAxis = bestAxis;
		binding.Invert = signedDelta < 0;
		binding.Center = Math.Clamp(axisWizardBaseline.Axes[bestAxis], binding.Min, binding.Max);
		binding.Enabled = true;
		axisWizardAssignedAxis = bestAxis;
		axisWizardWaitingForNeutral = true;
		axisWizardLabel.Text = string.Format(T("EasyAxisDetected"), T(target.ToString()), bestAxis, binding.Invert ? T("Inverted") : T("Normal"));
	}

	private void ShowAxisWizardPrompt()
	{
		AxisTarget target = AxisWizardTargets[axisWizardStep];
		axisWizardLabel.Text = T(target switch
		{
			AxisTarget.Yaw => "PromptYaw",
			AxisTarget.Throttle => "PromptThrottle",
			AxisTarget.Roll => "PromptRoll",
			_ => "PromptPitch"
		});
	}

	private void StopAxisWizard(string message)
	{
		axisWizardStep = -1;
		axisWizardWaitingForNeutral = false;
		axisWizardAssignedAxis = -1;
		axisWizardBaseline = null;
		axisWizardButton.Text = T("EasyAxisSetup");
		axisWizardLabel.Text = message;
	}

	private void StartLearning(int rowIndex)
	{
		if (rowIndex < 0 || rowIndex >= settings.Buttons.Count)
			return;

		CommitEdits();
		learningButtonRow = rowIndex;
		// DirectInput can occasionally miss a single poll while focus is moving
		// from the grid button.  A null baseline is completed by HandleLearning
		// on the next successful poll instead of leaving learning stuck forever.
		learningStartState = joystick.Read(selectedDevice);
		ReleaseActions();
		buttonGrid.Rows[rowIndex].Cells["Learn"].Value = T("Learning");
		SetStatus(T("StatusLearning"));
	}

	private void StopLearning()
	{
		int oldRow = learningButtonRow;
		learningButtonRow = -1;
		learningStartState = null;
		if (oldRow >= 0 && oldRow < buttonGrid.Rows.Count)
			buttonGrid.Rows[oldRow].Cells["Learn"].Value = T("Learn");
		SetStatus(T("StatusReady"));
	}

	private void HandleLearning(JoystickState state)
	{
		if (learningButtonRow < 0 || learningButtonRow >= settings.Buttons.Count)
			return;

		if (learningStartState == null)
		{
			learningStartState = state;
			return;
		}

		for (int button = 0; button < 32; button++)
		{
			if (state.IsButtonDown(button) && !learningStartState.IsButtonDown(button))
			{
				ButtonBinding binding = settings.Buttons[learningButtonRow];
				binding.InputKind = ActionInputKind.Button;
				binding.Button = button;
				binding.Enabled = true;
				FinishLearning(string.Format(T("StatusLearnedButton"), button));
				return;
			}
		}

		int movedAxis = -1;
		int largestDelta = 0;
		for (int axis = 0; axis < Math.Min(8, state.Axes.Length); axis++)
		{
			int delta = Math.Abs(state.Axes[axis] - learningStartState.Axes[axis]);
			if (delta > largestDelta)
			{
				largestDelta = delta;
				movedAxis = axis;
			}
		}

		// About 6% travel ignores ordinary jitter but also detects short-travel
		// switches and knobs that did not reach the old 12% threshold.
		if (movedAxis >= 0 && largestDelta >= 4000)
		{
			int percent = (int)Math.Round(state.Axes[movedAxis] / 65535.0 * 100.0);
			int center = Math.Clamp((int)Math.Round(percent / 5.0) * 5, 0, 100);
			int min = Math.Max(0, center - 10);
			int max = Math.Min(100, center + 10);
			ButtonBinding binding = settings.Buttons[learningButtonRow];
			binding.InputKind = ActionInputKind.AxisRange;
			binding.Axis = movedAxis;
			binding.RangeMinPercent = min;
			binding.RangeMaxPercent = max;
			binding.Enabled = true;
			FinishLearning(string.Format(T("StatusLearnedAxis"), movedAxis, min, max));
		}
	}

	private void FinishLearning(string status)
	{
		int oldRow = learningButtonRow;
		learningButtonRow = -1;
		learningStartState = null;
		BindButtonGrid();
		settings.Save();
		if (oldRow >= 0 && oldRow < buttonGrid.Rows.Count)
			buttonGrid.CurrentCell = buttonGrid.Rows[oldRow].Cells["Learn"];
		statusHoldUntilMs = clock.ElapsedMilliseconds + 2500;
		SetStatus(status);
	}

	private bool ShouldUpdateUi()
	{
		if (isDropDownOpen || WindowState == FormWindowState.Minimized) return false;
		long elapsedMilliseconds = clock.ElapsedMilliseconds;
		if (elapsedMilliseconds - lastUiUpdateMs < 66)
		{
			return false;
		}
		lastUiUpdateMs = elapsedMilliseconds;
		return true;
	}

	private void SetStatus(string text)
	{
		if (!(lastStatusText == text))
		{
			lastStatusText = text;
			statusLabel.Text = text;
		}
	}

	private void SendButtonAction(ButtonBinding button, bool down)
	{
		ButtonAction action = button.Action;
		if ((action != ButtonAction.None && action != ButtonAction.ModeSwitch) || 1 == 0)
		{
			if (button.Action == ButtonAction.CustomNote)
			{
				midi.SendNote(button.MidiChannel, button.Note, down);
			}
			else
			{
				midi.SendLegacyButtonSignal(button.MidiChannel, down);
			}
		}
	}

	private static ButtonBinding Snapshot(ButtonBinding button)
	{
		return new ButtonBinding
		{
			Action = button.Action,
			MidiChannel = button.MidiChannel,
			Note = button.Note
		};
	}

	private void ReleaseActions()
	{
		EndManualTest();
		for (int i = 0; i < activeOutputs.Length; i++)
		{
			ButtonBinding buttonBinding = activeOutputs[i];
			if (buttonBinding != null)
			{
				SendButtonAction(buttonBinding, down: false);
			}
			activeOutputs[i] = null;
		}
		Array.Clear(previousActionInputs);
		Array.Clear(toggledButtons);
		Array.Clear(pendingPulseReleaseMs);
		actionInputGate.Reset();
		foreach (MidiMapping mapping in settings.AdvancedMidiMappings)
		{
			if (mapping.MessageKind == MidiMessageKind.Note)
				midi.SendNote(mapping.MidiChannel, mapping.Number, down: false);
			else if (mapping.MessageKind == MidiMessageKind.ControlChange)
				midi.SendControlChange(mapping.MidiChannel, mapping.Number, 0);
		}
		previousAdvancedInputs.Clear();
		previousAdvancedValues.Clear();
	}

	private static bool IsActionInputActive(ButtonBinding button, JoystickState state)
	{
		int button2;
		if (button.InputKind == ActionInputKind.Button)
		{
			button2 = button.Button;
			if (button2 >= 0 && button2 < 32)
			{
				return state.IsButtonDown(button.Button);
			}
			return false;
		}
		button2 = button.Axis;
		if ((button2 < 0 || button2 >= 8) ? true : false)
		{
			return false;
		}
		double num = (double)state.Axes[button.Axis] / 65535.0 * 100.0;
		int num2 = Math.Min(button.RangeMinPercent, button.RangeMaxPercent);
		int num3 = Math.Max(button.RangeMinPercent, button.RangeMaxPercent);
		if (num >= (double)num2)
		{
			return num <= (double)num3;
		}
		return false;
	}

	private int ConvertAxis(JoystickState state, AxisBinding binding, int index)
	{
		int sourceAxis = binding.SourceAxis;
		if ((sourceAxis < 0 || sourceAxis >= 8) ? true : false)
		{
			return 8192;
		}
		int num = state.Axes[binding.SourceAxis];
		int num2 = Math.Min(binding.Min, binding.Max - 1);
		int num3 = Math.Max(binding.Max, num2 + 1);
		int num4 = Math.Clamp(binding.Center, num2, num3);
		double value = ((num < num4) ? ((double)(-(num4 - num)) / Math.Max(1.0, num4 - num2)) : ((double)(num - num4) / Math.Max(1.0, num3 - num4)));
		value = Math.Clamp(value, -1.0, 1.0);
		double num5 = (double)settings.DeadZonePercent / 100.0;
		if (Math.Abs(value) < num5)
		{
			value = 0.0;
		}
		if (binding.Invert)
		{
			value = 0.0 - value;
		}
		double num6 = (double)settings.SmoothingPercent / 100.0;
		smoothedValues[index] = value * (1.0 - num6) + smoothedValues[index] * num6;
		normalizedValues[index] = smoothedValues[index];
		return Math.Clamp((int)Math.Round((smoothedValues[index] + 1.0) * 8191.5), 0, 16383);
	}

	private double GetNormalized(AxisTarget target)
	{
		int num = settings.Axes.FindIndex((AxisBinding a) => a.Target == target);
		if (num < 0)
		{
			return 0.0;
		}
		return normalizedValues[num];
	}

	private void ToggleCalibrationCapture()
	{
		if (!isCapturingCalibration)
		{
			JoystickState joystickState = joystick.Read(selectedDevice);
			if ((object)joystickState != null)
			{
				foreach (AxisBinding axis in settings.Axes)
				{
					int sourceAxis = axis.SourceAxis;
					if ((sourceAxis >= 0 && sourceAxis < 8) || 1 == 0)
					{
						int max = (axis.Min = joystickState.Axes[axis.SourceAxis]);
						axis.Max = max;
					}
				}
				calibrationGrid.Refresh();
			}
			isCapturingCalibration = true;
			captureButton.Text = T("StopCal");
		}
		else
		{
			isCapturingCalibration = false;
			captureButton.Text = T("StartCal");
			settings.Save();
		}
	}

	private void CaptureCenter()
	{
		JoystickState joystickState = joystick.Read(selectedDevice);
		if ((object)joystickState == null)
		{
			return;
		}
		foreach (AxisBinding axis in settings.Axes)
		{
			int sourceAxis = axis.SourceAxis;
			if (sourceAxis >= 0 && sourceAxis < 8)
			{
				axis.Center = joystickState.Axes[axis.SourceAxis];
				axis.Min = Math.Min(axis.Min, axis.Center);
				axis.Max = Math.Max(axis.Max, axis.Center);
			}
		}
		calibrationGrid.Refresh();
	}

	private void RefreshDevices()
	{
		List<JoystickDeviceInfo> list = joystick.ListDevices(base.Handle);
		deviceCombo.Items.Clear();
		foreach (JoystickDeviceInfo item in list)
		{
			deviceCombo.Items.Add(item);
		}
		deviceCombo.SelectedItem = list.FirstOrDefault((JoystickDeviceInfo d) => d.Kind == settings.DeviceKind && d.Id == settings.DeviceId);
		if (deviceCombo.SelectedItem == null && deviceCombo.Items.Count > 0)
		{
			deviceCombo.SelectedIndex = 0;
		}
		selectedDevice = deviceCombo.SelectedItem as JoystickDeviceInfo;
	}

	private void RefreshMidiDevices()
	{
		// UDGPD+ sends to an existing MIDI output that the user selects.
		// The intended target is a loopback port created beforehand with
		// loopMIDI (named UDGPD by default); VRChat opens the same port
		// as an input with --midi=UDGPD. See docs/CONNECTION.md.
		List<MidiDeviceInfo> list = MidiOutput.ListDevices();
		midiCombo.Items.Clear();
		foreach (MidiDeviceInfo item in list)
		{
			midiCombo.Items.Add(item);
		}

		// Selection order: the previously saved device, then a single
		// output named UDGPD. If several outputs share that name they
		// cannot be told apart, so nothing is auto-selected and the
		// user picks manually (VRChat's partial name match could
		// otherwise open a different port than the one we send to).
		MidiDeviceInfo selected = list.FirstOrDefault((MidiDeviceInfo d) => d.Id == settings.MidiDeviceId);
		if (selected == null)
		{
			List<MidiDeviceInfo> named = list
				.Where((MidiDeviceInfo d) => string.Equals(d.Name, MidiOutput.DefaultPortName, StringComparison.OrdinalIgnoreCase))
				.ToList();
			if (named.Count == 1)
			{
				selected = named[0];
			}
			else if (named.Count == 0 && list.Count > 0)
			{
				selected = list[0];
			}
		}

		midiCombo.SelectedItem = selected;
		if (selected != null)
		{
			settings.MidiDeviceId = selected.Id;
			midi.Open(selected.Id);
			return;
		}
		ReleaseActions();
		midi.Close();
	}

	private void LoadSettingsToUi()
	{
		isUpdatingUi = true;
		languageCombo.SelectedIndex = ((settings.Language == "en") ? 1 : 0);
		ComboBox comboBox = modeCombo;
		comboBox.SelectedIndex = settings.ModePreset switch
		{
			"mode1" => 0, 
			"mode3" => 2, 
			"mode4" => 3, 
			_ => 1, 
		};
		deadZoneSlider.Value = Math.Clamp(settings.DeadZonePercent, deadZoneSlider.Minimum, deadZoneSlider.Maximum);
		smoothingSlider.Value = Math.Clamp(settings.SmoothingPercent, smoothingSlider.Minimum, smoothingSlider.Maximum);
		midiOutputCheck.Checked = settings.MidiOutputEnabled;
		isUpdatingUi = false;
	}

	private void CommitEdits()
	{
		axisGrid?.EndEdit();
		buttonGrid?.EndEdit();
		calibrationGrid?.EndEdit();
		developerGrid?.EndEdit();
		settings.DeadZonePercent = deadZoneSlider.Value;
		settings.SmoothingPercent = smoothingSlider.Value;
		settings.SleepAxisOutputWhenIdle = sleepAxisOutputCheck.Checked;
		settings.AxisIdleThresholdPercent = (int)axisIdleThresholdInput.Value;
		settings.AxisIdleDelayMs = (int)Math.Round(axisIdleDelayInput.Value * 1000m);
		settings.MidiOutputEnabled = midiOutputCheck.Checked;
		settings.SendVrcHeartbeat = false;
	}

	private void SaveSettingsNow()
	{
		CommitEdits();
		settings.Save();
		SetStatus(T("StatusSaved"));
	}

	private void BindAxisGrid()
	{
		axisGrid.DataSource = null;
		axisGrid.DataSource = settings.Axes;
	}

	private void BindCalibrationGrid()
	{
		if (calibrationGrid != null)
		{
			calibrationGrid.DataSource = null;
			calibrationGrid.DataSource = settings.Axes;
		}
	}

	private void BindButtonGrid()
	{
		buttonGrid.DataSource = null;
		buttonGrid.DataSource = settings.Buttons;
	}

	private void ApplyLanguage()
	{
		CommitEdits();
		settings.Save();
		Control[] array = base.Controls.Cast<Control>().ToArray();
		for (int i = 0; i < array.Length; i++)
		{
			array[i].Dispose();
		}
		lastStatusText = "";
		BuildUi();
		RefreshDevices();
		RefreshMidiDevices();
		LoadSettingsToUi();
	}

	private DataGridView BuildGrid()
	{
		DataGridView grid = new DataGridView
		{
			Dock = DockStyle.Fill,
			AutoGenerateColumns = false,
			AllowUserToAddRows = false,
			AllowUserToDeleteRows = false,
			RowHeadersVisible = false,
			BackgroundColor = Color.White,
			BorderStyle = BorderStyle.FixedSingle,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
			SelectionMode = DataGridViewSelectionMode.CellSelect,
			MultiSelect = false
		};
		grid.DataError += delegate(object? _, DataGridViewDataErrorEventArgs e)
		{
			e.ThrowException = false;
		};
		grid.EditingControlShowing += delegate(object? _, DataGridViewEditingControlShowingEventArgs e)
		{
			if (e.Control is ComboBox combo) WatchDropDown(combo);
		};
		grid.CellValidating += delegate(object? _, DataGridViewCellValidatingEventArgs e)
		{
			string dataPropertyName = grid.Columns[e.ColumnIndex].DataPropertyName;
			int num;
			switch (dataPropertyName)
			{
			case "MidiChannel":
				num = 16;
				break;
			case "Note":
				num = 127;
				break;
			case "RangeMaxPercent":
			case "RangeMinPercent":
				num = 100;
				break;
			case "Max":
			case "Min":
			case "Center":
				num = 65535;
				break;
			default:
				num = -1;
				break;
			}
			int num2 = num;
			if (num2 >= 0)
			{
				int num3 = ((dataPropertyName == "MidiChannel") ? 1 : 0);
				e.Cancel = !int.TryParse(Convert.ToString(e.FormattedValue), out var result) || result < num3 || result > num2;
				grid.Rows[e.RowIndex].ErrorText = (e.Cancel ? $"{num3}–{num2}" : "");
			}
		};
		return grid;
	}

	private void WatchDropDown(ComboBox combo)
	{
		if (combo.Tag as string == "dropdown-watched") return;
		combo.Tag = "dropdown-watched";
		combo.DropDown += delegate { isDropDownOpen = true; };
		combo.DropDownClosed += delegate { isDropDownOpen = false; };
	}

	private GroupBox CreateGroup(string text)
	{
		return new GroupBox
		{
			Dock = DockStyle.Fill,
			Text = text,
			Padding = new Padding(10),
			ForeColor = Color.Black
		};
	}

	private static Label CreateLabel(string text)
	{
		return new Label
		{
			Dock = DockStyle.Fill,
			Text = text,
			TextAlign = ContentAlignment.MiddleLeft,
			AutoEllipsis = true
		};
	}

	private static Button CreateButton(string text)
	{
		return new Button
		{
			Text = text,
			AutoSize = false,
			Height = 30,
			Width = 130,
			FlatStyle = FlatStyle.Flat,
			BackColor = Color.White,
			ForeColor = Color.Black
		};
	}

	private static TrackBar BuildSlider(int min, int max, int value)
	{
		return new TrackBar
		{
			Dock = DockStyle.Fill,
			Minimum = min,
			Maximum = max,
			Value = Math.Clamp(value, min, max),
			TickStyle = TickStyle.None
		};
	}

	private string T(string key)
	{
		return Texts.Get(settings.Language, key);
	}

	private static Icon BuildIcon()
	{
		using Bitmap bitmap = new Bitmap(32, 32);
		using Graphics graphics = Graphics.FromImage(bitmap);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.Clear(Color.White);
		using Pen pen = new Pen(Color.Black, 2f);
		graphics.DrawRectangle(pen, 5, 5, 22, 22);
		graphics.DrawLine(pen, 16, 8, 16, 24);
		graphics.DrawLine(pen, 8, 16, 24, 16);
		graphics.FillEllipse(Brushes.Black, 13, 13, 6, 6);
		nint handle = bitmap.GetHicon();
		try
		{
			using Icon borrowed = System.Drawing.Icon.FromHandle(handle);
			return (Icon)borrowed.Clone();
		}
		finally
		{
			NativeMethods.DestroyIcon(handle);
		}
	}
}

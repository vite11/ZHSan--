using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using GameObjects.TroopDetail;

namespace BattleLab.Gui;

/// <summary>
/// 战斗测试工具主窗口（全部用 C# 代码搭建 UI）。
/// 流程：选 CommonData.dat + 剧本 .dat → 载入 → 选势力/武将/兵种/兵力 → 调参数 → 运行 → 看逐回合伤亡与致死率。
/// </summary>
public sealed class MainWindow : Window
{
    private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#333333"));
    private static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#777777"));
    private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#C0392B"));
    private static readonly IBrush OkBrush = new SolidColorBrush(Color.Parse("#1E8449"));
    private static readonly IBrush LineBrush = new SolidColorBrush(Color.Parse("#D5D5D5"));

    private readonly TextBox _commonPath = new() { Watermark = "…/CommonData.dat" };
    private readonly TextBox _scenarioPath = new() { Watermark = "…/194QXGJ.dat" };
    private readonly TextBlock _status = new() { Foreground = Muted, TextWrapping = TextWrapping.Wrap };

    private readonly SideControls _attacker = new();
    private readonly SideControls _defender = new();

    private readonly TextBox _referenceDefence = new() { Text = "1200" };
    private readonly TextBox _damageBase = new() { Text = "580" };
    private readonly TextBox _damageExponent = new() { Text = "0.62" };
    private readonly TextBox _deathMidDefence = new() { Text = "1500" };
    private readonly TextBox _deathCurveGamma = new() { Text = "1.8" };
    private readonly TextBox _deathRateMin = new() { Text = "20" };
    private readonly TextBox _deathRateMax = new() { Text = "90" };
    private readonly TextBox _structureRate = new() { Text = "35" };
    private readonly TextBox _maxRounds = new() { Text = "12" };
    private readonly TextBox _stopRatio = new() { Text = "0" };
    private readonly TextBox _terrainRate = new() { Text = "1" };
    private readonly TextBox _offenceSubdue = new() { Text = "1" };
    private readonly TextBox _defenceSubdue = new() { Text = "1" };
    private readonly CheckBox _compare = new() { Content = "同时用文档默认参数对比" };
    private readonly CheckBox _legacy = new() { Content = "改用 1.26 旧口径（对照）" };
    private readonly CheckBox _noSoftCap = new() { Content = "关闭单次打击软上限" };

    private readonly TextBox _output = new()
    {
        IsReadOnly = true,
        AcceptsReturn = true,
        TextWrapping = TextWrapping.NoWrap,
        FontFamily = new FontFamily("Consolas, Microsoft YaHei UI, SimSun"),
        FontSize = 13,
        VerticalContentAlignment = VerticalAlignment.Top,
        Text = "选好两个 .dat 后点「载入数据」，再点「运行战斗」。"
    };

    private GameDatabase _database;
    private BattleResult _lastResult;

    public MainWindow()
    {
        Title = "中华三国志 · 1.27 战斗测试工具（真实数据 / M1 内核）";
        Width = 1240;
        Height = 940;
        MinWidth = 1000;
        MinHeight = 700;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brushes.White;

        _attacker.SelectionChanged += (_, _) => OnFactionChanged(_attacker);
        _attacker.KindChanged += (_, _) => OnKindChanged(_attacker);
        _attacker.SummaryDirty += (_, _) => UpdateSideSummary(_attacker);
        _defender.SelectionChanged += (_, _) => OnFactionChanged(_defender);
        _defender.KindChanged += (_, _) => OnKindChanged(_defender);
        _defender.SummaryDirty += (_, _) => UpdateSideSummary(_defender);

        Content = BuildRoot();
        TryAutoLoad();
    }

    #region 界面搭建

    private Control BuildRoot()
    {
        var root = new DockPanel { Margin = new Thickness(14), LastChildFill = true };

        var top = new StackPanel { Spacing = 8 };
        top.Children.Add(BuildFileSection());
        top.Children.Add(BuildArmySection());
        top.Children.Add(BuildParameterSection());
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(0, 10, 0, 10)
        };
        var runButton = new Button { Content = "运行战斗", MinWidth = 120, Padding = new Thickness(14, 6) };
        runButton.Click += (_, _) => RunBattle();
        var exportButton = new Button { Content = "导出 CSV", MinWidth = 110 };
        exportButton.Click += async (_, _) => await ExportCsvAsync();
        var paramsButton = new Button { Content = "读取 GameParameters.xml", MinWidth = 200 };
        paramsButton.Click += async (_, _) => await LoadGameParametersAsync();
        buttons.Children.Add(runButton);
        buttons.Children.Add(exportButton);
        buttons.Children.Add(paramsButton);
        buttons.Children.Add(new TextBlock
        {
            Text = "战法/特技/计策本轮仍为占位，只结算 M1 内核（C / L / 死伤拆分）。",
            Foreground = Muted,
            VerticalAlignment = VerticalAlignment.Center
        });
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);

        var outputBorder = new Border
        {
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6),
            Child = _output
        };
        root.Children.Add(outputBorder);
        return root;
    }

    private Control BuildFileSection()
    {
        var commonButton = new Button { Content = "浏览…", MinWidth = 84 };
        commonButton.Click += async (_, _) => await PickFileAsync(_commonPath, "选择 CommonData.dat", "*.dat", "数据文件");
        var scenarioButton = new Button { Content = "浏览…", MinWidth = 84 };
        scenarioButton.Click += async (_, _) => await PickFileAsync(_scenarioPath, "选择剧本 .dat", "*.dat", "剧本文件");
        var loadButton = new Button { Content = "载入数据", MinWidth = 120 };
        loadButton.Click += (_, _) => LoadData();

        var content = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                FileRow("CommonData", _commonPath, commonButton),
                FileRow("剧本", _scenarioPath, scenarioButton),
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    Children = { loadButton, _status }
                }
            }
        };
        return Section("① 数据文件", content);
    }

    private Control BuildArmySection()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 14 };
        Control attackPanel = WrapSide("② 攻方（进攻部队）", _attacker);
        Control defencePanel = WrapSide("② 守方（防守部队）", _defender);
        Grid.SetColumn(attackPanel, 0);
        Grid.SetColumn(defencePanel, 1);
        grid.Children.Add(attackPanel);
        grid.Children.Add(defencePanel);
        return grid;
    }

    private Control WrapSide(string title, SideControls side)
    {
        side.Faction.Width = 150;
        side.Person.Width = 190;
        side.Kind.Width = 190;
        side.Quantity.Width = 88;
        side.Morale.Width = 56;
        side.Experience.Width = 56;

        var content = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Stack(8, Caption("势力", 30), side.Faction, Caption("武将", 30), side.Person),
                Stack(8, Caption("兵种", 30), side.Kind, Caption("兵力", 30), side.Quantity),
                Stack(8, Caption("士气", 30), side.Morale, Caption("经验", 30), side.Experience),
                side.Summary
            }
        };
        side.Summary.Foreground = Muted;
        side.Summary.TextWrapping = TextWrapping.Wrap;
        return Section(title, content);
    }

    private Control BuildParameterSection()
    {
        var values = new WrapPanel { Orientation = Orientation.Horizontal };
        values.Children.Add(ParamCell("参考防御 D_ref", _referenceDefence));
        values.Children.Add(ParamCell("伤亡基准 Base", _damageBase));
        values.Children.Add(ParamCell("攻击压缩指数", _damageExponent));
        values.Children.Add(ParamCell("致死中位防御", _deathMidDefence));
        values.Children.Add(ParamCell("致死曲线陡度", _deathCurveGamma));
        values.Children.Add(ParamCell("致死率下限 %", _deathRateMin));
        values.Children.Add(ParamCell("致死率上限 %", _deathRateMax));
        values.Children.Add(ParamCell("器械承伤 %", _structureRate));
        values.Children.Add(ParamCell("最大回合", _maxRounds));
        values.Children.Add(ParamCell("停止兵力比例", _stopRatio));
        values.Children.Add(ParamCell("地形系数", _terrainRate));
        values.Children.Add(ParamCell("攻方克制", _offenceSubdue));
        values.Children.Add(ParamCell("守方克制", _defenceSubdue));

        var toggles = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 16,
            Margin = new Thickness(0, 6, 0, 0),
            Children = { _compare, _legacy, _noSoftCap }
        };

        var content = new StackPanel { Spacing = 4, Children = { values, toggles } };
        return Section("③ 公式参数（对应 GameParameters.xml 的 13 个 Combat* 项）", content);
    }

    private static Control Section(string title, Control content) => new Border
    {
        BorderBrush = LineBrush,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(10, 8),
        Child = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, Foreground = Ink },
                content
            }
        }
    };

    private static Control FileRow(string caption, TextBox box, Button button)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("92,*,Auto"), ColumnSpacing = 8 };
        var label = new TextBlock { Text = caption, VerticalAlignment = VerticalAlignment.Center, Foreground = Ink };
        Grid.SetColumn(label, 0);
        Grid.SetColumn(box, 1);
        Grid.SetColumn(button, 2);
        grid.Children.Add(label);
        grid.Children.Add(box);
        grid.Children.Add(button);
        return grid;
    }

    private static StackPanel Stack(double spacing, params Control[] children)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
        foreach (Control child in children) panel.Children.Add(child);
        return panel;
    }

    private static TextBlock Caption(string text, double width) => new()
    {
        Text = text,
        Width = width,
        VerticalAlignment = VerticalAlignment.Center,
        Foreground = Ink
    };

    private static Control ParamCell(string caption, TextBox box)
    {
        box.Width = 104;
        return new StackPanel
        {
            Width = 112,
            Margin = new Thickness(0, 0, 6, 6),
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = caption, FontSize = 11, Foreground = Muted },
                box
            }
        };
    }

    #endregion

    #region 数据载入

    /// <summary>尝试自动载入 exe 同级 data 目录里的数据（双击即用的默认路径）</summary>
    private void TryAutoLoad()
    {
        try
        {
            string dataDir = Path.Combine(AppContext.BaseDirectory, "data");
            if (!Directory.Exists(dataDir)) return;
            string common = Directory.GetFiles(dataDir, "CommonData*.dat").FirstOrDefault();
            if (common == null) return;
            string scenario = Directory.GetFiles(dataDir, "*.dat")
                .FirstOrDefault(x => !string.Equals(x, common, StringComparison.OrdinalIgnoreCase));
            _commonPath.Text = common;
            if (scenario != null) _scenarioPath.Text = scenario;
            LoadData();
        }
        catch
        {
            // 自动载入失败不打扰用户，仍可手动选文件
        }
    }

    private void LoadData()
    {
        try
        {
            string common = _commonPath.Text?.Trim();
            if (string.IsNullOrWhiteSpace(common)) throw new ArgumentException("请先选择 CommonData.dat");
            string scenario = _scenarioPath.Text?.Trim();

            _database = GameDatabase.Load(common, string.IsNullOrWhiteSpace(scenario) ? null : scenario);
            RefreshFactionCombos();
            SetStatus("已载入：" + _database.Describe(), false);
        }
        catch (Exception ex)
        {
            _database = null;
            SetStatus("载入失败：" + ex.Message, true);
        }
    }

    private void RefreshFactionCombos()
    {
        if (_database == null) return;
        var factions = _database.Factions.ToList();

        // 只给 CommonData.dat（没有剧本）时退化为“纯兵种对拼”，直接用全部兵种
        if (factions.Count == 0)
        {
            foreach (SideControls side in new[] { _attacker, _defender })
            {
                side.Faction.ItemsSource = null;
                side.Person.ItemsSource = null;
                side.Kind.ItemsSource = _database.MilitaryKinds;
            }
            if (_database.MilitaryKinds.Count > 0) _attacker.Kind.SelectedIndex = 0;
            if (_database.MilitaryKinds.Count > 1) _defender.Kind.SelectedIndex = 1;
            return;
        }

        foreach (SideControls side in new[] { _attacker, _defender })
        {
            side.Faction.ItemsSource = factions;
            side.Faction.SelectedIndex = -1;
        }
        _attacker.Faction.SelectedIndex = 0;
        _defender.Faction.SelectedIndex = factions.Count > 1 ? 1 : 0;
    }

    private async Task PickFileAsync(TextBox target, string title, string pattern, string typeName)
    {
        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType(typeName) { Patterns = new[] { pattern } } }
        });
        if (files.Count == 0) return;
        string path = files[0].TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(path)) target.Text = path;
    }

    private void OnFactionChanged(SideControls side)
    {
        if (_database == null) return;
        if (side.Faction.SelectedItem is not Faction faction)
        {
            side.Person.ItemsSource = null;
            side.Kind.ItemsSource = null;
            side.Summary.Text = "未选择势力";
            return;
        }

        var persons = _database.GetFactionPersons(faction.Id);
        side.Person.ItemsSource = persons;
        side.Person.SelectedIndex = persons.Count > 0 ? 0 : -1;

        var kinds = _database.GetFactionKinds(faction.Id);
        side.Kind.ItemsSource = kinds;
        side.Kind.SelectedIndex = kinds.Count > 0 ? 0 : -1;
    }

    private void OnKindChanged(SideControls side)
    {
        if (side.Kind.SelectedItem is MilitaryKind kind) side.Quantity.Text = kind.MaxScale.ToString();
        UpdateSideSummary(side);
    }

    private void UpdateSideSummary(SideControls side)
    {
        if (side.Kind.SelectedItem is not MilitaryKind kind)
        {
            side.Summary.Text = "未选择兵种";
            return;
        }
        int quantity = ParseInt(side.Quantity, kind.MaxScale);
        int morale = ParseInt(side.Morale, 100);
        int experience = ParseInt(side.Experience, 0);
        int command = (side.Person.SelectedItem as Person)?.Command ?? 50;
        int strength = (side.Person.SelectedItem as Person)?.Strength ?? 50;

        int attack = TroopMath.Attack(kind, quantity, strength, command, morale, experience, 0d, 1f);
        int defence = TroopMath.Defence(kind, quantity, command, morale, experience, 1f);
        side.Summary.Text = $"规模 {TroopMath.Scales(kind, quantity)}（MinScale {kind.MinScale}）｜满编 {kind.MaxScale}" +
                            $"｜类型 {kind.TypeName}｜开场 A≈{attack} D≈{defence}";
    }

    #endregion

    #region 运行与导出

    private void RunBattle()
    {
        try
        {
            if (_database == null)
            {
                SetStatus("请先载入数据文件", true);
                return;
            }

            BattleSettings settings = BuildSettings();
            BattleSide attacker = BuildSide(_attacker, "攻方");
            BattleSide defender = BuildSide(_defender, "守方");

            BattleResult result = BattleSimulator.Run(attacker, defender, settings);
            string text = BattleReport.ToText(result);

            if (_compare.IsChecked == true)
            {
                BattleSettings baseline = settings.Clone();
                baseline.Formula = CombatFormulaSettings.Default;
                baseline.TroopDamageRate = 1f;
                BattleResult other = BattleSimulator.Run(attacker.Clone(), defender.Clone(), baseline);
                text += Environment.NewLine + BattleReport.ToComparison(result, "当前参数", other, "文档默认参数");
            }

            _lastResult = result;
            _output.Text = text;
            SetStatus($"完成：{result.Rounds.Count} 回合，{result.EndReason}", false);
        }
        catch (Exception ex)
        {
            SetStatus("运行失败：" + ex.Message, true);
        }
    }

    private BattleSide BuildSide(SideControls side, string label)
    {
        var faction = side.Faction.SelectedItem as Faction;
        if (faction == null && _database.Factions.Count > 0) throw new ArgumentException($"{label}未选择势力");
        if (side.Kind.SelectedItem is not MilitaryKind kind) throw new ArgumentException($"{label}未选择兵种");

        var person = side.Person.SelectedItem as Person;
        int quantity = ParseInt(side.Quantity, 0);
        int morale = ParseInt(side.Morale, 100);
        int experience = ParseInt(side.Experience, 0);
        if (quantity <= 0) throw new ArgumentException($"{label}兵力必须大于 0");

        return BattleSideFactory.Create(_database, faction?.Id ?? -1, person?.Id ?? -1, kind.Id, quantity, morale, experience);
    }

    private BattleSettings BuildSettings()
    {
        var settings = new BattleSettings
        {
            Formula = new CombatFormulaSettings(
                true,
                ParseInt(_referenceDefence, 1200),
                ParseFloat(_damageBase, 580f),
                ParseFloat(_damageExponent, 0.62f),
                ParseInt(_deathMidDefence, 1500),
                ParseFloat(_deathCurveGamma, 1.8f),
                ParseFloat(_deathRateMin, 20f) / 100f,
                ParseFloat(_deathRateMax, 90f) / 100f,
                ParseFloat(_structureRate, 35f) / 100f),
            MaxRounds = Math.Max(1, ParseInt(_maxRounds, 12)),
            StopQuantityRatio = ParseFloat(_stopRatio, 0f),
            TerrainRate = ParseFloat(_terrainRate, 1f),
            OffenceSubdue = ParseFloat(_offenceSubdue, 1f),
            DefenceSubdue = ParseFloat(_defenceSubdue, 1f),
            SoftCapEnabled = _noSoftCap.IsChecked != true,
            UseNewFormula = _legacy.IsChecked != true
        };
        return settings;
    }

    private async Task ExportCsvAsync()
    {
        if (_lastResult == null)
        {
            SetStatus("请先运行一次战斗再导出", true);
            return;
        }
        IStorageFile file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "导出逐回合明细",
            SuggestedFileName = "battle_rounds.csv",
            FileTypeChoices = new[] { new FilePickerFileType("CSV") { Patterns = new[] { "*.csv" } } }
        });
        if (file == null) return;

        await using Stream stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream, new UTF8Encoding(true));
        await writer.WriteAsync(BattleReport.ToCsv(_lastResult));
        SetStatus("已导出：" + file.TryGetLocalPath(), false);
    }

    private async Task LoadGameParametersAsync()
    {
        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "选择 GameParameters.xml",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("参数文件") { Patterns = new[] { "*.xml" } } }
        });
        if (files.Count == 0) return;
        string path = files[0].TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            BattleSettings settings = BattleSettings.LoadGameParameters(path);
            CombatFormulaSettings formula = settings.Formula;
            _referenceDefence.Text = formula.ReferenceDefence.ToString();
            _damageBase.Text = formula.DamageBase.ToString("0.##");
            _damageExponent.Text = formula.DamageExponent.ToString("0.###");
            _deathMidDefence.Text = formula.DeathMidDefence.ToString();
            _deathCurveGamma.Text = formula.DeathCurveGamma.ToString("0.##");
            _deathRateMin.Text = (formula.DeathRateMin * 100f).ToString("0.##");
            _deathRateMax.Text = (formula.DeathRateMax * 100f).ToString("0.##");
            _structureRate.Text = (formula.StructureCasualtyRate * 100f).ToString("0.##");
            _legacy.IsChecked = !settings.UseNewFormula;
            SetStatus("已读取参数：" + settings.Describe(), false);
        }
        catch (Exception ex)
        {
            SetStatus("读取参数失败：" + ex.Message, true);
        }
    }

    #endregion

    #region 工具

    private void SetStatus(string message, bool isError)
    {
        _status.Text = message;
        _status.Foreground = isError ? ErrorBrush : OkBrush;
    }

    private static int ParseInt(TextBox box, int fallback)
        => int.TryParse(box.Text?.Trim(), out int value) ? value : fallback;

    private static float ParseFloat(TextBox box, float fallback)
        => float.TryParse(box.Text?.Trim(), out float value) ? value : fallback;

    #endregion

    /// <summary>一侧（攻/守）的输入控件集合</summary>
    private sealed class SideControls
    {
        public ComboBox Faction { get; } = new();
        public ComboBox Person { get; } = new();
        public ComboBox Kind { get; } = new();
        public TextBox Quantity { get; } = new();
        public TextBox Morale { get; } = new() { Text = "100" };
        public TextBox Experience { get; } = new() { Text = "0" };
        public TextBlock Summary { get; } = new();

        public SideControls()
        {
            Faction.SelectionChanged += (_, _) => SelectionChanged?.Invoke(this, EventArgs.Empty);
            Kind.SelectionChanged += (_, _) => KindChanged?.Invoke(this, EventArgs.Empty);
            Quantity.TextChanged += (_, _) => SummaryDirty?.Invoke(this, EventArgs.Empty);
            Morale.TextChanged += (_, _) => SummaryDirty?.Invoke(this, EventArgs.Empty);
            Experience.TextChanged += (_, _) => SummaryDirty?.Invoke(this, EventArgs.Empty);
        }

        public event EventHandler SelectionChanged;
        public event EventHandler KindChanged;
        public event EventHandler SummaryDirty;
    }
}

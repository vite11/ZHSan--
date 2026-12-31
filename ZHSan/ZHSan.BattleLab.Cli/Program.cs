using System.Globalization;
using System.Text;
using GameObjects.TroopDetail;

namespace BattleLab.Cli;

/// <summary>
/// 内部验证用命令行入口（交付形态是 GUI，本工程只用于跑真实数据、抓输出、回归锚点）。
/// </summary>
internal static class Program
{
    private static readonly Dictionary<string, string> Options = new(StringComparer.OrdinalIgnoreCase);

    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            PrintUsage();
            return 0;
        }

        try
        {
            ParseOptions(args);
            string command = args[0].ToLowerInvariant();
            string common = Require("common", "请用 --common 指定 CommonData.dat");
            GameDatabase database = GameDatabase.Load(common, Get("scenario"));

            switch (command)
            {
                case "info":
                    return RunInfo(database);
                case "factions":
                    return RunFactions(database);
                case "persons":
                    return RunPersons(database);
                case "kinds":
                    return RunKinds(database);
                case "battle":
                    return RunBattle(database);
                default:
                    Console.Error.WriteLine($"未知命令：{args[0]}");
                    PrintUsage();
                    return 1;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("错误：" + ex.Message);
            return 1;
        }
    }

    #region 命令

    private static int RunInfo(GameDatabase database)
    {
        Console.WriteLine("== 数据概览 ==");
        Console.WriteLine($"CommonData：{Path.GetFullPath(database.CommonDataPath)}");
        Console.WriteLine($"兵种：{database.MilitaryKinds.Count} 项（MinScale/MaxScale 齐全：{database.MilitaryKinds.All(x => x.MinScale > 0 && x.MaxScale > 0)}）");
        if (!string.IsNullOrWhiteSpace(database.ScenarioPath))
        {
            Console.WriteLine($"剧本：{Path.GetFullPath(database.ScenarioPath)}");
            Console.WriteLine($"武将：{database.Persons.Count}（在世 {database.Persons.Count(x => x.Alive)}）");
            Console.WriteLine($"势力：{database.Factions.Count}（有城池 {database.Factions.Count(x => x.ArchitectureIds.Count > 0)}）");
            Console.WriteLine($"城池：{database.Architectures.Count}");
        }
        BattleSettings settings = LoadSettings();
        Console.WriteLine($"参数：{settings.Describe()}");
        return 0;
    }

    private static int RunFactions(GameDatabase database)
    {
        Console.WriteLine("  ID  势力          城池  武将  可编兵种");
        Console.WriteLine("----  ------------  ----  ----  --------------------");
        foreach (Faction faction in database.Factions)
        {
            var persons = database.GetFactionPersons(faction.Id);
            string kinds = string.Join("/", database.GetFactionKinds(faction.Id).Take(6).Select(x => x.Name));
            Console.WriteLine($"{faction.Id,4}  {Pad(faction.Name, 12)}  {faction.ArchitectureIds.Count,4}  {persons.Count,4}  {kinds}");
        }
        return 0;
    }

    private static int RunPersons(GameDatabase database)
    {
        int factionId = GetInt("faction", -1);
        var persons = factionId >= 0 ? database.GetFactionPersons(factionId) : database.Persons;
        Console.WriteLine(factionId >= 0
            ? $"势力 {database.FindFaction(factionId)?.Name} 可出战武将 {persons.Count} 人"
            : $"全部武将 {persons.Count} 人");
        Console.WriteLine("    ID  姓名        统  武  智  勇  冷静");
        Console.WriteLine("------  ----------  --  --  --  --  ----");
        foreach (Person person in persons.Take(GetInt("limit", 200)))
        {
            Console.WriteLine($"{person.Id,6}  {Pad(person.Name, 10)}  {person.Command,2}  {person.Strength,2}  " +
                              $"{person.Intelligence,2}  {person.Braveness,2}  {person.Calmness,4}");
        }
        return 0;
    }

    private static int RunKinds(GameDatabase database)
    {
        Console.WriteLine("  ID  兵种        类   攻   防  PerScale(攻/防)  经验(攻/防)  Min/Max  Injury  Arrow");
        Console.WriteLine("----  ----------  --  ---  ---  --------------  ----------  -------  ------  -----");
        foreach (MilitaryKind kind in database.MilitaryKinds)
        {
            if (GetInt("type", -1) >= 0 && kind.Type != GetInt("type", -1)) continue;
            Console.WriteLine($"{kind.Id,4}  {Pad(kind.Name, 10)}  {kind.Type,2}  {kind.Offence,3}  {kind.Defence,3}  " +
                              $"{kind.OffencePerScale,6}/{kind.DefencePerScale,-6}  {kind.OffencePer100Experience,4}/{kind.DefencePer100Experience,-4}  " +
                              $"{kind.MinScale,3}/{kind.MaxScale,-4}  {kind.InjuryChance,6}  {(kind.ArrowOffence ? "是" : "否")}");
        }
        return 0;
    }

    private static int RunBattle(GameDatabase database)
    {
        BattleSettings settings = LoadSettings();

        BattleSide attacker = BuildSide(database, "att", settings);
        BattleSide defender = BuildSide(database, "def", settings);

        BattleResult result = BattleSimulator.Run(attacker, defender, settings);
        Console.WriteLine(BattleReport.ToText(result));

        if (Has("compare"))
        {
            // 用文档 §4.3 默认参数再跑一次，与当前参数并排对比
            BattleSettings baseline = settings.Clone();
            baseline.Formula = CombatFormulaSettings.Default;
            baseline.TroopDamageRate = 1f;

            BattleResult other = BattleSimulator.Run(
                attacker.Clone(), defender.Clone(), baseline);
            Console.WriteLine();
            Console.WriteLine(BattleReport.ToComparison(result, "当前参数", other, "文档默认参数"));
        }

        if (Get("csv") is string csvPath && !string.IsNullOrWhiteSpace(csvPath))
        {
            File.WriteAllText(csvPath, BattleReport.ToCsv(result), new UTF8Encoding(true));
            Console.WriteLine($"CSV 已写入：{Path.GetFullPath(csvPath)}");
        }
        return 0;
    }

    #endregion

    #region 组装

    private static BattleSide BuildSide(GameDatabase database, string prefix, BattleSettings settings)
    {
        int factionId = GetInt(prefix + "-faction", -1);
        if (factionId < 0) factionId = database.Factions.FirstOrDefault(x => database.GetFactionPersons(x.Id).Count > 0)?.Id ?? -1;

        int personId = GetInt(prefix + "-person", -1);
        if (personId < 0) personId = BattleSideFactory.DefaultPersonId(database, factionId);

        int kindId = GetInt(prefix + "-kind", -1);
        if (kindId < 0) kindId = BattleSideFactory.DefaultKindId(database, factionId);

        int quantity = GetInt(prefix + "-qty", 0);
        int morale = GetInt(prefix + "-morale", 100);
        int experience = GetInt(prefix + "-exp", 0);

        return BattleSideFactory.Create(database, factionId, personId, kindId, quantity, morale, experience);
    }

    private static BattleSettings LoadSettings()
    {
        BattleSettings settings = Get("params") is string path
            ? BattleSettings.LoadGameParameters(path)
            : BattleSettings.Default;

        settings.MaxRounds = GetInt("rounds", settings.MaxRounds);
        settings.StopQuantityRatio = GetFloat("stop-ratio", settings.StopQuantityRatio);
        settings.TerrainRate = GetFloat("terrain", settings.TerrainRate);
        settings.OffenceSubdue = GetFloat("off-subdue", settings.OffenceSubdue);
        settings.DefenceSubdue = GetFloat("def-subdue", settings.DefenceSubdue);
        settings.LeadershipOffenceRate = GetFloat("lead-off-rate", (float)settings.LeadershipOffenceRate);
        if (Has("legacy")) settings.UseNewFormula = false;
        if (Has("no-soft-cap")) settings.SoftCapEnabled = false;

        // 公式参数单点覆盖（调参扫描用），百分比项按 20 表示 20%
        CombatFormulaSettings formula = settings.Formula;
        settings.Formula = new CombatFormulaSettings(
            settings.UseNewFormula,
            GetInt("d-ref", formula.ReferenceDefence),
            GetFloat("base", formula.DamageBase),
            GetFloat("exponent", formula.DamageExponent),
            GetInt("mid-def", formula.DeathMidDefence),
            GetFloat("gamma", formula.DeathCurveGamma),
            GetFloat("lmin", formula.DeathRateMin * 100f) / 100f,
            GetFloat("lmax", formula.DeathRateMax * 100f) / 100f,
            GetFloat("structure", formula.StructureCasualtyRate * 100f) / 100f);
        return settings;
    }

    #endregion

    #region 参数解析

    private static void ParseOptions(string[] args)
    {
        for (int i = 1; i < args.Length; i++)
        {
            string token = args[i];
            if (!token.StartsWith("--", StringComparison.Ordinal)) continue;
            string key = token[2..];
            string value = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)
                ? args[++i]
                : "true";
            Options[key] = value;
        }
    }

    private static string Get(string key) => Options.TryGetValue(key, out string value) ? value : null;

    private static bool Has(string key) => Options.ContainsKey(key);

    private static string Require(string key, string message)
        => Get(key) ?? throw new ArgumentException(message);

    private static int GetInt(string key, int defaultValue)
        => Get(key) is string raw && int.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out int value)
            ? value : defaultValue;

    private static float GetFloat(string key, float defaultValue)
        => Get(key) is string raw && float.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out float value)
            ? value : defaultValue;

    private static string Pad(string text, int width)
    {
        text ??= string.Empty;
        int visual = 0;
        foreach (char c in text) visual += c > 0x7F ? 2 : 1;
        return visual >= width ? text : text + new string(' ', width - visual);
    }

    private static void PrintUsage()
    {
        Console.WriteLine("""
            战斗测试工具（内部验证 CLI）

            用法：
              BattleLab.Cli info     --common <CommonData.dat> [--scenario <剧本.dat>] [--params <GameParameters.xml>]
              BattleLab.Cli factions --common <CommonData.dat> --scenario <剧本.dat>
              BattleLab.Cli persons  --common <CommonData.dat> --scenario <剧本.dat> [--faction 16] [--limit 200]
              BattleLab.Cli kinds    --common <CommonData.dat> [--type 0]
              BattleLab.Cli battle   --common <CommonData.dat> --scenario <剧本.dat> [选项]

            battle 选项（攻/守各一套，前缀 --att / --def）：
              --att-faction 16     势力 ID（缺省取第一个有武将的势力）
              --att-person 146     武将 ID（缺省取该势力第一人，通常是君主）
              --att-kind 0         兵种 ID（缺省取该势力首个可编成兵种）
              --att-qty 3000       兵力（缺省取兵种 MaxScale 满编）
              --att-morale 100     士气
              --att-exp 0          部队经验

            参数：
              --params <GameParameters.xml>  读取游戏 13 个 Combat* 参数（缺省用文档 §4.3 默认）
              --d-ref / --base / --exponent / --mid-def / --gamma   覆盖单个公式参数
              --lmin 20 --lmax 90 --structure 35                    百分比项（20 表示 20%）
              --rounds 12                    最大回合数
              --stop-ratio 0                 兵力低于初始该比例即结束（0=关闭）
              --terrain 1.0                  地形攻防系数
              --off-subdue 1.0               攻方兵种克制增伤
              --def-subdue 1.0               守方兵种克制（只作用于致死率）
              --lead-off-rate 0              武力/统帅权重（GlobalVariables 默认 0）
              --legacy                       改用 1.26 旧口径对照
              --no-soft-cap                  关闭单次打击软上限
              --compare                      同时用文档默认参数再跑一遍并对比
              --csv <路径>                   导出逐回合明细 CSV
            """);
    }

    #endregion
}

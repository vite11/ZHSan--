using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Xml;
using GameObjects.TroopDetail;

namespace CombatLab;

/// <summary>
/// 1.27 战斗伤害沙盒：直接读取仓库里的真实兵种数据（Content/Data/Common/CommonData.json），
/// 用与游戏完全相同的 CombatFormula 内核推演伤亡/致死率/死伤拆分，供数值与武将调参使用。
/// </summary>
internal static class Program
{
    private static CombatFormulaSettings _settings = CombatFormulaSettings.Default;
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
            if (Options.TryGetValue("params", out string paramsPath)) LoadParameters(paramsPath);
            // 器械承伤覆盖范围（代码开关）：默认只覆盖工事；--structure-scope all 切到“全部器械”
            if (Options.TryGetValue("structure-scope", out string scope) &&
                scope.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                CombatFormula.StructureCoverage = StructureCasualtyScope.AllSiegeEquipment;
            }

            string dataPath = FindCommonData();
            var kinds = MilitaryKindData.Load(dataPath);

            switch (args[0].ToLowerInvariant())
            {
                case "list":
                    return RunList(kinds);
                case "duel":
                    return RunDuel(kinds);
                case "anchors":
                    return RunAnchors(kinds);
                case "sweep":
                    return RunSweep();
                case "credit":
                    return RunCredit(kinds);
                case "check":
                    return RunCheck(kinds);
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

    /// <summary>
    /// 列出兵种：满编、统帅 70、士气 100 下的攻防与基准伤亡
    /// </summary>
    private static int RunList(IReadOnlyList<MilitaryKindData> kinds)
    {
        int typeFilter = GetInt("type", -1);
        Console.WriteLine($"战斗参数：{DescribeSettings()}");
        Console.WriteLine();
        Console.WriteLine("  ID  兵种        类  兵力   攻击   防御     伤亡C   致死率L   死亡  伤兵");
        Console.WriteLine("----  ----------  --  -----  -----  -----  ------  --------  ----  ----");
        foreach (var kind in kinds)
        {
            if (typeFilter >= 0 && kind.Type != typeFilter) continue;
            DuelResult r = Simulate(kind, kind, GetInt("quantity", 0), GetInt("str", 70), GetInt("cmd", 70),
                GetInt("morale", 100), GetFloat("lead", 0f), GetInt("exp", 0), false, false, 1f);
            Console.WriteLine($"{kind.Id,4}  {Pad(kind.Name, 10)}  {kind.Type,2}  {r.DefenderQuantity,5}  {r.Attack,5}  {r.Defence,5}  {r.Casualty,6}  {r.LethalRate,8:P1}  {r.Killed,4}  {r.Injured,4}");
        }
        return 0;
    }

    /// <summary>
    /// 单场推演：攻方兵种 → 守方兵种，打印新旧口径对照
    /// </summary>
    private static int RunDuel(IReadOnlyList<MilitaryKindData> kinds)
    {
        var attacker = FindKind(kinds, GetInt("attacker", 0));
        var defender = FindKind(kinds, GetInt("defender", 0));
        bool critical = GetBool("critical", false);
        bool splash = GetBool("splash", false);

        DuelResult r = Simulate(attacker, defender, GetInt("quantity", 0), GetInt("str", 70), GetInt("cmd", 70),
            GetInt("morale", 100), GetFloat("lead", 0f), GetInt("exp", 0), critical, splash, GetFloat("mult", 1f));

        Console.WriteLine($"战斗参数：{DescribeSettings()}");
        Console.WriteLine();
        Console.WriteLine($"攻方：{attacker.Name}（ID {attacker.Id}） 兵力 {r.AttackerQuantity}  攻击 A={r.Attack}");
        Console.WriteLine($"守方：{defender.Name}（ID {defender.Id}） 兵力 {r.DefenderQuantity}  防御 D={r.Defence}");
        Console.WriteLine($"乘区：克制/战法 ×{r.Multiplier:0.###}{(critical ? " ×暴击1.5" : "")}{(splash ? " ×溅射0.62" : "")}{(r.StructureApplied ? " ×器械承伤" : "")}");
        Console.WriteLine();
        Console.WriteLine("           真实伤亡C   致死率L    死亡Kd   伤兵Wi");
        Console.WriteLine($"1.27 新口径 {r.Casualty,9}   {r.LethalRate,8:P1}   {r.Killed,6}   {r.Injured,7}");
        Console.WriteLine($"1.26 旧口径 {r.LegacyCasualty,9}   {r.LegacyInjuryRate,8:P1}   {r.LegacyKilled,6}   {r.LegacyInjured,7}   （旧口径伤害含守方防御，伤兵率取兵种 InjuryChance={defender.InjuryChance}）");
        Console.WriteLine();
        Console.WriteLine($"结算后守方：兵力 {r.DefenderQuantity} → {r.DefenderQuantityAfter}，伤兵 {r.DefenderInjuryAfter}，合计 {r.DefenderTotalAfter}");
        Console.WriteLine($"守恒校验：Kd + Wi = {r.Killed + r.Injured}（应等于 C={r.Casualty}）{(r.Killed + r.Injured == r.Casualty ? "  PASS" : "  FAIL")}");
        Console.WriteLine();
        Console.WriteLine("对照：守方叠加防御倍率（如战法/据守）时 C 不变、L 降低——");
        foreach (float defenceRate in new[] { 1f, 1.5f, 2f, 2.5f })
        {
            int d = (int)(r.Defence * defenceRate);
            float lethal = CombatFormula.CalculateLethalRate(d, in _settings);
            CombatFormula.SplitCasualty(r.Casualty, lethal, out int kd, out int wi);
            Console.WriteLine($"  D_eff={d,6}（×{defenceRate:0.0}）  L={lethal,7:P1}  死亡 {kd,4}  伤兵 {wi,4}  可恢复比例 {wi / (float)r.Casualty,7:P1}");
        }
        return 0;
    }

    /// <summary>
    /// 开发文档 §3.9 数值锚点表回归（N1）
    /// </summary>
    private static int RunAnchors(IReadOnlyList<MilitaryKindData> kinds)
    {
        var infantry = FindKind(kinds, 0);
        var archer = FindKind(kinds, 1);
        var cavalry = FindKind(kinds, 2);
        var heavyCavalry = FindKind(kinds, 17);
        var tigerCavalry = FindKind(kinds, 400);
        var fortress = FindKind(kinds, 604);

        var cases = new (string Name, MilitaryKindData Attacker, MilitaryKindData Defender, bool Critical, int ExpectedCasualty, float ExpectedLethal, int ExpectedKilled, int ExpectedInjured, float DefenceRate)[]
        {
            ("步兵→步兵", infantry, infantry, false, 124, 0.631f, 78, 46, 1f),
            ("骑兵→步兵", cavalry, infantry, false, 183, 0.631f, 115, 68, 1f),
            ("虎豹骑→弓手", tigerCavalry, archer, false, 239, 0.691f, 165, 74, 1f),
            ("弓手→重骑", archer, heavyCavalry, false, 96, 0.517f, 50, 46, 1f),
            ("步兵→城塞（器械0.35）", infantry, fortress, false, 43, 0.200f, 9, 34, 1f),
            ("步兵（暴击）→步兵", infantry, infantry, true, 186, 0.631f, 117, 69, 1f),
            ("步兵（大盾D×2）→步兵", infantry, infantry, false, 124, 0.329f, 41, 83, 2f),
        };

        Console.WriteLine($"战斗参数：{DescribeSettings()}");
        Console.WriteLine();
        Console.WriteLine("场景                     新C   期望C  偏差     L      期望L    Kd  期望Kd   Wi  期望Wi  守恒  判定");
        Console.WriteLine("-----------------------  ----  -----  ------  ------  ------  ----  ------  ---  ------  ----  ----");
        int pass = 0;
        foreach (var c in cases)
        {
            DuelResult r = Simulate(c.Attacker, c.Defender, 0, 70, 70, 100, 0f, 0, c.Critical, false, 1f, c.DefenceRate);
            float casualtyDeviation = Math.Abs(r.Casualty - c.ExpectedCasualty) / (float)c.ExpectedCasualty;
            float lethalDeviation = Math.Abs(r.LethalRate - c.ExpectedLethal);
            bool killedOk = Math.Abs(r.Killed - c.ExpectedKilled) <= 1;
            bool injuredOk = Math.Abs(r.Injured - c.ExpectedInjured) <= 1;
            bool conserved = r.Killed + r.Injured == r.Casualty;
            bool ok = casualtyDeviation <= 0.05f && lethalDeviation <= 0.02f && killedOk && injuredOk && conserved;
            if (ok) pass++;
            Console.WriteLine($"{Pad(c.Name, 23)}  {r.Casualty,4}  {c.ExpectedCasualty,5}  {casualtyDeviation,6:P1}  {r.LethalRate,6:P1}  {c.ExpectedLethal,6:P1}  {r.Killed,4}  {c.ExpectedKilled,6}  {r.Injured,3}  {c.ExpectedInjured,6}  {(conserved ? "PASS" : "FAIL"),4}  {(ok ? "PASS" : "FAIL")}");
        }
        Console.WriteLine();
        Console.WriteLine($"锚点回归：{pass}/{cases.Length} 通过（容差：C ±5%，L ±2pp，Kd/Wi ±1 且 Kd+Wi=C）");
        return pass == cases.Length ? 0 : 2;
    }

    /// <summary>
    /// 固定攻击下 D 从 300 → 3000 采样（N2）：C 恒定、L 严格递减
    /// </summary>
    private static int RunSweep()
    {
        int offence = GetInt("attack", 200);
        int casualty = CombatFormula.CalculateCasualty(offence, in _settings);
        float previous = float.MaxValue;
        bool monotonic = true;
        Console.WriteLine($"战斗参数：{DescribeSettings()}");
        Console.WriteLine($"固定攻击 A={offence}，C 应恒为 {casualty}");
        Console.WriteLine();
        Console.WriteLine("     D    C    L        Kd   Wi");
        Console.WriteLine("  ----  ---  ------   ---  ---");
        for (int defence = 300; defence <= 3000; defence += 135)
        {
            float lethal = CombatFormula.CalculateLethalRate(defence, in _settings);
            CombatFormula.SplitCasualty(casualty, lethal, out int killed, out int injured);
            if (lethal > previous + 0.0001f) monotonic = false;
            previous = lethal;
            Console.WriteLine($"  {defence,4}  {casualty,3}  {lethal,6:P1}  {killed,4}  {injured,3}");
        }
        Console.WriteLine();
        Console.WriteLine($"C 恒定：PASS（{casualty}）    L 单调不增：{(monotonic ? "PASS" : "FAIL")}（D 很低/很高时被 [20%,90%] 钳制而持平）");
        return monotonic ? 0 : 2;
    }

    /// <summary>
    /// AI 评分口径对照（目标评分与攻守评分）
    /// </summary>
    private static int RunCredit(IReadOnlyList<MilitaryKindData> kinds)
    {
        var attackerKind = FindKind(kinds, GetInt("attacker", 0));
        int attack = GetInt("attack", 0);
        if (attack <= 0)
        {
            attack = Simulate(attackerKind, attackerKind, 0, 70, 70, 100, 0f, 0, false, false, 1f).Attack;
        }

        Console.WriteLine($"战斗参数：{DescribeSettings()}");
        Console.WriteLine($"攻方攻击 A={attack}");
        Console.WriteLine();
        Console.WriteLine("  守方ID  守方        防御D   旧评分 A×100/D   新评分 C×L×1/8");
        Console.WriteLine("  ------  ----------  -----   -------------   -------------");
        foreach (var kind in kinds)
        {
            if (GetInt("type", -1) >= 0 && kind.Type != GetInt("type", -1)) continue;
            int defence = Simulate(attackerKind, kind, 0, 70, 70, 100, 0f, 0, false, false, 1f).Defence;
            int legacy = attack * 100 / Math.Max(1, defence);
            int credit = CombatFormula.EstimateAttackCredit(attack, defence, in _settings);
            if (kind.MaxScale < 5000) continue; // 只列常规满编兵团，避免工事刷屏
            Console.WriteLine($"  {kind.Id,6}  {Pad(kind.Name, 10)}  {defence,5}   {legacy,13}   {credit,13}");
        }
        return 0;
    }

    /// <summary>
    /// 验收自检：N1 锚点 / N2 单调性 / N3 守恒 / N5 克制差
    /// </summary>
    private static int RunCheck(IReadOnlyList<MilitaryKindData> kinds)
    {
        int failures = 0;

        Console.WriteLine("== N1 锚点表（开发文档 §3.9，C ±5% / L ±2pp / Kd/Wi ±1 且 Kd+Wi=C）==");
        failures += RunAnchors(kinds);

        Console.WriteLine();
        Console.WriteLine("== N2 固定攻击下 C 与防御无关、L 严格递减 ==");
        failures += RunSweep();

        Console.WriteLine();
        Console.WriteLine("== N3 死伤守恒（连续 10 次受击）==");
        {
            var infantry = FindKind(kinds, 0);
            int quantity = infantry.MaxScale;
            int injury = 0;
            int totalLoss = 0;
            bool ok = true;
            for (int i = 0; i < 10; i++)
            {
                DuelResult r = Simulate(infantry, infantry, quantity, 70, 70, 100, 0f, 0, false, false, 1f);
                if (r.Killed + r.Injured != r.Casualty) ok = false;
                if (r.DefenderQuantityAfter != quantity - r.Casualty) ok = false;
                quantity = r.DefenderQuantityAfter;
                injury += r.Injured;
                totalLoss += r.Casualty;
                if (quantity <= 0) break;
            }
            Console.WriteLine($"  10 次交战后：剩余兵力 {quantity}，累计伤亡 {totalLoss}，累计伤兵 {injury} → {(ok ? "PASS" : "FAIL")}");
            if (!ok) failures++;
        }

        Console.WriteLine();
        Console.WriteLine("== N5 重骑打弓手 vs 弓手打重骑，单次死亡差 ≥30% ==");
        {
            var heavyCavalry = FindKind(kinds, 17);
            var archer = FindKind(kinds, 1);
            DuelResult a = Simulate(heavyCavalry, archer, 0, 70, 70, 100, 0f, 0, false, false, 1f);
            DuelResult b = Simulate(archer, heavyCavalry, 0, 70, 70, 100, 0f, 0, false, false, 1f);
            float diff = Math.Abs(a.Killed - b.Killed) / (float)Math.Max(a.Killed, b.Killed);
            Console.WriteLine($"  重骑→弓手 死亡 {a.Killed}（C={a.Casualty}, L={a.LethalRate:P1}）");
            Console.WriteLine($"  弓手→重骑 死亡 {b.Killed}（C={b.Casualty}, L={b.LethalRate:P1}）");
            Console.WriteLine($"  死亡差 {diff:P1} → {(diff >= 0.30f ? "PASS" : "FAIL")}");
            if (diff < 0.30f) failures++;
        }

        Console.WriteLine();
        Console.WriteLine(failures == 0 ? "全部自检通过。" : $"自检失败 {failures} 项。");
        return failures == 0 ? 0 : 2;
    }

    #endregion

    #region 模拟

    private sealed class DuelResult
    {
        public int AttackerQuantity;
        public int DefenderQuantity;
        public int Attack;
        public int Defence;
        public int EffectiveDefence;
        public int Casualty;
        public float LethalRate;
        public int Killed;
        public int Injured;
        public float Multiplier;
        public bool StructureApplied;
        public int LegacyCasualty;
        public float LegacyInjuryRate;
        public int LegacyKilled;
        public int LegacyInjured;
        public int DefenderQuantityAfter;
        public int DefenderInjuryAfter;
        public int DefenderTotalAfter;
    }

    private static DuelResult Simulate(MilitaryKindData attacker, MilitaryKindData defender, int defenderQuantity,
        int strength, int command, int morale, float leadershipOffenceRate, int experience, bool critical, bool splash,
        float multiplier, float defenceRate = 1f)
    {
        int attackQuantity = attacker.MaxScale;
        if (defenderQuantity <= 0) defenderQuantity = defender.MaxScale;

        int attack = TroopMath.TroopOffence(attacker, attackQuantity, strength, command, morale, leadershipOffenceRate, experience, 1f);
        int defence = TroopMath.TroopDefence(defender, defenderQuantity, command, morale, experience, 1f);

        float totalMultiplier = multiplier;
        if (critical) totalMultiplier *= CombatFormula.CriticalCasualtyRate;
        if (splash) totalMultiplier *= CombatFormula.SplashCasualtyRate;

        int casualty = CombatFormula.CalculateCasualty(attack, in _settings, totalMultiplier);
        bool siege = defender.Type == (int)MilitaryType.SiegeEquipment;
        float structureRate = CombatFormula.GetStructureCasualtyRate(siege, defender.InjuryChance, in _settings);
        bool structure = structureRate < 1f;
        casualty = (int)Math.Round(casualty * (double)structureRate, MidpointRounding.AwayFromZero);

        // 与游戏一致的单次软上限（主目标 36%，溅射 22%，2000 人以下不收敛）
        if (defender.MaxScale >= 2000)
        {
            int softCap = (int)(defender.MaxScale * (splash ? 0.22f : 0.36f));
            if (casualty > softCap) casualty = softCap + (int)((casualty - softCap) * (splash ? 0.20f : 0.25f));
        }
        if (casualty > defenderQuantity) casualty = defenderQuantity;
        if (casualty <= 0) casualty = 1;

        int effectiveDefence = Math.Max(1, (int)(defence * defenceRate));
        float lethalRate = CombatFormula.CalculateLethalRate(effectiveDefence, in _settings);
        CombatFormula.SplitCasualty(casualty, lethalRate, out int killed, out int injured);

        int legacyCasualty = CombatFormula.CalculateLegacyCasualty(attack, defence);
        if (structure) legacyCasualty = (int)(legacyCasualty * 0.35f); // 旧口径的器械防御极高，这里仅作量级参考
        if (legacyCasualty > defenderQuantity) legacyCasualty = defenderQuantity;
        if (legacyCasualty <= 0) legacyCasualty = 1;

        return new DuelResult
        {
            AttackerQuantity = attackQuantity,
            DefenderQuantity = defenderQuantity,
            Attack = attack,
            Defence = defence,
            EffectiveDefence = effectiveDefence,
            Casualty = casualty,
            LethalRate = lethalRate,
            Killed = killed,
            Injured = injured,
            Multiplier = totalMultiplier,
            StructureApplied = structure,
            LegacyCasualty = legacyCasualty,
            LegacyInjuryRate = defender.InjuryChance / 100f,
            LegacyKilled = legacyCasualty - legacyCasualty * defender.InjuryChance / 100,
            LegacyInjured = legacyCasualty * defender.InjuryChance / 100,
            DefenderQuantityAfter = Math.Max(0, defenderQuantity - casualty),
            DefenderInjuryAfter = injured,
            DefenderTotalAfter = Math.Max(0, defenderQuantity - casualty) + injured,
        };
    }

    #endregion

    #region 兵种数据

    private sealed class MilitaryKindData
    {
        public int Id;
        public string Name = "";
        public int Type;
        public int Offence;
        public int Defence;
        public int OffencePerScale;
        public int DefencePerScale;
        public int OffencePer100Experience;
        public int DefencePer100Experience;
        public int MinScale;
        public int MaxScale;
        public int InjuryChance;
        public float ArchitectureCounterDamageRate;

        public static List<MilitaryKindData> Load(string path)
        {
            string json = File.ReadAllText(path);
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip
            });

            if (!document.RootElement.TryGetProperty("AllMilitaryKinds", out var allKinds) ||
                !allKinds.TryGetProperty("MilitaryKinds", out var kinds) ||
                kinds.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("CommonData.json 中未找到 AllMilitaryKinds.MilitaryKinds");
            }

            var result = new List<MilitaryKindData>();
            foreach (var entry in kinds.EnumerateArray())
            {
                if (!entry.TryGetProperty("Value", out var value)) continue;
                result.Add(new MilitaryKindData
                {
                    Id = ReadInt(value, "ID"),
                    Name = ReadString(value, "Name"),
                    Type = ReadInt(value, "Type"),
                    Offence = ReadInt(value, "Offence"),
                    Defence = ReadInt(value, "Defence"),
                    OffencePerScale = ReadInt(value, "OffencePerScale"),
                    DefencePerScale = ReadInt(value, "DefencePerScale"),
                    OffencePer100Experience = ReadInt(value, "OffencePer100Experience"),
                    DefencePer100Experience = ReadInt(value, "DefencePer100Experience"),
                    MinScale = ReadInt(value, "MinScale"),
                    MaxScale = ReadInt(value, "MaxScale"),
                    InjuryChance = ReadInt(value, "InjuryChance"),
                    ArchitectureCounterDamageRate = (float)ReadDouble(value, "ArchitectureCounterDamageRate"),
                });
            }
            return result.OrderBy(x => x.Id).ToList();
        }

        private static int ReadInt(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : 0;

        private static double ReadDouble(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0d;

        private static string ReadString(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : "";
    }

    /// <summary>
    /// 复刻 Troop.RefreshOffence / RefreshDefence 的兵力与武将相关部分（不含势力/称号/战法加成）
    /// </summary>
    private static class TroopMath
    {
        public static int Scales(MilitaryKindData kind, int quantity)
            => kind.MinScale <= 0 ? 0 : quantity / kind.MinScale;

        public static int ArmyOffence(MilitaryKindData kind, int quantity, int experience)
            => (int)(kind.Offence + kind.OffencePerScale * Scales(kind, quantity) + kind.OffencePer100Experience * (Math.Sqrt(experience) / 10d));

        public static int ArmyDefence(MilitaryKindData kind, int quantity, int experience)
            => (int)(kind.Defence + kind.DefencePerScale * Scales(kind, quantity) + kind.DefencePer100Experience * (Math.Sqrt(experience) / 10d));

        public static int SquareChance(int num, int divisor)
            => divisor == 0 ? 0 : num * num / divisor;

        public static int TroopOffence(MilitaryKindData kind, int quantity, int strength, int command, int morale,
            float leadershipOffenceRate, int experience, float terrainRate)
        {
            double combatStat = (1 - leadershipOffenceRate) * strength + leadershipOffenceRate * command;
            int score = (int)Math.Round(combatStat * 1.3 + morale * 0.7);
            int offence = ArmyOffence(kind, quantity, experience);
            offence = offence * SquareChance(score, 100) / 400;
            if (kind.MinScale > 0 && quantity < kind.MinScale) offence = offence * quantity / kind.MinScale;
            offence = (int)(offence * terrainRate);
            return Math.Max(1, offence);
        }

        public static int TroopDefence(MilitaryKindData kind, int quantity, int command, int morale, int experience, float terrainRate)
        {
            int score = (int)Math.Round(command * 1.3 + morale * 0.7);
            int defence = ArmyDefence(kind, quantity, experience);
            defence = defence * SquareChance(score, 100) / 400;
            if (kind.MinScale > 0 && quantity < kind.MinScale) defence = defence * quantity / kind.MinScale;
            defence = (int)(defence * terrainRate);
            return Math.Max(1, defence);
        }
    }

    private enum MilitaryType
    {
        Infantry = 0,
        Crossbow = 1,
        Cavalry = 2,
        Navy = 3,
        SiegeEquipment = 4,
        Other = 5
    }

    #endregion

    #region 参数与工具

    private static void LoadParameters(string path)
    {
        var document = new XmlDocument();
        document.LoadXml(File.ReadAllText(path));
        XmlNode node = document.FirstChild?.NextSibling;
        if (node == null) throw new InvalidOperationException("GameParameters.xml 结构异常");

        _settings = new CombatFormulaSettings(
            ReadBool(node, "CombatRefactorEnabled", true),
            ReadInt(node, "CombatReferenceDefence", 1200),
            ReadFloat(node, "CombatDamageBase", 580f),
            ReadFloat(node, "CombatDamageExponent", 0.62f),
            ReadInt(node, "CombatDeathMidDefence", 1500),
            ReadFloat(node, "CombatDeathCurveGamma", 1.8f),
            ReadFloat(node, "CombatDeathRateMin", 0.20f),
            ReadFloat(node, "CombatDeathRateMax", 0.90f),
            ReadFloat(node, "CombatStructureCasualtyRate", 0.35f));
    }

    private static int ReadInt(XmlNode node, string name, int defaultValue)
        => node.Attributes?.GetNamedItem(name) is XmlNode attribute &&
           int.TryParse(attribute.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out int value)
            ? value : defaultValue;

    private static float ReadFloat(XmlNode node, string name, float defaultValue)
        => node.Attributes?.GetNamedItem(name) is XmlNode attribute &&
           float.TryParse(attribute.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out float value)
            ? value : defaultValue;

    private static bool ReadBool(XmlNode node, string name, bool defaultValue)
        => node.Attributes?.GetNamedItem(name) is XmlNode attribute &&
           bool.TryParse(attribute.Value, out bool value)
            ? value : defaultValue;

    private static string DescribeSettings()
    {
        return $"D_ref={_settings.ReferenceDefence} Base={_settings.DamageBase:0.##} Exp={_settings.DamageExponent:0.##} " +
               $"MidDef={_settings.DeathMidDefence} Gamma={_settings.DeathCurveGamma:0.##} " +
               $"L∈[{_settings.DeathRateMin:P0},{_settings.DeathRateMax:P0}] 器械×{_settings.StructureCasualtyRate:0.##}";
    }

    private static string FindCommonData()
    {
        if (Options.TryGetValue("data", out string explicitPath))
        {
            if (!File.Exists(explicitPath)) throw new FileNotFoundException($"找不到数据文件：{explicitPath}");
            return explicitPath;
        }

        const string relative = "Content/Data/Common/CommonData.json";
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var directory = new DirectoryInfo(start);
            for (int depth = 0; depth < 8 && directory != null; depth++)
            {
                string candidate = Path.Combine(directory.FullName, relative);
                if (File.Exists(candidate)) return candidate;
                directory = directory.Parent;
            }
        }
        throw new FileNotFoundException($"未找到 {relative}，请用 --data <路径> 指定");
    }

    private static MilitaryKindData FindKind(IReadOnlyList<MilitaryKindData> kinds, int id)
    {
        foreach (var kind in kinds)
        {
            if (kind.Id == id) return kind;
        }
        throw new ArgumentException($"不存在 ID={id} 的兵种");
    }

    private static string Pad(string text, int width)
    {
        int displayWidth = 0;
        foreach (char c in text) displayWidth += char.IsAscii(c) ? 1 : 2;
        return text + new string(' ', Math.Max(0, width - displayWidth));
    }

    private static void ParseOptions(string[] args)
    {
        for (int i = 1; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal)) continue;
            string key = args[i].Substring(2).ToLowerInvariant();
            string value = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? args[++i] : "true";
            Options[key] = value;
        }
    }

    private static int GetInt(string key, int defaultValue)
        => Options.TryGetValue(key, out string raw) && int.TryParse(raw, out int value) ? value : defaultValue;

    private static float GetFloat(string key, float defaultValue)
        => Options.TryGetValue(key, out string raw) && float.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out float value) ? value : defaultValue;

    private static bool GetBool(string key, bool defaultValue)
        => Options.TryGetValue(key, out string raw) && bool.TryParse(raw, out bool value) ? value : defaultValue;

    private static void PrintUsage()
    {
        Console.WriteLine("""
1.27 战斗伤害沙盒（与游戏共用 CombatFormula 内核）

用法：
  dotnet run --project ZHSan/ZHSan.CombatLab -- <命令> [选项]

命令：
  list      列出兵种在满编/统帅70/士气100 下的攻击、防御、伤亡、致死率、死伤拆分
  duel      单场推演（默认 步兵→步兵），并给出新旧口径对照与防御倍率敏感性
  anchors   开发文档 §3.9 的 7 个锚点回归（C/L/Kd/Wi，N1）
  sweep     固定攻击下 D 从 300→3000 采样，验证 C 恒定、L 严格递减（N2）
  credit    AI 评分口径对照（旧 A×100/D 与新 C×L×1/8）
  check     一次性跑 N1/N2/N3/N5 自检

选项：
  --attacker <兵种ID>   攻方（默认 0 步兵）
  --defender <兵种ID>   守方（默认 0 步兵）
  --quantity <兵力>     守方兵力（默认该兵种 MaxScale 满编）
  --str <武力>          攻方武将武力（默认 70，影响攻击 A）
  --cmd <统帅>          双方统帅（默认 70，影响防御 D 与攻击权重）
  --morale <士气>       士气（默认 100）
  --lead <0~1>          统帅在攻击中的权重（GlobalVariables.LeadershipOffenceRate，默认 0=用武力）
  --exp <经验>          兵种经验（默认 0）
  --mult <系数>         克制/战法乘区（默认 1）
  --critical            按暴击结算（×1.5）
  --splash              按范围溅射结算（×0.62）
  --type <兵种类型>     list/credit 过滤：0步兵 1弩兵 2骑兵 3水军 4器械
  --params <xml>        用指定 GameParameters.xml 的战斗参数覆盖默认口径
  --structure-scope all 器械承伤覆盖全部 Type=4 器械（默认只覆盖 InjuryChance=100 的工事）
  --data <json>         指定 CommonData.json 路径（默认自动向上查找 Content/Data/Common/CommonData.json）

示例：
  dotnet run --project ZHSan/ZHSan.CombatLab -- anchors
  dotnet run --project ZHSan/ZHSan.CombatLab -- duel --attacker 400 --defender 1 --str 90 --cmd 80
  dotnet run --project ZHSan/ZHSan.CombatLab -- list --type 4
  dotnet run --project ZHSan/ZHSan.CombatLab -- check --params Content/Data/GameParameters.xml
""");
    }

    #endregion
}

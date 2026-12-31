using System.Globalization;
using System.Xml;
using GameObjects.TroopDetail;

namespace BattleLab;

/// <summary>
/// 一场推演的全部可调参数。
/// 公式参数（D_ref / Base / Exp / MidDef / Gamma / L 上下限 / 器械承伤）直接来自游戏
/// GameParameters.xml 的 13 个 Combat* 项，与 <see cref="CombatFormulaSettings"/> 一一对应；
/// 其余为沙盒自身的推演口径（回合上限、停止条件、地形、克制）。
/// </summary>
public sealed class BattleSettings
{
    /// <summary>1.27 战斗公式参数</summary>
    public CombatFormulaSettings Formula { get; set; } = CombatFormulaSettings.Default;

    /// <summary>全局兵力伤害倍率（GameParameters.TroopDamageRate）</summary>
    public float TroopDamageRate { get; set; } = 1f;

    /// <summary>地形攻防系数（1 = 平地）</summary>
    public float TerrainRate { get; set; } = 1f;

    /// <summary>攻方武力/统帅权重（GlobalVariables.LeadershipOffenceRate 默认 0，即纯武力）</summary>
    public double LeadershipOffenceRate { get; set; }

    /// <summary>单场最多推演回合数</summary>
    public int MaxRounds { get; set; } = 12;

    /// <summary>兵力低于初始的该比例即视为溃散（0 表示只在兵力归零/士气归零时结束）</summary>
    public float StopQuantityRatio { get; set; }

    /// <summary>攻方兵种克制增伤（无战法/克制数据时保持 1）</summary>
    public float OffenceSubdue { get; set; } = 1f;

    /// <summary>守方兵种克制系数（1.27 起只作用于致死率：L × 1/该系数）</summary>
    public float DefenceSubdue { get; set; } = 1f;

    /// <summary>是否启用单次打击伤亡软上限（游戏里 MaxScale ≥ 2000 时按 36% 起收敛）</summary>
    public bool SoftCapEnabled { get; set; } = true;

    /// <summary>是否走 1.27 新口径（false 则退化为 1.26 旧公式，仅作对照）</summary>
    public bool UseNewFormula { get; set; } = true;

    public static BattleSettings Default => new();

    public BattleSettings Clone() => (BattleSettings)MemberwiseClone();

    /// <summary>
    /// 从游戏 GameParameters.xml 读取 13 个战斗参数（缺失项沿用默认值）
    /// </summary>
    public static BattleSettings LoadGameParameters(string xmlPath)
    {
        var settings = Default;
        if (!File.Exists(xmlPath)) throw new FileNotFoundException($"找不到参数文件：{xmlPath}");

        var document = new XmlDocument();
        document.LoadXml(File.ReadAllText(xmlPath));
        XmlElement root = document.DocumentElement;
        if (root == null) throw new InvalidOperationException("GameParameters.xml 结构异常");

        bool enabled = ReadBool(root, "CombatRefactorEnabled", true);
        int referenceDefence = ReadInt(root, "CombatReferenceDefence", 1200);
        float damageBase = ReadFloat(root, "CombatDamageBase", 580f);
        float exponent = ReadFloat(root, "CombatDamageExponent", 0.62f);
        int midDefence = ReadInt(root, "CombatDeathMidDefence", 1500);
        float gamma = ReadFloat(root, "CombatDeathCurveGamma", 1.8f);
        float minRate = ReadFloat(root, "CombatDeathRateMin", 0.20f);
        float maxRate = ReadFloat(root, "CombatDeathRateMax", 0.90f);
        float structureRate = ReadFloat(root, "CombatStructureCasualtyRate", 0.35f);

        settings.UseNewFormula = enabled;
        settings.Formula = new CombatFormulaSettings(enabled, referenceDefence, damageBase, exponent,
            midDefence, gamma, minRate, maxRate, structureRate);
        settings.TroopDamageRate = ReadFloat(root, "TroopDamageRate", 1f);
        return settings;
    }

    /// <summary>参数单行描述（报告抬头/状态栏）</summary>
    public string Describe()
    {
        CombatFormulaSettings f = Formula;
        string range = string.Format(CultureInfo.InvariantCulture, "{0:0}%–{1:0}%",
            f.DeathRateMin * 100f, f.DeathRateMax * 100f);
        return string.Format(CultureInfo.InvariantCulture,
            "D_ref={0} Base={1:0.##} Exp={2:0.###} MidDef={3} Gamma={4:0.##} L∈[{5}] 器械×{6:0.##} 伤害倍率×{7:0.##}",
            f.ReferenceDefence, f.DamageBase, f.DamageExponent, f.DeathMidDefence, f.DeathCurveGamma,
            range, f.StructureCasualtyRate, TroopDamageRate);
    }

    private static int ReadInt(XmlElement root, string name, int defaultValue)
        => int.TryParse(root.GetAttribute(name), NumberStyles.Any, CultureInfo.InvariantCulture, out int value)
            ? value : defaultValue;

    private static float ReadFloat(XmlElement root, string name, float defaultValue)
        => float.TryParse(root.GetAttribute(name), NumberStyles.Any, CultureInfo.InvariantCulture, out float value)
            ? value : defaultValue;

    private static bool ReadBool(XmlElement root, string name, bool defaultValue)
    {
        string raw = root.GetAttribute(name);
        return string.IsNullOrWhiteSpace(raw) ? defaultValue : bool.TryParse(raw, out bool value) ? value : defaultValue;
    }
}

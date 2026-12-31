using System;

namespace GameObjects.TroopDetail;

/// <summary>
/// 1.27 战斗结算参数快照（由 <see cref="GameGlobal.Parameters.GetCombatFormulaSettings"/> 生成）
/// 只包含公式需要的值，便于沙盒工程复用同一份内核实现。
/// </summary>
public readonly struct CombatFormulaSettings
{
    /// <summary>
    /// 是否启用 1.27 新口径（false 走 1.26 旧公式）
    /// </summary>
    public readonly bool Enabled;

    /// <summary>
    /// 参考防御 D_ref（替换旧公式中的守方防御）
    /// </summary>
    public readonly int ReferenceDefence;

    /// <summary>
    /// 伤亡基准值
    /// </summary>
    public readonly float DamageBase;

    /// <summary>
    /// 攻击压缩指数
    /// </summary>
    public readonly float DamageExponent;

    /// <summary>
    /// 致死率 50% 对应的防御值
    /// </summary>
    public readonly int DeathMidDefence;

    /// <summary>
    /// 致死率曲线陡度
    /// </summary>
    public readonly float DeathCurveGamma;

    /// <summary>
    /// 致死率下限
    /// </summary>
    public readonly float DeathRateMin;

    /// <summary>
    /// 致死率上限
    /// </summary>
    public readonly float DeathRateMax;

    /// <summary>
    /// 器械/工事承伤系数
    /// </summary>
    public readonly float StructureCasualtyRate;

    public CombatFormulaSettings(bool enabled, int referenceDefence, float damageBase, float damageExponent,
        int deathMidDefence, float deathCurveGamma, float deathRateMin, float deathRateMax, float structureCasualtyRate)
    {
        Enabled = enabled;
        ReferenceDefence = referenceDefence > 0 ? referenceDefence : 1200;
        DamageBase = damageBase > 0f ? damageBase : 580f;
        DamageExponent = damageExponent > 0f ? damageExponent : 0.62f;
        DeathMidDefence = deathMidDefence > 0 ? deathMidDefence : 1500;
        DeathCurveGamma = deathCurveGamma > 0f ? deathCurveGamma : 1.8f;
        DeathRateMin = deathRateMin;
        DeathRateMax = deathRateMax;
        StructureCasualtyRate = structureCasualtyRate > 0f ? structureCasualtyRate : 0.35f;
    }

    /// <summary>
    /// 开发文档 §4.3 的默认值
    /// </summary>
    public static CombatFormulaSettings Default => new(
        true, 1200, 580f, 0.62f, 1500, 1.8f, 0.20f, 0.90f, 0.35f);
}

/// <summary>
/// 器械承伤（M_结构）的覆盖范围。代码开关，不占 XML 参数集。
/// </summary>
public enum StructureCasualtyScope
{
    /// <summary>只覆盖 InjuryChance=100 的工事/结构（23 个，默认）</summary>
    StructuresOnly = 0,

    /// <summary>覆盖全部 Type=4 器械（含 7 个野战器械，1.26 观感，仅备选）</summary>
    AllSiegeEquipment = 1
}

/// <summary>
/// 1.27 战斗结算内核（开发文档 §3.2 / §3.4 / §3.8）
/// 公式：C = CombatDamageBase × (A / D_ref)^Exponent × 乘区；
///       L = clamp(Min, Max, 1 / (1 + (D_eff / MidDefence)^Gamma))；
///       死亡 Kd = round(C × L)，伤兵 Wi = C − Kd（只对 Kd 取整一次）。
/// 本类只依赖 System，供游戏与伤害沙盒（ZHSan.CombatLab）共用，避免两套口径漂移。
/// </summary>
public static class CombatFormula
{    /// <summary>
    /// 溅射副目标伤亡衰减
    /// </summary>
    public const float SplashCasualtyRate = 0.62f;

    /// <summary>
    /// 暴击伤亡倍率（只放大伤亡，不改致死率）
    /// </summary>
    public const float CriticalCasualtyRate = 1.5f;

    /// <summary>
    /// 防御侧兵种克制的封底（最多把致死率放大到 1/0.40 = 2.5 倍）
    /// </summary>
    public const float MinDefenceSubdueRate = 0.40f;

    /// <summary>
    /// 攻方兵种克制增伤的收敛起点（开发文档 §3.2 M_克制）
    /// </summary>
    public const float OffenceSubdueSoftCap = 1.75f;

    /// <summary>
    /// 超过收敛起点后的边际系数（1.75 之上只按 50% 生效）
    /// </summary>
    public const float OffenceSubdueSoftCapRate = 0.50f;

    /// <summary>
    /// 工事/结构判定阈值：兵种 InjuryChance ≥ 100 即结构（现库 23 个工事全部命中，7 个野战器械不命中）
    /// </summary>
    public const int StructureInjuryChance = 100;

    /// <summary>
    /// 有效防御下限（开发文档 B1）
    /// </summary>
    public const int MinEffectiveDefence = 1;

    /// <summary>
    /// AI 评分缩放：把“期望击杀”折算回旧评分量级（旧式 Offence×100/Defence 在基准兵团约 9 分）
    /// </summary>
    public const float AICreditScale = 0.125f;

    /// <summary>
    /// 伤亡 C（开发文档 §3.2 ①）
    /// A_eff 已含士气/统帅平方项、地形、战法与爆发收敛；D_ref 是常量，与守方防御无关。
    /// </summary>
    /// <param name="offence">攻击方有效攻击 A_eff</param>
    /// <param name="settings">公式参数</param>
    /// <param name="multiplier">乘区（克制/暴击/溅射/战法/器械承伤），默认 1</param>
    public static int CalculateCasualty(int offence, in CombatFormulaSettings settings, float multiplier = 1f)
    {
        double ratio = Math.Max(0, offence) / (double)settings.ReferenceDefence;
        double raw = settings.DamageBase * Math.Pow(ratio, settings.DamageExponent) * Math.Max(0f, multiplier);
        if (raw <= 0d) return 1; // B2：未被格挡时取 1
        return (int)Math.Round(raw, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// 致死率 L（开发文档 §3.2 ②），已按 [DeathRateMin, DeathRateMax] 钳制
    /// </summary>
    /// <param name="defence">受击方有效防御 D_eff（含破防、TempRateOfDefence、城池据守与爆发收敛）</param>
    /// <param name="settings">公式参数</param>
    /// <param name="lethalityMultiplier">致死率修正（防御侧兵种克制 = 1/最终克制系数；E04 等）</param>
    public static float CalculateLethalRate(int defence, in CombatFormulaSettings settings, float lethalityMultiplier = 1f)
    {
        double effectiveDefence = Math.Max(MinEffectiveDefence, defence);
        double mid = Math.Max(1, settings.DeathMidDefence);
        double gamma = Math.Max(0.01f, settings.DeathCurveGamma);
        double raw = 1d / (1d + Math.Pow(effectiveDefence / mid, gamma));
        double value = raw * Math.Max(0f, lethalityMultiplier);
        double min = Math.Min(settings.DeathRateMin, settings.DeathRateMax);
        double max = Math.Max(settings.DeathRateMin, settings.DeathRateMax);
        return (float)Math.Clamp(value, min, max);
    }

    /// <summary>
    /// 死伤拆分（开发文档 §3.2 ③）：只对死亡取整一次，伤兵用减法，保证 Kd + Wi = C
    /// </summary>
    public static void SplitCasualty(int casualty, float lethalRate, out int killed, out int injured)
    {
        if (casualty <= 0)
        {
            killed = 0;
            injured = 0;
            return;
        }
        int kd = (int)Math.Round(casualty * (double)Math.Clamp(lethalRate, 0f, 1f), MidpointRounding.AwayFromZero);
        if (kd < 0) kd = 0;
        if (kd > casualty) kd = casualty;
        killed = kd;
        injured = casualty - kd;
    }

    /// <summary>
    /// 攻方兵种克制增伤（开发文档 §3.2 的 M_克制）：
    /// 1.75 以上温和收敛，避免极端叠加拉大最强与最弱鸿沟。
    /// 实战伤害与 AI 三处评分共用本方法，保证“同口径”。
    /// </summary>
    public static float GetOffenceSubdueMultiplier(float rawSubdue)
    {
        if (rawSubdue <= OffenceSubdueSoftCap) return rawSubdue;
        return OffenceSubdueSoftCap + (rawSubdue - OffenceSubdueSoftCap) * OffenceSubdueSoftCapRate;
    }
    /// <summary>
    /// 防御侧兵种克制转致死率修正（开发文档 §3.3）：不再乘伤亡，改为 1 / 最终克制系数
    /// </summary>
    public static float GetDefenceSubdueLethalityMultiplier(float defenceSubdue)
    {
        return 1f / Math.Max(MinDefenceSubdueRate, defenceSubdue);
    }

    /// <summary>
    /// 器械/工事承伤系数 M_结构（开发文档 §3.7）
    /// 2027-01-01 定稿：0.35 只覆盖 InjuryChance=100 的 23 个工事/结构；
    /// 冲车、井栏、投石车等 7 个野战器械按 1.0。切换见 <see cref="StructureCoverage"/>。
    /// </summary>
    /// <param name="isSiegeEquipment">是否 MilitaryType.SiegeEquipment（Type=4）</param>
    /// <param name="injuryChance">兵种数据里的 InjuryChance（用 Kind.InjuryChance，不受临时加成影响）</param>
    public static float GetStructureCasualtyRate(bool isSiegeEquipment, int injuryChance, in CombatFormulaSettings settings)
    {
        if (!isSiegeEquipment) return 1f;
        if (StructureCoverage == StructureCasualtyScope.AllSiegeEquipment) return settings.StructureCasualtyRate;
        return injuryChance >= StructureInjuryChance ? settings.StructureCasualtyRate : 1f;
    }

    /// <summary>
    /// 是否属于“工事/结构”（M_结构 覆盖对象）
    /// </summary>
    public static bool IsStructureKind(bool isSiegeEquipment, int injuryChance)
        => isSiegeEquipment && injuryChance >= StructureInjuryChance;

    /// <summary>
    /// 器械承伤的覆盖范围。这是**代码开关**（不占 M0 的 13 项参数集，也不写进 XML/存档）。
    /// 默认只覆盖工事；确认要回到“所有器械”时把默认值改成 <see cref="StructureCasualtyScope.AllSiegeEquipment"/>
    /// 或在启动处赋一次 <see cref="StructureCoverage"/> 即可，四处判定（实战 / AI 目标 / AI 攻守 / 反击评分）自动同步。
    /// </summary>
    public static StructureCasualtyScope StructureCoverage { get; set; } = StructureCasualtyScope.StructuresOnly;

    /// <summary>
    /// 建筑反击伤亡（开发文档 §3.4）：用 D_ref 替换攻方防御，去掉“防御=减伤”
    /// </summary>
    public static int CalculateArchitectureCounterCasualty(int endurance, int morale, float counterDamageRate, in CombatFormulaSettings settings)
    {
        double sum = Math.Max(0, endurance) + Math.Max(0, morale);
        double raw = sum * Math.Max(0f, counterDamageRate) * 15d / Math.Max(1, settings.ReferenceDefence);
        if (raw <= 0d) return 0;
        return (int)Math.Round(raw, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// 估算期望击杀 C × L（AI 目标评分 / 攻守评分 / 反击评分共用，开发文档 §3.3）
    /// </summary>
    /// <param name="casualtyMultiplier">伤亡乘区（器械承伤 M_结构 等）</param>
    /// <param name="lethalityMultiplier">致死率修正（防御侧兵种克制 1/finalDefMult 等）</param>
    public static int EstimateKilled(int offence, int defence, in CombatFormulaSettings settings,
        float casualtyMultiplier = 1f, float lethalityMultiplier = 1f)
    {
        int casualty = CalculateCasualty(offence, in settings, casualtyMultiplier);
        float lethal = CalculateLethalRate(defence, in settings, lethalityMultiplier);
        return (int)Math.Round(casualty * (double)lethal, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// AI 评分：把期望击杀折算到旧评分量级，避免距离/包夹等加分项被稀释
    /// </summary>
    public static int EstimateAttackCredit(int offence, int defence, in CombatFormulaSettings settings,
        float casualtyMultiplier = 1f, float lethalityMultiplier = 1f)
    {
        int killed = EstimateKilled(offence, defence, in settings, casualtyMultiplier, lethalityMultiplier);
        int credit = (int)Math.Round(killed * (double)AICreditScale, MidpointRounding.AwayFromZero);
        return Math.Max(1, credit);
    }

    /// <summary>
    /// 1.26 旧伤亡公式（仅用于 CombatRefactorEnabled=false 的回滚分支与沙盒对照）
    /// </summary>
    public static int CalculateLegacyCasualty(int offence, int defence, float damageRate = 1f)
    {
        if (defence <= 0) return 0;
        return (int)(Math.Pow(offence / (float)defence, 0.62) * 1.16 * 500 * damageRate);
    }
}

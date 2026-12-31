using GameObjects.TroopDetail;

namespace BattleLab;

/// <summary>
/// 参战部队（攻方或守方）。兵力/伤兵/士气会随回合变化，攻防每回合按当前兵力重算。
/// </summary>
public sealed class BattleSide
{
    public string FactionName { get; set; } = string.Empty;
    public MilitaryKind Kind { get; set; }
    public Person Leader { get; set; }

    public int InitialQuantity { get; set; }
    public int Quantity { get; set; }

    /// <summary>伤兵（已离开队列，可在战后恢复；1.27 由 Wi 累计）</summary>
    public int Injured { get; set; }

    public int InitialMorale { get; set; } = 100;
    public int Morale { get; set; } = 100;

    public int Experience { get; set; }

    public int Command => Leader?.Command ?? 50;
    public int Strength => Leader?.Strength ?? 50;

    /// <summary>累计减员（阵亡 + 伤兵离开队列）</summary>
    public int TotalLoss => InitialQuantity - Quantity;

    /// <summary>本场累计阵亡 = 减员 − 伤兵</summary>
    public int Killed => Math.Max(0, TotalLoss - Injured);

    /// <summary>战损率</summary>
    public float LossRate => InitialQuantity <= 0 ? 0f : TotalLoss / (float)InitialQuantity;

    public int Attack(BattleSettings settings) => TroopMath.Attack(Kind, Quantity, Strength, Command, Morale,
        Experience, settings.LeadershipOffenceRate, settings.TerrainRate);

    public int Defence(BattleSettings settings) => TroopMath.Defence(Kind, Quantity, Command, Morale,
        Experience, settings.TerrainRate);

    /// <summary>开场攻击力（用初始兵力/士气，报告抬头用）</summary>
    public int InitialAttack(BattleSettings settings) => TroopMath.Attack(Kind, InitialQuantity, Strength, Command,
        InitialMorale, Experience, settings.LeadershipOffenceRate, settings.TerrainRate);

    /// <summary>开场防御力</summary>
    public int InitialDefence(BattleSettings settings) => TroopMath.Defence(Kind, InitialQuantity, Command,
        InitialMorale, Experience, settings.TerrainRate);

    public string Name => Leader == null ? $"{Kind?.Name}队" : $"{Leader.Name}队";

    /// <summary>复制一份未开打的部队（对比多组参数时用）</summary>
    public BattleSide Clone() => new()
    {
        FactionName = FactionName,
        Kind = Kind,
        Leader = Leader,
        InitialQuantity = InitialQuantity,
        Quantity = InitialQuantity,
        Injured = 0,
        InitialMorale = InitialMorale,
        Morale = InitialMorale,
        Experience = Experience
    };

    public string Describe(BattleSettings settings)
    {
        string faction = string.IsNullOrWhiteSpace(FactionName) ? "（无所属）" : FactionName;
        return $"{faction} / {Name}（统{Command} 武{Strength}）/ {Kind?.Name}（ID {Kind?.Id}·{Kind?.TypeName}）" +
               $" 兵力 {InitialQuantity}（规模 {TroopMath.Scales(Kind, InitialQuantity)}，MinScale {Kind?.MinScale}，MaxScale {Kind?.MaxScale}）" +
               $" 士气 {InitialMorale} 经验 {Experience} → A={InitialAttack(settings)} D={InitialDefence(settings)}";
    }
}

/// <summary>
/// 单回合结算记录（一次攻方出手 + 一次守方出手）
/// </summary>
public sealed class RoundRecord
{
    public int Round { get; set; }

    /// <summary>回合开始时攻方兵力/士气</summary>
    public int AttackerQuantityBefore { get; set; }
    public int AttackerMoraleBefore { get; set; }

    /// <summary>回合开始时守方兵力/士气</summary>
    public int DefenderQuantityBefore { get; set; }
    public int DefenderMoraleBefore { get; set; }

    /// <summary>攻方攻击力 A、守方防御 D</summary>
    public int AttackerAttack { get; set; }
    public int DefenderDefence { get; set; }

    /// <summary>守方出手的攻击力与攻方防御</summary>
    public int DefenderAttack { get; set; }
    public int AttackerDefence { get; set; }

    /// <summary>攻方打守方：伤亡 C、致死率 L、阵亡 Kd、伤兵 Wi</summary>
    public int DefenderCasualty { get; set; }
    public float DefenderLethal { get; set; }
    public int DefenderKilled { get; set; }
    public int DefenderInjured { get; set; }
    public bool DefenderSoftCapped { get; set; }

    /// <summary>守方打攻方</summary>
    public int AttackerCasualty { get; set; }
    public float AttackerLethal { get; set; }
    public int AttackerKilled { get; set; }
    public int AttackerInjured { get; set; }
    public bool AttackerSoftCapped { get; set; }

    /// <summary>回合结束后兵力/士气</summary>
    public int AttackerQuantityAfter { get; set; }
    public int AttackerMoraleAfter { get; set; }
    public int DefenderQuantityAfter { get; set; }
    public int DefenderMoraleAfter { get; set; }
}

/// <summary>
/// 一场推演的结果
/// </summary>
public sealed class BattleResult
{
    public BattleSide Attacker { get; set; }
    public BattleSide Defender { get; set; }
    public BattleSettings Settings { get; set; }
    public List<RoundRecord> Rounds { get; } = new();
    public string EndReason { get; set; } = "未结算";

    public int TotalCasualtyToDefender => Rounds.Sum(x => x.DefenderCasualty);
    public int TotalCasualtyToAttacker => Rounds.Sum(x => x.AttackerCasualty);
    public int TotalInjuredToDefender => Rounds.Sum(x => x.DefenderInjured);
    public int TotalInjuredToAttacker => Rounds.Sum(x => x.AttackerInjured);
}

/// <summary>
/// 回合制战斗推演（1v1）。口径严格按 1.27 内核：
///   每回合双方同时出手 → C = Base × (A/D_ref)^Exp × 乘区（克制/器械承伤），受 36% 满编软上限约束；
///   再按守方 D 求致死率 L，Kd/Wi 拆分；兵力减 C、伤兵加 Wi、士气按 −(C/100 × ((75−统)/50 + 1)) 衰减；
///   下一回合用新的兵力/士气重算 A/D，直到兵尽、士气归零或达到回合/兵力停止条件。
/// 弹道/地形/战法/称号/科技/单挑等未建模（见使用说明的“限制”）。
/// </summary>
public static class BattleSimulator
{
    public static BattleResult Run(BattleSide attacker, BattleSide defender, BattleSettings settings)
    {
        if (attacker?.Kind == null) throw new ArgumentException("攻方未选择兵种");
        if (defender?.Kind == null) throw new ArgumentException("守方未选择兵种");
        settings ??= BattleSettings.Default;
        if (settings.MaxRounds < 1) settings.MaxRounds = 1;

        var result = new BattleResult { Attacker = attacker, Defender = defender, Settings = settings };

        for (int round = 1; round <= settings.MaxRounds; round++)
        {
            var record = new RoundRecord
            {
                Round = round,
                AttackerQuantityBefore = attacker.Quantity,
                AttackerMoraleBefore = attacker.Morale,
                DefenderQuantityBefore = defender.Quantity,
                DefenderMoraleBefore = defender.Morale,
                // 同时出手：双方都用回合初的数值，避免先手优势
                AttackerAttack = attacker.Attack(settings),
                DefenderDefence = defender.Defence(settings),
                DefenderAttack = defender.Attack(settings),
                AttackerDefence = attacker.Defence(settings)
            };

            Hit toDefender = Strike(settings, record.AttackerAttack, record.DefenderDefence, defender);
            Hit toAttacker = Strike(settings, record.DefenderAttack, record.AttackerDefence, attacker);

            record.DefenderCasualty = toDefender.Casualty;
            record.DefenderLethal = toDefender.Lethal;
            record.DefenderKilled = toDefender.Killed;
            record.DefenderInjured = toDefender.Injured;
            record.DefenderSoftCapped = toDefender.SoftCapped;

            record.AttackerCasualty = toAttacker.Casualty;
            record.AttackerLethal = toAttacker.Lethal;
            record.AttackerKilled = toAttacker.Killed;
            record.AttackerInjured = toAttacker.Injured;
            record.AttackerSoftCapped = toAttacker.SoftCapped;

            Apply(defender, toDefender);
            Apply(attacker, toAttacker);

            record.DefenderQuantityAfter = defender.Quantity;
            record.DefenderMoraleAfter = defender.Morale;
            record.AttackerQuantityAfter = attacker.Quantity;
            record.AttackerMoraleAfter = attacker.Morale;
            result.Rounds.Add(record);

            string reason = CheckEnd(attacker, defender, settings);
            if (reason != null)
            {
                result.EndReason = reason;
                return result;
            }
            if (round >= settings.MaxRounds)
            {
                result.EndReason = $"达到回合上限 {settings.MaxRounds}";
                return result;
            }
        }

        result.EndReason = $"达到回合上限 {settings.MaxRounds}";
        return result;
    }

    private readonly struct Hit
    {
        public readonly int Casualty;
        public readonly int Killed;
        public readonly int Injured;
        public readonly float Lethal;
        public readonly bool SoftCapped;

        public Hit(int casualty, int killed, int injured, float lethal, bool softCapped)
        {
            Casualty = casualty;
            Killed = killed;
            Injured = injured;
            Lethal = lethal;
            SoftCapped = softCapped;
        }
    }

    /// <summary>
    /// 一次打击的结算：先算伤亡 C（含器械承伤与软上限），再按目标当前防御算致死率并拆分。
    /// </summary>
    private static Hit Strike(BattleSettings settings, int offence, int targetDefence, BattleSide target)
    {
        if (target.Quantity <= 0) return default;

        if (!settings.UseNewFormula)
        {
            // 1.26 旧口径对照（伤害被守方防御压低，伤兵比例取兵种 InjuryChance）
            int legacy = CombatFormula.CalculateLegacyCasualty(offence, Math.Max(1, targetDefence), settings.TroopDamageRate);
            if (legacy <= 0) legacy = 1;
            if (legacy > target.Quantity) legacy = target.Quantity;
            int legacyInjured = (int)((long)legacy * target.Kind.InjuryChance / 100);
            float legacyRate = target.Kind.InjuryChance / 100f;
            return new Hit(legacy, legacy - legacyInjured, legacyInjured, 1f - legacyRate, false);
        }

        CombatFormulaSettings formula = settings.Formula;
        int casualty = CombatFormula.CalculateCasualty(offence, in formula,
            settings.OffenceSubdue * settings.TroopDamageRate);

        // 器械/工事承伤（§3.7 + 定稿：只覆盖 InjuryChance=100 的 23 个工事）
        float structureRate = CombatFormula.GetStructureCasualtyRate(target.Kind.IsSiegeEquipment, target.Kind.InjuryChance, in formula);
        if (Math.Abs(structureRate - 1f) > 0.0001f)
        {
            casualty = (int)Math.Round(casualty * (double)structureRate, MidpointRounding.AwayFromZero);
        }

        bool softCapped = ApplySoftCap(settings, target, ref casualty);

        if (casualty <= 0) casualty = 1;
        if (casualty > target.Quantity) casualty = target.Quantity;

        float lethal = CombatFormula.CalculateLethalRate(targetDefence, in formula,
            CombatFormula.GetDefenceSubdueLethalityMultiplier(settings.DefenceSubdue));
        CombatFormula.SplitCasualty(casualty, lethal, out int killed, out int injured);
        return new Hit(casualty, killed, injured, lethal, softCapped);
    }

    /// <summary>
    /// 单次打击伤亡软上限（与 Troop.ReceiveAttackDamage 一致）：满编 ≥ 2000 的兵种，
    /// 超过满编 36% 的部分只按 25% 生效。
    /// </summary>
    private static bool ApplySoftCap(BattleSettings settings, BattleSide target, ref int casualty)
    {
        if (!settings.SoftCapEnabled) return false;
        int maxScale = target.Kind.MaxScale;
        if (maxScale < 2000) return false;
        int softCap = (int)(maxScale * 0.36f);
        if (casualty <= softCap) return false;
        casualty = softCap + (int)((casualty - softCap) * 0.25f);
        return true;
    }

    /// <summary>
    /// 落地：兵力减 C、伤兵加 Wi、士气按 1.27 实战公式衰减
    /// </summary>
    private static void Apply(BattleSide side, Hit hit)
    {
        if (hit.Casualty <= 0) return;
        int casualty = Math.Min(hit.Casualty, side.Quantity);
        side.Quantity -= casualty;
        side.Injured += hit.Injured;
        // Troop.SendAttackDamage：-(伤亡/100 × ((75-统帅)/50 + 1))，其中 (75-统)/50 为整数除法
        int moraleFactor = (75 - side.Command) / 50 + 1;
        int moraleLoss = (int)(casualty / 100f * moraleFactor);
        side.Morale = Math.Max(0, side.Morale - moraleLoss);
    }

    private static string CheckEnd(BattleSide attacker, BattleSide defender, BattleSettings settings)
    {
        if (defender.Quantity <= 0) return "守方兵力归零（被全歼）";
        if (attacker.Quantity <= 0) return "攻方兵力归零（被全歼）";
        if (defender.Morale <= 0) return "守方士气归零（溃散）";
        if (attacker.Morale <= 0) return "攻方士气归零（溃散）";
        if (settings.StopQuantityRatio > 0f)
        {
            if (defender.Quantity <= defender.InitialQuantity * settings.StopQuantityRatio) return "守方兵力低于停止比例";
            if (attacker.Quantity <= attacker.InitialQuantity * settings.StopQuantityRatio) return "攻方兵力低于停止比例";
        }
        return null;
    }
}

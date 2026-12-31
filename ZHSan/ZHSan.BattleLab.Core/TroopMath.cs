namespace BattleLab;

/// <summary>
/// 部队攻防复刻（对齐 Troop.RefreshOffence / Troop.RefreshDefence 与 Military.Offence/Defence）：
///   基础值 = Kind.Offence + OffencePerScale × Scales + OffencePer100Experience × √经验 / 10
///   兵力/士气修正 = 基础值 × (统帅×1.3 + 士气×0.7)² / 10000    （SquareChance/400）
///   再乘地形系数，兵力不足 MinScale 时按比例缩减，最后保底 1。
/// 游戏里还有科技/战法/称号/名声/爆发等乘区，剧本里没有对应数据，这里固定为 1。
/// </summary>
public static class TroopMath
{
    /// <summary>规模数 = 兵力 / MinScale</summary>
    public static int Scales(MilitaryKind kind, int quantity)
        => kind.MinScale <= 0 ? 0 : quantity / kind.MinScale;

    public static int ArmyOffence(MilitaryKind kind, int quantity, int experience)
        => (int)(kind.Offence + kind.OffencePerScale * Scales(kind, quantity)
                 + kind.OffencePer100Experience * (Math.Sqrt(experience) / 10d));

    public static int ArmyDefence(MilitaryKind kind, int quantity, int experience)
        => (int)(kind.Defence + kind.DefencePerScale * Scales(kind, quantity)
                 + kind.DefencePer100Experience * (Math.Sqrt(experience) / 10d));

    /// <summary>n²/100，与 GameObject.SquareChance 一致</summary>
    public static int SquareChance(int number, int divisor)
        => divisor == 0 ? 0 : number * number / divisor;

    /// <summary>
    /// 部队攻击 A：主将武力/统帅按 LeadershipOffenceRate 合成，再与士气合成得分。
    /// </summary>
    public static int Attack(MilitaryKind kind, int quantity, int strength, int command, int morale,
        int experience, double leadershipOffenceRate, float terrainRate)
    {
        int attack = ArmyOffence(kind, quantity, experience);
        double combatStat = (1 - leadershipOffenceRate) * strength + leadershipOffenceRate * command;
        int score = (int)Math.Round(combatStat * 1.3 + morale * 0.7);
        attack = attack * SquareChance(score, 100) / 400;
        attack = (int)(attack * terrainRate);
        if (kind.MinScale > 0 && quantity < kind.MinScale) attack = attack * quantity / kind.MinScale;
        return Math.Max(1, attack);
    }

    /// <summary>
    /// 部队防御 D：只用统帅与士气合成得分。
    /// </summary>
    public static int Defence(MilitaryKind kind, int quantity, int command, int morale,
        int experience, float terrainRate)
    {
        int defence = ArmyDefence(kind, quantity, experience);
        int score = (int)Math.Round(command * 1.3 + morale * 0.7);
        defence = defence * SquareChance(score, 100) / 400;
        defence = (int)(defence * terrainRate);
        if (kind.MinScale > 0 && quantity < kind.MinScale) defence = defence * quantity / kind.MinScale;
        return Math.Max(1, defence);
    }
}

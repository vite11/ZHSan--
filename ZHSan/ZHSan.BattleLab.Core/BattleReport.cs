using System.Globalization;
using System.Text;

namespace BattleLab;

/// <summary>
/// 推演结果排版：等宽文本表（GUI 结果框 / CLI 输出）与 CSV 导出。
/// </summary>
public static class BattleReport
{
    public static string ToText(BattleResult result)
    {
        if (result == null) return string.Empty;
        var sb = new StringBuilder();
        BattleSettings settings = result.Settings;

        sb.AppendLine($"==== 战斗推演：{result.Attacker.Name} VS {result.Defender.Name} ====");
        sb.AppendLine($"参数：{settings.Describe()}");
        sb.AppendLine($"口径：{(settings.UseNewFormula ? "1.27 新口径（C 常量参考防御 / L 按防御）" : "1.26 旧口径（伤害被守方防御压低）")}" +
                      $"｜地形×{settings.TerrainRate:0.##}｜克制 攻×{settings.OffenceSubdue:0.##} 守×{settings.DefenceSubdue:0.##}" +
                      $"｜软上限{(settings.SoftCapEnabled ? "开" : "关")}");
        sb.AppendLine($"攻方：{result.Attacker.Describe(settings)}");
        sb.AppendLine($"守方：{result.Defender.Describe(settings)}");
        sb.AppendLine();

        sb.AppendLine(" 回  攻方兵力/士气    A     守方D    守C   L       亡/伤        守方兵力/士气    A     攻方D    攻C   L       亡/伤");
        sb.AppendLine(" --  -------------  -----  ------  ----  ------  ----------  -------------  -----  ------  ----  ------  ----------");
        foreach (RoundRecord r in result.Rounds)
        {
            sb.AppendLine(
                $"{r.Round,3}  " +
                $"{r.AttackerQuantityBefore,8}/{r.AttackerMoraleBefore,-4}  {r.AttackerAttack,5}  {r.DefenderDefence,6}  " +
                $"{r.DefenderCasualty,4}{Mark(r.DefenderSoftCapped)}  {Pct(r.DefenderLethal),6}  {r.DefenderKilled,4}/{r.DefenderInjured,-5}  " +
                $"{r.DefenderQuantityBefore,8}/{r.DefenderMoraleBefore,-4}  {r.DefenderAttack,5}  {r.AttackerDefence,6}  " +
                $"{r.AttackerCasualty,4}{Mark(r.AttackerSoftCapped)}  {Pct(r.AttackerLethal),6}  {r.AttackerKilled,4}/{r.AttackerInjured,-5}");
        }

        sb.AppendLine();
        sb.AppendLine($"结束：{result.EndReason}，共 {result.Rounds.Count} 回合");
        sb.AppendLine(DescribeSide("攻方", result.Attacker, result.TotalCasualtyToAttacker, result.TotalInjuredToAttacker));
        sb.AppendLine(DescribeSide("守方", result.Defender, result.TotalCasualtyToDefender, result.TotalInjuredToDefender));
        sb.AppendLine($"合计伤亡：守方 {result.TotalCasualtyToDefender}，攻方 {result.TotalCasualtyToAttacker}" +
                      $"（守方综合致死率 {Pct(Ratio(result.Rounds.Sum(x => x.DefenderKilled), result.TotalCasualtyToDefender))}，" +
                      $"攻方 {Pct(Ratio(result.Rounds.Sum(x => x.AttackerKilled), result.TotalCasualtyToAttacker))}）");
        sb.AppendLine("注：C 后带 * 表示触发了单次打击软上限（满编 36% 起按 25% 收敛）。");
        return sb.ToString();
    }

    /// <summary>
    /// 两组参数并排对比（同一支部队、同一参数快照，只改公式参数）。
    /// </summary>
    public static string ToComparison(BattleResult left, string leftLabel, BattleResult right, string rightLabel)
    {
        var sb = new StringBuilder();
        sb.AppendLine("==== 参数对比 ====");
        sb.AppendLine($"A：{leftLabel}");
        sb.AppendLine($"   {left.Settings.Describe()}");
        sb.AppendLine($"B：{rightLabel}");
        sb.AppendLine($"   {right.Settings.Describe()}");
        sb.AppendLine();
        sb.AppendLine("指标                          A            B");
        sb.AppendLine("----------------------------  -----------  -----------");
        AppendRow(sb, "结束原因", left.EndReason, right.EndReason);
        AppendRow(sb, "回合数", left.Rounds.Count.ToString(), right.Rounds.Count.ToString());
        AppendRow(sb, "守方累计伤亡 C", left.TotalCasualtyToDefender.ToString(), right.TotalCasualtyToDefender.ToString());
        AppendRow(sb, "守方累计阵亡 Kd", left.Defender.Killed.ToString(), right.Defender.Killed.ToString());
        AppendRow(sb, "守方累计伤兵 Wi", left.Defender.Injured.ToString(), right.Defender.Injured.ToString());
        AppendRow(sb, "守方战损率", Pct(left.Defender.LossRate), Pct(right.Defender.LossRate));
        AppendRow(sb, "攻方累计伤亡 C", left.TotalCasualtyToAttacker.ToString(), right.TotalCasualtyToAttacker.ToString());
        AppendRow(sb, "攻方累计阵亡 Kd", left.Attacker.Killed.ToString(), right.Attacker.Killed.ToString());
        AppendRow(sb, "攻方累计伤兵 Wi", left.Attacker.Injured.ToString(), right.Attacker.Injured.ToString());
        AppendRow(sb, "攻方战损率", Pct(left.Attacker.LossRate), Pct(right.Attacker.LossRate));
        AppendRow(sb, "守方综合致死率", Pct(Ratio(left.Rounds.Sum(x => x.DefenderKilled), left.TotalCasualtyToDefender)),
            Pct(Ratio(right.Rounds.Sum(x => x.DefenderKilled), right.TotalCasualtyToDefender)));
        AppendRow(sb, "攻方综合致死率", Pct(Ratio(left.Rounds.Sum(x => x.AttackerKilled), left.TotalCasualtyToAttacker)),
            Pct(Ratio(right.Rounds.Sum(x => x.AttackerKilled), right.TotalCasualtyToAttacker)));
        return sb.ToString();
    }

    public static string ToCsv(BattleResult result)
    {
        var sb = new StringBuilder();
        sb.AppendLine("round,att_quantity_before,att_morale_before,att_attack,def_defence," +
                      "def_casualty,def_lethal,def_killed,def_injured,def_soft_capped," +
                      "def_quantity_before,def_morale_before,def_attack,att_defence," +
                      "att_casualty,att_lethal,att_killed,att_injured,att_soft_capped," +
                      "att_quantity_after,att_morale_after,def_quantity_after,def_morale_after");
        foreach (RoundRecord r in result.Rounds)
        {
            sb.AppendLine(string.Join(',',
                r.Round,
                r.AttackerQuantityBefore, r.AttackerMoraleBefore, r.AttackerAttack, r.DefenderDefence,
                r.DefenderCasualty, r.DefenderLethal.ToString("0.0000", CultureInfo.InvariantCulture),
                r.DefenderKilled, r.DefenderInjured, r.DefenderSoftCapped ? 1 : 0,
                r.DefenderQuantityBefore, r.DefenderMoraleBefore, r.DefenderAttack, r.AttackerDefence,
                r.AttackerCasualty, r.AttackerLethal.ToString("0.0000", CultureInfo.InvariantCulture),
                r.AttackerKilled, r.AttackerInjured, r.AttackerSoftCapped ? 1 : 0,
                r.AttackerQuantityAfter, r.AttackerMoraleAfter, r.DefenderQuantityAfter, r.DefenderMoraleAfter));
        }
        return sb.ToString();
    }

    private static string DescribeSide(string label, BattleSide side, int totalCasualty, int totalInjured)
    {
        int killed = Math.Max(0, totalCasualty - totalInjured);
        int recoverable = side.Quantity + side.Injured;
        return $"{label} {side.Name}：减员 {totalCasualty}/{side.InitialQuantity}（{Pct(side.LossRate)}）" +
               $"＝阵亡 {killed} + 伤兵 {totalInjured}；剩余兵力 {side.Quantity}，士气 {side.Morale}，战后可恢复 {recoverable}";
    }

    /// <summary>统一百分比格式（避免不同区域设置出现 "51.3 %" 之类的空格差异）</summary>
    private static string Pct(float value, int digits = 1)
        => (value * 100f).ToString("0." + new string('0', digits), CultureInfo.InvariantCulture) + "%";

    private static string Mark(bool flagged) => flagged ? "*" : " ";

    private static float Ratio(int killed, int casualty) => casualty <= 0 ? 0f : killed / (float)casualty;

    private static void AppendRow(StringBuilder sb, string name, string left, string right)
        => sb.AppendLine($"{Pad(name, 28)}  {Pad(left, 11)}  {right}");

    private static string Pad(string text, int width)
    {
        text ??= string.Empty;
        // 中文按两个字符宽度对齐
        int visual = 0;
        foreach (char c in text) visual += c > 0x7F ? 2 : 1;
        return visual >= width ? text : text + new string(' ', width - visual);
    }
}

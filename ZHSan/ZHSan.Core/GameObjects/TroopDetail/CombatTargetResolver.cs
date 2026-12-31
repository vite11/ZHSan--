namespace GameObjects.TroopDetail;

/// <summary>
/// 战法目标解析器（1.27 开发文档 §2.7，M2 实现）
/// 本轮（M0+M1）仅占位，不参与任何结算：
/// - 自身 / 单体 / 范围三形态；
/// - 范围分“视野内全体（View/Attack）”与“视野内 N 格”；
/// - 友军规则、多目标筛选、边缘衰减（Fixed062 0.62）、命中与抵抗。
/// 目标层只决定“谁进入结算”，不修改 §3.2 的伤亡/致死率公式。
/// </summary>
public static class CombatTargetResolver
{
}

namespace GameObjects.TroopDetail;

/// <summary>
/// 战法效果求值器（1.27 开发文档 §2.6 / §3.5，M2 实现）
/// 本轮（M0+M1）仅占位，不参与任何结算：
/// - P1 在 Troop.InitializeInQueue() 求值一次并写入状态；
/// - P2 在 Troop.SendAttackDamage() / ReceiveAttackDamage() 按 Trigger 求值；
/// - P3 在 Troop.FinalizeInQueue() 按 SettleOrder 结算（账本 → 转化 → 恢复）。
/// 三阶段状态载体、互斥组与账本同属 M2，本轮不落盘。
/// </summary>
public static class CombatEffectResolver
{
}

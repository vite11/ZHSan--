
using System;
using System.ComponentModel;

namespace GameEnums;

/// <summary>
/// 战法触发阶段（1.27 三阶段框架，位标志可组合：P1=1，P2=2，P3=4）
/// </summary>
[Flags]
public enum CombatMethodPhase
{
    /// <summary>
    /// 未声明（旧数据，加载时按影响类型推断）
    /// </summary>
    [Description("未声明")]
    None = 0,

    /// <summary>
    /// P1 回合开始前（准备）
    /// </summary>
    [Description("回合开始前")]
    Prepare = 1,

    /// <summary>
    /// P2 回合进行时（打击）
    /// </summary>
    [Description("回合进行时")]
    During = 2,

    /// <summary>
    /// P3 回合结束时（结算）
    /// </summary>
    [Description("回合结束时")]
    Settle = 4
}

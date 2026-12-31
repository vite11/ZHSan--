
using System.ComponentModel;

namespace GameEnums;

/// <summary>
/// 战法 P2（回合进行时）触发条件
/// </summary>
public enum CombatMethodTriggerKind
{
    /// <summary>
    /// 主动攻击时
    /// </summary>
    [Description("主动攻击时")]
    Attack = 0,

    /// <summary>
    /// 受到攻击时
    /// </summary>
    [Description("受到攻击时")]
    Damaged = 1,

    /// <summary>
    /// 暴击时
    /// </summary>
    [Description("暴击时")]
    Critical = 2,

    /// <summary>
    /// 击破时
    /// </summary>
    [Description("击破时")]
    Kill = 3,

    /// <summary>
    /// 首次接敌时
    /// </summary>
    [Description("首次接敌时")]
    FirstContact = 4
}

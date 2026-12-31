
using System.ComponentModel;

namespace GameEnums;

/// <summary>
/// 战法效果数值来源
/// </summary>
public enum CombatValueSource
{
    /// <summary>
    /// 固定值
    /// </summary>
    [Description("固定值")]
    Fixed = 0,

    /// <summary>
    /// 属性引用
    /// </summary>
    [Description("属性引用")]
    Attr = 1
}

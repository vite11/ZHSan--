
using System.ComponentModel;

namespace GameEnums;

/// <summary>
/// 战法属性引用对象
/// </summary>
public enum CombatAttrOwner
{
    /// <summary>
    /// 只读主将（默认）
    /// </summary>
    [Description("主将")]
    Leader = 0,

    /// <summary>
    /// 复刻现库：取最优副将（兄弟全额 / 亲密半额）
    /// </summary>
    [Description("最优副将")]
    BestSub = 1,

    /// <summary>
    /// 每名副将按关系权重累加（默认关闭）
    /// </summary>
    [Description("全部副将")]
    AllSubs = 2,

    /// <summary>
    /// 读部队派生值
    /// </summary>
    [Description("部队")]
    Troop = 3
}

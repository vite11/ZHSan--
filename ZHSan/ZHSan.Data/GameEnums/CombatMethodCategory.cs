
using System.ComponentModel;

namespace GameEnums;

/// <summary>
/// 战法效果类（1.27 开发文档 §2.6.2 的 A–F）
/// </summary>
public enum CombatMethodCategory
{
    /// <summary>
    /// 未分类
    /// </summary>
    [Description("未分类")]
    None = 0,

    /// <summary>
    /// A 输出类（E01/E02/E16/E17/E18/E22）
    /// </summary>
    [Description("输出")]
    Offence = 1,

    /// <summary>
    /// B 死伤构成类（E03/E04/E11/E19）
    /// </summary>
    [Description("死伤构成")]
    Casualty = 2,

    /// <summary>
    /// C 状态类（E05/E06/E07/E08/E20/E21）
    /// </summary>
    [Description("状态")]
    Status = 3,

    /// <summary>
    /// D 防御结算类（E03 转化型/E12/E13）
    /// </summary>
    [Description("防御结算")]
    Defence = 4,

    /// <summary>
    /// E 资源类（E08/E14/E18）
    /// </summary>
    [Description("资源")]
    Resource = 5,

    /// <summary>
    /// F 场域类（E15）
    /// </summary>
    [Description("场域")]
    Field = 6
}

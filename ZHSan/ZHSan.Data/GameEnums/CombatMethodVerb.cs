
using System.ComponentModel;

namespace GameEnums;

/// <summary>
/// 战法效果动词（1.27 开发文档 §2.6.2，E01–E22）
/// </summary>
public enum CombatMethodVerb
{
    /// <summary>
    /// 未识别
    /// </summary>
    [Description("未识别")]
    None = 0,

    /// <summary>
    /// E01 增加伤害（C 乘区）
    /// </summary>
    [Description("增加伤害")]
    E01 = 1,

    /// <summary>
    /// E02 增加额外伤害（C 加区）
    /// </summary>
    [Description("增加额外伤害")]
    E02 = 2,

    /// <summary>
    /// E03 增加额外伤兵（转化型 / 追加型）
    /// </summary>
    [Description("增加额外伤兵")]
    E03 = 3,

    /// <summary>
    /// E04 提高/降低致死率
    /// </summary>
    [Description("改变致死率")]
    E04 = 4,

    /// <summary>
    /// E05 增加/减少士气
    /// </summary>
    [Description("改变士气")]
    E05 = 5,

    /// <summary>
    /// E06 增加/减少战意
    /// </summary>
    [Description("改变战意")]
    E06 = 6,

    /// <summary>
    /// E07 获得状态
    /// </summary>
    [Description("获得状态")]
    E07 = 7,

    /// <summary>
    /// E08 减少目标数值
    /// </summary>
    [Description("减少目标数值")]
    E08 = 8,

    /// <summary>
    /// E09 消耗
    /// </summary>
    [Description("消耗")]
    E09 = 9,

    /// <summary>
    /// E10 获得增益
    /// </summary>
    [Description("获得增益")]
    E10 = 10,

    /// <summary>
    /// E11 获得减益
    /// </summary>
    [Description("获得减益")]
    E11 = 11,

    /// <summary>
    /// E12 恢复伤兵/兵力
    /// </summary>
    [Description("恢复伤兵")]
    E12 = 12,

    /// <summary>
    /// E13 伤亡转伤兵
    /// </summary>
    [Description("伤亡转伤兵")]
    E13 = 13,

    /// <summary>
    /// E14 夺取
    /// </summary>
    [Description("夺取")]
    E14 = 14,

    /// <summary>
    /// E15 火攻/点燃
    /// </summary>
    [Description("火攻")]
    E15 = 15,

    /// <summary>
    /// E16 范围/贯穿/溅射
    /// </summary>
    [Description("范围溅射")]
    E16 = 16,

    /// <summary>
    /// E17 再行动/连击
    /// </summary>
    [Description("再行动")]
    E17 = 17,

    /// <summary>
    /// E18 提高建筑伤害
    /// </summary>
    [Description("提高建筑伤害")]
    E18 = 18,

    /// <summary>
    /// E19 压低防御（破防）
    /// </summary>
    [Description("压低防御")]
    E19 = 19,

    /// <summary>
    /// E20 反击修正
    /// </summary>
    [Description("反击修正")]
    E20 = 20,

    /// <summary>
    /// E21 免疫/抵挡
    /// </summary>
    [Description("免疫抵挡")]
    E21 = 21,

    /// <summary>
    /// E22 属性直伤
    /// </summary>
    [Description("属性直伤")]
    E22 = 22
}

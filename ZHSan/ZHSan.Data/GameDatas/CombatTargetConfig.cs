
namespace GameDatas;

/// <summary>
/// 战法目标形态配置（1.27 新增，开发文档 §2.7.3）
/// 目标层独立于效果层；本轮（M0）只落字段，解析与求值留到 M2。
/// </summary>
public class CombatTargetConfig
{
    /// <summary>
    /// 目标形态：0=Self，1=Single，2=Area（见开发文档 §2.7.1）
    /// </summary>
    public int TargetShape { get; set; } = 1;

    /// <summary>
    /// 范围口径：0=None，1=VisionAll，2=VisionRange，3=Line
    /// </summary>
    public int RangeMode { get; set; } = 0;

    /// <summary>
    /// 范围数值 N∈[1,5]，0 = 取兵种射程 OffenceRadius（仅 VisionRange）
    /// </summary>
    public int RangeValue { get; set; } = 1;

    /// <summary>
    /// 范围依据：0=View（视野），1=Attack（射程），仅 VisionAll 生效
    /// </summary>
    public int RangeBasis { get; set; } = 0;

    /// <summary>
    /// 锚点：0=PrimaryTarget（主目标所在格），1=Self（施放者所在格）
    /// </summary>
    public int Anchor { get; set; } = 0;
}


namespace GameDatas;

/// <summary>
/// 战法效果配置（1.27 新增，开发文档 §2.6.3）
/// 描述语法：触发时机（Begin/During/End）× 效果动词（E01–E22）× 数值来源（Fixed/Attr）
/// 本轮（M0）只做字段与加载校验，求值由 M2 的 CombatEffectResolver 实现。
/// </summary>
public class CombatMethodEffectConfig
{
    /// <summary>
    /// 效果动词：E01–E22（字符串，加载期转 <see cref="GameEnums.CombatMethodVerb"/> 并校验）
    /// </summary>
    public string Verb { get; set; } = "";

    /// <summary>
    /// 触发时机：Begin / During / End
    /// </summary>
    public string Timing { get; set; } = "";

    /// <summary>
    /// P2 触发条件：Attack / Damaged / Critical / Kill / FirstContact
    /// </summary>
    public string Trigger { get; set; } = "Attack";

    /// <summary>
    /// 目标形态：Self / Enemy / AreaEnemies / AreaAllies / Building（效果级覆盖）
    /// </summary>
    public string Target { get; set; } = "Enemy";

    /// <summary>
    /// 数值来源：Fixed / Attr
    /// </summary>
    public string ValueSource { get; set; } = "Fixed";

    /// <summary>
    /// 属性引用对象：Leader / BestSub / AllSubs / Troop
    /// </summary>
    public string AttrOwner { get; set; } = "Leader";

    /// <summary>
    /// 属性名（见开发文档 §2.6.5 白名单：Strength/Command/Intelligence/…）
    /// </summary>
    public string Attr { get; set; } = "";

    /// <summary>
    /// 系数
    /// </summary>
    public float Coeff { get; set; } = 1f;

    /// <summary>
    /// 固定加值
    /// </summary>
    public int Flat { get; set; }

    /// <summary>
    /// 取整方式：本轮只允许 Floor
    /// </summary>
    public string Round { get; set; } = "Floor";

    /// <summary>
    /// 单效果钳制下限
    /// </summary>
    public int CapMin { get; set; }

    /// <summary>
    /// 单效果钳制上限（0 = 使用动词默认硬上限）
    /// </summary>
    public int CapMax { get; set; }

    /// <summary>
    /// 叠加方式：Add / Max / Refresh / Replace
    /// </summary>
    public string StackMode { get; set; } = "Add";

    /// <summary>
    /// 叠加分组（-1 = 不互斥）
    /// </summary>
    public int StackGroup { get; set; } = -1;

    /// <summary>
    /// 状态/增益持续回合
    /// </summary>
    public int Duration { get; set; } = 1;

    /// <summary>
    /// 仅 E03：Convert（转化型，总伤亡不变）/ Append（追加型，计入总伤亡）
    /// </summary>
    public string ExtraInjuredMode { get; set; } = "Convert";

    /// <summary>
    /// 仅 E07：状态枚举 ID
    /// </summary>
    public int StatusId { get; set; } = -1;

    /// <summary>
    /// 兼容旧影响管线时映射到的 InfluenceKind
    /// </summary>
    public int InfluenceKindId { get; set; } = -1;

    #region 目标层覆盖项（开发文档 §2.7.3，M2 使用）

    /// <summary>
    /// 友军规则：EnemyOnly / EnemyAndAllyDamage / AllyBuffOnly
    /// </summary>
    public string AllyRule { get; set; } = "EnemyOnly";

    /// <summary>
    /// 误伤总开关（仅 EnemyAndAllyDamage 需要）
    /// </summary>
    public bool AllowFriendlyFire { get; set; }

    /// <summary>
    /// 范围增益是否包含施放者
    /// </summary>
    public bool IncludeSelf { get; set; }

    /// <summary>
    /// 多目标筛选：Nearest / LowestQuantity / HighestAttr / LowestAttr / Random
    /// </summary>
    public string TargetFilter { get; set; } = "Nearest";

    /// <summary>
    /// 筛选属性：Strength / Command / Intelligence ...
    /// </summary>
    public string FilterAttr { get; set; } = "Strength";

    /// <summary>
    /// 目标数上限（Single 强制 1，Area ≤8）
    /// </summary>
    public int MaxTargets { get; set; } = 1;

    /// <summary>
    /// 边缘衰减：None / Fixed062 / Linear
    /// </summary>
    public string EdgeDecay { get; set; } = "Fixed062";

    /// <summary>
    /// 命中模式：Sure / Probabilistic
    /// </summary>
    public string HitMode { get; set; } = "Sure";

    /// <summary>
    /// 命中基数（%）
    /// </summary>
    public int HitBase { get; set; } = 100;

    /// <summary>
    /// 抵抗属性：Calmness / Intelligence
    /// </summary>
    public string ResistAttr { get; set; } = "Calmness";

    /// <summary>
    /// 抵抗系数
    /// </summary>
    public float ResistCoeff { get; set; } = 0.5f;

    /// <summary>
    /// 抵抗上限（%）
    /// </summary>
    public int ResistCap { get; set; } = 60;

    /// <summary>
    /// 属性值是否逐目标重算
    /// </summary>
    public bool PerTarget { get; set; }

    /// <summary>
    /// 不作为目标的状态（逗号分隔）
    /// </summary>
    public string ExcludeStatus { get; set; } = "混乱";

    #endregion
}

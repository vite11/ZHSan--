
using System.Collections.Generic;
using GameEnums;

namespace GameDatas;

public class CombatMethodConfig : BaseConfig
{
    /// <summary>
    /// 所需战意
    /// </summary>
    public int Combativity { get; set; }

    /// <summary>
    /// 描述
    /// </summary>
    public string Description { get; set; }

    /// <summary>
    /// 影响列表
    /// </summary>
    public string InfluencesString { get; set; }

    /// <summary>
    /// 目标可能为建筑
    /// </summary>
    public bool ArchitectureTarget { get; set; }

    /// <summary>
    /// 使用条件
    /// </summary>
    public string CastConditionsString { get; set; }

    /// <summary>
    /// 视野内敌军越多越有可能使用
    /// </summary>
    public bool ViewingHostile { get; set; }

    /// <summary>
    /// 动画
    /// </summary>
    public TileAnimationKind AnimationKind { get; set; }

    /// <summary>
    /// 攻击默认类型
    /// </summary>
    public int AttackDefaultString { get; set; }

    /// <summary>
    /// 攻击目标类型
    /// </summary>
    public int AttackTargetString { get; set; }

    public string AIConditionWeightSelfString { get; set; }

    public string AIConditionWeightEnemyString { get; set; }

    #region 1.27 三阶段与效果模型（M0 落字段，M2 求值）

    /// <summary>
    /// 触发阶段位标志：1=P1 回合开始前，2=P2 回合进行时，4=P3 回合结束时，可组合
    /// </summary>
    public int Phases { get; set; }

    /// <summary>
    /// 效果类（A/B/C/D/E/F，逗号分隔），用于 UI 筛选与 AI
    /// </summary>
    public string EffectCategories { get; set; } = "";

    /// <summary>
    /// 互斥组：1=阵型姿态，2=攻击姿态，3=防御结算，4=控制，-1=不互斥
    /// </summary>
    public int StackGroupId { get; set; } = -1;

    /// <summary>
    /// P2 每回合触发次数上限（硬上限 3）
    /// </summary>
    public int MaxTriggersPerTurn { get; set; } = 1;

    /// <summary>
    /// P1/P3 持续回合
    /// </summary>
    public int DurationTurns { get; set; } = 1;

    /// <summary>
    /// P3 结算顺序（越小越先，医疗类 200）
    /// </summary>
    public int SettleOrder { get; set; } = 100;

    /// <summary>
    /// P2 触发条件，见 <see cref="CombatMethodTriggerKind"/>
    /// </summary>
    public int TriggerKind { get; set; }

    /// <summary>
    /// 效果数组（新口径）；为 null 时按旧 InfluencesString 走旧管线
    /// </summary>
    public List<CombatMethodEffectConfig> Effects { get; set; }

    /// <summary>
    /// 目标形态与范围；为 null 时按“有 AOE 影响→Area，否则 Single”推断（M2）
    /// </summary>
    public CombatTargetConfig Target { get; set; }

    /// <summary>
    /// 效果版本：1=旧 InfluencesString，2=新 Effects
    /// </summary>
    public int EffectVersion { get; set; } = 1;

    #endregion
}
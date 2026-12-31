using GameObjects.Conditions;
using GameObjects.Influences;
using System.Collections.Generic;
using GameEnums;
using GameDatas;

namespace GameObjects.TroopDetail;

/// <summary>
/// 战法
/// </summary>
public class CombatMethod : GameObject
{
    #region DataMember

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

    #region 1.27 三阶段与效果模型（M0 只落数据，M2 求值）

    /// <summary>
    /// 触发阶段位标志，见 <see cref="CombatMethodPhase"/>
    /// </summary>
    public int Phases { get; set; }

    /// <summary>
    /// 效果类（A/B/C/D/E/F，逗号分隔）
    /// </summary>
    public string EffectCategories { get; set; }

    /// <summary>
    /// 互斥组
    /// </summary>
    public int StackGroupId { get; set; } = -1;

    /// <summary>
    /// P2 每回合触发次数上限
    /// </summary>
    public int MaxTriggersPerTurn { get; set; } = 1;

    /// <summary>
    /// P1/P3 持续回合
    /// </summary>
    public int DurationTurns { get; set; } = 1;

    /// <summary>
    /// P3 结算顺序
    /// </summary>
    public int SettleOrder { get; set; } = 100;

    /// <summary>
    /// P2 触发条件
    /// </summary>
    public int TriggerKind { get; set; }

    /// <summary>
    /// 效果数组（新口径），为空表示沿用旧 InfluencesString
    /// </summary>
    public List<CombatMethodEffectConfig> Effects { get; set; } = new();

    /// <summary>
    /// 目标形态与范围（M2 使用）
    /// </summary>
    public CombatTargetConfig Target { get; set; }

    /// <summary>
    /// 效果版本：1=旧，2=新
    /// </summary>
    public int EffectVersion { get; set; } = 1;

    #endregion

    #endregion

    public CombatMethod(CombatMethodConfig config)
    {
        ID = config.Id;
        Name = config.Name;
        Combativity = config.Combativity;
        Description = config.Description;
        InfluencesString = config.InfluencesString;
        ArchitectureTarget = config.ArchitectureTarget;
        CastConditionsString = config.CastConditionsString;
        ViewingHostile = config.ViewingHostile;
        AnimationKind = config.AnimationKind;
        AttackDefaultString = config.AttackDefaultString;
        AttackTargetString = config.AttackTargetString;
        AIConditionWeightSelfString = config.AIConditionWeightEnemyString;
        AIConditionWeightEnemyString = config.AIConditionWeightEnemyString;
        Phases = config.Phases;
        EffectCategories = config.EffectCategories;
        StackGroupId = config.StackGroupId;
        MaxTriggersPerTurn = config.MaxTriggersPerTurn;
        DurationTurns = config.DurationTurns;
        SettleOrder = config.SettleOrder;
        TriggerKind = config.TriggerKind;
        Effects = config.Effects ?? new List<CombatMethodEffectConfig>();
        Target = config.Target;
        EffectVersion = config.EffectVersion;
    }

    public Influence AI;
    public List<Condition> CastConditions { get; set; } = new();

    public List<Influence> Influences { get; set; } = new();

    public Dictionary<Condition, float> AIConditionWeightSelf = new();

    public Dictionary<Condition, float> AIConditionWeightEnemy = new();

    public void Apply(Troop troop)
    {
        if ((troop.Combativity + troop.DecrementOfCombatMethodCombativityConsuming) >= this.Combativity)
        {
            troop.CombatMethodApplied = true;
            troop.DecreaseCombativity(this.Combativity - troop.DecrementOfCombatMethodCombativityConsuming);
            troop.ShowNumber = true;
            foreach (var influence in Influences)
            {
                influence.ApplyInfluence(troop.Leader, Applier.CombatMethod, 0);
            }
        }
    }

    public bool IsCastable(Troop troop)
    {
        return Condition.CheckConditionList(CastConditions, troop);
    }

    public void Purify(Troop troop)
    {
        if (troop.CombatMethodApplied)
        {
            troop.CombatMethodApplied = false;
            foreach (var influence in Influences)
            {
                influence.PurifyInfluence(troop.Leader, Applier.CombatMethod, 0);
            }
        }
    }

    public bool SimulateApply(Troop troop)
    {
        foreach (var influence in Influences)
        {
            influence.ApplyInfluence(troop.Leader, Applier.CombatMethod, 0);
        }
        return true;
    }

    public void SimulatePurify(Troop troop)
    {
        foreach (var influence in Influences)
        {
            influence.PurifyInfluence(troop.Leader, Applier.CombatMethod, 0);
        }
    }
}
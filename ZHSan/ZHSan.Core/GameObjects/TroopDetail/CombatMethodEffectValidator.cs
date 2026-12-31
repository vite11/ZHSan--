using System;
using System.Collections.Generic;
using GameDatas;
using GameEnums;
using Serilog;

namespace GameObjects.TroopDetail;

/// <summary>
/// 战法效果配置加载校验（1.27 M0）
/// 对应开发文档 §6.1 F7 / §6.3 E6：非法动词、未知属性、超上限的效果在加载期告警并拒绝生效。
/// 本轮只做校验与日志，效果求值由 M2 的 CombatEffectResolver 承担。
/// </summary>
public static class CombatMethodEffectValidator
{
    /// <summary>
    /// 允许的触发时机
    /// </summary>
    private static readonly HashSet<string> AllowedTimings = new(StringComparer.OrdinalIgnoreCase)
    {
        "Begin", "During", "End"
    };

    /// <summary>
    /// 允许的 P2 触发条件
    /// </summary>
    private static readonly HashSet<string> AllowedTriggers = new(StringComparer.OrdinalIgnoreCase)
    {
        "Attack", "Damaged", "Critical", "Kill", "FirstContact"
    };

    /// <summary>
    /// 允许的效果级目标形态
    /// </summary>
    private static readonly HashSet<string> AllowedTargets = new(StringComparer.OrdinalIgnoreCase)
    {
        "Self", "Enemy", "AreaEnemies", "AreaAllies", "Building"
    };

    /// <summary>
    /// 允许的数值来源
    /// </summary>
    private static readonly HashSet<string> AllowedValueSources = new(StringComparer.OrdinalIgnoreCase)
    {
        "Fixed", "Attr"
    };

    /// <summary>
    /// 允许的属性引用对象
    /// </summary>
    private static readonly HashSet<string> AllowedAttrOwners = new(StringComparer.OrdinalIgnoreCase)
    {
        "Leader", "BestSub", "AllSubs", "Troop"
    };

    /// <summary>
    /// 允许引用的属性白名单（开发文档 §2.6.5）
    /// </summary>
    private static readonly HashSet<string> AllowedAttrs = new(StringComparer.OrdinalIgnoreCase)
    {
        "Strength", "Command", "Intelligence", "Braveness", "Calmness", "Reputation",
        "Morale", "Combativity", "Quantity", "Offence", "Defence"
    };

    /// <summary>
    /// 允许的叠加方式
    /// </summary>
    private static readonly HashSet<string> AllowedStackModes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Add", "Max", "Refresh", "Replace"
    };

    /// <summary>
    /// 允许的友军规则
    /// </summary>
    private static readonly HashSet<string> AllowedAllyRules = new(StringComparer.OrdinalIgnoreCase)
    {
        "EnemyOnly", "EnemyAndAllyDamage", "AllyBuffOnly"
    };

    /// <summary>
    /// 伤害类动词（禁止 AllyBuffOnly）
    /// </summary>
    private static readonly HashSet<CombatMethodVerb> DamageVerbs = new()
    {
        CombatMethodVerb.E01, CombatMethodVerb.E02, CombatMethodVerb.E08,
        CombatMethodVerb.E14, CombatMethodVerb.E15, CombatMethodVerb.E22
    };

    /// <summary>
    /// 增益/恢复类动词（禁止 EnemyAndAllyDamage）
    /// </summary>
    private static readonly HashSet<CombatMethodVerb> BuffVerbs = new()
    {
        CombatMethodVerb.E10, CombatMethodVerb.E12, CombatMethodVerb.E21
    };

    /// <summary>
    /// 单条效果的效果数硬上限（开发文档 §4.3，参数缺省时使用）
    /// </summary>
    private const int HardMaxEffectsPerMethod = 8;

    /// <summary>
    /// 校验全部战法，返回被拒绝的效果条数
    /// </summary>
    public static int Validate(IEnumerable<CombatMethod> methods, int maxEffectsPerMethod, ILogger logger)
    {
        if (methods == null) return 0;

        int maxEffects = maxEffectsPerMethod > 0
            ? Math.Min(maxEffectsPerMethod, HardMaxEffectsPerMethod)
            : HardMaxEffectsPerMethod;
        int rejected = 0;

        foreach (var method in methods)
        {
            if (method == null) continue;

            if ((method.Phases & ~7) != 0)
            {
                logger?.Warning("战法[{Id}]「{Name}」Phases={Phases} 含非法位，已忽略非法位", method.ID, method.Name, method.Phases);
                method.Phases &= 7;
            }
            if (method.MaxTriggersPerTurn > 3)
            {
                logger?.Warning("战法[{Id}]「{Name}」MaxTriggersPerTurn={Value} 超过硬上限 3，按 3 处理", method.ID, method.Name, method.MaxTriggersPerTurn);
                method.MaxTriggersPerTurn = 3;
            }
            if (method.EffectVersion != 1 && method.EffectVersion != 2)
            {
                logger?.Warning("战法[{Id}]「{Name}」EffectVersion={Version} 非法，按 1 处理", method.ID, method.Name, method.EffectVersion);
                method.EffectVersion = 1;
            }

            // 目标形态校验必须独立于 Effects：旧数据（EffectVersion=1、无 Effects）也可能配了 Target，
            // 不能让下面的空效果 continue 把它短路掉
            if (method.Target != null && !ValidateTarget(method, method.Target, logger)) rejected++;

            var effects = method.Effects;
            if (effects == null || effects.Count == 0) continue;

            if (effects.Count > maxEffects)
            {
                logger?.Warning("战法[{Id}]「{Name}」效果条数 {Count} 超过上限 {Max}，超出的效果不生效",
                    method.ID, method.Name, effects.Count, maxEffects);
                rejected += effects.Count - maxEffects;
            }

            int effectiveCount = Math.Min(effects.Count, maxEffects);
            for (int i = 0; i < effectiveCount; i++)
            {
                if (ValidateEffect(method, effects[i], i, logger)) continue;
                rejected++;
            }
        }

        return rejected;
    }

    /// <summary>
    /// 校验单条效果，返回是否合法
    /// </summary>
    private static bool ValidateEffect(CombatMethod method, CombatMethodEffectConfig effect, int index, ILogger logger)
    {
        if (effect == null)
        {
            logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 为空", method.ID, method.Name, index);
            return false;
        }

        bool valid = true;

        if (!TryParseVerb(effect.Verb, out var verb))
        {
            logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 动词 [{Verb}] 未识别（仅 E01–E22）",
                method.ID, method.Name, index, effect.Verb);
            valid = false;
        }

        if (string.IsNullOrWhiteSpace(effect.Timing) || !AllowedTimings.Contains(effect.Timing.Trim()))
        {
            logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 时机 [{Timing}] 非法（Begin/During/End）",
                method.ID, method.Name, index, effect.Timing);
            valid = false;
        }

        if (!string.IsNullOrWhiteSpace(effect.Trigger) && !AllowedTriggers.Contains(effect.Trigger.Trim()))
        {
            logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 触发 [{Trigger}] 非法",
                method.ID, method.Name, index, effect.Trigger);
            valid = false;
        }

        if (!string.IsNullOrWhiteSpace(effect.Target) && !AllowedTargets.Contains(effect.Target.Trim()))
        {
            logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 目标形态 [{Target}] 非法",
                method.ID, method.Name, index, effect.Target);
            valid = false;
        }

        string valueSource = effect.ValueSource?.Trim() ?? "Fixed";
        if (!AllowedValueSources.Contains(valueSource))
        {
            logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 数值来源 [{ValueSource}] 非法（Fixed/Attr）",
                method.ID, method.Name, index, effect.ValueSource);
            valid = false;
        }
        else if (string.Equals(valueSource, "Attr", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(effect.Attr) || !AllowedAttrs.Contains(effect.Attr.Trim()))
            {
                logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 属性引用 [{Attr}] 不在白名单",
                    method.ID, method.Name, index, effect.Attr);
                valid = false;
            }
            if (!string.IsNullOrWhiteSpace(effect.AttrOwner) && !AllowedAttrOwners.Contains(effect.AttrOwner.Trim()))
            {
                logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 属性对象 [{Owner}] 非法",
                    method.ID, method.Name, index, effect.AttrOwner);
                valid = false;
            }
            if (effect.Flat != 0)
            {
                // Flat 允许叠加，但属性引用时系数为 0 会导致结果恒为 Flat，提示配置意图
                logger?.Information("战法[{Id}]「{Name}」效果[{Index}] 属性引用同时配置了 Flat={Flat}",
                    method.ID, method.Name, index, effect.Flat);
            }
        }

        if (!string.IsNullOrWhiteSpace(effect.Round) && !string.Equals(effect.Round.Trim(), "Floor", StringComparison.OrdinalIgnoreCase))
        {
            logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 取整方式 [{Round}] 本轮只支持 Floor",
                method.ID, method.Name, index, effect.Round);
            valid = false;
        }

        if (!string.IsNullOrWhiteSpace(effect.StackMode) && !AllowedStackModes.Contains(effect.StackMode.Trim()))
        {
            logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 叠加方式 [{Mode}] 非法",
                method.ID, method.Name, index, effect.StackMode);
            valid = false;
        }

        if (effect.Duration < 0)
        {
            logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] Duration={Duration} 非法", method.ID, method.Name, index, effect.Duration);
            valid = false;
        }

        if (effect.MaxTargets < 1 || effect.MaxTargets > 8)
        {
            logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] MaxTargets={Value} 超出 [1,8]",
                method.ID, method.Name, index, effect.MaxTargets);
            valid = false;
        }

        if (!string.IsNullOrWhiteSpace(effect.AllyRule))
        {
            string allyRule = effect.AllyRule.Trim();
            if (!AllowedAllyRules.Contains(allyRule))
            {
                logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 友军规则 [{Rule}] 非法",
                    method.ID, method.Name, index, effect.AllyRule);
                valid = false;
            }
            else if (DamageVerbs.Contains(verb) && string.Equals(allyRule, "AllyBuffOnly", StringComparison.OrdinalIgnoreCase))
            {
                logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 伤害动词 {Verb} 不得使用 AllyBuffOnly",
                    method.ID, method.Name, index, effect.Verb);
                valid = false;
            }
            else if (BuffVerbs.Contains(verb) && string.Equals(allyRule, "EnemyAndAllyDamage", StringComparison.OrdinalIgnoreCase))
            {
                logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 增益动词 {Verb} 不得使用 EnemyAndAllyDamage",
                    method.ID, method.Name, index, effect.Verb);
                valid = false;
            }
            else if (string.Equals(allyRule, "EnemyAndAllyDamage", StringComparison.OrdinalIgnoreCase) && !effect.AllowFriendlyFire)
            {
                logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] 误伤未显式开启 AllowFriendlyFire，拒绝该效果",
                    method.ID, method.Name, index);
                valid = false;
            }
        }

        if (valid && verb == CombatMethodVerb.E03 &&
            !string.Equals(effect.ExtraInjuredMode?.Trim() ?? "Convert", "Convert", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(effect.ExtraInjuredMode?.Trim() ?? "Convert", "Append", StringComparison.OrdinalIgnoreCase))
        {
            logger?.Warning("战法[{Id}]「{Name}」效果[{Index}] E03 口径 [{Mode}] 非法（Convert/Append）",
                method.ID, method.Name, index, effect.ExtraInjuredMode);
            valid = false;
        }

        return valid;
    }

    /// <summary>
    /// 校验目标形态配置（开发文档 §2.7.1 / §6.1 F8）
    /// 逐项检查并累计全部问题，避免首项失败return把后面的非法值掩盖掉
    /// </summary>
    private static bool ValidateTarget(CombatMethod method, CombatTargetConfig target, ILogger logger)
    {
        bool valid = true;

        if (target.TargetShape < 0 || target.TargetShape > 2)
        {
            logger?.Warning("战法[{Id}]「{Name}」TargetShape={Shape} 非法（0=Self/1=Single/2=Area）",
                method.ID, method.Name, target.TargetShape);
            valid = false;
        }
        if (target.RangeMode < 0 || target.RangeMode > 3)
        {
            logger?.Warning("战法[{Id}]「{Name}」RangeMode={Mode} 非法（0=None/1=VisionAll/2=VisionRange/3=Line）",
                method.ID, method.Name, target.RangeMode);
            valid = false;
        }
        if (target.TargetShape == 0 && target.RangeMode != 0)
        {
            logger?.Warning("战法[{Id}]「{Name}」目标形态为 Self 时不得配置范围", method.ID, method.Name);
            valid = false;
        }
        if (target.TargetShape == 2 && target.RangeMode == 0)
        {
            logger?.Warning("战法[{Id}]「{Name}」目标形态为 Area 时必须配置 RangeMode", method.ID, method.Name);
            valid = false;
        }
        if (target.RangeValue < 0 || target.RangeValue > 5)
        {
            logger?.Warning("战法[{Id}]「{Name}」RangeValue={Value} 超出 [0,5]", method.ID, method.Name, target.RangeValue);
            valid = false;
        }
        if (target.RangeBasis < 0 || target.RangeBasis > 1)
        {
            logger?.Warning("战法[{Id}]「{Name}」RangeBasis={Basis} 非法（0=View/1=Attack）",
                method.ID, method.Name, target.RangeBasis);
            valid = false;
        }
        if (target.Anchor < 0 || target.Anchor > 1)
        {
            logger?.Warning("战法[{Id}]「{Name}」Anchor={Anchor} 非法（0=PrimaryTarget/1=Self）",
                method.ID, method.Name, target.Anchor);
            valid = false;
        }
        return valid;
    }

    /// <summary>
    /// 把 "E01"–"E22" 解析为枚举
    /// </summary>
    public static bool TryParseVerb(string text, out CombatMethodVerb verb)
    {
        verb = CombatMethodVerb.None;
        if (string.IsNullOrWhiteSpace(text)) return false;
        return Enum.TryParse(text.Trim(), true, out verb) && verb != CombatMethodVerb.None;
    }
}
